"""Standalone GameMaker external texture layout tests.

Builds synthetic game folders (same approach as tests/fixtures/mk_gm.py) and
runs source/scripts/extract_gamemaker.py via subprocess with GAME_PATH /
OUTPUT_PATH set, then asserts the RESULT protocol and the converted PNGs.

Run directly: python tests/test_gamemaker_layouts.py
"""
import os
import random
import shutil
import struct
import subprocess
import sys
import tempfile
import zlib

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPT = os.path.join(ROOT, "source", "scripts", "extract_gamemaker.py")

RNG = random.Random(4321)

# 4x1 QOI payload from fixtures/mk_gm.py: color-mask, index-hit, diff8, run8(1)
T1 = bytes([0xFF, 10, 20, 30, 255, 0x3F, 0xA0, 0x41])
T1PX = [
    (10, 20, 30, 255),
    (10, 20, 30, 255),
    (8, 20, 30, 255),
    (8, 20, 30, 255),
]


def png_chunk(chunk_type, payload):
    return struct.pack(">I", len(payload)) + chunk_type + payload + struct.pack(">I", zlib.crc32(chunk_type + payload) & 0xFFFFFFFF)


def png_2x2():
    header = struct.pack(">IIBBBBB", 2, 2, 8, 6, 0, 0, 0)
    raw = b"\x00" + bytes([10, 20, 30, 40] * 2) + b"\x00" + bytes([50, 60, 70, 80] * 2)
    return b"\x89PNG\r\n\x1a\n" + png_chunk(b"IHDR", header) + png_chunk(b"IDAT", zlib.compress(raw)) + png_chunk(b"IEND", b"")


def fioq(width, height, payload):
    return b"fioq" + struct.pack("<HHI", width, height, len(payload)) + payload


def bz2qoi(width, height, payload):
    # 2zoq container whose payload is the bzip2 stream starting at offset 12
    # ("BZ" marker), wrapping a full fioq container.
    return b"2zoq" + struct.pack("<HH", width, height) + bz2_compress(fioq(width, height, payload))


def bz2_compress(data):
    import bz2
    return bz2.compress(data)


def run_script(game_path, output_path):
    environment = os.environ.copy()
    environment["GAME_PATH"] = game_path
    environment["OUTPUT_PATH"] = output_path
    process = subprocess.run(
        [sys.executable, SCRIPT],
        env=environment,
        capture_output=True,
        text=True,
    )
    return process


def parse_result(log):
    for line in log.splitlines():
        if line.startswith("RESULT:"):
            fields = line.split(":")[1:]
            assert len(fields) == 5, "RESULT must carry 5 fields: {}".format(line)
            return [int(field) for field in fields]
    raise AssertionError("No RESULT line in log:\n" + log)


def assert_pixels(path, expected):
    with Image.open(path) as image:
        rgba = image.convert("RGBA")
        assert rgba.size == (len(expected), 1), "{} size {}".format(path, rgba.size)
        for index, pixel in enumerate(expected):
            assert rgba.getpixel((index, 0)) == pixel, "{} pixel {}".format(path, index)


def assert_embedded_png_pixels(path):
    with Image.open(path) as image:
        rgba = image.convert("RGBA")
        assert rgba.size == (2, 2)
        assert rgba.getpixel((0, 0)) == (10, 20, 30, 40)
        assert rgba.getpixel((1, 1)) == (50, 60, 70, 80)


def tpag_entry(source_x, texture_id):
    # UndertaleModLib UndertaleTexturePageItem: 10 uint16 coordinate fields
    # followed by an int16 texture id, padded to 24 bytes on 4-byte aligned
    # builds.
    coords = (source_x, 0, 4, 1, 0, 0, 4, 1, 0, 0)
    return struct.pack("<10HhH", *coords, texture_id, 0)


