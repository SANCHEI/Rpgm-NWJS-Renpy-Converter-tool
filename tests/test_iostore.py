# -*- coding: utf-8 -*-
"""Standalone tests for the Unreal IoStore (.utoc/.ucas) extractor.

Run directly (no pytest):  python tests/test_iostore.py
Exit code 0 = success.

The tests SYNTHESIZE minimal .utoc/.ucas pairs (TOC header + directory
index + compression block maps built here from scratch, following the
layout verified against CUE4Parse FIoStoreTocHeader/FIoStoreTocResource/
FIoOffsetAndLength/FIoStoreTocCompressedBlockEntry/FIoChunkId, UEcastoc
utoc.go and the reverseengineering.wiki "Format:Unreal IoStore" page) and
check the extractor end to end through its stdout protocol.

Oodle payloads cannot be produced in Python, so the Oodle path is
verified at unit level: block-map/method-name parsing plus the graceful
"WARN + skipped" behaviour when Oodle decoding fails or is unavailable.

Covered cases:
  (a) Zlib container, 3 named packages (one with a .ubulk sibling, one
      name without an extension) -> files extracted with the names and
      payloads from the directory index, multi-block splicing, manifest.
  (b) Zstd container (skipped when the zstandard module is absent).
  (c) Store (no compression) container.
  (d) AES-encrypted container + OPTIONAL_KEY -> decrypts correctly
      (skipped when the interpreter lacks the AES module).
  (e) AES-encrypted container without a key -> payloads skipped, WARN
      raised, protocol-correct RESULT, exit code 0.
  (f) Unknown TOC version -> WARN, nothing crashes, exit code 0.
  (g) End-to-end subprocess run with GAME_PATH/OUTPUT_PATH env vars and
      RESULT line format checks.
  (h) Empty folder -> RESULT:0:0:0:0:0, exit code 0.
  (i) Unit-level asserts: big-endian 40-bit offset/length decode, packed
      compression block entry decode, chunk-type -> extension mapping,
      mount-point stripping, and the Oodle block-map path.
"""
from __future__ import print_function

import importlib.util
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
SCRIPT = os.path.join(ROOT, "source", "scripts", "extract_iostore.py")

TOC_MAGIC = b"-==--==--==--==-"
INVALID_ENTRY = 0xFFFFFFFF
FLAG_COMPRESSED = 1
FLAG_ENCRYPTED = 2
FLAG_INDEXED = 8

try:
    import zstandard as _zstandard
    HAVE_ZSTD = True
except ImportError:
    HAVE_ZSTD = False

try:
    import pyuepak  # noqa: F401  (presence implies the AES shim is there)
    from pyuepak.aes_windows import aes_ecb_decrypt as _pyuepak_ecb_decrypt
    HAVE_AES = True
except ImportError:
    HAVE_AES = False

try:
    from Crypto.Cipher import AES as _AES
    HAVE_CRYPTO = True
except ImportError:
    HAVE_CRYPTO = False


# ---------------------------------------------------------------------------
# Synthetic container builder (mirrors the verified on-disk layout).
# ---------------------------------------------------------------------------

def _pack_fstring(text):
    data = text.encode("utf-8") + b"\x00"
    return struct.pack("<i", len(data)) + data


