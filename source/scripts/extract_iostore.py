# -*- coding: utf-8 -*-
"""Unreal IoStore (.utoc/.ucas) extractor for the Game Asset Tool.

Recovers per-package payload bytes from .utoc/.ucas container pairs into
regular files (raw package recovery: the .uasset export-bundle chunk plus
its bulk siblings), NOT a full UE object/asset deserialization.

Protocol on stdout (same style as the other extractor scripts):
    PHASE:<name>            one line at startup
    TOTAL:<count>           number of .utoc containers found
    PROGRESS:<i>:<n>:<bytes>  after each container
    WARN:<file>:<message>   skipped or failed items (capped by MAX_WARNINGS)
    RESULT:<extracted>:<bytes>:<errors>:<renamed>:<skipped>   final line

Environment:
    GAME_PATH     game root or any folder containing .utoc files
    OUTPUT_PATH   extraction destination
    OPTIONAL_KEY  optional AES-256 key(s), hex or base64, whitespace/comma
                  separated (same acceptance rules as extract_unreal.py)

Format verified against (2026-12):
 * CUE4Parse FIoStoreTocHeader.cs / FIoStoreTocResource.cs / FIoOffsetAndLength.cs
   / FIoStoreTocCompressedBlockEntry.cs / FIoChunkId.cs and IoStoreReader.cs
   (github.com/FabianFG/CUE4Parse, master)
 * UEcastoc utoc.go (github.com/gitMenv/UEcastoc)
 * reverseengineering.wiki "Format:Unreal IoStore" (CUE4Parse-derived layout)

Layout summary (little endian):
 * .utoc: 144-byte header starting with the 16 ASCII bytes
   "-==--==--==--==-", then in file order:
   chunk ids (TOC entry count x 12 bytes: u64 chunk id, u16 chunk index
   (network order), u8 padding, u8 chunk type), chunk offset/length
   (count x 10 bytes: two big-endian 40-bit numbers), perfect-hash seeds
   (TOC version 4+: u32 seeds, version 5+: u32 overflow indices),
   compressed block entries (count x 12 bytes packed as u64 LE
   [40-bit .ucas offset | 24-bit compressed size] + u32 LE
   [24-bit uncompressed size | 8-bit compression method index]),
   optional AES-CTR IVs (TOC version 10+, not supported here),
   compression method names (count x name length bytes, ASCII, NUL
   padded; block method index 0 means store, n means name n-1),
   optional signatures (container flag Signed), the Zlib-compressed...
   rather, AES-encrypted-or-plain directory index (container flag
   Indexed, version 2+), then per-chunk metas (not read here).
 * .ucas: compression blocks addressed by the entries above; encrypted
   containers store each block padded to a 16-byte AES boundary.
 * Directory index (decrypted if the container flag Encrypted is set):
   FString mount point, then TArray<FIoDirectoryIndexEntry> (u32 name,
   u32 first child, u32 next sibling, u32 first file entry),
   TArray<FIoFileIndexEntry> (u32 name, u32 next file entry,
   u32 user data = TOC chunk index of the package's export-bundle
   chunk), TArray<FString> string table.

Design notes:
 * TOC versions 1..9 share the body layout for everything read here
   (versions 3+ only make the partition fields meaningful and versions
   4/5 insert the perfect-hash sections whose sizes come from the
   header); version 10+ (AES-CTR IVs) and unknown versions are skipped
   with a WARN, like partitioned containers (_s1.ucas/_s2.ucas...).
 * Encrypted containers need a key: without one every payload is
   skipped with WARN and an error is counted (the tool's previous
   "detected but not extracted" promise for keyless games).
 * AES-256-ECB (the classic IoStore mode, FAES::DecryptData) is the
   only cipher implemented; AES-CTR containers (TOC version 10) are
   skipped with WARN.
 * Oodle payloads need the pyuepak.oodle module (present in the dev and
   portable runtimes); if it is missing the affected payloads are
   skipped with WARN and counted, and the skip reason is reported.
"""
from __future__ import print_function

import base64
import io
import os
import struct
import sys
import zlib

try:
    from pyuepak.oodle import oodle as oodle_factory
except ImportError:
    oodle_factory = None