def build_tpag_game(game_path):
    """data.win with a FORM chunk tree: GEN8 + STRG + TPAG + TXTR.

    TXTR carries three UndertaleEmbeddedTexture entries (GMS 1.x layout:
    Scaled uint32 + blob-pointer uint32):
      entry 0: blob pointer NULL -> EXTERNAL texture (index 0)
      entry 1: blob pointer NULL -> EXTERNAL texture (index 1)
      entry 2: blob pointer to an embedded fioq blob inside the TXTR chunk
    TPAG carries three page items referencing texture ids 0, 1 and 5; id 5
    is out of range and must fall back to magic sniffing. External texture
    0 resolves to pages/page_2.qoi and external texture 1 to
    pages/page_10.png by POSITION (natural-sorted sibling file list), which
    differs from plain alphabetical order - proving the resolution runs by
    reference index, not discovery order.
    """
    os.makedirs(os.path.join(game_path, "pages"))
    embedded_blob = fioq(4, 1, T1)

    # --- STRG: uint32 count + pointer list + string entries (each entry is
    # a uint32 self-pointer, int32 length, UTF-8 bytes, NUL, padded to 4).
    strings = ["datafiles", "page"]
    strg_entries = []
    for text in strings:
        raw = text.encode()
        entry = struct.pack("<Ii", 0, len(raw)) + raw + b"\x00"
        entry += b"\x00" * ((-len(entry)) % 4)
        strg_entries.append(entry)
    strg_size = 4 + 4 * len(strings) + sum(len(entry) for entry in strg_entries)

    # --- TPAG: uint32 count + 3 padded page items (ids 0, 1, 5).
    tpag_payload = struct.pack("<I", 3) + tpag_entry(0, 0) + tpag_entry(4, 1) + tpag_entry(8, 5)
    assert len(tpag_payload) == 4 + 24 * 3

    # --- TXTR: uint32 count + pointer list + entries (Scaled + blob pointer)
    # + the embedded blob, 4-byte aligned.
    txtr_size = 4 + 4 * 3 + 3 * 8 + len(embedded_blob)

    # Absolute payload offsets (FORM header 8 bytes, chunk headers 8 bytes,
    # all chunk sizes kept 4-byte aligned).
    gen8_payload = b"GEN8DUMMY" + b"\xEE" * 55
    assert len(gen8_payload) == 64
    strg_payload_offset = 8 + (8 + len(gen8_payload)) + 8
    tpag_payload_offset = strg_payload_offset + 8 + strg_size
    txtr_payload_offset = tpag_payload_offset + 8 + len(tpag_payload)
    strg_entry_offsets = [strg_payload_offset + 4 + 4 * len(strings)]
    for entry in strg_entries:
        strg_entry_offsets.append(strg_entry_offsets[-1] + len(entry))
    strg_entry_offsets = strg_entry_offsets[:-1]
    strg_payload = struct.pack("<I", len(strings))
    for text, offset in zip(strings, strg_entry_offsets):
        strg_payload += struct.pack("<I", offset)
    for text, offset in zip(strings, strg_entry_offsets):
        raw = text.encode()
        strg_payload += struct.pack("<Ii", offset, len(raw)) + raw + b"\x00"
        strg_payload += b"\x00" * ((-(len(raw) + 1)) % 4)
    assert len(strg_payload) == strg_size, (len(strg_payload), strg_size)

    txtr_entry_offsets = [
        txtr_payload_offset + 4 + 4 * 3 + 8 * index for index in range(3)
    ]
    txtr_blob_offset = txtr_payload_offset + 4 + 4 * 3 + 3 * 8
    txtr_payload = struct.pack("<I", 3)
    # Entry 2 points at the embedded blob; entries 0 and 1 are external.
    blob_pointers = [0, 0, txtr_blob_offset]
    for offset in txtr_entry_offsets:
        txtr_payload += struct.pack("<I", offset)
    for pointer in blob_pointers:
        txtr_payload += struct.pack("<I", 0) + struct.pack("<I", pointer)
    txtr_payload += embedded_blob
    assert len(txtr_payload) == txtr_size, (len(txtr_payload), txtr_size)

    form_size = (8 + len(gen8_payload)) + (8 + strg_size) + (8 + len(tpag_payload)) + (8 + txtr_size)
    blob = b"FORM" + struct.pack("<I", form_size)
    blob += b"GEN8" + struct.pack("<I", len(gen8_payload)) + gen8_payload
    blob += b"STRG" + struct.pack("<I", strg_size) + strg_payload
    blob += b"TPAG" + struct.pack("<I", len(tpag_payload)) + tpag_payload
    blob += b"TXTR" + struct.pack("<I", txtr_size) + txtr_payload
    assert len(blob) == 8 + form_size
    with open(os.path.join(game_path, "data.win"), "wb") as stream:
        stream.write(blob)

    # Corrupt FORM container: must degrade gracefully, not crash.
    with open(os.path.join(game_path, "audiogroup1.dat"), "wb") as stream:
        stream.write(b"FORM" + struct.pack("<I", 0xFFFFFFF0) + b"JUNKJUNK")

    # External texture files. page_2.qoi sorts before page_10.png only under
    # natural (numeric) ordering - alphabetical order would swap them.
    with open(os.path.join(game_path, "pages", "page_2.qoi"), "wb") as stream:
        stream.write(fioq(4, 1, T1))
    with open(os.path.join(game_path, "pages", "page_10.png"), "wb") as stream:
        stream.write(png_2x2())
    # Unreferenced loose QOI page: resolved by nobody, must still be
    # converted by the magic-sniffing fallback.
    with open(os.path.join(game_path, "texpage_0"), "wb") as stream:
        stream.write(fioq(4, 1, T1))
    # Ordinary loose PNG keeps the plain-copy behavior.
    with open(os.path.join(game_path, "screenshot.png"), "wb") as stream:
        stream.write(png_2x2())
    with open(os.path.join(game_path, "notes.txt"), "wb") as stream:
        stream.write(b"not an image")


