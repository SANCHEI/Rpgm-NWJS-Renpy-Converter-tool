# -*- coding: utf-8 -*-
"""Standalone tests for source/scripts/convert_gpu_textures.py.

Run with:  python tests/test_gpu_textures.py
Exits 0 on success, raises AssertionError on failure.  No pytest.

Requires texture2ddecoder==1.0.6 and pillow (pip install both).  etcpak and
zstandard are optional; the round-trip and KTX2-zstd checks are skipped when
they are missing.

Every synthetic container below is hand-encoded byte by byte following the
container specs (DDS, KTX1, KTX2, PVR3, PKM, raw ASTC), and decoded pixel
values are cross-checked against texture2ddecoder directly so the script's
channel/row handling is verified against the real backend.
"""
from __future__ import print_function

import importlib.util
import os
import shutil
import struct
import subprocess
import sys
import tempfile

try:
    import texture2ddecoder
except ImportError:
    texture2ddecoder = None

try:
    from PIL import Image
except ImportError:
    Image = None

try:
    import etcpak
except ImportError:
    etcpak = None

try:
    import zstandard
except ImportError:
    zstandard = None

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPT_PATH = os.path.join(HERE, "..", "source", "scripts", "convert_gpu_textures.py")


def check(condition, message):
    if not condition:
        raise AssertionError(message)


def load_module(env_input_path=""):
    old = os.environ.get("INPUT_PATH")
    os.environ["INPUT_PATH"] = env_input_path
    try:
        scripts_dir = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "source", "scripts")
        if scripts_dir not in sys.path:
            sys.path.insert(0, scripts_dir)
        spec = importlib.util.spec_from_file_location("convert_gpu_textures_under_test", SCRIPT_PATH)
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        return module
    finally:
        if old is None:
            os.environ.pop("INPUT_PATH", None)
        else:
            os.environ["INPUT_PATH"] = old


def png_pixels(image):
    return image.convert("RGBA").tobytes()


def pixel(image, x, y):
    return image.convert("RGBA").getpixel((x, y))


# ---------------------------------------------------------------------------
# Synthetic container builders
# ---------------------------------------------------------------------------

def bc1_solid_block(rgb565_color0):
    """One BC1 block (8 bytes) with every pixel selecting colour 0."""
    return struct.pack("<HHI", rgb565_color0, 0, 0)


def bc1_two_rows(row0_color0, row1_color0):
    """4 blocks for an 8x8 image (2x2 block grid), row-major file order.

    Block row 0 is the first half of the payload (the first rows of the
    stored image), block row 1 the second half."""
    return bc1_solid_block(row0_color0) * 2 + bc1_solid_block(row1_color0) * 2


def build_dds_dxt1(block_data, width, height):
    header = bytearray(128)
    struct.pack_into("<I", header, 0, 0x20534444)          # 'DDS '
    struct.pack_into("<I", header, 4, 124)                 # header size
    flags = 0x1 | 0x2 | 0x4 | 0x1000 | 0x80000             # CAPS|HEIGHT|WIDTH|PIXELFORMAT|LINEARSIZE
    struct.pack_into("<I", header, 8, flags)
    struct.pack_into("<I", header, 12, height)
    struct.pack_into("<I", header, 16, width)
    struct.pack_into("<I", header, 20, len(block_data))    # linear size
    struct.pack_into("<I", header, 28, 1)                  # mip count
    struct.pack_into("<I", header, 76, 32)                 # ddspf size
    struct.pack_into("<I", header, 80, 0x4)                # DDPF_FOURCC
    header[84:88] = b"DXT1"
    struct.pack_into("<I", header, 108, 0x1000)            # caps
    return bytes(header) + block_data


def build_ktx1_dxt1(block_data, width, height):
    header = bytearray(64)
    header[0:12] = b"\xabKTX 11\xbb\r\n\x1a\n"
    struct.pack_into("<I", header, 12, 0x04030201)         # endianness
    struct.pack_into("<I", header, 16, 0)                  # glType (compressed)
    struct.pack_into("<I", header, 20, 1)                  # glTypeSize
    struct.pack_into("<I", header, 24, 0)                  # glFormat
    struct.pack_into("<I", header, 28, 0x83F0)             # GL_COMPRESSED_RGB_S3TC_DXT1_EXT
    struct.pack_into("<I", header, 32, 0x1907)             # glBaseInternalFormat GL_RGB
    struct.pack_into("<I", header, 36, width)
    struct.pack_into("<I", header, 40, height)
    struct.pack_into("<I", header, 44, 0)                  # depth
    struct.pack_into("<I", header, 48, 0)                  # array elements
    struct.pack_into("<I", header, 52, 1)                  # faces
    struct.pack_into("<I", header, 56, 1)                  # mip levels
    struct.pack_into("<I", header, 60, 0)                  # kvd bytes
    return bytes(header) + struct.pack("<I", len(block_data)) + block_data