try:
    from pyuepak.aes_windows import aes_ecb_decrypt as _aes_ecb_decrypt
except ImportError:
    _aes_ecb_decrypt = None

MAX_WARNINGS = int(os.environ.get("MAX_WARNINGS", "120"))

_warn_count = [0]


def safe_getattr(obj, name, default=None):
    try:
        return getattr(obj, name)
    except Exception:
        return default


if sys.version_info[0] >= 3:
    # Re-wrap stdout/stderr as UTF-8 (same pattern as the other extractor
    # scripts) but only once: re-exec'ing this module must not create a
    # second wrapper whose GC would close the shared buffer.
    def _wrap_utf8(stream, flag_name):
        try:
            if safe_getattr(stream, flag_name, False) or not hasattr(stream, "buffer"):
                return stream
            wrapped = io.TextIOWrapper(stream.buffer, encoding="utf-8", errors="replace")
            setattr(wrapped, flag_name, True)
            return wrapped
        except Exception:
            return stream
    sys.stdout = _wrap_utf8(sys.stdout, "_iostore_wrapped")
    sys.stderr = _wrap_utf8(sys.stderr, "_iostore_wrapped")


def log(message):
    try:
        print(message)
        sys.stdout.flush()
    except Exception:
        pass


def log_warn(message):
    if _warn_count[0] >= MAX_WARNINGS:
        return
    _warn_count[0] += 1
    log("WARN:" + message)


# ---------------------------------------------------------------------------
# TOC format constants (see module docstring for the source references).
# ---------------------------------------------------------------------------

TOC_MAGIC = b"-==--==--==--==-"
TOC_HEADER_SIZE = 144
HEADER_STRUCT = struct.Struct("<16sBBH9IQ16sBBHIQI")  # 100 bytes, tail reserved

INVALID_ENTRY = 0xFFFFFFFF
TOC_VERSION_MIN = 1
TOC_VERSION_MAX = 9  # 10 (ContainerEncryptionMethod / AES-CTR IVs) unsupported

FLAG_COMPRESSED = 1 << 0
FLAG_ENCRYPTED = 1 << 1
FLAG_SIGNED = 1 << 2
FLAG_INDEXED = 1 << 3

CHUNK_TYPE_EXPORT_BUNDLE_DATA = 1  # UE5 numbering; UE4.26 used 2 (see below)
CHUNK_TYPE_INVALID = 0


def read_u40_be(data, offset):
    """Big-endian 40-bit unsigned int (FIoOffsetAndLength halves)."""
    return (data[offset] << 32) | (data[offset + 1] << 24) | \
        (data[offset + 2] << 16) | (data[offset + 3] << 8) | data[offset + 4]


def parse_block_entry(data, offset):
    """FIoStoreTocCompressedBlockEntry: u64 LE [offset:40|csize:24] + u32 LE
    [usize:24|method:8] -> (offset, compressed_size, uncompressed_size, method)."""
    packed64 = struct.unpack_from("<Q", data, offset)[0]
    packed32 = struct.unpack_from("<I", data, offset + 8)[0]
    block_offset = packed64 & 0xFFFFFFFFFF          # low 40 bits
    compressed_size = (packed64 >> 40) & 0xFFFFFF    # next 24 bits
    uncompressed_size = packed32 & 0xFFFFFF          # low 24 bits
    method_index = (packed32 >> 24) & 0xFF           # high 8 bits
    return block_offset, compressed_size, uncompressed_size, method_index


def parse_chunk_id(data, offset):
    """FIoChunkId: u64 chunk id, u16 chunk index (network order), u8 pad,
    u8 chunk type -> (chunk_id, chunk_index, chunk_type)."""
    chunk_id, chunk_index, _padding, chunk_type = struct.unpack_from("<QHBB", data, offset)
    chunk_index = ((chunk_index & 0xFF) << 8) | ((chunk_index >> 8) & 0xFF)
    return chunk_id, chunk_index, chunk_type


def align16(value):
    return (value + 15) & ~15