def _build_directory_index(mount_point, file_paths):
    """file_paths: list of (index path, TOC chunk index).

    Returns the FIoDirectoryIndexResource buffer: mount point FString,
    TArray<FIoDirectoryIndexEntry>, TArray<FIoFileIndexEntry>,
    TArray<FString> string table.
    """
    strings = []
    string_index = {}

    def intern(text):
        if text not in string_index:
            string_index[text] = len(strings)
            strings.append(text)
        return string_index[text]

    groups = {}
    order = []
    for path, chunk_index in file_paths:
        if "/" in path:
            dirname, basename = path.rsplit("/", 1)
        else:
            dirname, basename = "", path
        if dirname not in groups:
            groups[dirname] = []
            order.append(dirname)
        groups[dirname].append((basename, chunk_index))

    files = []       # (name, next_file, user_data)
    file_ranges = {}  # dirname -> (first file index, count)
    for dirname in order:
        file_ranges[dirname] = (len(files), len(groups[dirname]))
        for basename, chunk_index in groups[dirname]:
            files.append((intern(basename), INVALID_ENTRY, chunk_index))
    for dirname in order:
        first, count = file_ranges[dirname]
        for local in range(count - 1):
            name, _next, user_data = files[first + local]
            files[first + local] = (name, first + local + 1, user_data)

    directories = []  # (name, first_child, next_sibling, first_file)
    root_files = groups.get("", [])
    subdirs = [dirname for dirname in order if dirname]
    first_subdir = 1 if subdirs else INVALID_ENTRY
    directories.append((INVALID_ENTRY, first_subdir, INVALID_ENTRY,
                        file_ranges[""][0] if root_files else INVALID_ENTRY))
    for position, dirname in enumerate(subdirs):
        next_sibling = position + 1 if position + 1 < len(subdirs) else INVALID_ENTRY
        directories.append((intern(dirname), INVALID_ENTRY, next_sibling,
                            file_ranges[dirname][0]))

    buffer = _pack_fstring(mount_point)
    buffer += struct.pack("<I", len(directories))
    for entry in directories:
        buffer += struct.pack("<IIII", *entry)
    buffer += struct.pack("<I", len(files))
    for entry in files:
        buffer += struct.pack("<III", *entry)
    buffer += struct.pack("<I", len(strings))
    for text in strings:
        buffer += _pack_fstring(text)
    return buffer


def _pack_header(version, entry_count, block_count, method_count, method_length,
                 block_size, directory_index_size, flags, container_id):
    header = struct.pack("<16sBBH", TOC_MAGIC, version, 0, 0)
    header += struct.pack("<9I", 144, entry_count, block_count, 12,
                          method_count, method_length, block_size,
                          directory_index_size, 1)
    header += struct.pack("<Q", container_id)
    header += struct.pack("<16s", b"\x00" * 16)
    header += struct.pack("<BBHI", flags, 0, 0, 0)
    header += struct.pack("<Q", 0)          # PartitionSize (unused for v1/v2)
    header += struct.pack("<I", 0)          # TocChunksWithoutPerfectHashCount
    header += b"\x00" * 44                  # reserved tail up to 144 bytes
    assert len(header) == 144
    return header


def _u40_be(value):
    return struct.pack(">Q", value)[3:8]


def _aes_ecb_encrypt(key, data):
    if not HAVE_CRYPTO:
        raise RuntimeError("pycryptodome is required to build encrypted fixtures")
    cipher = _AES.new(key, _AES.MODE_ECB)
    return cipher.encrypt(data)


def _compress_block(payload, method_name):
    if method_name == "":
        return payload
    if method_name == "Zlib":
        return zlib.compress(payload)
    if method_name == "Zstd":
        return _zstandard.ZstdCompressor().compress(payload)
    if method_name == "Oodle":
        # Real Oodle frames cannot be produced in Python; the payload is
        # deliberately not valid Oodle data so the extractor must WARN and
        # skip the affected entries instead of crashing.
        return b"NOT-OODLE-DATA-" + payload[:8]
    raise ValueError("unsupported fixture method %r" % method_name)


