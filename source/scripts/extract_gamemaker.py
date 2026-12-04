import bz2
import mmap
import os
import re
import shutil
import struct
import sys

from PIL import Image


PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
PNG_END = b"IEND"
IMAGE_EXTENSIONS = {
    ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".svg", ".ico", ".tif", ".tiff"
}
MAX_TEXTURE_BYTES = 512 * 1024 * 1024
MAX_PIXELS = 100_000_000


def normalize_name(value):
    value = value.replace("\\", "/")
    parts = []
    for part in value.split("/"):
        if not part or part == ".":
            continue
        if part == "..":
            raise ValueError("Archive entry escapes the output folder.")
        clean = "".join(char for char in part if char not in '<>:"|?*\0')
        parts.append(clean or "asset")
    return os.path.join(*parts) if parts else "asset"


def safe_output_path(root, relative):
    root = os.path.abspath(root)
    candidate = os.path.abspath(os.path.join(root, normalize_name(relative)))
    if candidate != root and not candidate.startswith(root + os.sep):
        raise ValueError("Archive entry escapes the output folder.")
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


def find_files(game_path, output_path):
    if os.path.isfile(game_path):
        return [os.path.abspath(game_path)]
    output_path = os.path.abspath(output_path)
    matches = []
    for root, directories, files in os.walk(game_path):
        directories[:] = [
            name for name in directories
            if not os.path.abspath(os.path.join(root, name)).startswith(output_path + os.sep)
            and name.lower() != "extracted"
        ]
        for name in files:
            lowered = name.lower()
            if lowered == "data.win" or lowered.startswith("audiogroup") and lowered.endswith(".dat"):
                matches.append(os.path.join(root, name))
    return sorted(set(matches))


def copy_original(source, output_path):
    destination = safe_output_path(output_path, os.path.join("originals", os.path.basename(source)))
    destination, renamed = unique_path(destination)
    os.makedirs(os.path.dirname(destination), exist_ok=True)
    shutil.copy2(source, destination)
    return os.path.getsize(destination), int(renamed)


def png_size(data, offset):
    if data[offset:offset + len(PNG_SIGNATURE)] != PNG_SIGNATURE:
        return 0
    position = offset + len(PNG_SIGNATURE)
    chunks = 0
    while position + 12 <= len(data) and chunks < 100000:
        size = struct.unpack_from(">I", data, position)[0]
        chunk_type = data[position + 4:position + 8]
        if size > 256 * 1024 * 1024 or position + 12 + size > len(data):
            return 0
        position += 12 + size
        chunks += 1
        if chunk_type == PNG_END:
            return position - offset if size == 0 else 0
    return 0


def sign_extend(value, bits):
    sign = 1 << (bits - 1)
    return value - (1 << bits) if value & sign else value