def parse_read_fstring(data, offset):
    """UE FString: i32 count, positive = ANSI bytes incl. NUL, negative =
    UTF-16LE, -count chars incl. NUL.  Returns (text, new_offset)."""
    count = struct.unpack_from("<i", data, offset)[0]
    offset += 4
    if count == 0:
        return "", offset
    if count > 0:
        end = offset + count
        if end > len(data):
            raise ValueError("directory index string truncated")
        return data[offset:end - 1].decode("utf-8", "replace"), end
    end = offset - count * 2
    if end > len(data):
        raise ValueError("directory index string truncated")
    return data[offset:end - 2].decode("utf-16-le", "replace"), end


def parse_directory_index(data):
    """Parse the (decrypted) FIoDirectoryIndexResource buffer.

    Returns a dict mapping TOC chunk index -> relative file path as stored
    in the directory index tree (mount point included, so callers strip
    leading "../" segments themselves).
    """
    offset = 0
    mount_point, offset = parse_read_fstring(data, offset)

    entry_count = struct.unpack_from("<I", data, offset)[0]
    offset += 4
    directories = []
    for _ in range(entry_count):
        name, first_child, next_sibling, first_file = struct.unpack_from("<IIII", data, offset)
        offset += 16
        directories.append((name, first_child, next_sibling, first_file))

    entry_count = struct.unpack_from("<I", data, offset)[0]
    offset += 4
    files = []
    for _ in range(entry_count):
        name, next_file, user_data = struct.unpack_from("<III", data, offset)
        offset += 12
        files.append((name, next_file, user_data))

    string_count = struct.unpack_from("<I", data, offset)[0]
    offset += 4
    strings = []
    for _ in range(string_count):
        text, offset = parse_read_fstring(data, offset)
        strings.append(text)

    if not directories:
        raise ValueError("directory index has no entries")

    # Iterative walk of the directory tree (root = entry 0), mirroring the
    # CUE4Parse IoStoreReader.ProcessIndex / ReadIndex traversal.
    chunk_names = {}
    pending = [(0, mount_point)]
    while pending:
        dir_index, prefix = pending.pop()
        if dir_index >= len(directories):
            raise ValueError("directory index entry out of range")
        name_index, first_child, next_sibling, first_file = directories[dir_index]
        directory_path = prefix
        if name_index != INVALID_ENTRY:
            if name_index >= len(strings):
                raise ValueError("directory index string index out of range")
            dir_name = strings[name_index]
            if dir_name:
                directory_path = _join_index_path(prefix, dir_name)
        if next_sibling != INVALID_ENTRY:
            pending.append((next_sibling, prefix))
        if first_child != INVALID_ENTRY:
            pending.append((first_child, directory_path))
        file_entry = first_file
        while file_entry != INVALID_ENTRY:
            if file_entry >= len(files):
                raise ValueError("directory index file entry out of range")
            file_name_index, next_file, user_data = files[file_entry]
            if file_name_index != INVALID_ENTRY:
                if file_name_index >= len(strings):
                    raise ValueError("directory index string index out of range")
                file_path = _join_index_path(directory_path, strings[file_name_index])
                if user_data != INVALID_ENTRY:
                    chunk_names[user_data] = file_path
            file_entry = next_file
    return chunk_names


def _join_index_path(prefix, name):
    if not prefix:
        return name
    if prefix.endswith("/"):
        return prefix + name
    return prefix + "/" + name


def normalize_name(value):
    """Sanitize a directory-index path for the output folder."""
    value = value.replace("\\", "/")
    # Drop the UE mount point ("../../../Game/..." -> "Game/...").
    parts = []
    for part in value.split("/"):
        if not part or part == ".":
            continue
        if part == "..":
            if parts:
                continue  # skip leading mount segments emitted by the index
            continue
        parts.append(part)
    cleaned = []
    for part in parts:
        clean = "".join(char for char in part if char not in '<>:"|?*\0')
        cleaned.append(clean or "asset")
    return "/".join(cleaned) if cleaned else "asset"


def safe_output_path(root, relative):
    root = os.path.abspath(root)
    candidate = os.path.abspath(os.path.join(root, normalize_name(relative)))
    if candidate != root and not candidate.startswith(root + os.sep):
        raise ValueError("Output path escapes the output folder.")
    return candidate


def unique_path(path):
    if not os.path.exists(path):
        return path, False
    stem, extension = os.path.splitext(path)
    suffix = 2
    while True:
        candidate = "{} ({}){}".format(stem, suffix, extension)
        if not os.path.exists(candidate):
            return candidate, True
        suffix += 1