def test_tpag_reference_resolution(temp):
    game = os.path.join(temp, "tpag-references", "game")
    output = os.path.join(temp, "tpag-references", "output")
    build_tpag_game(game)
    process = run_script(game, output)
    assert process.returncode == 0, "exit {}: {}".format(process.returncode, process.stderr)
    extracted, byte_count, errors, renamed, skipped = parse_result(process.stdout)
    # originals data.win(1) + broken audiogroup1.dat(1) + embedded qoi(2)
    # + referenced qoi page(2) + referenced png page(1)
    # + fallback-sniffed qoi(2) + plain png copy(1)
    assert extracted == 10, process.stdout
    assert errors == 0, process.stdout
    assert renamed == 0, process.stdout
    assert skipped == 0, process.stdout
    assert byte_count > 0

    # (a) External pages resolved BY REFERENCE: the output name carries the
    # TPAG texture id, and the mapping is positional over the natural-sorted
    # sibling list - index 0 got page_2.qoi (NOT the alphabetically-first
    # page_10.png) and index 1 got page_10.png.
    assert_pixels(os.path.join(output, "referenced", "data", "texture-page-0000.png"), T1PX)
    with open(os.path.join(output, "referenced", "data", "texture-page-0000.qoi"), "rb") as stream:
        assert stream.read() == fioq(4, 1, T1)
    with open(os.path.join(output, "referenced", "data", "texture-page-0001.png"), "rb") as stream:
        assert stream.read() == png_2x2()

    # Claimed pages are not converted a second time by magic sniffing.
    assert not os.path.exists(os.path.join(output, "external", "pages", "page_2.png"))
    assert not os.path.exists(os.path.join(output, "external", "pages", "page_10.png"))

    # (b) The unresolvable TPAG id 5 and the unreferenced texpage_0 fall back
    # to the magic-sniffing path.
    assert_pixels(os.path.join(output, "external", "texpage_0.png"), T1PX)
    with open(os.path.join(output, "external", "texpage_0.qoi"), "rb") as stream:
        assert stream.read() == fioq(4, 1, T1)
    with open(os.path.join(output, "external", "screenshot.png"), "rb") as stream:
        assert stream.read() == png_2x2()
    assert not os.path.exists(os.path.join(output, "external", "notes.txt"))

    # The embedded TXTR blob is still extracted by the magic scan.
    assert_pixels(os.path.join(output, "embedded", "data", "texture-page-0001.png"), T1PX)
    with open(os.path.join(output, "embedded", "data", "texture-page-0001.qoi"), "rb") as stream:
        assert stream.read() == fioq(4, 1, T1)

    # The corrupt FORM container (audiogroup1.dat) only yields its original copy.
    assert os.path.exists(os.path.join(output, "originals", "audiogroup1.dat"))
    assert not os.path.exists(os.path.join(output, "referenced", "audiogroup1"))

    print("tpag-reference-resolution=ok")