def decode_fioq(data):
    if len(data) < 12 or data[:4] != b"fioq":
        raise ValueError("GameMaker QOI header was not found.")
    width, height = struct.unpack_from("<HH", data, 4)
    encoded_size = struct.unpack_from("<I", data, 8)[0]
    if not width or not height or width * height > MAX_PIXELS:
        raise ValueError("GameMaker QOI dimensions are invalid.")
    if encoded_size > MAX_TEXTURE_BYTES or 12 + encoded_size > len(data):
        raise ValueError("GameMaker QOI payload is truncated or too large.")

    chunks = memoryview(data)[12:12 + encoded_size]
    index = [[0, 0, 0, 0] for _ in range(64)]
    pixels = bytearray(width * height * 4)
    red = green = blue = 0
    alpha = 255
    position = 0
    run = 0
    for pixel in range(width * height):
        if run:
            run -= 1
        else:
            if position >= len(chunks):
                raise ValueError("GameMaker QOI pixel stream is truncated.")
            first = chunks[position]
            position += 1
            if first & 0xC0 == 0x00:
                red, green, blue, alpha = index[first & 0x3F]
            elif first & 0xE0 == 0x40:
                run = first & 0x1F
            elif first & 0xE0 == 0x60:
                if position >= len(chunks):
                    raise ValueError("GameMaker QOI run is truncated.")
                run = ((first & 0x1F) << 8 | chunks[position]) + 32
                position += 1
            elif first & 0xC0 == 0x80:
                red = (red + sign_extend((first >> 4) & 0x03, 2)) & 0xFF
                green = (green + sign_extend((first >> 2) & 0x03, 2)) & 0xFF
                blue = (blue + sign_extend(first & 0x03, 2)) & 0xFF
            elif first & 0xE0 == 0xC0:
                if position >= len(chunks):
                    raise ValueError("GameMaker QOI diff is truncated.")
                merged = first << 8 | chunks[position]
                position += 1
                red = (red + sign_extend((merged >> 8) & 0x1F, 5)) & 0xFF
                green = (green + sign_extend((merged >> 4) & 0x0F, 4)) & 0xFF
                blue = (blue + sign_extend(merged & 0x0F, 4)) & 0xFF
            elif first & 0xF0 == 0xE0:
                if position + 2 > len(chunks):
                    raise ValueError("GameMaker QOI alpha diff is truncated.")
                merged = first << 16 | chunks[position] << 8 | chunks[position + 1]
                position += 2
                red = (red + sign_extend((merged >> 15) & 0x1F, 5)) & 0xFF
                green = (green + sign_extend((merged >> 10) & 0x1F, 5)) & 0xFF
                blue = (blue + sign_extend((merged >> 5) & 0x1F, 5)) & 0xFF
                alpha = (alpha + sign_extend(merged & 0x1F, 5)) & 0xFF
            elif first & 0xF0 == 0xF0:
                if first & 8:
                    red = chunks[position]
                    position += 1
                if first & 4:
                    green = chunks[position]
                    position += 1
                if first & 2:
                    blue = chunks[position]
                    position += 1
                if first & 1:
                    alpha = chunks[position]
                    position += 1
            slot = (red ^ green ^ blue ^ alpha) & 63
            index[slot] = [red, green, blue, alpha]
        target = pixel * 4
        pixels[target:target + 4] = bytes((red, green, blue, alpha))
    return width, height, bytes(pixels), 12 + encoded_size


def classify_texture_magic(header):
    if header[:8] == PNG_SIGNATURE:
        return "png"
    if header[:4] == b"fioq":
        return "fioq"
    if header[:4] == b"2zoq":
        return "2zoq"
    return ""


FORM_MAGIC = b"FORM"
TEXTURE_CHUNK_NAMES = (b"TXTR", b"TPE ", b"TPEG")
MAX_FORM_CHUNKS = 256
MAX_LIST_ENTRIES = 100000


def parse_form_chunks(data):
    """Walk the top-level FORM chunk tree of a GameMaker data file.

    Reference: UndertaleModLib (UnderminersTeam/UndertaleModTool) - a FORM
    chunk holds a sequence of 4-character chunk IDs, each followed by a uint32
    length and the chunk payload; chunk sizes are padded to 4-byte alignment.
    Returns {chunk_name(bytes): (payload_offset, size)} or None when the file
    is not a GameMaker FORM container.
    """
    if len(data) < 8 or bytes(data[:4]) != FORM_MAGIC:
        return None
    form_size = struct.unpack_from("<I", data, 4)[0]
    limit = min(8 + form_size, len(data))
    chunks = {}
    position = 8
    seen = 0
    while position + 8 <= limit and seen < MAX_FORM_CHUNKS:
        seen += 1
        name = bytes(data[position:position + 4])
        size = struct.unpack_from("<I", data, position + 4)[0]
        if position + 8 + size > len(data):
            break
        chunks.setdefault(name, (position + 8, size))
        position += 8 + size
        if position % 4 and position + 8 <= limit:
            # Chunk payloads are 4-byte aligned in GameMaker files; fall back
            # to the unaligned position when the aligned one does not look
            # like a chunk header.
            aligned = (position + 3) & ~3
            candidate = bytes(data[aligned:aligned + 4])
            if aligned + 8 <= limit and candidate.strip() and all(0x20 <= byte < 0x7F for byte in candidate):
                position = aligned
    return chunks