def normalize_key(value):
    value = value.strip().strip("\"'")
    if value.lower().startswith("0x"):
        value = value[2:]
    if not value:
        return None
    try:
        decoded = bytes.fromhex(value) if len(value) == 64 else base64.b64decode(value, validate=True)
        return decoded.hex() if len(decoded) == 32 else None
    except (ValueError, TypeError):
        return None


def parse_keys(optional_key):
    # Same acceptance rules as extract_unreal.py: whitespace, comma and
    # semicolon separated hex or base64 candidates.
    keys = []
    for value in optional_key.replace(",", " ").replace(";", " ").split():
        key = normalize_key(value)
        if key and key not in keys:
            keys.append(key)
    return keys


def has_oodle():
    """True when the pyuepak oodle factory returned a working decoder."""
    if oodle_factory is None:
        return False
    return safe_getattr(oodle_factory(), "name", None) is not None


# ---------------------------------------------------------------------------
# Compression codecs.  Method names come from the TOC header (block entries
# reference them by index), so dispatch on the trimmed ASCII name.
# ---------------------------------------------------------------------------

def decompress_block(data, uncompressed_size, method_name, oodle_available):
    if method_name in ("None", "Store", ""):
        return data
    if method_name in ("Zlib", "ZlibArchive"):
        try:
            return zlib.decompress(data)
        except zlib.error:
            pass
        try:
            return zlib.decompress(data, wbits=-15)  # raw deflate fallback
        except zlib.error:
            return zlib.decompress(data, wbits=31)   # gzip fallback
    if method_name in ("Gzip", "GzipArchive"):
        try:
            return zlib.decompress(data, wbits=31)
        except zlib.error:
            return zlib.decompress(data)
    if method_name == "Oodle":
        if oodle_factory is None or not oodle_available:
            raise ValueError("Oodle-compressed payload but the Oodle decoder is unavailable")
        return oodle_factory().decompress(bytes(data), uncompressed_size)
    if method_name in ("Zstd", "ZstdArchive"):
        try:
            import zstandard
        except ImportError:
            raise ValueError("Zstd-compressed payload but the zstandard module is unavailable")
        return zstandard.ZstdDecompressor().decompress(data, max_output_size=uncompressed_size)
    if method_name in ("LZ4", "LZ4Archive"):
        try:
            import lz4.block
        except ImportError:
            raise ValueError("LZ4-compressed payload but the lz4 module is unavailable")
        return lz4.block.decompress(bytes(data), uncompressed_size=uncompressed_size)
    if method_name in ("Brotli", "BrotliArchive"):
        try:
            import brotli
        except ImportError:
            raise ValueError("Brotli-compressed payload but the brotli module is unavailable")
        return brotli.decompress(bytes(data))
    raise ValueError("unknown compression method %r" % method_name)


# ---------------------------------------------------------------------------
# Container parsing and extraction.
# ---------------------------------------------------------------------------