def build_container(game_dir, stem, packages, method_name="",
                    aes_key=None, toc_version=2, block_size=64):
    """Write <stem>.utoc + <stem>.ucas into game_dir.

    packages: list of dicts {"name": index path, "base": payload bytes,
    "bulk": optional .ubulk payload bytes}.  The base chunk carries the
    directory-index file name (the export-bundle / .uasset chunk), bulk
    becomes its type+1 sibling.
    """
    method_names = [name for name in [method_name] if name]
    chunks = []      # (chunk_id, chunk_index, chunk_type, payload)
    file_paths = []  # (index path, TOC chunk index)
    chunk_cursor = 0
    for position, package in enumerate(packages):
        chunk_id = position + 1
        chunks.append((chunk_id, 0, 1, package["base"]))
        file_paths.append((package["name"], chunk_cursor))
        chunk_cursor += 1
        if package.get("bulk") is not None:
            chunks.append((chunk_id, 0, 2, package["bulk"]))
            chunk_cursor += 1

    # Compression block map.  Chunk offsets live in the block-aligned
    # "uncompressed" domain; on-disk .ucas offsets advance independently
    # by compressed size (padded to the AES boundary when encrypted).
    ucas = bytearray()
    blocks = []
    disk_cursor = 0           # on-disk .ucas offset cursor
    for _chunk_id, _chunk_index, _chunk_type, payload in chunks:
        for start in range(0, len(payload), block_size):
            piece = payload[start:start + block_size]
            compressed = _compress_block(piece, method_name)
            on_disk = compressed
            if aes_key is not None:
                padded = compressed + b"\x00" * ((-len(compressed)) % 16)
                on_disk = _aes_ecb_encrypt(aes_key, padded)
            blocks.append((disk_cursor, len(compressed), len(piece), len(method_names)))
            ucas += on_disk
            disk_cursor += len(on_disk)

    # Chunk offsets live in the block-aligned uncompressed domain; each
    # chunk owns ceil(length / block_size) consecutive block entries.
    offsets = []
    block_cursor = 0
    for _chunk_id, _chunk_index, _chunk_type, payload in chunks:
        offsets.append((block_cursor * block_size, len(payload)))
        block_cursor += (len(payload) + block_size - 1) // block_size

    index_buffer = _build_directory_index("../../../", file_paths)
    directory_index = index_buffer
    if aes_key is not None:
        padded = index_buffer + b"\x00" * ((-len(index_buffer)) % 16)
        directory_index = _aes_ecb_encrypt(aes_key, padded)

    flags = FLAG_INDEXED
    if method_name:
        flags |= FLAG_COMPRESSED
    if aes_key is not None:
        flags |= FLAG_ENCRYPTED

    method_length = 32
    toc = _pack_header(toc_version, len(chunks), len(blocks), len(method_names),
                       method_length, block_size, len(directory_index), flags, 0x1000)
    for chunk_id, chunk_index, chunk_type, _payload in chunks:
        toc += struct.pack("<QHBB", chunk_id, chunk_index, 0, chunk_type)
    for chunk_offset, chunk_length in offsets:
        toc += _u40_be(chunk_offset) + _u40_be(chunk_length)
    for block_offset, compressed_size, uncompressed_size, method_index in blocks:
        packed64 = block_offset | (compressed_size << 40)
        packed32 = uncompressed_size | (method_index << 24)
        toc += struct.pack("<QI", packed64, packed32)
    for name in method_names:
        toc += name.encode("ascii") + b"\x00" * (method_length - len(name))
    toc += directory_index

    with open(os.path.join(game_dir, stem + ".utoc"), "wb") as handle:
        handle.write(toc)
    with open(os.path.join(game_dir, stem + ".ucas"), "wb") as handle:
        handle.write(bytes(ucas))
    return chunks, offsets


# ---------------------------------------------------------------------------
# Test helpers.
# ---------------------------------------------------------------------------

def run_script(game_path, optional_key=""):
    output_path = game_path + "_out"
    os.makedirs(output_path, exist_ok=True)
    env = dict(os.environ)
    env["GAME_PATH"] = game_path
    env["OUTPUT_PATH"] = output_path
    env["OPTIONAL_KEY"] = optional_key
    proc = subprocess.run([sys.executable, SCRIPT], capture_output=True,
                          text=True, env=env)
    match = re.search(r"^RESULT:(\d+):(\d+):(\d+):(\d+):(\d+)\s*$",
                      proc.stdout, re.MULTILINE)
    result = tuple(int(group) for group in match.groups()) if match else None
    warns = [line for line in proc.stdout.splitlines() if line.startswith("WARN:")]
    return output_path, proc, result, warns