def parse_strg_strings(data, offset, size):
    """Parse the STRG chunk (string table).

    Reference: UndertaleModLib UndertaleChunkSTRG / UndertaleString - the
    chunk starts with a uint32 count followed by uint32 file pointers to
    string entries; each entry holds a uint32 data pointer, an int32 length
    and the UTF-8 bytes (NUL terminated, padded to 4 bytes). Returns the list
    of decoded strings, or None when the chunk does not parse cleanly.
    """
    if size < 4 or offset + 4 > len(data):
        return None
    count = struct.unpack_from("<I", data, offset)[0]
    if count > MAX_LIST_ENTRIES:
        return None
    if offset + 4 + 4 * count > len(data):
        return None
    strings = []
    for index in range(count):
        pointer = struct.unpack_from("<I", data, offset + 4 + 4 * index)[0]
        if pointer == 0 or pointer + 8 > len(data):
            strings.append("")
            continue
        length = struct.unpack_from("<i", data, pointer + 4)[0]
        if length < 0 or length > MAX_TEXTURE_BYTES or pointer + 8 + length > len(data):
            strings.append("")
            continue
        strings.append(bytes(data[pointer + 8:pointer + 8 + length]).decode("utf-8", "replace"))
    return strings


def parse_tpag_texture_ids(data, offset, size):
    """Parse the TPAG chunk (texture page items).

    Reference: UndertaleModLib UndertaleTexturePageItem (ChildObjectsSize = 22
    and UnserializeById(reader, ReadInt16())) - each entry is 10 uint16 fields
    (SourceX/Y, SourceWidth/Height, TargetX/Y, TargetWidth/Height,
    BoundingWidth/Height) followed by an int16 texture page id that indexes
    the TXTR chunk ("TPAG.SpritesheetId - ID into TXTR", UndertaleModTool
    wiki). On 4-byte aligned builds every entry is padded to 24 bytes.
    Returns the list of texture ids, or None when the chunk does not parse
    cleanly.
    """
    if size < 4 or offset + 4 > len(data):
        return None
    count = struct.unpack_from("<I", data, offset)[0]
    if count > MAX_LIST_ENTRIES:
        return None
    if count == 0:
        return []
    if size == 4 + 22 * count:
        stride = 22
    elif size == 4 + 24 * count:
        stride = 24
    else:
        return None
    ids = []
    for index in range(count):
        base = offset + 4 + index * stride
        if base + 22 > len(data):
            return None
        ids.append(struct.unpack_from("<h", data, base + 20)[0])
    return ids


def parse_txtr_blob_pointers(data, offset, size):
    """Parse a texture blob chunk (TXTR and aliases).

    Reference: UndertaleModLib UndertaleChunkTXTR (a pointer list of
    UndertaleEmbeddedTexture entries) - the chunk starts with a uint32 count
    followed by uint32 file pointers to the entries, and each entry ends with
    a pointer to its texture blob. A NULL blob pointer marks the texture as
    EXTERNAL: the image data lives outside the data file
    (UndertaleEmbeddedTexture.Unserialize: TextureExternal = pointer == null).
    Entry headers vary by runtime (Scaled [+GeneratedMips] [+TextureBlockSize]
    [+TextureWidth/Height/IndexInGroup]) but every entry of one chunk shares
    the same header width, so the width is chosen globally: a width is
    consistent when each entry's pointer field is either NULL (external) or
    lands on known texture magic (embedded). If no width is consistent, each
    entry falls back to the first width that reads NULL or a magic pointer.
    Returns a list of {"external": bool, "blob_offset": int} dicts
    (None = unresolvable).
    """
    if size < 4 or offset + 4 > len(data):
        return None
    count = struct.unpack_from("<I", data, offset)[0]
    if count > MAX_LIST_ENTRIES:
        return None
    if offset + 4 + 4 * count > len(data):
        return None
    widths = (4, 8, 12, 24)
    pointers = [struct.unpack_from("<I", data, offset + 4 + 4 * index)[0] for index in range(count)]

    def resolve_blob(blob):
        if blob == 0:
            return {"external": True, "blob_offset": None}
        if blob + 4 <= len(data) and classify_texture_magic(bytes(data[blob:blob + 8])):
            return {"external": False, "blob_offset": blob}
        return None

    # Global header-width detection (one runtime version per file).
    for width in widths:
        resolved = []
        consistent = True
        for pointer in pointers:
            field = pointer + width
            if pointer == 0 or field + 4 > len(data):
                consistent = False
                break
            entry = resolve_blob(struct.unpack_from("<I", data, field)[0])
            if entry is None:
                consistent = False
                break
            resolved.append(entry)
        if consistent:
            return resolved

    # Per-entry fallback: first width that reads NULL (external) or a
    # texture-magic pointer (embedded); anything else stays unresolvable.
    entries = []
    for pointer in pointers:
        resolved = None
        if pointer and pointer + 4 <= len(data):
            for width in widths:
                field = pointer + width
                if field + 4 > len(data):
                    break
                resolved = resolve_blob(struct.unpack_from("<I", data, field)[0])
                if resolved is not None:
                    break
        entries.append(resolved)
    return entries