class IoStoreContainer(object):
    """Parsed .utoc plus lazily decoded chunks from its sibling .ucas."""

    def __init__(self, utoc_path):
        self.utoc_path = utoc_path
        self.stem = os.path.splitext(os.path.basename(utoc_path))[0]
        self.ucas_path = os.path.splitext(utoc_path)[0] + ".ucas"
        with open(utoc_path, "rb") as handle:
            toc_data = handle.read()
        if len(toc_data) < TOC_HEADER_SIZE:
            raise ValueError(".utoc file is smaller than the TOC header")
        self._parse_header(toc_data)
        self._parse_body(toc_data)
        self.ucas_size = os.path.getsize(self.ucas_path) if os.path.exists(self.ucas_path) else 0

    def _parse_header(self, toc_data):
        fields = HEADER_STRUCT.unpack_from(toc_data, 0)
        (magic, version, _r0, _r1, toc_header_size, entry_count,
         block_entry_count, block_entry_size, method_name_count,
         method_name_length, compression_block_size, directory_index_size,
         partition_count, container_id, encryption_key_guid, container_flags,
         encryption_method, _r4, perfect_hash_seeds_count, partition_size,
         chunks_without_perfect_hash_count) = fields
        if magic != TOC_MAGIC:
            raise ValueError("not an IoStore TOC (bad magic)")
        self.version = version
        self.toc_header_size = toc_header_size
        self.entry_count = entry_count
        self.block_entry_count = block_entry_count
        self.block_entry_size = block_entry_size
        self.method_name_count = method_name_count
        self.method_name_length = method_name_length or 32
        self.compression_block_size = compression_block_size
        self.directory_index_size = directory_index_size
        self.partition_count = partition_count
        self.container_id = container_id
        self.encryption_key_guid = encryption_key_guid
        self.container_flags = container_flags
        self.encryption_method = encryption_method
        self.perfect_hash_seeds_count = perfect_hash_seeds_count
        self.partition_size = partition_size
        self.chunks_without_perfect_hash_count = chunks_without_perfect_hash_count
        if version < TOC_VERSION_MIN or version > TOC_VERSION_MAX:
            raise ValueError("unsupported TOC version %d" % version)
        # The AES-CTR IV count lives at the offset 0x64 slot only in
        # version 10+ containers; older versions keep that slot reserved.
        if version >= 10 and len(toc_data) >= 0x68:
            self.encryption_iv_count = struct.unpack_from("<I", toc_data, 0x64)[0]
        else:
            self.encryption_iv_count = 0

    def _parse_body(self, toc_data):
        offset = TOC_HEADER_SIZE
        entry_count = self.entry_count

        self.chunk_ids = []
        for _ in range(entry_count):
            self.chunk_ids.append(parse_chunk_id(toc_data, offset))
            offset += 12

        self.chunk_offsets = []
        for _ in range(entry_count):
            chunk_offset = read_u40_be(toc_data, offset)
            chunk_length = read_u40_be(toc_data, offset + 5)
            offset += 10
            self.chunk_offsets.append((chunk_offset, chunk_length))

        # Perfect-hash sections (TOC version 4/5+); skipped, sizes come
        # from the header exactly like CUE4Parse FIoStoreTocResource.
        if self.version >= 4 and self.perfect_hash_seeds_count:
            offset += self.perfect_hash_seeds_count * 4
        if self.version >= 5 and self.chunks_without_perfect_hash_count:
            offset += self.chunks_without_perfect_hash_count * 4

        if self.block_entry_size and self.block_entry_size != 12:
            raise ValueError("unsupported compressed block entry size %d" % self.block_entry_size)
        self.blocks = []
        for _ in range(self.block_entry_count):
            self.blocks.append(parse_block_entry(toc_data, offset))
            offset += 12

        # AES-CTR IVs (TOC version 10+); unsupported, but must be skipped.
        if self.encryption_iv_count:
            offset += self.encryption_iv_count * 16

        self.methods = ["None"]
        for index in range(self.method_name_count):
            start = offset + index * self.method_name_length
            raw = toc_data[start:start + self.method_name_length]
            name = raw.split(b"\x00", 1)[0].decode("ascii", "replace").strip()
            self.methods.append(name)
        offset += self.method_name_count * self.method_name_length

        if self.container_flags & FLAG_SIGNED:
            if offset + 4 > len(toc_data):
                raise ValueError("signed TOC truncated")
            hash_size = struct.unpack_from("<I", toc_data, offset)[0]
            offset += 4 + 2 * hash_size + 20 * self.block_entry_count

        self.directory_index_offset = -1
        if self.version >= 2 and (self.container_flags & FLAG_INDEXED) and self.directory_index_size:
            self.directory_index_offset = offset
            offset += self.directory_index_size

        self.compressed_flag = bool(self.container_flags & FLAG_COMPRESSED)
        self.encrypted_flag = bool(self.container_flags & FLAG_ENCRYPTED)

    # -- payload decoding ---------------------------------------------------

    def _read_ucas(self, file_offset, size):
        if file_offset < 0 or size < 0 or file_offset + size > self.ucas_size:
            raise ValueError("payload extends past the end of %s" % os.path.basename(self.ucas_path))
        with open(self.ucas_path, "rb") as handle:
            handle.seek(file_offset)
            data = handle.read(size)
        if len(data) != size:
            raise ValueError("short read from the .ucas container")
        return data

    def read_region(self, offset, length, aes_key):
        """Decode a chunk payload region starting at .ucas 'offset'.

        Blocks are spliced per the compression block map: each block is
        read (padded to the AES boundary when the container is
        encrypted), decrypted with AES-256-ECB, then decompressed with
        the method named by its block entry.
        """
        if length == 0:
            return b""
        block_size = self.compression_block_size or (1 << 30)
        partition_size = self.partition_size or ((1 << 64) - 1)
        first_block = offset // block_size
        offset_in_block = offset % block_size
        remaining = length
        pieces = []
        block_index = first_block
        while remaining > 0:
            if block_index >= len(self.blocks):
                raise ValueError("compression block map is too short for the payload")
            block_offset, compressed_size, uncompressed_size, method_index = self.blocks[block_index]
            raw_size = align16(compressed_size) if self.encrypted_flag else compressed_size
            data = self._read_ucas(block_offset % partition_size, raw_size)
            if self.encrypted_flag:
                if aes_key is None:
                    raise ValueError("payload is AES-encrypted but no key was provided")
                if _aes_ecb_decrypt is None:
                    raise ValueError("payload is AES-encrypted but the AES module is unavailable")
                data = _aes_ecb_decrypt(bytes.fromhex(aes_key), data)
            method_name = self.methods[method_index] if method_index < len(self.methods) else None
            if method_name is None:
                raise ValueError("compression method index %d is out of range" % method_index)
            if method_name != "None" or compressed_size != uncompressed_size:
                data = decompress_block(data[:compressed_size], uncompressed_size, method_name, has_oodle())
            if len(data) < uncompressed_size:
                raise ValueError("block decompressed to %d instead of %d bytes" % (len(data), uncompressed_size))
            take = min(block_size - offset_in_block, remaining)
            if take <= 0:
                raise ValueError("invalid payload region crossing compression blocks")
            pieces.append(data[offset_in_block:offset_in_block + take])
            offset_in_block = 0
            remaining -= take
            block_index += 1
        return b"".join(pieces)