def build_ktx2_bc1(block_data, width, height, vk_format=131):
    header = bytearray(80)
    header[0:12] = b"\xabKTX 20\xbb\r\n\x1a\n"
    struct.pack_into("<I", header, 12, vk_format)
    struct.pack_into("<I", header, 16, 1)                  # typeSize
    struct.pack_into("<I", header, 20, width)
    struct.pack_into("<I", header, 24, height)
    struct.pack_into("<I", header, 28, 0)                  # depth
    struct.pack_into("<I", header, 32, 0)                  # layerCount
    struct.pack_into("<I", header, 36, 1)                  # faceCount
    struct.pack_into("<I", header, 40, 1)                  # levelCount
    struct.pack_into("<I", header, 44, 0)                  # scheme none
    struct.pack_into("<I", header, 48, 104)                # dfdByteOffset
    struct.pack_into("<I", header, 52, 0)                  # dfdByteLength
    struct.pack_into("<I", header, 56, 104)                # kvdByteOffset
    struct.pack_into("<I", header, 60, 0)                  # kvdByteLength
    struct.pack_into("<Q", header, 64, 104)                # sgdByteOffset
    struct.pack_into("<Q", header, 72, 0)                  # sgdByteLength
    level_index = struct.pack("<QQQ", 104, len(block_data), len(block_data))
    return bytes(header) + level_index + block_data


def astc_void_extent_block(rgba16):
    """ASTC void-extent LDR block: marker + 8 reserved 0xFF + constant colour."""
    return bytes([0xFC, 0xFD, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF]) + struct.pack("<HHHH", *rgba16)


def build_astc(block_data, width, height, block_w=4, block_h=4):
    header = bytearray(16)
    struct.pack_into("<I", header, 0, 0x13ABA15C)          # magic
    header[4] = block_w
    header[5] = block_h
    header[6] = 1                                          # block_z
    header[7] = width & 0xFF
    header[8] = (width >> 8) & 0xFF
    header[9] = (width >> 16) & 0xFF
    header[10] = height & 0xFF
    header[11] = (height >> 8) & 0xFF
    header[12] = (height >> 16) & 0xFF
    header[13] = 0
    header[14] = 0
    header[15] = 0
    return bytes(header) + block_data


def build_pkm_etc1(block_data, width, height, version=b"10", format_id=0):
    header = bytearray(16)
    header[0:6] = b"PKM " + version
    struct.pack_into(">H", header, 6, format_id)
    struct.pack_into(">H", header, 8, width)
    struct.pack_into(">H", header, 10, height)
    struct.pack_into(">H", header, 12, width)
    struct.pack_into(">H", header, 14, height)
    return bytes(header) + block_data


def etc1_differential_solid_block(r5, g5, b5):
    """ETC1 differential-mode block, table 0, all pixel indices 0.

    Byte layout per the Khronos Data Format spec (big-endian 64-bit word):
    q0=(R5,dR) q1=(G5,dG) q2=(B5,dB) q3=(cw1,cw2,diff=1,flip=0) q4..q7=index words.
    Base colour 5-bit values expand to 8-bit as (v<<3)|(v>>2) and every
    pixel adds modifier +2 (table 0, index 0), clamped per channel.
    """
    block = bytearray(8)
    block[0] = (r5 & 31) << 3
    block[1] = (g5 & 31) << 3
    block[2] = (b5 & 31) << 3
    block[3] = 0x02                                        # diff=1, tables 0/0, flip=0
    return bytes(block)