def parse_gamemaker_external_references(data):
    """Resolve TPAG texture references against the texture blob chunk.

    Returns the TPAG-referenced texture indices whose TXTR entry has a NULL
    blob pointer (external pages), in TPAG entry order, or None when the FORM
    tree or the chunks do not parse. The TPAG id indexes the TXTR list
    (UndertaleModLib: "TPAG.SpritesheetId - ID into TXTR"); UndertaleModTool
    resolves external GM 2022.9+ pages through TGIN STRG strings
    (Directory + Name + "_" + IndexInGroup + Extension), which this minimal
    chunk set does not carry, so callers map the indices positionally.
    """
    try:
        chunks = parse_form_chunks(data)
        if not chunks:
            return None
        tpag = chunks.get(b"TPAG")
        txtr = None
        for name in TEXTURE_CHUNK_NAMES:
            if name in chunks:
                txtr = chunks[name]
                break
        if tpag is None or txtr is None:
            return None
        # STRG strings are parsed for FORM tree coverage; the reference
        # resolution below is positional, so the strings are not used here.
        strg = chunks.get(b"STRG")
        if strg is not None:
            parse_strg_strings(data, *strg)
        ids = parse_tpag_texture_ids(data, *tpag)
        entries = parse_txtr_blob_pointers(data, *txtr)
        if ids is None or entries is None:
            return None
        external_indices = []
        seen = set()
        for texture_id in ids:
            if texture_id < 0 or texture_id >= len(entries) or texture_id in seen:
                continue
            seen.add(texture_id)
            entry = entries[texture_id]
            if entry is not None and entry["external"]:
                external_indices.append(texture_id)
        return external_indices
    except Exception:
        return None


def natural_sort_key(text):
    return [int(part) if part.isdigit() else part.lower() for part in re.split(r"(\d+)", text)]


def external_texture_candidates(base, output_path):
    """Sibling files that sniff as texture pages, in a deterministic order.

    This is the positional external-texture mapping for engine versions that
    reference external pages by position: TPAG texture index -> Nth candidate
    (the TXTR/TPE blob list is in creation order, so the Nth texture page
    maps to the Nth sibling file, natural-sorted by relative path).
    """
    base = os.path.abspath(base)
    output_root = os.path.abspath(output_path)
    candidates = []
    for root, directories, files in os.walk(base):
        directories[:] = [
            name for name in directories
            if name.lower() != "extracted"
            and not os.path.abspath(os.path.join(root, name)).startswith(output_root + os.sep)
        ]
        for name in files:
            if is_gamemaker_container(name):
                continue
            candidate = os.path.join(root, name)
            if classify_texture_magic(read_file_header(candidate)):
                candidates.append(candidate)
    candidates.sort(key=lambda path: natural_sort_key(os.path.relpath(path, base)))
    return candidates


def referenced_page_path(output_path, source, texture_index, extension):
    stem = os.path.splitext(os.path.basename(source))[0]
    return safe_output_path(output_path, os.path.join(
        "referenced", stem, "texture-page-{:04d}{}".format(texture_index, extension)))