def find_containers(game_path, output_path):
    """Collect .utoc paths under game_path, skipping the output subtree."""
    output_abs = os.path.abspath(output_path)
    result = []
    for root, directories, files in os.walk(game_path):
        directories[:] = [
            name for name in directories
            if not os.path.abspath(os.path.join(root, name)).startswith(output_abs + os.sep)
        ]
        for name in sorted(files):
            if name.lower().endswith(".utoc"):
                result.append(os.path.join(root, name))
    return sorted(set(result))


def _package_suffix(chunk_type, base_type):
    """Map a sibling chunk type onto an output extension.

    Verified against CUE4Parse FIoChunkId.GetExtension: ExportBundleData
    -> .uasset, BulkData -> .ubulk, OptionalBulkData -> .uptnl,
    MemoryMappedBulkData -> .m.ubulk (UE4.26 shifted the numbers by one
    but the relative order is identical, so base-relative offsets work
    for both numberings).
    """
    delta = chunk_type - base_type
    if delta == 0:
        return ".uasset"
    if delta == 1:
        return ".ubulk"
    if delta == 2:
        return ".uptnl"
    if delta == 3:
        return ".m.ubulk"
    return ".upack"


def _split_index_name(name):
    """Return (stem, base_file_name) for a directory index file name."""
    last = name.rsplit("/", 1)[-1]
    if "." in last and not last.startswith("."):
        return name[: len(name) - len(last)] + last.rsplit(".", 1)[0], name
    return name, name + ".uasset"


