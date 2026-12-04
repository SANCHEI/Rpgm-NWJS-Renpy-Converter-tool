# -*- coding: utf-8 -*-
"""GPU texture container to PNG converter for the Game Asset Tool.

Converts GPU texture containers carved as original files by the C#
signature-recovery extractor (.dds, .ktx, .ktx2, .pvr, .pkm, .astc) into
regular .png files next to them, using the bundled texture2ddecoder
library for block-compressed formats and PIL for the PNG encoding.

Protocol on stdout (same style as the other extractor scripts):
    PHASE:<name>            one line at startup
    TOTAL:<count>           number of candidate containers found
    PROGRESS:<i>:<n>:<bytes>  after each file
    WARN:<file>:<message>   skipped or failed files (capped by MAX_WARNINGS)
    RESULT:<converted>:<bytes>:<errors>:<renamed>:<skipped>   final line

Where <converted> is the number of PNG files written, <bytes> the total
PNG size written, <errors> failed decodes, <renamed> always 0 (no rename
logic here) and <skipped> containers left untouched.

Design notes:
 * Only the top-level (mip level 0, array layer 0, cubemap face +X)
   image of each container is decoded; smaller mips/faces/layers are
   ignored. The carved original stays on disk, so nothing is lost.
 * Row orientation per container spec:
     - DDS is stored top-down (D3D convention)   -> no flip.
     - KTX1/KTX2/PKM/PVR3/raw ASTC store rows in GL/PowerVR order
       (first row = bottom row)                  -> flip vertically so the
       PNG matches what other viewers show. KTX2 honours a
       "KTXorientation" key/value with 'u' (bottom-left origin) by
       flipping, and is left as-is by default (Vulkan top-left origin).
     - PVR3 files carrying the legacy 0x10000 "vertically flipped" flag
       are already top-down and are not flipped again.
 * BC6H float payloads (DDS DXGI 95/96, KTX1 GL 0x8E8E/0x8E8F, KTX2
   vkFormat 143/144, PVR3 code 14) are decoded with texture2ddecoder's
   decode_bc6.  That decoder always treats the block as UF16 (unsigned),
   so SF16 containers decode best-effort; the decoded HDR values are
   tone-mapped into an 8-bit sRGB PNG preview and the raw BC6H block
   bytes are kept as a <stem>.bc6h.bin companion file.
 * CRN/CRND payloads inside .dds and .crn files need a different decoder
   (crunch) and are skipped with a WARN, like the other unsupported
   formats (BasisLZ KTX2, ...).
"""
from __future__ import print_function

import io
import os
import struct
import sys
import zlib

try:
    import texture2ddecoder
except ImportError:
    texture2ddecoder = None

try:
    from PIL import Image
except ImportError:
    Image = None

INPUT_PATH = os.environ.get("INPUT_PATH", "") or os.environ.get("OUTPUT_PATH", "")
MAX_WARNINGS = int(os.environ.get("MAX_WARNINGS", "120"))
PNG_COMPRESSION_LEVEL = max(0, min(int(os.environ.get("PNG_COMPRESSION_LEVEL", "1")), 9))

CONTAINER_EXTENSIONS = (".dds", ".ktx", ".ktx2", ".pvr", ".pkm", ".astc", ".crn")

ETC1_MODIFIER_TABLES = (
    (2, 8, -2, -8),
    (5, 17, -5, -17),
    (9, 26, -9, -26),
    (13, 29, -13, -29),
)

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
    if not safe_getattr(sys.stdout, "_gpu_textures_wrapped", False):
        sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", errors="replace")
        sys.stdout._gpu_textures_wrapped = True
    if not safe_getattr(sys.stderr, "_gpu_textures_wrapped", False):
        sys.stderr = io.TextIOWrapper(sys.stderr.buffer, encoding="utf-8", errors="replace")
        sys.stderr._gpu_textures_wrapped = True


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


def _u16le(data, offset):
    return struct.unpack_from("<H", data, offset)[0]


def _u32le(data, offset):
    return struct.unpack_from("<I", data, offset)[0]


def _u64le(data, offset):
    return struct.unpack_from("<Q", data, offset)[0]


def _u16be(data, offset):
    return struct.unpack_from(">H", data, offset)[0]


def _bgra_to_rgba(buf):
    """texture2ddecoder returns 32-bit BGRA rows; PNG wants RGBA."""
    out = bytearray(buf)
    out[0::4] = buf[2::4]
    out[2::4] = buf[0::4]
    return bytes(out)


def _flip_rows(buf, width, height):
    """Reverse row order (first row = bottom row containers)."""
    stride = width * 4
    rows = [buf[y * stride:(y + 1) * stride] for y in range(height)]
    rows.reverse()
    return b"".join(rows)


def _image_from_bgra(buf, width, height, flip=False):
    if width <= 0 or height <= 0:
        raise ValueError("invalid decoded size")
    expected = width * height * 4
    if len(buf) < expected:
        raise ValueError("decoder returned too few bytes")
    buf = buf[:expected]
    rgba = _bgra_to_rgba(buf)
    if flip:
        rgba = _flip_rows(rgba, width, height)
    if Image is None:
        raise ValueError("PIL is not available")
    return Image.frombytes("RGBA", (width, height), rgba)