def convert_referenced_page(output_path, source, texture_index, candidate):
    """Convert one external texture page that a TPAG reference resolved to.

    The output name comes from the TPAG texture reference (the texture index
    into the TXTR list), not from where the file was discovered. Returns
    (byte_count, renamed, count)."""
    if os.path.getsize(candidate) > MAX_TEXTURE_BYTES:
        raise ValueError("Referenced texture page is too large.")
    with open(candidate, "rb") as stream:
        data = stream.read()
    kind = classify_texture_magic(data)
    if kind == "png":
        length = png_size(data, 0)
        if not length:
            raise ValueError("Referenced texture page is not a decodable PNG.")
        destination, was_renamed = unique_path(
            referenced_page_path(output_path, source, texture_index, ".png"))
        os.makedirs(os.path.dirname(destination), exist_ok=True)
        with open(destination, "wb") as output:
            output.write(data[:length])
        return length, int(was_renamed), 1
    if kind == "fioq":
        width, height, pixels, length = decode_fioq(data)
        raw_data = data[:length]
        raw_extension = ".qoi"
    elif kind == "2zoq":
        width, height, pixels, length = decode_bz2qoi(data)
        raw_data = data
        raw_extension = ".bz2qoi"
    else:
        raise ValueError("Referenced texture page has no texture magic.")
    destination, was_renamed = unique_path(
        referenced_page_path(output_path, source, texture_index, ".png"))
    os.makedirs(os.path.dirname(destination), exist_ok=True)
    image = Image.frombytes("RGBA", (width, height), pixels)
    try:
        image.save(destination, "PNG")
    finally:
        image.close()
    raw_path, raw_renamed = unique_path(
        referenced_page_path(output_path, source, texture_index, raw_extension))
    with open(raw_path, "wb") as output:
        output.write(raw_data)
    return os.path.getsize(destination) + len(raw_data), int(was_renamed) + int(raw_renamed), 2


def read_file_header(source):
    try:
        with open(source, "rb") as stream:
            return stream.read(8)
    except Exception:
        return b""


def external_texture_path(output_path, game_path, source, extension):
    relative = os.path.relpath(source, game_path)
    stem = os.path.splitext(relative)[0] or relative
    return safe_output_path(output_path, os.path.join("external", stem + extension))


def write_external_page(output_path, game_path, source, image, raw_extension=None, raw_data=None):
    png_path = external_texture_path(output_path, game_path, source, ".png")
    png_path, was_renamed = unique_path(png_path)
    os.makedirs(os.path.dirname(png_path), exist_ok=True)
    try:
        image.save(png_path, "PNG")
    finally:
        image.close()
    byte_count = os.path.getsize(png_path)
    renamed = int(was_renamed)
    count = 1
    if raw_extension and raw_data:
        raw_path = external_texture_path(output_path, game_path, source, raw_extension)
        raw_path, raw_renamed = unique_path(raw_path)
        with open(raw_path, "wb") as output:
            output.write(raw_data)
        byte_count += len(raw_data)
        renamed += int(raw_renamed)
        count += 1
    return byte_count, renamed, count


def decode_bz2qoi(data):
    if len(data) < 14 or data[:4] != b"2zoq":
        raise ValueError("GameMaker BZ2QOI header was not found.")
    header_size = 12 if data[12:14] == b"BZ" else 8
    decoder = bz2.BZ2Decompressor()
    raw = decoder.decompress(data[header_size:], MAX_TEXTURE_BYTES)
    if not decoder.eof:
        raise ValueError("GameMaker BZ2QOI payload is truncated or too large.")
    width, height, pixels, _ = decode_fioq(raw)
    consumed = len(data[header_size:]) - len(decoder.unused_data)
    return width, height, pixels, header_size + consumed


def save_texture(output_path, folder, index, image, raw_extension=None, raw_data=None):
    destination = safe_output_path(output_path, os.path.join(folder, "texture-page-{:04d}.png".format(index)))
    destination, renamed = unique_path(destination)
    os.makedirs(os.path.dirname(destination), exist_ok=True)
    try:
        image.save(destination, "PNG")
    finally:
        image.close()
    byte_count = os.path.getsize(destination)
    if raw_extension and raw_data:
        raw_path = safe_output_path(output_path, os.path.join(folder, "texture-page-{:04d}{}".format(index, raw_extension)))
        raw_path, raw_renamed = unique_path(raw_path)
        with open(raw_path, "wb") as output:
            output.write(raw_data)
        return byte_count + len(raw_data), int(renamed) + int(raw_renamed), 2
    return byte_count, int(renamed), 1