def plan_container_packages(container, chunk_names):
    """Resolve directory-index names onto chunk indices.

    Returns (plans, unhandled_count) where plans maps a TOC chunk index to
    its output file name and unhandled_count counts chunks that stay
    inside the container (unnamed index/metadata chunks, optional
    segments, chunk types outside the per-package set).
    """
    # Group chunk indices by chunk id once (O(n)); per-package sibling
    # lookup then only scans that package's own chunks.
    siblings = {}
    for index in range(len(container.chunk_ids)):
        chunk_id = container.chunk_ids[index][0]
        siblings.setdefault(chunk_id, []).append(index)

    plans = {}
    seen_keys = set()
    handled = set()
    for chunk_index, raw_name in sorted(chunk_names.items()):
        if chunk_index >= len(container.chunk_ids) or chunk_index in handled:
            continue
        chunk_id, _chunk_index_field, base_type = container.chunk_ids[chunk_index]
        raw_name = normalize_name(raw_name)
        if not raw_name:
            continue
        stem, base_file_name = _split_index_name(raw_name)
        plans[chunk_index] = base_file_name
        handled.add(chunk_index)
        for sibling_index in siblings.get(chunk_id, ()):
            if sibling_index in handled:
                continue
            sib_index_field, sib_type = container.chunk_ids[sibling_index][1:]
            if sib_type == base_type:
                continue
            key = (chunk_id, sib_type)
            if key in seen_keys:
                continue
            # Prefer the main segment (chunk index 0); optional segments
            # (non-zero chunk index) stay inside the container.
            if sib_index_field != 0:
                continue
            seen_keys.add(key)
            plans[sibling_index] = stem + _package_suffix(sib_type, base_type)
            handled.add(sibling_index)
    unhandled = len(container.chunk_ids) - len(handled)
    return plans, unhandled


def try_key_on_directory_index(container, toc_data, key):
    """Decrypt the directory index with 'key' and try to parse it."""
    start = container.directory_index_offset
    size = container.directory_index_size
    if start < 0 or size <= 0:
        return None
    end = min(len(toc_data), start + size)
    encrypted = toc_data[start:end]
    if _aes_ecb_decrypt is None:
        raise ValueError("container is AES-encrypted but the AES module is unavailable")
    padded = encrypted[: align16(len(encrypted))]
    if len(padded) < len(encrypted):
        padded = encrypted + b"\x00" * (align16(len(encrypted)) - len(encrypted))
    try:
        decrypted = _aes_ecb_decrypt(bytes.fromhex(key), padded)
    except Exception:
        return None
    try:
        return parse_directory_index(decrypted[:size])
    except Exception:
        return None


def extract_container(utoc_path, container_output, keys, manifest_lines):
    """Extract one .utoc/.ucas pair.  Returns (extracted, bytes, errors,
    renamed, skipped)."""
    extracted = 0
    byte_count = 0
    errors = 0
    renamed = 0
    skipped = 0

    label = os.path.basename(utoc_path)
    try:
        container = IoStoreContainer(utoc_path)
    except Exception as exc:
        log_warn(label + ": " + str(exc))
        return 0, 0, 1, 0, 1

    if not os.path.exists(container.ucas_path):
        log_warn(label + ": sibling .ucas container is missing")
        return 0, 0, 1, 0, 1
    if container.partition_count > 1:
        log_warn(label + ": partitioned IoStore containers (_s1/_s2...) are not supported")
        return 0, 0, 1, 0, 1
    if container.encryption_iv_count:
        log_warn(label + ": AES-CTR IoStore containers (TOC version 10+) are not supported")
        return 0, 0, 1, 0, 1

    with open(utoc_path, "rb") as handle:
        toc_data = handle.read()

    aes_key = None
    if container.encrypted_flag:
        if not keys:
            log_warn(label + ": container is AES-encrypted but no key was provided")
        elif _aes_ecb_decrypt is None:
            log_warn(label + ": container is AES-encrypted but the AES module is unavailable")
        else:
            for key in keys:
                chunk_names = try_key_on_directory_index(container, toc_data, key)
                if chunk_names is not None:
                    aes_key = key
                    break
            if aes_key is None:
                log_warn(label + ": none of the provided keys decrypts this container")
    else:
        chunk_names = None
        if container.directory_index_offset >= 0 and container.directory_index_size:
            try:
                chunk_names = parse_directory_index(
                    toc_data[container.directory_index_offset:
                             container.directory_index_offset + container.directory_index_size])
            except Exception as exc:
                log_warn(label + ": directory index is unreadable: " + str(exc))
                chunk_names = None

    if container.encrypted_flag and aes_key is None:
        # Keyless encrypted container: report every package as skipped and
        # count one error, matching the previous not-extracted behaviour.
        skipped += max(container.entry_count, 1)
        errors += 1
        manifest_lines.append("?\t-\t(encrypted, no key)\t0\t0\tAES-256-ECB")
        return extracted, byte_count, errors, renamed, skipped

    chunk_names = chunk_names or {}
    plans, unhandled = plan_container_packages(container, chunk_names)
    if unhandled:
        log_warn(label + ": %d non-package chunk(s) stay inside the container" % unhandled)
        skipped += unhandled

    for chunk_index in sorted(plans):
        output_name = plans[chunk_index]
        chunk_offset, chunk_length = container.chunk_offsets[chunk_index]
        try:
            payload = container.read_region(chunk_offset, chunk_length, aes_key)
            destination = safe_output_path(container_output, output_name)
            destination, was_renamed = unique_path(destination)
            os.makedirs(os.path.dirname(destination), exist_ok=True)
            with open(destination, "wb") as output:
                output.write(payload)
            extracted += 1
            byte_count += len(payload)
            renamed += int(was_renamed)
            chunk_id, _chunk_index_field, chunk_type = container.chunk_ids[chunk_index]
            block_offset = container.chunk_offsets[chunk_index][0]
            method = "-"
            if container.blocks:
                first_block = block_offset // (container.compression_block_size or (1 << 30))
                if first_block < len(container.blocks):
                    method = container.methods[container.blocks[first_block][3]]
            manifest_lines.append("0x%016X\t%d\t%s\t%d\t%d\t%s" % (
                chunk_id, chunk_type, output_name, chunk_offset, len(payload), method))
        except Exception as exc:
            reason = str(exc).strip() or exc.__class__.__name__
            skipped += 1
            log_warn(label + ": %s: %s" % (output_name, reason))
            manifest_lines.append("?\t?\t%s\t%d\t%d\tskipped (%s)" % (
                output_name, chunk_offset, chunk_length, reason))
    return extracted, byte_count, errors, renamed, skipped


