import os
import struct
import sys
import zlib

from PIL import Image


MAGIC = b"XP3\r\n \n\x1a\x8bg\x01"
INDEX_CONTINUES = 0x80
INDEX_COMPRESSED = 0x01
SEGMENT_COMPRESSED = 0x01
TLG0 = b"TLG0.0\0sds\x1a"
TLG5 = b"TLG5.0\0raw\x1a"
TLG6 = b"TLG6.0\0raw\x1a"
MAX_TLG_PIXELS = 4096 * 4096


def read_exact(stream, size):
    value = stream.read(size)
    if len(value) != size:
        raise ValueError("Unexpected end of XP3 archive.")
    return value


def read_u8(stream):
    return struct.unpack("<B", read_exact(stream, 1))[0]


def read_u64(stream):
    return struct.unpack("<Q", read_exact(stream, 8))[0]


def unpack_chunks(data):
    position = 0
    while position < len(data):
        if position + 12 > len(data):
            raise ValueError("Broken XP3 chunk header.")
        name = data[position:position + 4]
        size = struct.unpack_from("<Q", data, position + 4)[0]
        position += 12
        end = position + size
        if end > len(data):
            raise ValueError("Broken XP3 chunk size.")
        yield name, data[position:end]
        position = end


def read_index(stream, offset):
    stream.seek(offset)
    while True:
        flags = read_u8(stream)
        if flags != INDEX_CONTINUES:
            break
        read_exact(stream, 8)
        stream.seek(read_u64(stream))

    if flags == INDEX_COMPRESSED:
        compressed_size = read_u64(stream)
        original_size = read_u64(stream)
        block = zlib.decompress(read_exact(stream, compressed_size))
        if len(block) != original_size:
            raise ValueError("XP3 index size mismatch.")
        return block
    if flags == 0:
        return read_exact(stream, read_u64(stream))
    raise ValueError("Unsupported XP3 index flags: {}".format(flags))


def parse_entries(data):
    entries = []
    for chunk_name, chunk_data in unpack_chunks(data):
        if chunk_name != b"File":
            continue
        info = None
        segments = []
        for name, value in unpack_chunks(chunk_data):
            if name == b"info":
                if len(value) < 22:
                    raise ValueError("Broken XP3 info chunk.")
                flags, original_size, stored_size, name_length = struct.unpack_from("<IQQH", value)
                if flags & 0x80000000:
                    raise ValueError("Encrypted XP3 entries are not supported yet.")
                filename = value[22:22 + name_length * 2].decode("utf-16le", "replace")
                info = (filename, original_size, stored_size, flags)
            elif name == b"segm":
                if len(value) % 28:
                    raise ValueError("Broken XP3 segment chunk.")
                for position in range(0, len(value), 28):
                    segments.append(struct.unpack_from("<IQQQ", value, position))
        if info is not None and segments:
            entries.append((info, segments))
    return entries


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


def lzss_decompress(context, input_data, output_size):
    output = bytearray()
    position = 0
    flags = 0
    while position < len(input_data) and len(output) < output_size:
        flags >>= 1
        if flags & 0x100 != 0x100:
            flags = input_data[position] | 0xFF00
            position += 1
        if flags & 1:
            if position + 2 > len(input_data):
                raise ValueError("TLG5 LZSS block is truncated.")
            first, second = input_data[position:position + 2]
            position += 2
            dictionary_position = first | (second & 0x0F) << 8
            length = 3 + (second >> 4)
            if length == 18:
                if position >= len(input_data):
                    raise ValueError("TLG5 LZSS run is truncated.")
                length += input_data[position]
                position += 1
            for _ in range(length):
                value = context[0][dictionary_position]
                dictionary_position = (dictionary_position + 1) & 0xFFF
                context[0][context[1]] = value
                context[1] = (context[1] + 1) & 0xFFF
                output.append(value)
                if len(output) == output_size:
                    break
        else:
            if position >= len(input_data):
                raise ValueError("TLG5 LZSS literal is truncated.")
            value = input_data[position]
            position += 1
            context[0][context[1]] = value
            context[1] = (context[1] + 1) & 0xFFF
            output.append(value)
    if len(output) != output_size:
        raise ValueError("TLG5 LZSS output size mismatch.")
    return output