def build_external_layout_game(game_path):
    """data.win with embedded PNG+QOI, plus external pages in broken layouts."""
    os.makedirs(os.path.join(game_path, "textures"))
    blob = b"GAMEDATA" + RNG.randbytes(64)
    blob += png_2x2()
    blob += RNG.randbytes(40)
    blob += fioq(4, 1, T1)
    blob += RNG.randbytes(24)
    blob += b"TRAILER"
    with open(os.path.join(game_path, "data.win"), "wb") as stream:
        stream.write(blob)
    # Numbered page with .png extension that is really a QOI container.
    with open(os.path.join(game_path, "textures", "0000000.png"), "wb") as stream:
        stream.write(fioq(4, 1, T1))
    # Numbered page with .png extension that is really a BZ2QOI container.
    with open(os.path.join(game_path, "textures", "0000001.png"), "wb") as stream:
        stream.write(bz2qoi(4, 1, T1))
    # Extensionless numbered page, QOI container.
    with open(os.path.join(game_path, "texpage_0"), "wb") as stream:
        stream.write(fioq(4, 1, T1))
    # Plain PNG hidden behind a non-image extension.
    with open(os.path.join(game_path, "texpage_1.dat"), "wb") as stream:
        stream.write(png_2x2())
    # Ordinary loose PNG keeps the plain-copy behavior.
    with open(os.path.join(game_path, "screenshot.png"), "wb") as stream:
        stream.write(png_2x2())
    with open(os.path.join(game_path, "notes.txt"), "wb") as stream:
        stream.write(b"not an image")
    with open(os.path.join(game_path, "textures", "readme.txt"), "wb") as stream:
        stream.write(b"readme")