def extract_textures(source, output_path):
    extracted = byte_count = renamed = skipped = 0
    claimed = set()
    folder = os.path.join("embedded", os.path.splitext(os.path.basename(source))[0])
    with open(source, "rb") as stream:
        with mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as data:
            # TPAG/TXTR reference resolution first: pages the chunk tree marks
            # as external (NULL blob pointer) are converted by reference and
            # claimed, so the magic sniffing pass never duplicates them.
            references = parse_gamemaker_external_references(data)
            if references:
                candidates = external_texture_candidates(
                    os.path.dirname(os.path.abspath(source)), output_path)
                for texture_index in references:
                    if texture_index >= len(candidates):
                        # Unresolvable reference: the loose-file magic sniffing
                        # pass (copy_external_images) still applies.
                        continue
                    candidate = candidates[texture_index]
                    try:
                        saved, collisions, count = convert_referenced_page(
                            output_path, source, texture_index, candidate)
                        extracted += count
                        byte_count += saved
                        renamed += collisions
                        claimed.add(os.path.abspath(candidate))
                    except Exception as error:
                        skipped += 1
                        print("WARN:{}@tpag{}: {}".format(os.path.basename(source), texture_index, error))
            position = 0
            magic_index = 0
            while position < len(data):
                candidates = [offset for offset in (
                    data.find(PNG_SIGNATURE, position),
                    data.find(b"fioq", position),
                    data.find(b"2zoq", position),
                ) if offset >= 0]
                if not candidates:
                    break
                offset = min(candidates)
                try:
                    if data[offset:offset + 8] == PNG_SIGNATURE:
                        length = png_size(data, offset)
                        if not length:
                            raise ValueError("Invalid embedded PNG.")
                        raw = data[offset:offset + length]
                        destination = safe_output_path(output_path, os.path.join(folder, "texture-page-{:04d}.png".format(magic_index + 1)))
                        destination, was_renamed = unique_path(destination)
                        os.makedirs(os.path.dirname(destination), exist_ok=True)
                        with open(destination, "wb") as output:
                            output.write(raw)
                        byte_count += len(raw)
                        renamed += int(was_renamed)
                        extracted += 1
                        magic_index += 1
                    elif data[offset:offset + 4] == b"fioq":
                        raw_size = 12 + struct.unpack_from("<I", data, offset + 8)[0]
                        raw = data[offset:offset + raw_size]
                        width, height, pixels, length = decode_fioq(raw)
                        saved, collisions, count = save_texture(
                            output_path, folder, magic_index + 1, Image.frombytes("RGBA", (width, height), pixels), ".qoi", raw[:length]
                        )
                        byte_count += saved
                        renamed += collisions
                        extracted += count
                        magic_index += count
                    else:
                        width, height, pixels, length = decode_bz2qoi(data[offset:])
                        raw = data[offset:offset + length]
                        saved, collisions, count = save_texture(
                            output_path, folder, magic_index + 1, Image.frombytes("RGBA", (width, height), pixels), ".bz2qoi", raw
                        )
                        byte_count += saved
                        renamed += collisions
                        extracted += count
                        magic_index += count
                    position = offset + max(length, 1)
                except Exception as error:
                    skipped += 1
                    print("WARN:{}@{}: {}".format(os.path.basename(source), offset, error))
                    position = offset + 1
    return extracted, byte_count, renamed, skipped, claimed


def is_gamemaker_container(name):
    lowered = name.lower()
    return lowered == "data.win" or lowered.startswith("audiogroup") and lowered.endswith(".dat")