def bc6h_mode3_solid_block(value):
    """One BC6H UF16 block (16 bytes), mode 3, solid colour = endpoint 0.

    Hand-packed following the BC6H spec / the reference decoder layout:
    mode 3 (d[4:0] = 00011, LSB-first at bit 0) is a 1-subset 2-endpoint
    mode without endpoint transform; the two endpoints hold 10-bit
    mantissa values per channel (RW,RX,GW,GX,BW,BX at bits 5..64) and the
    4-bit indices (with a 3-bit anchor at texel 0) sit at bits 65..127.
    With every index = 0 each texel selects endpoint 0, so the block
    decodes to one uniform colour.  The 10-bit value expands through
    unquantize ((v << 15) + 0x4000) >> 9 and finish_unquantize
    ((v * 31) >> 6) into a half-float, which texture2ddecoder scales
    linearly to 0..255 (HDR > 1.0 clamps to 255).
    """
    def pack_bits(buf, start, val, nbits):
        for i in range(nbits):
            if (val >> i) & 1:
                pos = start + i
                buf[pos // 8] |= 1 << (pos % 8)

    block = bytearray(16)
    pack_bits(block, 0, 0b00011, 5)     # mode 3
    pack_bits(block, 5, value, 10)      # epR[0]
    pack_bits(block, 15, value, 10)     # epG[0]
    pack_bits(block, 25, value, 10)     # epB[0]
    pack_bits(block, 35, 0, 10)         # epR[1] (only used at index != 0)
    pack_bits(block, 45, 0, 10)         # epG[1]
    pack_bits(block, 55, 0, 10)         # epB[1]
    # index bits 65..127 stay 0 -> solid endpoint-0 colour
    return bytes(block)


def build_dds_dx10_bc6h(block_data, width, height, dxgi=96):
    """DDS with a DX10 extension header selecting a BC6H DXGI format."""
    header = bytearray(128)
    struct.pack_into("<I", header, 0, 0x20534444)          # 'DDS '
    struct.pack_into("<I", header, 4, 124)                 # header size
    flags = 0x1 | 0x2 | 0x4 | 0x1000 | 0x80000             # CAPS|HEIGHT|WIDTH|PIXELFORMAT|LINEARSIZE
    struct.pack_into("<I", header, 8, flags)
    struct.pack_into("<I", header, 12, height)
    struct.pack_into("<I", header, 16, width)
    struct.pack_into("<I", header, 20, len(block_data))    # linear size
    struct.pack_into("<I", header, 28, 1)                  # mip count
    struct.pack_into("<I", header, 76, 32)                 # ddspf size
    struct.pack_into("<I", header, 80, 0x4)                # DDPF_FOURCC
    header[84:88] = b"DX10"
    struct.pack_into("<I", header, 108, 0x1000)            # caps
    dx10 = bytearray(20)
    struct.pack_into("<I", dx10, 0, dxgi)                  # DXGI_FORMAT
    struct.pack_into("<I", dx10, 16, 1)                    # array size
    return bytes(header) + bytes(dx10) + block_data


def build_pvr3(block_data, width, height, pixel_format=2):
    header = bytearray(52)
    struct.pack_into("<I", header, 0, 0x03525650)          # version
    struct.pack_into("<I", header, 4, 0)                   # flags
    struct.pack_into("<Q", header, 8, pixel_format)
    struct.pack_into("<I", header, 16, 0)                  # colourMode
    struct.pack_into("<I", header, 20, 0)                  # channelType UBN
    struct.pack_into("<I", header, 24, height)
    struct.pack_into("<I", header, 28, width)
    struct.pack_into("<I", header, 32, 0)                  # depth
    struct.pack_into("<I", header, 36, 0)                  # numSurfaces
    struct.pack_into("<I", header, 40, 1)                  # numFaces
    struct.pack_into("<I", header, 44, 1)                  # mip count
    struct.pack_into("<I", header, 48, 0)                  # metadata size
    return bytes(header) + block_data


# ---------------------------------------------------------------------------
# (a) DDS DXT1 solid magenta
# ---------------------------------------------------------------------------

def test_dds_dxt1(module):
    check(texture2ddecoder is not None, "texture2ddecoder must be installed")
    block = bc1_solid_block(0xF81F)
    # Verify the exact RGB through texture2ddecoder first: it returns BGRA.
    raw = bytes(texture2ddecoder.decode_bc1(block, 4, 4))
    check(raw[0:4] == bytes([255, 0, 255, 255]),
          "decode_bc1 BGRA for solid magenta block, got %s" % raw[0:4].hex())

    payload = block * 4  # 8x8 = 4 blocks
    info = module.parse_dds(build_dds_dxt1(payload, 8, 8))
    check(info["width"] == 8 and info["height"] == 8, "DDS dimensions")
    check(info["codec"] == "bc1" and info["flip"] is False, "DDS codec/flip flags")
    check(len(info["data"]) == 32, "DDS level-0 payload size")

    image = module.decode_container("dds", build_dds_dxt1(payload, 8, 8))
    check(image.size == (8, 8), "DDS decoded size")
    check(png_pixels(image) == bytes(bytearray([255, 0, 255, 255]) * 64),
          "DDS DXT1 decodes to exact magenta")
    # DDS rows are top-down: no flip, block row 0 = PNG top row.
    payload_two = bc1_two_rows(0xF81F, 0x07E0)  # row0=magenta top, row1=green bottom
    image = module.decode_container("dds", build_dds_dxt1(payload_two, 8, 8))
    check(pixel(image, 0, 0) == (255, 0, 255, 255), "DDS top row keeps file row 0")
    check(pixel(image, 0, 7) == (0, 255, 0, 255), "DDS bottom row keeps file row 1")

    # Round-trip through etcpak's own BC1 encoder when available.
    if etcpak is not None:
        source = Image.new("RGBA", (8, 8), (255, 0, 255, 255))
        encoded = etcpak.compress_to_dxt1(source.tobytes(), 8, 8)
        image = module.decode_container("dds", build_dds_dxt1(bytes(encoded), 8, 8))
        r, g, b, a = pixel(image, 0, 0)
        check(abs(r - 255) <= 8 and abs(g - 0) <= 8 and abs(b - 255) <= 8,
              "etcpak BC1 round-trip colour drift too large: %r" % ((r, g, b),))
    print("ok (a) DDS DXT1")


# ---------------------------------------------------------------------------
# (b) KTX1 with the same DXT1 payload
# ---------------------------------------------------------------------------

def test_ktx1_dxt1(module):
    # row0=green (file bottom), row1=magenta (file top): flip puts magenta on top.
    payload = bc1_two_rows(0x07E0, 0xF81F)
    data = build_ktx1_dxt1(payload, 8, 8)
    info = module.parse_ktx1(data)
    check(info["width"] == 8 and info["height"] == 8, "KTX1 dimensions")
    check(info["codec"] == "bc1", "KTX1 codec")
    check(info["flip"] is True, "KTX1 must flip (GL origin is bottom-left)")

    image = module.decode_container("ktx", data)
    check(image.size == (8, 8), "KTX1 decoded size")
    # GL origin bottom-left: file block row 0 becomes the PNG BOTTOM row.
    # payload was built as (row0=green, row1=magenta): flip -> top=magenta.
    check(pixel(image, 0, 0) == (255, 0, 255, 255), "KTX1 top row = file row 1 (flipped)")
    check(pixel(image, 0, 7) == (0, 255, 0, 255), "KTX1 bottom row = file row 0 (flipped)")
    print("ok (b) KTX1 DXT1")


def test_ktx2_bc1(module):
    payload = bc1_two_rows(0xF81F, 0x07E0)
    data = build_ktx2_bc1(payload, 8, 8)
    info = module.parse_ktx2(data)
    check(info["codec"] == "bc1", "KTX2 codec")
    check(info["flip"] is False, "KTX2 default orientation is top-down")
    image = module.decode_container("ktx2", data)
    check(pixel(image, 0, 0) == (255, 0, 255, 255), "KTX2 top row = file row 0")
    check(pixel(image, 0, 7) == (0, 255, 0, 255), "KTX2 bottom row = file row 1")

    # KTXorientation=su opts back into the GL (bottom-up) convention.
    payload = bc1_two_rows(0x07E0, 0xF81F)  # row0=green bottom, row1=magenta top
    kvd = b"\x18\x00\x00\x00KTXorientation" + b"\x00\x00\x00\x00" + b"su\x00\x00\x00\x00"
    header = bytearray(80)
    header[0:12] = b"\xabKTX 20\xbb\r\n\x1a\n"
    struct.pack_into("<I", header, 12, 131)
    struct.pack_into("<I", header, 20, 8)
    struct.pack_into("<I", header, 24, 8)
    struct.pack_into("<I", header, 36, 1)
    struct.pack_into("<I", header, 40, 1)
    struct.pack_into("<I", header, 48, 104)
    struct.pack_into("<I", header, 56, 104)
    struct.pack_into("<I", header, 60, len(kvd))
    struct.pack_into("<Q", header, 64, 104 + len(kvd))
    level_index = struct.pack("<QQQ", 104 + len(kvd), len(payload), len(payload))
    data = bytes(header) + level_index + kvd + payload
    info = module.parse_ktx2(data)
    check(info["flip"] is True, "KTX2 KTXorientation=su must flip")
    image = module.decode_container("ktx2", data)
    check(pixel(image, 0, 0) == (255, 0, 255, 255), "KTX2 su orientation flips rows")

    # KTX2 zstd supercompression when zstandard is available.
    if zstandard is not None:
        payload = bc1_two_rows(0xF81F, 0x07E0)  # plain top-down payload again
        compressed = zstandard.ZstdCompressor().compress(payload)
        header = bytearray(80)
        header[0:12] = b"\xabKTX 20\xbb\r\n\x1a\n"
        struct.pack_into("<I", header, 12, 131)
        struct.pack_into("<I", header, 20, 8)
        struct.pack_into("<I", header, 24, 8)
        struct.pack_into("<I", header, 36, 1)
        struct.pack_into("<I", header, 40, 1)
        struct.pack_into("<I", header, 44, 2)              # zstd scheme
        struct.pack_into("<I", header, 48, 104)
        struct.pack_into("<I", header, 56, 104)
        struct.pack_into("<Q", header, 64, 104)
        level_index = struct.pack("<QQQ", 104, len(compressed), len(payload))
        data = bytes(header) + level_index + compressed
        image = module.decode_container("ktx2", data)
        check(pixel(image, 0, 0) == (255, 0, 255, 255), "KTX2 zstd level decodes")
    print("ok (extra) KTX2 BC1 + orientation/zstd")


def test_ktx2_etc2_rgba8(module):
    """KTX2 ETC2 RGBA8: EAC alpha block + ETC2 RGB differential block."""
    # Alpha block: base 0xFF, multiplier 1, table 0, indices 0 -> 255 - 3 = 252.
    alpha = bytearray(8)
    alpha[0] = 0xFF                                        # base alpha
    struct.pack_into(">H", alpha, 1, (1 << 4) | 0)         # multiplier=1, table=0
    # RGB part: differential solid magenta (same layout as ETC1).
    rgb = etc1_differential_solid_block(31, 0, 31)
    payload = bytes(alpha + rgb) * 4
    data = build_ktx2_bc1(payload, 8, 8, vk_format=151)
    info = module.parse_ktx2(data)
    check(info["codec"] == "etc2_rgba8", "KTX2 ETC2 RGBA8 codec")
    image = module.decode_container("ktx2", data)
    r, g, b, a = pixel(image, 0, 0)
    check(abs(r - 255) <= 12 and abs(g - 0) <= 12 and abs(b - 255) <= 12,
          "ETC2 RGBA8 colour within tolerance: %r" % ((r, g, b),))
    check(abs(a - 252) <= 12, "ETC2 RGBA8 alpha within tolerance: %r" % (a,))
    print("ok (extra) KTX2 ETC2 RGBA8")


# ---------------------------------------------------------------------------
# (c) ASTC raw file with void-extent constant-colour blocks
# ---------------------------------------------------------------------------

def test_astc(module):
    magenta = astc_void_extent_block((0xFFFF, 0x0000, 0xFFFF, 0xFFFF))
    green = astc_void_extent_block((0x0000, 0xFFFF, 0x0000, 0xFFFF))
    raw = bytes(texture2ddecoder.decode_astc(magenta, 4, 4, 4, 4))
    check(raw[0:4] == bytes([255, 0, 255, 255]),
          "ASTC void-extent BGRA constant colour, got %s" % raw[0:4].hex())

    # 8x8 image, 2x2 blocks; file block row 0 = bottom row (astcenc flips).
    # row0=green (bottom), row1=magenta (top): flip puts magenta on top.
    payload = green * 2 + magenta * 2
    data = build_astc(payload, 8, 8)
    info = module.parse_astc(data)
    check(info["block"] == (4, 4), "ASTC block size")
    check(info["width"] == 8 and info["height"] == 8, "ASTC dimensions")
    check(info["flip"] is True, "ASTC raw files store rows bottom-up")
    image = module.decode_container("astc", data)
    check(image.size == (8, 8), "ASTC decoded size")
    check(pixel(image, 0, 0) == (255, 0, 255, 255), "ASTC top row = file row 1")
    check(pixel(image, 0, 7) == (0, 255, 0, 255), "ASTC bottom row = file row 0")
    print("ok (c) ASTC void-extent")


# ---------------------------------------------------------------------------
# (d) PKM ETC1 differential-mode solid colour
# ---------------------------------------------------------------------------

def test_pkm_etc1(module):
    # Solid magenta-ish: 5-bit base (31,0,31), delta 0 -> (255,2,255) decoded.
    magenta_block = etc1_differential_solid_block(31, 0, 31)
    green_block = etc1_differential_solid_block(0, 31, 0)
    raw = bytes(texture2ddecoder.decode_etc1(magenta_block, 4, 4))
    check(abs(raw[2] - 255) <= 12 and abs(raw[1] - 0) <= 12 and abs(raw[0] - 255) <= 12,
          "ETC1 differential magenta through t2d: %s" % raw[0:4].hex())

    # file block row 0 = bottom row (GL order): row0=green, row1=magenta.
    payload = green_block * 2 + magenta_block * 2
    data = build_pkm_etc1(payload, 8, 8)
    info = module.parse_pkm(data)
    check(info["codec"] == "etc1", "PKM codec")
    check(info["flip"] is True, "PKM rows are GL order")
    image = module.decode_container("pkm", data)
    check(image.size == (8, 8), "PKM decoded size")
    r, g, b, a = pixel(image, 0, 0)
    check(abs(r - 255) <= 12 and abs(g - 0) <= 12 and abs(b - 255) <= 12,
          "PKM magenta within 12/255: %r" % ((r, g, b),))
    r, g, b, a = pixel(image, 0, 7)
    check(abs(r - 0) <= 12 and abs(g - 255) <= 12 and abs(b - 0) <= 12,
          "PKM green within 12/255: %r" % ((r, g, b),))
    print("ok (d) PKM ETC1")


# ---------------------------------------------------------------------------
# (e) PVR3 4bpp RGB solid block
# ---------------------------------------------------------------------------

def test_pvr3(module):
    import random
    random.seed(1234)
    block_data = bytes(random.getrandbits(8) for _ in range(32))  # 8x8 @ 4bpp
    data = build_pvr3(block_data, 8, 8, pixel_format=2)
    info = module.parse_pvr3(data)
    check(info["width"] == 8 and info["height"] == 8, "PVR3 dimensions")
    check(info["codec"] == "pvrtc4bpp", "PVR3 codec")
    image = module.decode_container("pvr", data)
    check(image.size == (8, 8), "PVR3 decoded size")

    # Dimension round-trip: PNG size must match the container even though
    # the PVRTC1 block content itself is opaque random data.
    block_data = bytes(random.getrandbits(8) for _ in range(128))  # 16x16 @ 4bpp
    image = module.decode_container("pvr", build_pvr3(block_data, 16, 16, pixel_format=2))
    check(image.size == (16, 16), "PVR3 16x16 decoded size")
    print("ok (e) PVR3 PVRTC1")


# ---------------------------------------------------------------------------
# (e2) BC6H float (DDS DX10 / KTX1 / KTX2 / PVR3) tone-mapped preview
# ---------------------------------------------------------------------------

def test_bc6h(module):
    check(texture2ddecoder is not None, "texture2ddecoder must be installed")
    check(hasattr(texture2ddecoder, "decode_bc6"),
          "texture2ddecoder lacks decode_bc6 (BC6H support requires 1.0.6)")

    # 10-bit endpoint 462 -> unquantize -> half 0x3801 (~0.5005) -> the
    # decoder scales linearly to u8 128; HDR white (512) clamps at 255.
    gray_block = bc6h_mode3_solid_block(462)
    raw = bytes(texture2ddecoder.decode_bc6(gray_block, 4, 4))
    check(raw[0:4] == bytes([128, 128, 128, 255]),
          "BC6H mode-3 solid gray through decode_bc6, got %s" % raw[0:4].hex())
    white_block = bc6h_mode3_solid_block(512)
    raw = bytes(texture2ddecoder.decode_bc6(white_block, 4, 4))
    check(raw[0:4] == bytes([255, 255, 255, 255]),
          "BC6H HDR white clamps to 255, got %s" % raw[0:4].hex())

    expected = int(round(255 * ((128 / 255.0) ** (1.0 / 2.2))))

    # DDS DX10 BC6H_UF16 (95=SF16, 96=UF16): both parse, SF16 is decoded
    # best-effort as unsigned by decode_bc6.
    for dxgi in (95, 96):
        data = build_dds_dx10_bc6h(gray_block * 4, 8, 8, dxgi=dxgi)
        info = module.parse_dds(data)
        check(info["codec"] == "bc6h", "DDS DX10 %d codec is bc6h" % dxgi)
        check(len(info["data"]) == 64, "BC6H level-0 payload is 64 bytes")
        image = module.decode_container("dds", data)
        check(image.size == (8, 8), "BC6H DDS decoded size")
        check(pixel(image, 0, 0) == (expected, expected, expected, 255),
              "BC6H gamma-2.2 tonemap 128 -> %d, got %r" % (expected, pixel(image, 0, 0)))
    # HDR white: tonemap keeps 255.
    image = module.decode_container("dds", build_dds_dx10_bc6h(white_block * 4, 8, 8))
    check(pixel(image, 0, 0) == (255, 255, 255, 255), "BC6H white stays white")

    # KTX1 GL_COMPRESSED_RGB_BPTC_UNSIGNED_FLOAT (0x8E8F).
    data = build_ktx1_dxt1(gray_block * 4, 8, 8)
    header = bytearray(data)
    struct.pack_into("<I", header, 28, 0x8E8F)
    data = bytes(header)
    info = module.parse_ktx1(data)
    check(info["codec"] == "bc6h", "KTX1 BC6H codec")
    image = module.decode_container("ktx", data)
    check(pixel(image, 0, 0) == (expected, expected, expected, 255), "KTX1 BC6H tonemap")

    # KTX2 vkFormat 143 (VK_FORMAT_BC6H_SFLOAT_BLOCK).
    data = build_ktx2_bc1(gray_block * 4, 8, 8, vk_format=143)
    info = module.parse_ktx2(data)
    check(info["codec"] == "bc6h", "KTX2 BC6H codec")
    image = module.decode_container("ktx2", data)
    check(pixel(image, 0, 0) == (expected, expected, expected, 255), "KTX2 BC6H tonemap")

    # PVR3 pixel format 14 (BC6H).
    data = build_pvr3(gray_block * 4, 8, 8, pixel_format=14)
    info = module.parse_pvr3(data)
    check(info["codec"] == "bc6h", "PVR3 BC6H codec")
    image = module.decode_container("pvr", data)
    check(pixel(image, 0, 0) == (expected, expected, expected, 255), "PVR3 BC6H tonemap")

    # convert_file writes the raw BC6H blocks as a <stem>.bc6h.bin companion.
    workdir = tempfile.mkdtemp(prefix="gpu_textures_bc6h_")
    try:
        path = os.path.join(workdir, "hdr.dds")
        with open(path, "wb") as handle:
            handle.write(build_dds_dx10_bc6h(gray_block * 4, 8, 8))
        converted, png_bytes, skipped, errors = module.convert_file(path)
        check(converted == 1 and errors == 0, "BC6H DDS converts: %r" % ((converted, errors),))
        companion = os.path.join(workdir, "hdr.bc6h.bin")
        check(os.path.exists(companion), "BC6H companion .bc6h.bin written")
        with open(companion, "rb") as handle:
            check(handle.read() == gray_block * 4, "companion holds the raw BC6H blocks")
    finally:
        shutil.rmtree(workdir, ignore_errors=True)
    print("ok (extra) BC6H tone-mapped preview")


# ---------------------------------------------------------------------------
# (f) parsers reject truncated / garbage input
# ---------------------------------------------------------------------------

def test_invalid_inputs(module):
    garbage = b"this is definitely not a texture container"
    truncated_valid = {
        "dds": build_dds_dxt1(bc1_solid_block(0xF81F) * 4, 8, 8),
        "ktx": build_ktx1_dxt1(bc1_solid_block(0xF81F) * 4, 8, 8),
        "ktx2": build_ktx2_bc1(bc1_solid_block(0xF81F) * 4, 8, 8),
        "pvr": build_pvr3(bytes(32), 8, 8),
        "pkm": build_pkm_etc1(bytes(128), 8, 8),
        "astc": build_astc(astc_void_extent_block((0xFFFF, 0, 0xFFFF, 0xFFFF)) * 4, 8, 8),
    }
    for name, parser in module.PARSERS.items():
        try:
            parser(garbage)
        except ValueError:
            pass
        else:
            raise AssertionError("%s parser accepted garbage input" % name)
        try:
            parser(truncated_valid[name][:12])
        except ValueError:
            pass
        else:
            raise AssertionError("%s parser accepted truncated input" % name)
        # Payload cut short must also be rejected.
        try:
            parser(truncated_valid[name][:40])
        except ValueError:
            pass
        else:
            raise AssertionError("%s parser accepted short payload" % name)
    print("ok (f) invalid inputs rejected")


# ---------------------------------------------------------------------------
# (g) end-to-end: subprocess run over a directory of synthetic containers
# ---------------------------------------------------------------------------

def run_script(input_path):
    env = dict(os.environ)
    env["INPUT_PATH"] = input_path
    env["PYTHONIOENCODING"] = "utf-8"
    process = subprocess.Popen(
        [sys.executable, SCRIPT_PATH],
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        env=env,
    )
    out, err = process.communicate()
    return process.returncode, out.decode("utf-8", "replace"), err.decode("utf-8", "replace")


def test_end_to_end(module):
    workdir = tempfile.mkdtemp(prefix="gpu_textures_test_")
    try:
        write = lambda name, blob: open(os.path.join(workdir, name), "wb").write(blob)
        # Unique stems: all containers target "<stem>.png", so a shared stem
        # would make the newer-PNG skip rule suppress the later ones.
        write("red.dds", build_dds_dxt1(bc1_solid_block(0xF81F) * 4, 8, 8))
        write("red_ktx.ktx", build_ktx1_dxt1(bc1_solid_block(0xF81F) * 4, 8, 8))
        write("red_ktx2.ktx2", build_ktx2_bc1(bc1_solid_block(0xF81F) * 4, 8, 8))
        write("red_astc.astc", build_astc(astc_void_extent_block((0xFFFF, 0, 0xFFFF, 0xFFFF)) * 4, 8, 8))
        write("red_pkm.pkm", build_pkm_etc1(etc1_differential_solid_block(31, 0, 31) * 16, 8, 8))
        write("noise.pvr", build_pvr3(bytes(bytearray([0x12] * 32)), 8, 8))
        write("hdr.dds", build_dds_dx10_bc6h(bc6h_mode3_solid_block(462) * 4, 8, 8))
        write("broken.dds", b"DDS " + b"\x00" * 40)          # truncated header
        write("unsupported.crn", b"CRN~" + bytes(64))

        code, out, err = run_script(workdir)
        check(code == 0, "script exit code %d, stderr: %s" % (code, err))
        lines = [line for line in out.splitlines() if line.strip()]
        check(lines[0] == "PHASE:gpu-textures", "PHASE line: %r" % lines[0])
        total_line = [line for line in lines if line.startswith("TOTAL:")]
        check(total_line == ["TOTAL:9"], "TOTAL line: %r" % total_line)
        progress = [line for line in lines if line.startswith("PROGRESS:")]
        check(len(progress) == 9, "PROGRESS per file: %r" % progress)
        result = [line for line in lines if line.startswith("RESULT:")]
        check(len(result) == 1, "single RESULT line: %r" % result)
        parts = result[0][len("RESULT:"):].split(":")
        check(len(parts) == 5, "RESULT format <converted>:<bytes>:<errors>:<renamed>:<skipped>: %r" % result)
        converted, png_bytes, errors, renamed, skipped = (int(p) for p in parts)
        check(converted == 7, "7 containers converted, got %d" % converted)
        check(png_bytes > 0, "PNG bytes reported")
        check(errors == 1, "1 broken container failed, got %d" % errors)
        check(renamed == 0, "renamed always 0")
        check(skipped == 1, "1 CRN skipped, got %d" % skipped)
        check(sum(1 for line in lines if line.startswith("WARN:")) >= 2, "WARN lines emitted")

        for name in ("red.dds", "red_ktx.ktx", "red_ktx2.ktx2", "red_astc.astc", "red_pkm.pkm", "noise.pvr", "hdr.dds"):
            png_path = os.path.join(workdir, os.path.splitext(name)[0] + ".png")
            check(os.path.exists(png_path), "PNG written for %s" % name)
            with Image.open(png_path) as image:
                check(image.size == (8, 8), "PNG size for %s" % name)
        # BC6H also keeps the raw blocks as a companion file.
        companion = os.path.join(workdir, "hdr.bc6h.bin")
        check(os.path.exists(companion), "BC6H companion written in batch mode")
        with open(companion, "rb") as handle:
            check(len(handle.read()) == 64, "companion holds 64 BC6H block bytes")
        check(not os.path.exists(os.path.join(workdir, "unsupported.png")), "no PNG for CRN")
        check(not os.path.exists(os.path.join(workdir, "broken.png")), "no PNG for broken DDS")

        # Second run: sibling PNGs are newer, so everything is skipped.
        code, out, err = run_script(workdir)
        result = [line for line in out.splitlines() if line.startswith("RESULT:")][0]
        converted, png_bytes, errors, renamed, skipped = (int(p) for p in result[7:].split(":"))
        check(converted == 0, "second run converts nothing, got %d" % converted)
        check(skipped == 8, "second run skips the 7 up-to-date + CRN, got %d" % skipped)
        check(errors == 1, "broken DDS keeps failing, got %d" % errors)

        # Third run: touch the containers again -> PNGs are older -> redo.
        for name in ("red.dds", "red_ktx.ktx", "red_ktx2.ktx2", "red_astc.astc", "red_pkm.pkm", "noise.pvr", "hdr.dds", "broken.dds", "unsupported.crn"):
            path = os.path.join(workdir, name)
            with open(path, "ab") as handle:
                handle.write(b"")  # no change, but mtime bump
            os.utime(path, None)
        code, out, err = run_script(workdir)
        result = [line for line in out.splitlines() if line.startswith("RESULT:")][0]
        converted, png_bytes, errors, renamed, skipped = (int(p) for p in result[7:].split(":"))
        check(converted == 7, "stale PNGs are reconverted, got %d" % converted)
    finally:
        shutil.rmtree(workdir, ignore_errors=True)
    print("ok (g) end-to-end")


def test_empty_directory(module):
    workdir = tempfile.mkdtemp(prefix="gpu_textures_empty_")
    try:
        code, out, err = run_script(workdir)
        check(code == 0, "empty dir exit code")
        result = [line for line in out.splitlines() if line.startswith("RESULT:")]
        check(result == ["RESULT:0:0:0:0:0"], "empty dir RESULT, got %r" % result)
    finally:
        shutil.rmtree(workdir, ignore_errors=True)
    print("ok (extra) empty directory")


def test_missing_decoder(module):
    """Without texture2ddecoder the script skips gracefully, no crash."""
    saved = sys.modules.get("texture2ddecoder", None)
    sys.modules["texture2ddecoder"] = None  # makes `import` raise ImportError
    try:
        sub = load_module()
        check(sub.texture2ddecoder is None, "decoder import failed cleanly")
        workdir = tempfile.mkdtemp(prefix="gpu_textures_nodec_")
        try:
            path = os.path.join(workdir, "solid.dds")
            with open(path, "wb") as handle:
                handle.write(build_dds_dxt1(bc1_solid_block(0xF81F) * 4, 8, 8))
            converted, png_bytes, skipped, errors = sub.convert_file(path)
            check(converted == 0 and png_bytes == 0, "no PNG without decoder")
            check(skipped == 0 and errors == 1, "missing decoder counts as error: %r" % ((skipped, errors),))
            check(not os.path.exists(os.path.join(workdir, "solid.png")), "no PNG written")
        finally:
            shutil.rmtree(workdir, ignore_errors=True)
    finally:
        if saved is None:
            sys.modules.pop("texture2ddecoder", None)
        else:
            sys.modules["texture2ddecoder"] = saved
    print("ok (extra) missing decoder handled")


def main():
    check(os.path.exists(SCRIPT_PATH), "script not found: %s" % SCRIPT_PATH)
    module = load_module()
    check(module.decode_container("dds", build_dds_dxt1(bc1_solid_block(0xF81F) * 4, 8, 8)) is not None,
          "smoke decode")
    test_dds_dxt1(module)
    test_ktx1_dxt1(module)
    test_ktx2_bc1(module)
    test_ktx2_etc2_rgba8(module)
    test_astc(module)
    test_pkm_etc1(module)
    test_pvr3(module)
    test_bc6h(module)
    test_invalid_inputs(module)
    test_end_to_end(module)
    test_empty_directory(module)
    test_missing_decoder(module)
    print("ALL GPU TEXTURE TESTS PASSED")


if __name__ == "__main__":
    main()