def test_external_layouts(temp):
    game = os.path.join(temp, "external-layouts", "game")
    output = os.path.join(temp, "external-layouts", "output")
    build_external_layout_game(game)
    process = run_script(game, output)
    assert process.returncode == 0, "exit {}: {}".format(process.returncode, process.stderr)
    extracted, byte_count, errors, renamed, skipped = parse_result(process.stdout)
    # originals(1) + embedded png(1) + embedded qoi(2) + external qoi(2)
    # + external bz2qoi(2) + extensionless qoi(2) + png as .dat(1) + plain png(1)
    assert extracted == 12, process.stdout
    assert errors == 0, process.stdout
    assert renamed == 0, process.stdout
    assert skipped == 0, process.stdout
    assert byte_count > 0

    # QOI page with wrong .png extension got decoded into a real PNG.
    assert_pixels(os.path.join(output, "external", "textures", "0000000.png"), T1PX)
    with open(os.path.join(output, "external", "textures", "0000000.qoi"), "rb") as stream:
        assert stream.read() == fioq(4, 1, T1)

    # BZ2QOI page with wrong .png extension got decoded into a real PNG.
    assert_pixels(os.path.join(output, "external", "textures", "0000001.png"), T1PX)
    assert os.path.exists(os.path.join(output, "external", "textures", "0000001.bz2qoi"))

    # Extensionless QOI page got decoded with a .png name plus raw copy.
    assert_pixels(os.path.join(output, "external", "texpage_0.png"), T1PX)
    with open(os.path.join(output, "external", "texpage_0.qoi"), "rb") as stream:
        assert stream.read() == fioq(4, 1, T1)

    # PNG behind a .dat extension is recovered as .png, byte-identical.
    with open(os.path.join(output, "external", "texpage_1.png"), "rb") as stream:
        assert stream.read() == png_2x2()

    # Ordinary loose PNG still copied verbatim.
    with open(os.path.join(output, "external", "screenshot.png"), "rb") as stream:
        assert stream.read() == png_2x2()

    # Non-image non-texture files are ignored.
    assert not os.path.exists(os.path.join(output, "external", "notes.txt"))
    assert not os.path.exists(os.path.join(output, "external", "textures", "readme.txt"))

    # Embedded pages from data.win are still extracted.
    assert_embedded_png_pixels(os.path.join(output, "embedded", "data", "texture-page-0001.png"))
    assert_pixels(os.path.join(output, "embedded", "data", "texture-page-0002.png"), T1PX)
    with open(os.path.join(output, "embedded", "data", "texture-page-0002.qoi"), "rb") as stream:
        assert stream.read() == fioq(4, 1, T1)

    print("external-layouts=ok")


def test_garbage_data_win_does_not_crash(temp):
    game = os.path.join(temp, "garbage", "game")
    output = os.path.join(temp, "garbage", "output")
    os.makedirs(os.path.join(game, "nested"))
    blob = b"JUNKJUNK" * 512
    # Truncated QOI container inside data.win: warned, skipped, run continues.
    blob += b"fioq" + struct.pack("<HHI", 2, 2, 100) + b"\x00" * 5
    blob += b"TAIL"
    with open(os.path.join(game, "data.win"), "wb") as stream:
        stream.write(blob)
    # Garbage loose file with an image extension: plain copy, no crash.
    with open(os.path.join(game, "corrupt.png"), "wb") as stream:
        stream.write(b"\x00\x01\x02garbage")
    # Truncated QOI with wrong .png extension: warned, skipped, run continues.
    with open(os.path.join(game, "nested", "0000002.png"), "wb") as stream:
        stream.write(b"fioq" + b"\x00" * 4)
    process = run_script(game, output)
    assert process.returncode == 0, "exit {}: {}".format(process.returncode, process.stderr)
    extracted, byte_count, errors, renamed, skipped = parse_result(process.stdout)
    # data.win original copy + corrupt.png copy; the two broken QOI
    # containers are skipped with WARN lines but do not abort the run.
    assert extracted == 2, process.stdout
    assert errors == 0, process.stdout
    assert skipped == 2, process.stdout
    assert process.stdout.count("WARN:") == 2, process.stdout
    assert os.path.exists(os.path.join(output, "originals", "data.win"))
    assert os.path.exists(os.path.join(output, "external", "corrupt.png"))
    print("garbage-data-win=ok")


def test_empty_directory(temp):
    game = os.path.join(temp, "empty", "game")
    output = os.path.join(temp, "empty", "output")
    os.makedirs(game)
    process = run_script(game, output)
    assert process.returncode == 0, "exit {}: {}".format(process.returncode, process.stderr)
    extracted, byte_count, errors, renamed, skipped = parse_result(process.stdout)
    assert (extracted, byte_count, errors, renamed, skipped) == (0, 0, 0, 0, 0), process.stdout
    print("empty-dir=ok")


def main():
    temp = tempfile.mkdtemp(prefix="GameAssetTool-GmLayouts-")
    try:
        test_tpag_reference_resolution(temp)
        test_external_layouts(temp)
        test_garbage_data_win_does_not_crash(temp)
        test_empty_directory(temp)
        print("all-gamemaker-layout-tests=ok")
    finally:
        shutil.rmtree(temp, ignore_errors=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