def copy_external_images(game_path, output_path, claimed=()):
    if os.path.isfile(game_path):
        return 0, 0, 0, 0
    extracted = byte_count = renamed = skipped = 0
    output_path = os.path.abspath(output_path)
    claimed = {os.path.abspath(path) for path in claimed}
    for root, directories, files in os.walk(game_path):
        directories[:] = [
            name for name in directories
            if name.lower() != "extracted"
            and not os.path.abspath(os.path.join(root, name)).startswith(output_path + os.sep)
        ]
        for name in files:
            source = os.path.join(root, name)
            extension = os.path.splitext(name)[1].lower()
            # data.win / audiogroup*.dat containers are handled by
            # extract_textures; never sniff them again as external pages.
            if is_gamemaker_container(name):
                continue
            # Files already resolved and converted through their TPAG/STRG
            # reference must not be converted a second time by magic sniffing.
            if os.path.abspath(source) in claimed:
                continue
            try:
                kind = classify_texture_magic(read_file_header(source))
                if kind == "fioq" or kind == "2zoq":
                    # External texture page stored with a wrong/missing
                    # extension: the file is a QOI/BZ2QOI container, not an
                    # image, so decode it instead of copying it verbatim.
                    if os.path.getsize(source) > MAX_TEXTURE_BYTES:
                        raise ValueError("External texture page is too large.")
                    with open(source, "rb") as stream:
                        data = stream.read()
                    if kind == "fioq":
                        width, height, pixels, length = decode_fioq(data)
                        raw_data = data[:length]
                        raw_extension = ".qoi"
                    else:
                        width, height, pixels, length = decode_bz2qoi(data)
                        raw_data = data
                        raw_extension = ".bz2qoi"
                    saved, collisions, count = write_external_page(
                        output_path, game_path, source,
                        Image.frombytes("RGBA", (width, height), pixels),
                        raw_extension, raw_data
                    )
                    extracted += count
                    byte_count += saved
                    renamed += collisions
                elif kind == "png":
                    if os.path.getsize(source) > MAX_TEXTURE_BYTES:
                        raise ValueError("External texture page is too large.")
                    with open(source, "rb") as stream:
                        data = stream.read()
                    length = png_size(data, 0)
                    destination = external_texture_path(output_path, game_path, source, ".png")
                    if not length:
                        # Not a decodable PNG: fall back to the plain copy
                        # below so ordinary images keep their old behavior.
                        destination = None
                    if destination is not None:
                        destination, was_renamed = unique_path(destination)
                        os.makedirs(os.path.dirname(destination), exist_ok=True)
                        with open(destination, "wb") as output:
                            output.write(data[:length])
                        extracted += 1
                        byte_count += length
                        renamed += int(was_renamed)
                    elif extension in IMAGE_EXTENSIONS:
                        destination = safe_output_path(output_path, os.path.join("external", os.path.relpath(source, game_path)))
                        destination, was_renamed = unique_path(destination)
                        os.makedirs(os.path.dirname(destination), exist_ok=True)
                        shutil.copy2(source, destination)
                        extracted += 1
                        byte_count += os.path.getsize(destination)
                        renamed += int(was_renamed)
                elif extension in IMAGE_EXTENSIONS:
                    relative = os.path.relpath(source, game_path)
                    destination = safe_output_path(output_path, os.path.join("external", relative))
                    destination, was_renamed = unique_path(destination)
                    os.makedirs(os.path.dirname(destination), exist_ok=True)
                    shutil.copy2(source, destination)
                    extracted += 1
                    byte_count += os.path.getsize(destination)
                    renamed += int(was_renamed)
            except Exception as error:
                skipped += 1
                print("WARN:{}: {}".format(name, error))
    return extracted, byte_count, renamed, skipped


def main():
    game_path = os.environ["GAME_PATH"]
    output_path = os.environ["OUTPUT_PATH"]
    os.makedirs(output_path, exist_ok=True)
    files = find_files(game_path, output_path)
    print("TOTAL:{}".format(len(files)))

    extracted = byte_count = errors = renamed = skipped = 0
    claimed = set()
    for index, source in enumerate(files, 1):
        try:
            print("Processing GameMaker container: {}".format(os.path.relpath(source, game_path)))
            original_bytes, original_renamed = copy_original(source, output_path)
            extracted += 1
            byte_count += original_bytes
            renamed += original_renamed
            current = extract_textures(source, output_path)
            extracted += current[0]
            byte_count += current[1]
            renamed += current[2]
            skipped += current[3]
            claimed.update(current[4])
        except Exception as error:
            errors += 1
            print("WARN:{}: {}".format(os.path.basename(source), error))
        print("PROGRESS:{}:{}:{}".format(index, len(files), byte_count))

    external = copy_external_images(game_path, output_path, claimed)
    extracted += external[0]
    byte_count += external[1]
    renamed += external[2]
    skipped += external[3]
    print("SKIPPED:{}".format(skipped))
    print("RESULT:{}:{}:{}:{}:{}".format(extracted, byte_count, errors, renamed, skipped))
    return 0 if errors == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