def main():
    log("PHASE:iostore")
    game_path = os.environ.get("GAME_PATH", "")
    output_path = os.environ.get("OUTPUT_PATH", "")
    keys = parse_keys(os.environ.get("OPTIONAL_KEY", ""))
    if keys:
        log("AES key candidate(s) from OPTIONAL_KEY: %d" % len(keys))
    if oodle_factory is not None:
        log("Oodle decoder: %s" % (safe_getattr(oodle_factory(), "name", "unavailable") or "unavailable"))
    else:
        log("Oodle decoder: pyuepak.oodle is unavailable")

    if not game_path or not os.path.isdir(game_path):
        log_warn("game_path:%s:not a directory" % (game_path or "(empty)"))
        log("RESULT:0:0:0:0:0")
        return 0

    try:
        os.makedirs(output_path, exist_ok=True)
    except Exception as exc:
        log_warn("output:%s: %s" % (output_path, exc))
        log("RESULT:0:0:1:0:0")
        return 0

    containers = find_containers(game_path, output_path)
    log("TOTAL:%d" % len(containers))

    extracted = 0
    byte_count = 0
    errors = 0
    renamed = 0
    skipped = 0
    for index, utoc_path in enumerate(containers):
        manifest_lines = []
        container_output = os.path.join(output_path, normalize_name(
            os.path.splitext(os.path.basename(utoc_path))[0]))
        try:
            current = extract_container(utoc_path, container_output, keys, manifest_lines)
            extracted += current[0]
            byte_count += current[1]
            errors += current[2]
            renamed += current[3]
            skipped += current[4]
        except Exception as exc:
            errors += 1
            log_warn(os.path.basename(utoc_path) + ": extraction failed: " + str(exc))
        if manifest_lines:
            try:
                os.makedirs(container_output, exist_ok=True)
                manifest = os.path.join(
                    container_output,
                    os.path.splitext(os.path.basename(utoc_path))[0] + ".manifest.tsv")
                with open(manifest, "w", encoding="utf-8") as output:
                    header = "package_id\tchunk_type\tname\toffset\tsize\tcompression"
                    output.write("\n".join([header] + manifest_lines) + "\n")
            except Exception as exc:
                log_warn(os.path.basename(utoc_path) + ": manifest write failed: " + str(exc))
        log("PROGRESS:%d:%d:%d" % (index + 1, len(containers), byte_count))

    log("RESULT:%d:%d:%d:%d:%d" % (extracted, byte_count, errors, renamed, skipped))
    return 0


if __name__ == "__main__":
    sys.exit(main())