def load_module():
    scripts_dir = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "source", "scripts")
    if scripts_dir not in sys.path:
        sys.path.insert(0, scripts_dir)
    spec = importlib.util.spec_from_file_location("extract_iostore", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


FAILURES = []


def check(condition, message):
    if condition:
        print("  ok - " + message)
    else:
        print("  FAIL - " + message)
        FAILURES.append(message)


def read(path):
    with open(path, "rb") as handle:
        return handle.read()


# ---------------------------------------------------------------------------
# Cases.
# ---------------------------------------------------------------------------

def case_a_zlib(module, workdir):
    print("(a) zlib container with 3 named packages")
    game = os.path.join(workdir, "a_game")
    os.makedirs(game)
    payload_one = b"ALPHA-EXPORT-BUNDLE-" + os.urandom(180)
    payload_bulk = b"ALPHA-BULK-" + os.urandom(100)
    payload_two = b"BETA-EXPORT-BUNDLE-" + os.urandom(150)
    payload_three = b"NOEXT-EXPORT-BUNDLE-" + os.urandom(120)
    build_container(game, "pakchunk0", [
        {"name": "Content/Alpha.uasset", "base": payload_one, "bulk": payload_bulk},
        {"name": "Content/Beta.uasset", "base": payload_two},
        {"name": "Content/NoExt", "base": payload_three},
    ], method_name="Zlib", block_size=64)

    output_path, proc, result, warns = run_script(game)
    check(proc.returncode == 0, "exit code 0")
    check(result == (4, len(payload_one) + len(payload_bulk) + len(payload_two) + len(payload_three), 0, 0, 0),
          "RESULT counters: extracted=4 bytes=payload total errors=0 (got %r)" % (result,))
    expected = [
        ("Content/Alpha.uasset", payload_one),
        ("Content/Alpha.ubulk", payload_bulk),
        ("Content/Beta.uasset", payload_two),
        ("Content/NoExt.uasset", payload_three),
    ]
    for relative, payload in expected:
        path = os.path.join(output_path, "pakchunk0", relative.replace("/", os.sep))
        check(os.path.isfile(path) and read(path) == payload,
              "file %s extracted with correct payload" % relative)
    manifest = os.path.join(output_path, "pakchunk0", "pakchunk0.manifest.tsv")
    check(os.path.isfile(manifest), "manifest.tsv written")
    if os.path.isfile(manifest):
        lines = read(manifest).decode("utf-8").splitlines()
        check(lines[0].split("\t") == ["package_id", "chunk_type", "name", "offset", "size", "compression"],
              "manifest header columns")
        check(len(lines) == 5 and all(line.count("\t") == 5 for line in lines[1:]),
              "manifest has one row per extracted chunk")


def case_b_zstd(module, workdir):
    print("(b) zstd container")
    if not HAVE_ZSTD:
        print("  SKIP - zstandard module is not available in this interpreter")
        return
    game = os.path.join(workdir, "b_game")
    os.makedirs(game)
    payload = b"ZSTD-PACKAGE-" + os.urandom(220)
    build_container(game, "zstdpak", [
        {"name": "Content/Zed.uasset", "base": payload},
    ], method_name="Zstd", block_size=128)

    output_path, proc, result, warns = run_script(game)
    check(proc.returncode == 0, "exit code 0")
    check(result == (1, len(payload), 0, 0, 0), "RESULT counters (got %r)" % (result,))
    path = os.path.join(output_path, "zstdpak", "Content", "Zed.uasset")
    check(os.path.isfile(path) and read(path) == payload, "payload decoded via zstd")


def case_c_store(module, workdir):
    print("(c) store (no compression) container")
    game = os.path.join(workdir, "c_game")
    os.makedirs(game)
    payload_one = b"STORE-ONE-" + os.urandom(70)
    payload_two = b"STORE-TWO-" + os.urandom(30)
    build_container(game, "storepak", [
        {"name": "Data/One.uasset", "base": payload_one},
        {"name": "Data/Two.uasset", "base": payload_two},
    ], method_name="", block_size=64)

    output_path, proc, result, warns = run_script(game)
    check(proc.returncode == 0, "exit code 0")
    check(result == (2, len(payload_one) + len(payload_two), 0, 0, 0),
          "RESULT counters (got %r)" % (result,))
    for relative, payload in (("Data/One.uasset", payload_one), ("Data/Two.uasset", payload_two)):
        path = os.path.join(output_path, "storepak", relative.replace("/", os.sep))
        check(os.path.isfile(path) and read(path) == payload, "store payload %s" % relative)


def case_d_aes(module, workdir):
    print("(d) AES-encrypted container with OPTIONAL_KEY")
    if not HAVE_AES or not HAVE_CRYPTO:
        print("  SKIP - pyuepak AES shim or pycryptodome not available in this interpreter")
        return
    game = os.path.join(workdir, "d_game")
    os.makedirs(game)
    key = bytes(range(32))
    payload = b"SECRET-PACKAGE-" + os.urandom(200)
    build_container(game, "secretpak", [
        {"name": "Vault/Hidden.uasset", "base": payload},
    ], method_name="Zlib", aes_key=key, block_size=64)

    output_path, proc, result, warns = run_script(game, optional_key=key.hex())
    check(proc.returncode == 0, "exit code 0")
    check(result == (1, len(payload), 0, 0, 0), "RESULT counters (got %r)" % (result,))
    path = os.path.join(output_path, "secretpak", "Vault", "Hidden.uasset")
    check(os.path.isfile(path) and read(path) == payload, "AES payload decrypted correctly")


def case_e_aes_no_key(module, workdir):
    print("(e) AES-encrypted container without a key")
    if not HAVE_CRYPTO:
        print("  SKIP - pycryptodome is not available to build the encrypted fixture")
        return
    game = os.path.join(workdir, "e_game")
    os.makedirs(game)
    payload = b"LOCKED-" + os.urandom(120)
    build_container(game, "lockedpak", [
        {"name": "Vault/Locked.uasset", "base": payload},
    ], method_name="Zlib", aes_key=bytes(range(32)), block_size=64)

    output_path, proc, result, warns = run_script(game)
    check(proc.returncode == 0, "exit code 0")
    check(result is not None and result[0] == 0, "nothing extracted (got %r)" % (result,))
    check(result is not None and result[2] >= 1, "error counted (got %r)" % (result,))
    check(result is not None and result[4] >= 1, "payload skipped (got %r)" % (result,))
    check(any("no key" in warn.lower() for warn in warns), "WARN mentions the missing key")


def case_f_unknown_version(module, workdir):
    print("(f) unknown TOC version")
    game = os.path.join(workdir, "f_game")
    os.makedirs(game)
    payload = b"FUTURE-" + os.urandom(80)
    build_container(game, "futurepak", [
        {"name": "Content/Future.uasset", "base": payload},
    ], method_name="Zlib", toc_version=99, block_size=64)

    output_path, proc, result, warns = run_script(game)
    check(proc.returncode == 0, "exit code 0 (no crash)")
    check(result is not None and result[0] == 0, "nothing extracted (got %r)" % (result,))
    check(result is not None and result[2] >= 1, "error counted (got %r)" % (result,))
    check(any("version" in warn.lower() for warn in warns), "WARN mentions the version")


def case_g_subprocess(module, workdir):
    print("(g) end-to-end subprocess run + RESULT line format")
    game = os.path.join(workdir, "g_game")
    os.makedirs(game)
    payload = b"PIPELINE-" + os.urandom(90)
    build_container(game, "wirepak", [
        {"name": "Content/Wire.uasset", "base": payload},
    ], method_name="Zlib", block_size=64)

    output_path, proc, result, warns = run_script(game, optional_key="")
    check(proc.returncode == 0, "exit code 0")
    check(result == (1, len(payload), 0, 0, 0), "RESULT counters (got %r)" % (result,))
    check(re.search(r"^PHASE:iostore\s*$", proc.stdout, re.MULTILINE) is not None, "PHASE line")
    check(re.search(r"^TOTAL:1\s*$", proc.stdout, re.MULTILINE) is not None, "TOTAL line")
    check(re.search(r"^PROGRESS:1:1:\d+\s*$", proc.stdout, re.MULTILINE) is not None, "PROGRESS line")
    check(re.search(r"^RESULT:\d+:\d+:\d+:\d+:\d+\s*$", proc.stdout, re.MULTILINE) is not None,
          "RESULT line format")


def case_h_empty(module, workdir):
    print("(h) empty folder")
    game = os.path.join(workdir, "h_game")
    os.makedirs(game)
    output_path, proc, result, warns = run_script(game)
    check(proc.returncode == 0, "exit code 0")
    check(result == (0, 0, 0, 0, 0), "RESULT:0:0:0:0:0 (got %r)" % (result,))


def case_i_unit(module, workdir):
    print("(i) unit-level block-map and helper asserts")
    check(module.read_u40_be(b"\x01\xff\xff\xff\xff", 0) == 0x1FFFFFFFF,
          "big-endian 40-bit offset/length decode")
    packed64 = (0x123456789A) | (0x0BCDEF << 40)
    packed32 = 0x0FEDCB | (3 << 24)
    entry = module.parse_block_entry(struct.pack("<QI", packed64, packed32), 0)
    check(entry == (0x123456789A, 0x0BCDEF, 0x0FEDCB, 3),
          "packed compression block entry decode (offset, csize, usize, method)")
    check(module._package_suffix(1, 1) == ".uasset" and
          module._package_suffix(2, 1) == ".ubulk" and
          module._package_suffix(3, 1) == ".uptnl" and
          module._package_suffix(4, 1) == ".m.ubulk" and
          module._package_suffix(5, 1) == ".upack" and
          module._package_suffix(3, 2) == ".ubulk",
          "chunk-type to extension mapping (UE5 and UE4.26 numberings)")
    check(module.normalize_name("../../../Game/Content/X.uasset") == "Game/Content/X.uasset",
          "mount point stripped from directory-index paths")

    # Directory index round-trip: two files under one subdirectory.
    index = _build_directory_index("../../../", [
        ("Content/One.uasset", 3), ("Content/Two.uasset", 7)])
    names = module.parse_directory_index(index)
    check(names.get(3) == "../../../Content/One.uasset" and
          names.get(7) == "../../../Content/Two.uasset",
          "directory index tree traversal maps chunk indices to paths")

    # Oodle block-map path: the container parses and maps its single
    # block onto the "Oodle" method name; extraction must WARN + skip,
    # never crash, whether or not a real Oodle decoder is present.
    game = os.path.join(workdir, "i_game")
    os.makedirs(game)
    payload = b"OODLE-" + os.urandom(70)
    build_container(game, "oodlepak", [
        {"name": "Content/Oodle.uasset", "base": payload},
    ], method_name="Oodle", block_size=64)
    container = module.IoStoreContainer(os.path.join(game, "oodlepak.utoc"))
    check(len(container.blocks) >= 1 and
          container.methods[container.blocks[0][3]] == "Oodle" and
          "Oodle" in container.methods,
          "Oodle method name resolved through the block map")
    check(not module.has_oodle() or container.methods[1] == "Oodle",
          "oodle availability probe works")
    output_path, proc, result, warns = run_script(game)
    check(proc.returncode == 0, "oodle container: exit code 0")
    check(result is not None and result[0] == 0 and result[4] >= 1,
          "oodle payload skipped (got %r)" % (result,))
    check(any("oodle" in warn.lower() for warn in warns), "WARN mentions oodle")


def main():
    if not os.path.isfile(SCRIPT):
        print("extractor script not found: %s" % SCRIPT)
        return 1
    module = load_module()
    workdir = tempfile.mkdtemp(prefix="iostore-tests-")
    try:
        case_a_zlib(module, workdir)
        case_b_zstd(module, workdir)
        case_c_store(module, workdir)
        case_d_aes(module, workdir)
        case_e_aes_no_key(module, workdir)
        case_f_unknown_version(module, workdir)
        case_g_subprocess(module, workdir)
        case_h_empty(module, workdir)
        case_i_unit(module, workdir)
    finally:
        shutil.rmtree(workdir, ignore_errors=True)
    if FAILURES:
        print("\n%d check(s) FAILED:" % len(FAILURES))
        for message in FAILURES:
            print("  - " + message)
        return 1
    print("\nAll IoStore extractor tests passed.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