def _require_decoder():
    if texture2ddecoder is None:
        raise ValueError("texture2ddecoder is not available")
    return texture2ddecoder


# ---------------------------------------------------------------------------
# Codec dispatch.  Values are texture2ddecoder function names; the decode
# helpers below turn a canonical format id plus the level-0 payload into a
# PIL image.  All decoders return BGRA row buffers, so _image_from_bgra does
# the channel swap.
# ---------------------------------------------------------------------------

def _blocks_needed(width, height, block_w, block_h):
    return ((width + block_w - 1) // block_w) * ((height + block_h - 1) // block_h)


def _decode_block_codec(data, width, height, func_name):
    dec = _require_decoder()
    func = getattr(dec, func_name, None)
    if func is None:
        raise ValueError("decoder lacks %s" % func_name)
    buf = func(bytes(data), width, height)
    return bytes(buf)


def _decode_bc2(data, width, height):
    """BC2/DXT3: 8 bytes explicit 4-bit alpha + DXT1-style colour block."""
    dec = _require_decoder()
    block_w, block_h = 4, 4
    count = _blocks_needed(width, height, block_w, block_h)
    expected = count * 16
    if len(data) < expected:
        raise ValueError("BC2 payload truncated")
    colours = bytearray()
    for i in range(count):
        colours += data[i * 16 + 8:i * 16 + 16]
    buf = bytearray(dec.decode_bc1(bytes(colours), width, height))
    bw = (width + 3) // 4
    bh = (height + 3) // 4
    for by in range(bh):
        for bx in range(bw):
            index = (by * bw + bx) * 16
            alpha_bits = data[index:index + 8]
            for py in range(4):
                for px in range(4):
                    x = bx * 4 + px
                    y = by * 4 + py
                    if x >= width or y >= height:
                        continue
                    nibble = alpha_bits[py] >> (px * 4) & 0x0F
                    a = nibble | (nibble << 4)
                    offset = (y * width + x) * 4 + 3
                    buf[offset] = a
    return bytes(buf)


def _decode_bc6h(data, width, height):
    """BC6H half-float HDR -> tone-mapped 8-bit BGRA preview.

    texture2ddecoder.decode_bc6 always decodes as UF16 (signed SF16 files
    come out best-effort, with any sign bits interpreted as magnitude) and
    returns BGRA bytes already scaled linearly to 0..255 with HDR values
    above 1.0 clamped.  PNG is 8-bit, so this preview applies a gamma
    1/2.2 tonemap per RGB channel (the classic linear -> sRGB
    approximation: srgb = clamp(v, 0, 1) ** (1/2.2)); white stays white
    and mid-tones read correctly on a display that expects sRGB.  The
    untouched source blocks are preserved by the caller as .bc6h.bin.
    """
    buf = bytearray(_decode_block_codec(data, width, height, "decode_bc6"))
    inverse_gamma = 1.0 / 2.2
    for i in range(0, len(buf), 4):
        for c in (0, 1, 2):
            value = buf[i + c] / 255.0
            if value <= 0.0:
                continue
            tonemapped = round(255.0 * (value ** inverse_gamma))
            if tonemapped > 255:
                tonemapped = 255
            buf[i + c] = tonemapped
    return bytes(buf)


def _decode_etc1(data, width, height):
    return _decode_block_codec(data, width, height, "decode_etc1")


def _decode_etc2_rgb(data, width, height):
    return _decode_block_codec(data, width, height, "decode_etc2")


def _decode_etc2_rgba8(data, width, height):
    return _decode_block_codec(data, width, height, "decode_etc2a8")


def _decode_etc2_rgba1(data, width, height):
    return _decode_block_codec(data, width, height, "decode_etc2a1")


def _decode_eac_r11(data, width, height):
    return _decode_block_codec(data, width, height, "decode_eacr")


def _decode_eac_rg11(data, width, height):
    return _decode_block_codec(data, width, height, "decode_eacrg")


def _decode_astc(data, width, height, block_w, block_h):
    dec = _require_decoder()
    buf = dec.decode_astc(bytes(data), width, height, block_w, block_h)
    return bytes(buf)


def _decode_pvrtc(data, width, height, is2bpp):
    dec = _require_decoder()
    buf = dec.decode_pvrtc(bytes(data), width, height, is2bpp)
    return bytes(buf)


def _decode_raw_r8(data, width, height):
    if len(data) < width * height:
        raise ValueError("raw payload truncated")
    buf = bytearray(width * height * 4)
    for i in range(width * height):
        v = data[i]
        buf[i * 4] = v
        buf[i * 4 + 1] = v
        buf[i * 4 + 2] = v
        buf[i * 4 + 3] = 0xFF
    return bytes(buf)


def _decode_raw_r8g8(data, width, height):
    if len(data) < width * height * 2:
        raise ValueError("raw payload truncated")
    buf = bytearray(width * height * 4)
    for i in range(width * height):
        buf[i * 4] = data[i * 2 + 1]
        buf[i * 4 + 1] = data[i * 2]
        buf[i * 4 + 2] = 0
        buf[i * 4 + 3] = 0xFF
    return bytes(buf)


def _decode_raw_rgba8(data, width, height, byte_order):
    stride = width * 4
    expected = stride * height
    if len(data) < expected:
        raise ValueError("raw payload truncated")
    if byte_order == "bgra":
        return _bgra_to_rgba(data[:expected])
    return data[:expected]


def _decode_raw_rgb8(data, width, height):
    stride = width * 3
    expected = stride * height
    if len(data) < expected:
        raise ValueError("raw payload truncated")
    buf = bytearray(width * height * 4)
    for i in range(width * height):
        buf[i * 4] = data[i * 3]
        buf[i * 4 + 1] = data[i * 3 + 1]
        buf[i * 4 + 2] = data[i * 3 + 2]
        buf[i * 4 + 3] = 0xFF
    return bytes(buf)


def _build_image(codec, data, width, height, flip, block=None):
    """Decode level-0 payload bytes into a PIL RGBA image."""
    if codec == "bc2":
        buf = _decode_bc2(data, width, height)
    elif codec == "bc6h":
        buf = _decode_bc6h(data, width, height)
    elif codec == "astc":
        if not block:
            raise ValueError("ASTC requires a block size")
        buf = _decode_astc(data, width, height, block[0], block[1])
    elif codec == "pvrtc2bpp":
        buf = _decode_pvrtc(data, width, height, True)
    elif codec == "pvrtc4bpp":
        buf = _decode_pvrtc(data, width, height, False)
    elif codec == "raw_r8":
        buf = _decode_raw_r8(data, width, height)
    elif codec == "raw_r8g8":
        buf = _decode_raw_r8g8(data, width, height)
    elif codec == "raw_rgb8":
        buf = _decode_raw_rgb8(data, width, height)
    elif codec == "raw_rgba8":
        buf = _decode_raw_rgba8(data, width, height, "rgba")
    elif codec == "raw_bgra8":
        buf = _decode_raw_rgba8(data, width, height, "bgra")
    else:
        func_name = {
            "bc1": "decode_bc1",
            "bc3": "decode_bc3",
            "bc4": "decode_bc4",
            "bc5": "decode_bc5",
            "bc7": "decode_bc7",
            "etc1": "decode_etc1",
            "etc2_rgb": "decode_etc2",
            "etc2_rgba1": "decode_etc2a1",
            "etc2_rgba8": "decode_etc2a8",
            "eac_r11": "decode_eacr",
            "eac_rg11": "decode_eacrg",
        }.get(codec)
        if func_name is None:
            raise ValueError("unsupported codec %s" % codec)
        buf = _decode_block_codec(data, width, height, func_name)
    return _image_from_bgra(buf, width, height, flip)


def _level0_image(codec, data, width, height, flip, block=None):
    """Wrap _build_image with the mip/face/layer note (base level only)."""
    # Only the base level (mip 0, layer 0, face 0) is decoded; smaller
    # mips, array layers and cubemap faces stay inside the container.
    return _build_image(codec, data, width, height, flip, block)


# ---------------------------------------------------------------------------
# Container parsers.  Each raises ValueError on truncated or garbage input
# and returns a dict:
#   {width, height, codec, flip, data, block(optional)}
# ---------------------------------------------------------------------------

def parse_dds(data):
    """Parse a DirectDraw Surface (DDS) file, DX10 extension included."""
    if len(data) < 128:
        raise ValueError("DDS file too small")
    if _u32le(data, 0) != 0x20534444:
        raise ValueError("not a DDS file (bad magic)")
    height = _u32le(data, 12)
    width = _u32le(data, 16)
    if width <= 0 or height <= 0:
        raise ValueError("DDS has no 2D base image")
    fourcc = data[84:88]
    rgb_bit_count = _u32le(data, 88)
    r_mask = _u32le(data, 92)
    g_mask = _u32le(data, 96)
    b_mask = _u32le(data, 100)

    if fourcc == b"DX10":
        if len(data) < 148:
            raise ValueError("DDS DX10 header truncated")
        dxgi = _u32le(data, 128)
        array_size = _u32le(data, 140)
        if array_size > 1:
            # Base layer 0 of the array only.
            pass
        codec, block = _dds_dxgi_codec(dxgi)
        data_offset = 148
    elif fourcc == b"\x00\x00\x00\x00" or fourcc[:3] == b"\x00\x00\x00":
        # Uncompressed: classify via masks / bit count.
        codec, block = _dds_raw_codec(rgb_bit_count, r_mask, g_mask, b_mask)
        data_offset = 128
    else:
        codec, block = _dds_fourcc_codec(fourcc)
        data_offset = 128
    expected = _level0_payload_size(codec, width, height, block)
    if len(data) < data_offset + expected:
        raise ValueError("DDS level-0 payload truncated")
    payload = data[data_offset:data_offset + expected]
    return {
        "width": width,
        "height": height,
        "codec": codec,
        "block": block,
        "flip": False,  # DDS rows are top-down (D3D convention).
        "data": payload,
    }


def _dds_dxgi_codec(dxgi):
    if dxgi in (70, 71, 72):
        return "bc1", None
    if dxgi in (74, 75):
        return "bc2", None
    if dxgi in (77, 78):
        return "bc3", None
    if dxgi in (80, 81):
        return "bc4", None
    if dxgi in (83, 84):
        return "bc5", None
    if dxgi in (95, 96):
        # BC6H_SF16 / BC6H_UF16: decode_bc6 treats both as unsigned
        # half-float (best effort for the signed variant).
        return "bc6h", None
    if dxgi in (98, 99):
        return "bc7", None
    if dxgi in (28, 29):
        return "raw_rgba8", None
    if dxgi in (87, 91, 88, 93):
        return "raw_bgra8", None
    if dxgi == 61:
        return "raw_r8", None
    if dxgi == 49:
        return "raw_r8g8", None
    if dxgi in (24, 25):
        raise ValueError("R10G10B10A2 DDS is not supported")
    raise ValueError("unsupported DXGI format %d" % dxgi)


def _dds_fourcc_codec(fourcc):
    if fourcc == b"DXT1":
        return "bc1", None
    if fourcc == b"DXT3":
        return "bc2", None
    if fourcc == b"DXT5":
        return "bc3", None
    if fourcc in (b"BC4U", b"BC4S", b"ATI1"):
        return "bc4", None
    if fourcc in (b"BC5U", b"BC5S", b"ATI2"):
        return "bc5", None
    if fourcc[:3] == b"BC7":
        return "bc7", None
    if fourcc[:3] == b"CRN":
        raise ValueError("CRN payload needs the crunch decoder")
    raise ValueError("unsupported DDS fourcc %r" % fourcc)


def _dds_raw_codec(rgb_bit_count, r_mask, g_mask, b_mask):
    if rgb_bit_count == 32:
        if r_mask == 0x000000FF:
            return "raw_rgba8", None
        if r_mask == 0x00FF0000:
            return "raw_bgra8", None
        raise ValueError("unsupported 32bpp DDS mask 0x%08X" % r_mask)
    if rgb_bit_count == 24 and r_mask == 0x00FF0000:
        return "raw_rgb8", None
    raise ValueError("unsupported raw DDS format (bpp %d mask 0x%08X)" % (rgb_bit_count, r_mask))


def _level0_payload_size(codec, width, height, block=None):
    bw, bh = block if block else (4, 4)
    if codec in ("raw_r8",):
        return width * height
    if codec in ("raw_r8g8",):
        return width * height * 2
    if codec in ("raw_rgba8", "raw_bgra8"):
        return width * height * 4
    if codec in ("raw_rgb8",):
        return width * height * 3
    if codec == "pvrtc2bpp":
        # PVRTC 2bpp: 1/2 byte per pixel of the padded square POT area.
        pot = _next_power_of_two(max(width, height))
        return max(pot * pot // 4, 8)
    if codec == "pvrtc4bpp":
        pot = _next_power_of_two(max(width, height))
        return max(pot * pot // 2, 8)
    if codec == "astc":
        # ASTC always uses 16 bytes per block, whatever the footprint.
        return _blocks_needed(width, height, bw, bh) * 16
    return _blocks_needed(width, height, bw, bh) * _block_bytes(codec, bw, bh)


def _block_bytes(codec, block_w, block_h):
    if codec in ("bc1", "bc4", "etc1", "etc2_rgb", "etc2_rgba1", "eac_r11"):
        return 8
    if codec in ("bc3", "bc2", "bc5", "bc6h", "bc7", "etc2_rgba8", "eac_rg11"):
        return 16
    return (block_w * block_h * 16) // 128  # ASTC: 16 bytes per block


def _next_power_of_two(value):
    pot = 1
    while pot < value:
        pot <<= 1
    return pot


KTX1_MAGIC = b"\xabKTX 11\xbb\r\n\x1a\n"

GL_FORMAT_CODECS = {
    0x83F0: ("bc1", None),          # COMPRESSED_RGB_S3TC_DXT1_EXT
    0x83F1: ("bc1", None),          # COMPRESSED_RGBA_S3TC_DXT1_EXT
    0x83F2: ("bc2", None),          # COMPRESSED_RGBA_S3TC_DXT3_EXT
    0x83F3: ("bc3", None),          # COMPRESSED_RGBA_S3TC_DXT5_EXT
    0x8DBB: ("bc4", None),          # COMPRESSED_RED_RGTC1
    0x8DBC: ("bc4", None),          # COMPRESSED_SIGNED_RED_RGTC1
    0x8DBD: ("bc5", None),          # COMPRESSED_RG_RGTC2
    0x8DBE: ("bc5", None),          # COMPRESSED_SIGNED_RG_RGTC2
    0x8E8C: ("bc7", None),          # COMPRESSED_RGBA_BPTC_UNORM
    0x8E8D: ("bc7", None),          # COMPRESSED_SRGB_ALPHA_BPTC_UNORM
    0x8E8E: ("bc6h", None),         # COMPRESSED_RGB_BPTC_SIGNED_FLOAT
    0x8E8F: ("bc6h", None),         # COMPRESSED_RGB_BPTC_UNSIGNED_FLOAT
    0x8D64: ("etc1", None),         # GL_ETC1_RGB8_OES
    0x88EE: ("etc1", None),         # GL_ETC1_SRGB8_NV
    0x9270: ("eac_r11", None),      # COMPRESSED_R11_EAC
    0x9271: ("eac_r11", None),      # COMPRESSED_SIGNED_R11_EAC
    0x9272: ("eac_rg11", None),     # COMPRESSED_RG11_EAC
    0x9273: ("eac_rg11", None),     # COMPRESSED_SIGNED_RG11_EAC
    0x9274: ("etc2_rgb", None),     # COMPRESSED_RGB8_ETC2
    0x9275: ("etc2_rgb", None),     # COMPRESSED_SRGB8_ETC2
    0x9276: ("etc2_rgba1", None),   # COMPRESSED_RGB8_PUNCHTHROUGH_ALPHA1_ETC2
    0x9277: ("etc2_rgba1", None),   # COMPRESSED_SRGB8_PUNCHTHROUGH_ALPHA1_ETC2
    0x9278: ("etc2_rgba8", None),   # COMPRESSED_RGBA8_ETC2_EAC
    0x9279: ("etc2_rgba8", None),   # COMPRESSED_SRGB8_ALPHA8_ETC2_EAC
}

# GL ASTC enums 0x93B0..0x93BD (UNORM) and 0x93D0..0x93DD (SRGB).
GL_ASTC_BLOCK_SIZES = {
    0x93B0: (4, 4), 0x93B1: (5, 4), 0x93B2: (5, 5), 0x93B3: (6, 5),
    0x93B4: (6, 6), 0x93B5: (8, 5), 0x93B6: (8, 6), 0x93B7: (8, 8),
    0x93B8: (10, 5), 0x93B9: (10, 6), 0x93BA: (10, 8), 0x93BB: (10, 10),
    0x93BC: (12, 10), 0x93BD: (12, 12),
    0x93D0: (4, 4), 0x93D1: (5, 4), 0x93D2: (5, 5), 0x93D3: (6, 5),
    0x93D4: (6, 6), 0x93D5: (8, 5), 0x93D6: (8, 6), 0x93D7: (8, 8),
    0x93D8: (10, 5), 0x93D9: (10, 6), 0x93DA: (10, 8), 0x93DB: (10, 10),
    0x93DC: (12, 10), 0x93DD: (12, 12),
}


def parse_ktx1(data):
    """Parse a KTX 1.x file (OpenGL container, GL origin bottom-left)."""
    if len(data) < 64:
        raise ValueError("KTX1 file too small")
    if data[:12] != KTX1_MAGIC:
        raise ValueError("not a KTX1 file (bad identifier)")
    if _u32le(data, 12) != 0x04030201:
        raise ValueError("KTX1 endianness mismatch")
    gl_type = _u32le(data, 16)
    gl_format = _u32le(data, 24)
    internal_format = _u32le(data, 28)
    width = _u32le(data, 36)
    height = _u32le(data, 40)
    kvd_size = _u32le(data, 60)
    if width <= 0 or height <= 0:
        raise ValueError("KTX1 has no 2D base image")
    offset = 64 + kvd_size
    if len(data) < offset + 4:
        raise ValueError("KTX1 mip level truncated")
    image_size = _u32le(data, offset)
    offset += 4
    expected = _ktx1_payload_size(internal_format, gl_type, gl_format, width, height)
    if expected is None or image_size < expected or len(data) < offset + image_size:
        raise ValueError("KTX1 level-0 payload truncated")
    payload = data[offset:offset + image_size]

    codec = block = None
    if internal_format in GL_ASTC_BLOCK_SIZES:
        codec, block = "astc", GL_ASTC_BLOCK_SIZES[internal_format]
    elif internal_format in GL_FORMAT_CODECS:
        codec, block = GL_FORMAT_CODECS[internal_format]
        if codec is None:
            raise ValueError("unsupported compressed KTX1 format")
    elif gl_type == 0x1401 and gl_format in (0x1907, 0x1908, 0x80E1):
        # Uncompressed UNSIGNED_BYTE RGB(A)/BGRA base level.
        codec = "raw_rgba8" if gl_format == 0x1908 else (
            "raw_rgb8" if gl_format == 0x1907 else "raw_bgra8")
        block = None
        if len(payload) < width * height * (3 if codec == "raw_rgb8" else 4):
            raise ValueError("KTX1 raw payload truncated")
    if codec is None:
        raise ValueError("unsupported KTX1 internal format 0x%04X" % internal_format)
    return {
        "width": width,
        "height": height,
        "codec": codec,
        "block": block,
        # KTX1 follows the GL convention: first row = bottom row.
        "flip": True,
        "data": payload,
    }


def _ktx1_payload_size(internal_format, gl_type, gl_format, width, height):
    if internal_format in GL_ASTC_BLOCK_SIZES:
        bw, bh = GL_ASTC_BLOCK_SIZES[internal_format]
        return _blocks_needed(width, height, bw, bh) * 16
    entry = GL_FORMAT_CODECS.get(internal_format)
    if entry is not None:
        codec = entry[0]
        if codec is None:
            return None
        return _level0_payload_size(codec, width, height)
    if gl_type == 0x1401:
        if gl_format == 0x1907:  # GL_RGB: 3 bytes per pixel.
            return width * height * 3
        return width * height * 4
    return None


KTX2_MAGIC = b"\xabKTX 20\xbb\r\n\x1a\n"

VK_FORMAT_CODECS = {
    9: ("raw_r8", None),
    16: ("raw_r8g8", None),
    37: ("raw_rgba8", None),        # VK_FORMAT_R8G8B8A8_UNORM
    44: ("raw_bgra8", None),        # VK_FORMAT_B8G8R8A8_UNORM
    131: ("bc1", None), 132: ("bc1", None),
    133: ("bc1", None), 134: ("bc1", None),
    135: ("bc2", None), 136: ("bc2", None),
    137: ("bc3", None), 138: ("bc3", None),
    139: ("bc4", None), 140: ("bc4", None),
    141: ("bc5", None), 142: ("bc5", None),
    143: ("bc6h", None), 144: ("bc6h", None),  # BC6H SF16/UF16
    145: ("bc7", None), 146: ("bc7", None),
    147: ("etc2_rgb", None), 148: ("etc2_rgb", None),
    149: ("etc2_rgba1", None), 150: ("etc2_rgba1", None),
    151: ("etc2_rgba8", None), 152: ("etc2_rgba8", None),
    153: ("eac_r11", None), 154: ("eac_r11", None),
    155: ("eac_rg11", None), 156: ("eac_rg11", None),
}

# VK_FORMAT_ASTC_*_UNORM/SRGB_BLOCK: block size per enum value.
VK_ASTC_BLOCK_SIZES = {
    157: (4, 4), 158: (4, 4),
    159: (5, 4), 160: (5, 4),
    161: (5, 5), 162: (5, 5),
    163: (6, 5), 164: (6, 5),
    165: (6, 6), 166: (6, 6),
    167: (8, 5), 168: (8, 5),
    169: (8, 6), 170: (8, 6),
    171: (8, 8), 172: (8, 8),
    173: (10, 5), 174: (10, 5),
    175: (10, 6), 176: (10, 6),
    177: (10, 8), 178: (10, 8),
    179: (10, 10), 180: (10, 10),
    181: (12, 10), 182: (12, 10),
    183: (12, 12), 184: (12, 12),
}


def parse_ktx2(data):
    """Parse a KTX 2.0 file (Vulkan container, rows stored top-down)."""
    if len(data) < 80:
        raise ValueError("KTX2 file too small")
    if data[:12] != KTX2_MAGIC:
        raise ValueError("not a KTX2 file (bad identifier)")
    vk_format = _u32le(data, 12)
    width = _u32le(data, 20)
    height = _u32le(data, 24)
    level_count = _u32le(data, 40)
    scheme = _u32le(data, 44)
    kvd_offset = _u32le(data, 56)
    kvd_size = _u32le(data, 60)
    if width <= 0 or height <= 0:
        raise ValueError("KTX2 has no 2D base image")
    if level_count <= 0:
        raise ValueError("KTX2 has no mip levels")
    if scheme == 1:
        raise ValueError("KTX2 BasisLZ needs the basis transcoder")
    entry = 80  # levelIndex[0] sits right after the header (3x u64 per level)
    level0_offset = _u64le(data, entry)
    level0_length = _u64le(data, entry + 8)
    uncompressed_length = _u64le(data, entry + 16)
    if len(data) < level0_offset + level0_length:
        raise ValueError("KTX2 level-0 payload truncated")
    raw_level = data[level0_offset:level0_offset + level0_length]
    if scheme == 2:
        raw_level = _ktx2_decompress_zstd(raw_level, uncompressed_length)
    elif scheme == 3:
        raw_level = zlib.decompress(raw_level)
    elif scheme != 0:
        raise ValueError("unsupported KTX2 supercompression scheme %d" % scheme)

    codec = block = None
    if vk_format in VK_ASTC_BLOCK_SIZES:
        codec, block = "astc", VK_ASTC_BLOCK_SIZES[vk_format]
    elif vk_format in VK_FORMAT_CODECS:
        codec, block = VK_FORMAT_CODECS[vk_format]
        if codec is None:
            raise ValueError("unsupported compressed KTX2 format")
    if codec is None:
        raise ValueError("unsupported KTX2 vkFormat %d" % vk_format)
    expected = _level0_payload_size(codec, width, height, block)
    if len(raw_level) < expected:
        raise ValueError("KTX2 level-0 payload truncated")
    return {
        "width": width,
        "height": height,
        "codec": codec,
        "block": block,
        # KTX2 follows the Vulkan convention: first row = top row.  A
        # KTXorientation key/value containing 'u' (bottom-left origin)
        # opts back into the GL behaviour and triggers a flip.
        "flip": _ktx2_wants_flip(data, kvd_offset, kvd_size),
        "data": raw_level[:expected],
    }


def _ktx2_decompress_zstd(raw_level, uncompressed_length):
    try:
        import zstandard
    except ImportError:
        raise ValueError("zstandard module is not available")
    context = zstandard.ZstdDecompressor()
    if uncompressed_length:
        return context.decompress(raw_level, max_output_size=int(uncompressed_length))
    return context.decompress(raw_level)


def _ktx2_wants_flip(data, kvd_offset, kvd_size):
    try:
        kvd = data[kvd_offset:kvd_offset + kvd_size]
        if b"KTXorientation" in kvd:
            # Crude but safe: 'u' in the orientation value means bottom-left.
            index = kvd.find(b"KTXorientation")
            tail = kvd[index:index + 48]
            return b"u" in tail and b"s" in tail
    except Exception:
        pass
    return False


PVR3_MAGIC = 0x03525650

PVR3_CODECS = {
    0: ("pvrtc2bpp", None),      # PVRTC 2bpp RGB
    1: ("pvrtc2bpp", None),      # PVRTC 2bpp RGBA
    2: ("pvrtc4bpp", None),      # PVRTC 4bpp RGB
    3: ("pvrtc4bpp", None),      # PVRTC 4bpp RGBA
    4: (None, None),             # PVRTC-II
    5: (None, None),             # PVRTC-II
    6: ("etc1", None),           # ETC1
    7: ("bc1", None),            # DXT1 / BC1
    9: ("bc2", None),            # DXT3 / BC2
    11: ("bc3", None),           # DXT5 / BC3
    12: ("bc4", None),           # BC4
    13: ("bc5", None),           # BC5
    14: ("bc6h", None),          # BC6H float
    15: ("bc7", None),           # BC7
    22: ("etc2_rgb", None),      # ETC2 RGB
    23: ("etc2_rgba8", None),    # ETC2 RGBA
    24: ("etc2_rgba1", None),    # ETC2 RGB A1
    25: ("eac_r11", None),       # EAC R11
    26: ("eac_rg11", None),      # EAC RG11
    27: (4, 4), 28: (5, 4), 29: (5, 5), 30: (6, 5),
    31: (6, 6), 32: (8, 5), 33: (8, 6), 34: (8, 8),
    35: (10, 5), 36: (10, 6), 37: (10, 8), 38: (10, 10),
    39: (12, 10), 40: (12, 12),
}


def parse_pvr3(data):
    """Parse a PowerVR v3 texture (PVRTC family, rows stored bottom-up)."""
    if len(data) < 52:
        raise ValueError("PVR3 file too small")
    if _u32le(data, 0) != PVR3_MAGIC:
        raise ValueError("not a PVR3 file (bad version)")
    flags = _u32le(data, 4)
    pixel_format = _u64le(data, 8)
    width = _u32le(data, 28)
    height = _u32le(data, 24)
    meta_size = _u32le(data, 48)
    if width <= 0 or height <= 0:
        raise ValueError("PVR3 has no 2D base image")
    if pixel_format > 0xFFFFFFFF:
        # FourCC string payload (e.g. 'PVRT', 'DXT1').
        fourcc = struct.pack("<Q", pixel_format)[:4]
        raise ValueError("unsupported PVR3 FourCC %r" % fourcc)
    if pixel_format in (27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40):
        codec, block = "astc", PVR3_CODECS[pixel_format]
    elif pixel_format in PVR3_CODECS:
        codec, block = PVR3_CODECS[pixel_format]
        if codec is None:
            raise ValueError("PVRTC-II PVR3 payload is not supported")
    else:
        raise ValueError("unsupported PVR3 pixel format %d" % pixel_format)
    expected = _level0_payload_size(codec, width, height, block)
    offset = 52 + meta_size
    if len(data) < offset + expected:
        raise ValueError("PVR3 level-0 payload truncated")
    # Legacy "vertically flipped" flag (PVR v2 semantics): when set the
    # rows are already stored top-down, so do not flip again.
    flip = (flags & 0x10000) == 0
    return {
        "width": width,
        "height": height,
        "codec": codec,
        "block": block,
        "flip": flip,
        "data": data[offset:offset + expected],
    }


def parse_pkm(data):
    """Parse a PKM v1/v2 ETC container (Android, rows stored bottom-up)."""
    if len(data) < 16:
        raise ValueError("PKM file too small")
    if data[:4] != b"PKM ":
        raise ValueError("not a PKM file (bad magic)")
    version = data[4:6]
    if version == b"10":
        format_id = _u16be(data, 6)
    elif version == b"20":
        format_id = _u16be(data, 6)
    else:
        raise ValueError("unsupported PKM version %r" % version)
    width = _u16be(data, 12)
    height = _u16be(data, 14)
    if width <= 0 or height <= 0:
        raise ValueError("PKM has no image data")
    if version == b"10":
        if format_id != 0:
            raise ValueError("unsupported PKM v1 format %d" % format_id)
        codec = "etc1"
    else:
        codec = {0: "etc1", 1: "etc2_rgb", 3: "etc2_rgba8", 4: "etc2_rgba1"}.get(format_id)
        if codec is None:
            raise ValueError("unsupported PKM v2 format %d" % format_id)
    expected = _level0_payload_size(codec, width, height)
    if len(data) < 16 + expected:
        raise ValueError("PKM level-0 payload truncated")
    return {
        "width": width,
        "height": height,
        "codec": codec,
        "block": None,
        # Android ETC data is uploaded via glCompressedTexImage2D, i.e.
        # rows are in GL order (bottom row first).
        "flip": True,
        "data": data[16:16 + expected],
    }


ASTC_MAGIC = 0x13ABA15C


def parse_astc(data):
    """Parse a raw .astc file (ARM astcenc, rows stored bottom-up)."""
    if len(data) < 26:
        raise ValueError("ASTC file too small")
    if _u32le(data, 0) != ASTC_MAGIC:
        raise ValueError("not an ASTC file (bad magic)")
    block_x = data[4]
    block_y = data[5]
    if block_x < 4 or block_x > 12 or block_y < 4 or block_y > 12:
        raise ValueError("unsupported ASTC block size %dx%d" % (block_x, block_y))
    width = data[7] | (data[8] << 8) | (data[9] << 16)
    height = data[10] | (data[11] << 8) | (data[12] << 16)
    if width <= 0 or height <= 0:
        raise ValueError("ASTC has no 2D base image")
    expected = _blocks_needed(width, height, block_x, block_y) * 16
    if len(data) < 16 + expected:
        raise ValueError("ASTC level-0 payload truncated")
    return {
        "width": width,
        "height": height,
        "codec": "astc",
        "block": (block_x, block_y),
        # astcenc Y-flips when converting from/to top-down formats
        # (PNG/TGA), i.e. the .astc payload's first row is the bottom row.
        "flip": True,
        "data": data[16:16 + expected],
    }


PARSERS = {
    "dds": parse_dds,
    "ktx": parse_ktx1,
    "ktx2": parse_ktx2,
    "pvr": parse_pvr3,
    "pkm": parse_pkm,
    "astc": parse_astc,
}


def decode_container(name, data, info_out=None):
    """Decode one container into a PIL RGBA image or raise ValueError.

    'name' is the lowercase file extension without the dot
    ('dds', 'ktx', 'ktx2', 'pvr', 'pkm', 'astc').  Only the base level
    (mip 0, layer 0, face 0) is decoded.  When 'info_out' is a list, the
    parsed container description (width, height, codec, raw level-0
    payload, ...) is appended to it so callers can keep companion data
    such as the raw BC6H blocks.
    """
    parser = PARSERS.get(name)
    if parser is None:
        if name == "crn":
            raise ValueError("CRN payload needs the crunch decoder")
        raise ValueError("unsupported container %r" % name)
    info = parser(data)
    if info_out is not None:
        info_out.append(info)
    return _level0_image(info["codec"], info["data"], info["width"], info["height"],
                         info["flip"], info.get("block"))


# ---------------------------------------------------------------------------
# Batch driver
# ---------------------------------------------------------------------------

def find_containers(root):
    result = []
    try:
        for dirpath, dirnames, filenames in os.walk(root):
            dirnames.sort()
            for filename in sorted(filenames):
                ext = os.path.splitext(filename)[1].lower()
                if ext in CONTAINER_EXTENSIONS:
                    result.append(os.path.join(dirpath, filename))
    except Exception as exc:
        log_warn("walk:" + root + ":" + str(exc))
    return result


def convert_file(path):
    """Convert one container.  Returns (converted, bytes, skipped, errors)."""
    name = os.path.splitext(path)[1].lower().lstrip(".")
    if name == "crn":
        log_warn(os.path.basename(path) + ": CRN payload needs the crunch decoder")
        return 0, 0, 1, 0
    try:
        with open(path, "rb") as handle:
            data = handle.read()
    except Exception as exc:
        log_warn(os.path.basename(path) + ": unreadable: " + str(exc))
        return 0, 0, 0, 1
    target = os.path.splitext(path)[0] + ".png"
    try:
        if os.path.exists(target):
            if os.path.getmtime(target) >= os.path.getmtime(path):
                return 0, 0, 1, 0  # Sibling PNG already up to date.
            os.remove(target)
    except Exception:
        pass
    info_box = []
    try:
        image = decode_container(name, data, info_box)
    except ValueError as exc:
        log_warn(os.path.basename(path) + ": " + str(exc))
        return 0, 0, 0, 1
    except Exception as exc:
        log_warn(os.path.basename(path) + ": decode failed: " + str(exc))
        return 0, 0, 0, 1
    # BC6H payloads are HDR: the PNG is a tone-mapped preview, so keep the
    # raw BC6H blocks next to it as <stem>.bc6h.bin so nothing is lost.
    if info_box and info_box[0].get("codec") == "bc6h":
        try:
            companion = os.path.splitext(path)[0] + ".bc6h.bin"
            with open(companion, "wb") as handle:
                handle.write(info_box[0]["data"])
        except Exception as exc:
            log_warn(os.path.basename(path) + ": BC6H companion write failed: " + str(exc))
    try:
        image.save(target, "PNG", compress_level=PNG_COMPRESSION_LEVEL)
    except Exception as exc:
        log_warn(os.path.basename(path) + ": PNG write failed: " + str(exc))
        return 0, 0, 0, 1
    try:
        size = os.path.getsize(target)
    except Exception:
        size = 0
    return 1, size, 0, 0


def main():
    log("PHASE:gpu-textures")
    root = INPUT_PATH
    if not root or not os.path.isdir(root):
        log_warn("input:" + (root or "(empty)") + ":not a directory")
        log("RESULT:0:0:0:0:0")
        return 1
    files = find_containers(root)
    log("TOTAL:%d" % len(files))
    converted = 0
    total_bytes = 0
    errors = 0
    skipped = 0
    index = 0
    for path in files:
        index += 1
        file_converted, file_bytes, file_skipped, file_errors = convert_file(path)
        converted += file_converted
        total_bytes += file_bytes
        skipped += file_skipped
        errors += file_errors
        log("PROGRESS:%d:%d:%d" % (index, len(files), total_bytes))
    log("RESULT:%d:%d:%d:%d:%d" % (converted, total_bytes, errors, 0, skipped))
    return 0


if __name__ == "__main__":
    sys.exit(main())
