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
        test_external_layouts(temp)
        test_garbage_data_win_does_not_crash(temp)
        test_empty_directory(temp)
        print("all-gamemaker-layout-tests=ok")
    finally:
        shutil.rmtree(temp, ignore_errors=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