def decode_tlg5(content):
    if content.startswith(TLG0):
        if len(content) < 15:
            raise ValueError("TLG0 wrapper is truncated.")
        content = content[15:]
    if not content.startswith(TLG5) or len(content) < 24:
        raise ValueError("TLG5 header was not found.")

    channels = content[11]
    width, height, block_height = struct.unpack_from("<III", content, 12)
    if channels not in (3, 4) or not width or not height or not block_height or width * height > MAX_TLG_PIXELS:
        raise ValueError("Unsupported TLG5 dimensions or channel count.")
    position = 24 + ((height - 1) // block_height + 1) * 4
    context = [bytearray(4096), 0]
    pixels = bytearray(width * height * 4)
    previous = bytearray(width * 4)

    for block_y in range(0, height, block_height):
        rows = min(block_height, height - block_y)
        plane_size = width * rows
        planes = []
        for _ in range(channels):
            if position + 5 > len(content):
                raise ValueError("TLG5 block header is truncated.")
            marker = content[position]
            size = struct.unpack_from("<I", content, position + 1)[0]
            position += 5
            if position + size > len(content):
                raise ValueError("TLG5 block is truncated.")
            block = content[position:position + size]
            position += size
            planes.append(lzss_decompress(context, block, plane_size) if marker == 0 else bytearray(block))
            if len(planes[-1]) != plane_size:
                raise ValueError("TLG5 raw plane size mismatch.")

        for row in range(rows):
            current = bytearray(width * 4)
            previous_r = previous_g = previous_b = previous_a = 0
            row_offset = row * width
            for x in range(width):
                index = row_offset + x
                blue = (planes[0][index] + planes[1][index]) & 0xFF
                green = planes[1][index]
                red = (planes[2][index] + green) & 0xFF
                alpha = planes[3][index] if channels == 4 else 0xFF
                previous_r = (previous_r + red + previous[x * 4]) & 0xFF
                previous_g = (previous_g + green + previous[x * 4 + 1]) & 0xFF
                previous_b = (previous_b + blue + previous[x * 4 + 2]) & 0xFF
                previous_a = (previous_a + alpha + previous[x * 4 + 3]) & 0xFF if channels == 4 else 0xFF
                current[x * 4:x * 4 + 4] = bytes((previous_r, previous_g, previous_b, previous_a))
            target = (block_y + row) * width * 4
            pixels[target:target + width * 4] = current
            previous = current
    return Image.frombytes("RGBA", (width, height), bytes(pixels))


# TLG6 reference: krkrz tlg-wic-codec libtlg (LoadTLG.cpp, tvpgl.c) and
# krkrz visual/SaveTLG6.cpp; cross-checked against morkt/GARbro
# ArcFormats/KiriKiri/ImageTLG.cs and vn-tools/tlg2png.
#
# Entropy coding method field (verified against krkrz visual/LoadTLG.cpp,
# tlg-wic-codec libtlg/LoadTLG.cpp and GARbro ImageTLG.cs): the two most
# significant bits of every per-block-row per-channel bit_length word are
# method = (bit_length >> 30) & 3 with bit_length &= 0x3fffffff --
# 00 = Golomb, 01 = gamma, 10 = modified LZSS, 11 = raw. The field is read
# once per (8-row band, channel), so methods may differ per block-row AND
# per channel. No reference implementation decodes anything but Golomb:
# krkrz and libtlg raise "Unsupported entropy coding method" and GARbro
# throws InvalidFormatException for methods 1-3, and both encoders
# (krkrz visual/SaveTLG6.cpp, libtlg TLG6Saver.cpp) always write method 0
# while rejecting bit lengths >= 0x40000000. The layouts used below for
# methods 1-3 are therefore this tool's documented interpretation, built
# only from primitives the references do define (TLG6BitStream::PutGamma,
# the CompressValuesGolomb signed mapping, TVPTLG5DecompressSlide); they
# round-trip byte-exactly with our own encoder but cannot be verified
# against a third-party producer, because none is known to exist.
TLG6_BLOCK_SIZE = 8
TLG6_GOLOMB_COMPRESSED = (
    (3, 7, 15, 27, 63, 108, 223, 448, 130),
    (3, 5, 13, 24, 51, 95, 192, 384, 257),
    (2, 5, 12, 21, 39, 86, 155, 320, 384),
    (2, 3, 9, 18, 33, 61, 129, 258, 511),
)


def _tlg6_bit_length_table():
    table = [[0] * 4 for _ in range(4 * 2 * 128)]
    for n in range(4):
        a = 0
        for i in range(9):
            for _ in range(TLG6_GOLOMB_COMPRESSED[n][i]):
                table[a][n] = i
                a += 1
    return table


TLG6_BIT_LENGTH_TABLE = _tlg6_bit_length_table()

# Chroma mode mixing table (chroma_mode -> ((bB, bG, bR), (gB, gG, gR), (rB, rG, rR)));
# the stored delta bytes (IB, IG, IR) mix into the B/G/R delta contributions:
# B = bB*IB + bG*IG + bR*IR and so on, all modulo 256.
TLG6_CHROMA_MODES = (
    ((1, 0, 0), (0, 1, 0), (0, 0, 1)),
    ((1, 1, 0), (0, 1, 0), (0, 1, 1)),
    ((1, 0, 0), (1, 1, 0), (1, 1, 1)),
    ((1, 1, 1), (0, 1, 1), (0, 0, 1)),
    ((1, 0, 1), (1, 1, 1), (1, 1, 2)),
    ((1, 0, 1), (1, 1, 1), (0, 0, 1)),
    ((1, 1, 0), (0, 1, 0), (0, 0, 1)),
    ((1, 0, 0), (1, 1, 0), (0, 0, 1)),
    ((1, 0, 0), (0, 1, 0), (0, 1, 1)),
    ((2, 1, 1), (1, 1, 1), (1, 0, 1)),
    ((1, 0, 1), (0, 1, 1), (0, 0, 1)),
    ((1, 0, 0), (1, 1, 0), (1, 0, 1)),
    ((1, 0, 0), (1, 1, 1), (1, 0, 1)),
    ((1, 1, 0), (1, 2, 1), (1, 1, 1)),
    ((1, 1, 1), (0, 1, 1), (1, 1, 2)),
    ((1, 0, 0), (2, 1, 0), (2, 0, 1)),
)


def _tlg6_filter_types_context():
    # LZSS dictionary seeded with the training text used by the TLG6
    # chroma filter type stream (krkrz TVPTLG6 chroma filter codes).
    context = [bytearray(4096), 0]
    position = 0
    for i in range(32):
        for j in range(16):
            for _ in range(4):
                context[0][position] = i
                position += 1
            for _ in range(4):
                context[0][position] = j
                position += 1
    return context


def _tlg6_bit_skip(pool, state, count):
    total = state[0] * 8 + state[1] + count
    if (total + 7) // 8 > len(pool):
        raise ValueError("TLG6 golomb stream is truncated.")
    state[0], state[1] = total // 8, total % 8


def _tlg6_bit_read(pool, state, count):
    value = 0
    for shift in range(count):
        if state[0] >= len(pool):
            raise ValueError("TLG6 golomb stream is truncated.")
        value |= ((pool[state[0]] >> state[1]) & 1) << shift
        state[1] += 1
        if state[1] == 8:
            state[1] = 0
            state[0] += 1
    return value


def _tlg6_leading_zeros(pool, state, limit):
    byte_index, bit_index = state
    count = 0
    while count < limit:
        if byte_index >= len(pool):
            raise ValueError("TLG6 golomb stream is truncated.")
        value = pool[byte_index] >> bit_index
        if value:
            count += (value & -value).bit_length() - 1
            return count
        take = 8 - bit_index
        if count + take >= limit:
            return limit
        count += take
        byte_index += 1
        bit_index = 0
    return count


def _tlg6_read_golomb_value(pool, state, k):
    # Escape window: the krkrz decoder fetches 32 bits from the current byte
    # and shifts by the intra-byte position, so only 32 - p bits are checked.
    zeros = _tlg6_leading_zeros(pool, state, 32 - state[1])
    if zeros == 32 - state[1]:
        _tlg6_bit_skip(pool, state, zeros)
        quotient = _tlg6_bit_read(pool, state, 8)
        low = _tlg6_bit_read(pool, state, k)
        return (quotient << k) + low
    _tlg6_bit_skip(pool, state, zeros + 1)
    suffix = _tlg6_bit_read(pool, state, k)
    return (zeros << k) + suffix


def _tlg6_decode_golomb_channel(bit_pool, pixel_count):
    pool = bytes(bit_pool) + bytes(8)
    state = [0, 1]
    zero = 0 if (pool[0] & 1) else 1
    values = []
    n = 3
    a = 0
    filled = 0
    while filled < pixel_count:
        zeros = _tlg6_leading_zeros(pool, state, 1 << 30)
        _tlg6_bit_skip(pool, state, zeros + 1)
        count = (1 << zeros) + _tlg6_bit_read(pool, state, zeros)
        if filled + count > pixel_count:
            raise ValueError("TLG6 golomb run overflows the block.")
        if zero:
            values.extend([0] * count)
            filled += count
        else:
            for _ in range(count):
                k = TLG6_BIT_LENGTH_TABLE[a][n]
                m = _tlg6_read_golomb_value(pool, state, k)
                if m & 1:
                    values.append((m >> 1) + 1)
                else:
                    values.append(255 - (m >> 1))
                a += m >> 1
                n -= 1
                if n < 0:
                    a >>= 1
                    n = 3
            filled += count
        zero ^= 1
    return values


def _tlg6_read_gamma(pool, state):
    # Elias gamma value as written by krkrz TLG6BitStream::PutGamma
    # (tlg-wic-codec libtlg/TLG6BS.h): q zero bits, a 1 bit, then the
    # q low bits of the value.
    q = _tlg6_leading_zeros(pool, state, 1 << 30)
    _tlg6_bit_skip(pool, state, q)
    if _tlg6_bit_read(pool, state, 1) != 1:
        raise ValueError("TLG6 gamma stream is truncated.")
    return (1 << q) + _tlg6_bit_read(pool, state, q)


def _tlg6_decode_gamma_channel(bit_pool, pixel_count):
    # Entropy method 1 ("gamma"): the references name this method but none
    # implements it, so this is the documented interpretation of this tool:
    # the run-length stream structure of the Golomb method (initial
    # zero/nonzero state bit, gamma-coded zero runs, gamma-coded nonzero
    # runs) with each signed delta Elias-gamma coded through the shared
    # mapping m = 2e - 1 (e > 0) / m = -2e - 2 (e < 0), coding m + 1.
    pool = bytes(bit_pool) + bytes(8)
    state = [0, 1]
    zero = 0 if (pool[0] & 1) else 1
    values = []
    filled = 0
    while filled < pixel_count:
        count = _tlg6_read_gamma(pool, state)
        if filled + count > pixel_count:
            raise ValueError("TLG6 gamma run overflows the block.")
        if zero:
            values.extend([0] * count)
        else:
            for _ in range(count):
                m = _tlg6_read_gamma(pool, state) - 1
                if m & 1:
                    values.append((m >> 1) + 1)
                else:
                    values.append(255 - (m >> 1))
        zero ^= 1
        filled += count
    return values


def _tlg6_decode_lzss_channel(bit_pool, pixel_count):
    # Entropy method 2 ("modified LZSS"): named but unimplemented in every
    # reference decoder; interpreted here as the TLG5 modified LZSS
    # (TVPTLG5DecompressSlide, the same decompressor libtlg already uses
    # for TLG6 chroma filter types) packing the raw byte stream of the
    # same signed delta values that method 3 stores, with a fresh zeroed
    # 4096-byte dictionary for each channel block.
    values = lzss_decompress([bytearray(4096), 0], bytes(bit_pool), pixel_count)
    return list(values)


def _tlg6_decode_raw_channel(bit_pool, pixel_count):
    # Entropy method 3 ("raw"): the signed delta values stored one byte
    # each (two's complement), i.e. the same bytes krkrz's
    # WRITE_ENTROPY_VALUES debug dump writes for the channel buffer.
    if len(bit_pool) < pixel_count:
        raise ValueError("TLG6 raw block is truncated.")
    return list(bytes(bit_pool)[:pixel_count])


def _tlg6_decode_channel(bit_pool, pixel_count, method):
    # Two most significant bits of the per-block-row per-channel
    # bit_length word (krkrz visual/LoadTLG.cpp, tlg-wic-codec
    # libtlg/LoadTLG.cpp, GARbro ImageTLG.cs):
    # 00 = Golomb (the only method any reference implements),
    # 01 = gamma, 10 = modified LZSS, 11 = raw.
    if method == 0:
        return _tlg6_decode_golomb_channel(bit_pool, pixel_count)
    if method == 1:
        return _tlg6_decode_gamma_channel(bit_pool, pixel_count)
    if method == 2:
        return _tlg6_decode_lzss_channel(bit_pool, pixel_count)
    if method == 3:
        return _tlg6_decode_raw_channel(bit_pool, pixel_count)
    raise ValueError("Unsupported TLG6 entropy coding method: {}".format(method))


def _tlg6_med(a, b, c):
    if c >= (a if a > b else b):
        return a if a < b else b
    if c < (a if a < b else b):
        return a if a > b else b
    return (a + b - c) & 0xFF


def _tlg6_decode_line(image, width, prevline, curline, yy, y, ylim, bheight,
                      filter_types, ft_row, skipblockbytes, pixelbuf,
                      initialp, colors):
    p = list(initialp)
    up = list(initialp)
    for i in range((width + TLG6_BLOCK_SIZE - 1) // TLG6_BLOCK_SIZE):
        block_x = i * TLG6_BLOCK_SIZE
        ww = min(TLG6_BLOCK_SIZE, width - block_x)
        mode = filter_types[ft_row + i]
        chroma = TLG6_CHROMA_MODES[(mode >> 1) & 15]
        average = mode & 1
        r = yy - y
        stream_row = r if i % 2 == 0 else bheight - 1 - r
        reversed_row = 1 if (r & 1) else 0
        for c in range(ww):
            x = block_x + c
            column = ww - 1 - c if reversed_row else c
            index = (i * skipblockbytes + stream_row * ww + column) * 4
            ib = pixelbuf[index]
            ig = pixelbuf[index + 1]
            ir = pixelbuf[index + 2]
            ia = pixelbuf[index + 3]
            offset = (prevline + x) * 4 if prevline is not None else None
            u = list(image[offset:offset + 4]) if offset is not None else list(initialp)
            delta = [
                (chroma[0][0] * ib + chroma[0][1] * ig + chroma[0][2] * ir) & 0xFF,
                (chroma[1][0] * ib + chroma[1][1] * ig + chroma[1][2] * ir) & 0xFF,
                (chroma[2][0] * ib + chroma[2][1] * ig + chroma[2][2] * ir) & 0xFF,
                ia,
            ]
            current = [0, 0, 0, 0]
            for j in range(4):
                if average:
                    predicted = ((p[j] + u[j] + 1) >> 1) & 0xFF
                else:
                    predicted = _tlg6_med(p[j], u[j], up[j])
                current[j] = (predicted + delta[j]) & 0xFF
            image[(curline + x) * 4:(curline + x) * 4 + 4] = bytes(current)
            up = u
            p = current


def decode_tlg6(content):
    if content.startswith(TLG0):
        if len(content) < 15:
            raise ValueError("TLG0 wrapper is truncated.")
        content = content[15:]
    if not content.startswith(TLG6) or len(content) < 27:
        raise ValueError("TLG6 header was not found.")

    colors = content[11]
    if colors not in (1, 3, 4):
        raise ValueError("Unsupported TLG6 color count: {}".format(colors))
    if content[12] != 0:
        raise ValueError("Unsupported TLG6 data flag: {}".format(content[12]))
    if content[13] != 0:
        raise ValueError("Unsupported TLG6 color type: {}".format(content[13]))
    if content[14] != 0:
        raise ValueError("External TLG6 golomb table is not supported.")
    width, height, max_bit_length = struct.unpack_from("<III", content, 15)
    if not width or not height or width * height > MAX_TLG_PIXELS:
        raise ValueError("Unsupported TLG6 dimensions.")

    x_block_count = (width - 1) // TLG6_BLOCK_SIZE + 1
    y_block_count = (height - 1) // TLG6_BLOCK_SIZE + 1
    position = 27
    if position + 4 > len(content):
        raise ValueError("TLG6 filter type header is truncated.")
    filter_size = struct.unpack_from("<I", content, position)[0]
    position += 4
    if position + filter_size > len(content):
        raise ValueError("TLG6 filter type block is truncated.")
    filter_types = lzss_decompress(_tlg6_filter_types_context(),
                                   content[position:position + filter_size],
                                   x_block_count * y_block_count)
    position += filter_size

    initialp = (0, 0, 0, 255) if colors == 3 else (0, 0, 0, 0)
    image = bytearray(width * height * 4)
    for y in range(0, height, TLG6_BLOCK_SIZE):
        ylim = min(y + TLG6_BLOCK_SIZE, height)
        bheight = ylim - y
        pixel_count = bheight * width
        pixelbuf = bytearray(pixel_count * 4)
        for c in range(colors):
            if position + 4 > len(content):
                raise ValueError("TLG6 block header is truncated.")
            bit_length = struct.unpack_from("<I", content, position)[0]
            position += 4
            method = (bit_length >> 30) & 3
            bit_length &= 0x3FFFFFFF
            byte_length = (bit_length + 7) // 8
            if position + byte_length > len(content):
                raise ValueError("TLG6 block is truncated.")
            values = _tlg6_decode_channel(content[position:position + byte_length], pixel_count, method)
            position += byte_length
            for i in range(pixel_count):
                pixelbuf[i * 4 + c] = values[i]

        ft_row = (y // TLG6_BLOCK_SIZE) * x_block_count
        skipblockbytes = bheight * TLG6_BLOCK_SIZE
        for yy in range(y, ylim):
            prevline = (yy - 1) * width if yy else None
            curline = yy * width
            _tlg6_decode_line(image, width, prevline, curline, yy, y, ylim, bheight,
                              filter_types, ft_row, skipblockbytes, pixelbuf,
                              initialp, colors)

    result = bytearray(width * height * 4)
    for i in range(width * height):
        blue, green, red, alpha = image[i * 4:i * 4 + 4]
        if colors == 1:
            result[i * 4:i * 4 + 4] = bytes((blue, blue, blue, 255))
        elif colors == 3:
            result[i * 4:i * 4 + 4] = bytes((red, green, blue, 255))
        else:
            result[i * 4:i * 4 + 4] = bytes((red, green, blue, alpha))
    return Image.frombytes("RGBA", (width, height), bytes(result))


def save_tlg_preview(content, destination):
    raw = bytes(content)
    wrapped = raw[15:] if raw.startswith(TLG0) and len(raw) >= 15 else raw
    if wrapped.startswith(TLG6):
        try:
            image = decode_tlg6(raw)
        except ValueError as error:
            note = os.path.splitext(destination)[0] + ".preview-note.txt"
            try:
                with open(note, "w", encoding="utf-8") as output:
                    output.write("TLG6 image was extracted as the original .tlg file.\n")
                    output.write("Built-in PNG preview conversion failed for this TLG6 image: {}.\n".format(error))
            except Exception:
                pass
            print("WARN:{}: TLG6 preview conversion failed ({}); original TLG was kept.".format(os.path.basename(destination), error))
            return 0, 0
        preview = os.path.splitext(destination)[0] + ".png"
        preview, renamed = unique_path(preview)
        try:
            image.save(preview, "PNG")
        finally:
            image.close()
        return os.path.getsize(preview), int(renamed)
    if not wrapped.startswith(TLG5):
        return 0, 0
    preview = os.path.splitext(destination)[0] + ".png"
    preview, renamed = unique_path(preview)
    image = decode_tlg5(raw)
    try:
        image.save(preview, "PNG")
    finally:
        image.close()
    return os.path.getsize(preview), int(renamed)


def find_archives(game_path, output_path):
    output_path = os.path.abspath(output_path)
    archives = []
    for root, directories, files in os.walk(game_path):
        directories[:] = [
            name for name in directories
            if not os.path.abspath(os.path.join(root, name)).startswith(output_path + os.sep)
        ]
        archives.extend(os.path.join(root, name) for name in files if name.lower().endswith(".xp3"))
    return sorted(set(archives))


def extract_archive(archive, output_path):
    archive_output = os.path.join(output_path, "archives", normalize_name(os.path.splitext(os.path.basename(archive))[0]))
    extracted = 0
    byte_count = 0
    renamed = 0
    with open(archive, "rb") as stream:
        if read_exact(stream, len(MAGIC)) != MAGIC:
            raise ValueError("XP3 header was not found.")
        index = read_index(stream, read_u64(stream))
        for info, segments in parse_entries(index):
            filename, expected_size, _, _ = info
            content = bytearray()
            for flags, offset, original_size, stored_size in segments:
                stream.seek(offset)
                value = read_exact(stream, stored_size)
                if flags & SEGMENT_COMPRESSED:
                    value = zlib.decompress(value)
                if len(value) != original_size:
                    raise ValueError("XP3 segment size mismatch for {}".format(filename))
                content.extend(value)
            if len(content) != expected_size:
                raise ValueError("XP3 file size mismatch for {}".format(filename))
            destination = safe_output_path(archive_output, filename)
            destination, was_renamed = unique_path(destination)
            renamed += int(was_renamed)
            os.makedirs(os.path.dirname(destination), exist_ok=True)
            with open(destination, "wb") as output:
                output.write(content)
            extracted += 1
            byte_count += len(content)
            preview_bytes, preview_renamed = save_tlg_preview(content, destination)
            if preview_bytes:
                extracted += 1
                byte_count += preview_bytes
                renamed += preview_renamed
    return extracted, byte_count, renamed


def main():
    game_path = os.environ["GAME_PATH"]
    output_path = os.environ["OUTPUT_PATH"]
    os.makedirs(output_path, exist_ok=True)
    archives = find_archives(game_path, output_path)
    print("TOTAL:{}".format(len(archives)))

    extracted = 0
    byte_count = 0
    errors = 0
    renamed = 0
    for index, archive in enumerate(archives, 1):
        try:
            print("Processing XP3: {}".format(os.path.relpath(archive, game_path)))
            current_extracted, current_bytes, current_renamed = extract_archive(archive, output_path)
            extracted += current_extracted
            byte_count += current_bytes
            renamed += current_renamed
        except Exception as error:
            errors += 1
            print("WARN:{}: {}".format(os.path.basename(archive), error))
        print("PROGRESS:{}:{}:{}".format(index, len(archives), byte_count))

    print("RESULT:{}:{}:{}:{}".format(extracted, byte_count, errors, renamed))
    return 0 if archives else 1


if __name__ == "__main__":
    sys.exit(main())
