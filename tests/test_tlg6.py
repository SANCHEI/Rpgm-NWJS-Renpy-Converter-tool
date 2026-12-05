"""Round-trip tests for the TLG6 preview decoder in source/scripts/extract_xp3.py.

The test implements a minimal TLG6 encoder following the krkrz encoder
(visual/SaveTLG6.cpp, tlg-wic-codec) so that decoded pixels can be compared
with the originals byte for byte.
"""
import importlib.util
import pathlib
import struct
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "source" / "scripts"))  # for gat_common
SPEC = importlib.util.spec_from_file_location(
    "extract_xp3", ROOT / "source" / "scripts" / "extract_xp3.py")
extract_xp3 = importlib.util.module_from_spec(SPEC)
sys.modules["extract_xp3"] = extract_xp3
SPEC.loader.exec_module(extract_xp3)

BLOCK = 8

# Chroma mixing modes transcribed from the krkrz tvpgl.c DO_CHROMA_DECODE
# table: stored delta bytes (IB, IG, IR) mix into B/G/R delta contributions.
CHROMA_MODES = (
    ((1, 0, 0), (0, 1, 0), (0, 0, 1)),  # 0:  B, G, R
    ((1, 1, 0), (0, 1, 0), (0, 1, 1)),  # 1:  B-G, G, R-G
    ((1, 0, 0), (1, 1, 0), (1, 1, 1)),  # 2:  B, G-B, R-B-G
    ((1, 1, 1), (0, 1, 1), (0, 0, 1)),  # 3:  B-R-G, G-R, R
    ((1, 0, 1), (1, 1, 1), (1, 1, 2)),  # 4:  B-R, G-B-R, R-B-R-G
    ((1, 0, 1), (1, 1, 1), (0, 0, 1)),  # 5:  B-R, G-B-R, R
    ((1, 1, 0), (0, 1, 0), (0, 0, 1)),  # 6:  B-G, G, R
    ((1, 0, 0), (1, 1, 0), (0, 0, 1)),  # 7:  B, G-B, R
    ((1, 0, 0), (0, 1, 0), (0, 1, 1)),  # 8:  B, G, R-G
    ((2, 1, 1), (1, 1, 1), (1, 0, 1)),  # 9:  B-G-R-B, G-R-B, R-B
    ((1, 0, 1), (0, 1, 1), (0, 0, 1)),  # 10: B-R, G-R, R
    ((1, 0, 0), (1, 1, 0), (1, 0, 1)),  # 11: B, G-B, R-B
    ((1, 0, 0), (1, 1, 1), (1, 0, 1)),  # 12: B, G-R-B, R-B
    ((1, 1, 0), (1, 2, 1), (1, 1, 1)),  # 13: B-G, G-R-B-G, R-B-G
    ((1, 1, 1), (0, 1, 1), (1, 1, 2)),  # 14: B-G-R, G-R, R-B-G-R
    ((1, 0, 0), (2, 1, 0), (2, 0, 1)),  # 15: B, G-(B<<1), R-(B<<1)
)


def _adjugate_inverse(matrix):
    # Every TLG6 chroma mode matrix has determinant 1, so the inverse is the
    # adjugate itself (mod 256).
    a, b, c = matrix[0]
    d, e, f = matrix[1]
    g, h, i = matrix[2]
    cof = [
        [(e * i - f * h) % 256, (f * g - d * i) % 256, (d * h - e * g) % 256],
        [(c * h - b * i) % 256, (a * i - c * g) % 256, (b * g - a * h) % 256],
        [(b * f - c * e) % 256, (c * d - a * f) % 256, (a * e - b * d) % 256],
    ]
    inverse = [[cof[0][0], cof[1][0], cof[2][0]],
               [cof[0][1], cof[1][1], cof[2][1]],
               [cof[0][2], cof[1][2], cof[2][2]]]
    # sanity: matrix * inverse must be the identity mod 256
    for row in range(3):
        for col in range(3):
            total = sum(matrix[row][k] * inverse[k][col] for k in range(3)) % 256
            assert total == (1 if row == col else 0), "bad chroma mode matrix"
    return inverse


CHROMA_INVERSES = tuple(_adjugate_inverse(mode) for mode in CHROMA_MODES)


def _signed(value):
    return value - 256 if value >= 128 else value


def _med(pa, pb, pc):
    if pc >= (pa if pa > pb else pb):
        return pa if pa < pb else pb
    if pc < (pa if pa < pb else pb):
        return pa if pa > pb else pb
    return (pa + pb - pc) & 0xFF


def lzss_compress(data):
    # Greedy encoder for the TLG5 modified LZSS consumed by
    # TVPTLG5DecompressSlide: one flag byte per 8 items, LSB first;
    # bit 0 = literal, bit 1 = back reference stored as a 12-bit absolute
    # dictionary position plus a 4-bit length-3 nibble, with one extra
    # byte (length - 18) when the nibble is 15. The dictionary is the
    # zero-initialized 4096-byte ring the decoder starts from; references
    # only reach positions already written.
    out = bytearray()
    text = bytearray(4096)
    wpos = 0
    i = 0
    n = len(data)
    while i < n:
        flag = 0
        group = bytearray()
        for bit in range(8):
            if i >= n:
                break
            best_len = 0
            best_dist = 0
            limit = min(273, n - i)
            if limit >= 3:
                for dist in range(1, min(wpos, 4096) + 1):
                    length = 0
                    while length < limit:
                        # overlapping references: for length >= dist the
                        # decoder rereads bytes the copy itself just wrote,
                        # which are the matched prefix bytes of the input
                        if length < dist:
                            expected = text[(wpos - dist + length) & 0xFFF]
                        else:
                            expected = data[i + length - dist]
                        if expected != data[i + length]:
                            break
                        length += 1
                    if length > best_len:
                        best_len, best_dist = length, dist
                        if best_len == limit:
                            break
            if best_len >= 3:
                flag |= 1 << bit
                position = (wpos - best_dist) & 0xFFF
                group.append(position & 0xFF)
                if best_len - 3 <= 14:
                    group.append((position >> 8) | ((best_len - 3) << 4))
                else:
                    group.append((position >> 8) | (15 << 4))
                    group.append(best_len - 18)
                for length in range(best_len):
                    text[wpos & 0xFFF] = text[(wpos - best_dist + length) & 0xFFF]
                    wpos += 1
                i += best_len
            else:
                group.append(data[i])
                text[wpos & 0xFFF] = data[i]
                wpos += 1
                i += 1
        out.append(flag)
        out += group
    return bytes(out)


class BitWriter(object):
    """LSB-first bit writer matching the krkrz TLG6BitStream."""

    def __init__(self):
        self.buf = bytearray()
        self.bit = 0

    def put(self, value, count):
        for i in range(count):
            if self.bit == 0:
                self.buf.append(0)
            if (value >> i) & 1:
                self.buf[-1] |= 1 << self.bit
            self.bit += 1
            if self.bit == 8:
                self.bit = 0

    def bit_length(self):
        if not self.buf:
            return 0
        return (len(self.buf) - 1) * 8 + self.bit if self.bit else len(self.buf) * 8

    def put_gamma(self, count):
        # krkrz PutGamma: q zero bits, a 1 bit, then the low q bits of count.
        q = count.bit_length() - 1
        self.put(0, q)
        self.put(1, 1)
        self.put(count - (1 << q), q)

    def put_golomb(self, e, k):
        # krkrz: m = 2e-1 for e > 0, m = -2e-2 for e < 0; quotient q = m >> k.
        # Escape (32 zero bits would be needed): write 32 - p zeros, then the
        # quotient as a full byte-aligned byte, then the k low bits.
        m = 2 * e - 1 if e > 0 else -2 * e - 2
        q = m >> k
        p = self.bit
        if q >= 32 - p:
            self.put(0, 32 - p)
            self.put(q, 8)
            self.put(m, k)
        else:
            self.put(0, q)
            self.put(1, 1)
            self.put(m, k)

    def put_channel_gamma(self, values):
        # entropy method 1: run-length structure of CompressValuesGolomb,
        # each signed value Elias-gamma coded via m = 2e-1 / -2e-2 (m + 1)
        self.put(1 if values and values[0] != 0 else 0, 1)
        i = 0
        while i < len(values):
            if values[i]:
                run = []
                while i < len(values) and values[i]:
                    run.append(values[i])
                    i += 1
                self.put_gamma(len(run))
                for e in run:
                    self.put_gamma((2 * e - 1 if e > 0 else -2 * e - 2) + 1)
            else:
                zero_run = 0
                while i < len(values) and not values[i]:
                    zero_run += 1
                    i += 1
                self.put_gamma(zero_run)
        return self.bit_length()

    def put_channel_raw(self, values):
        # entropy method 3: one signed byte per value, byte aligned
        self.buf += bytes(value & 0xFF for value in values)
        self.bit = 0
        return self.bit_length()

    def put_channel_lzss(self, values):
        # entropy method 2: TLG5 modified LZSS over the method 3 bytes
        self.buf = bytearray(lzss_compress(bytes(value & 0xFF for value in values)))
        self.bit = 0
        return self.bit_length()

    def put_channel(self, values):
        # krkrz CompressValuesGolomb, with the shared adaptive a/n state.
        self.put(1 if values and values[0] != 0 else 0, 1)
        n = 3
        a = 0
        i = 0
        zero_run = 0
        while i < len(values):
            if values[i]:
                if zero_run:
                    self.put_gamma(zero_run)
                    zero_run = 0
                run = []
                while i < len(values) and values[i]:
                    run.append(values[i])
                    i += 1
                self.put_gamma(len(run))
                for e in run:
                    k = extract_xp3.TLG6_BIT_LENGTH_TABLE[a][n]
                    self.put_golomb(e, k)
                    m = 2 * e - 1 if e > 0 else -2 * e - 2
                    a += m >> 1
                    n -= 1
                    if n < 0:
                        a >>= 1
                        n = 3
            else:
                zero_run += 1
                i += 1
        if zero_run:
            self.put_gamma(zero_run)
        return self.bit_length()


def encode_tlg6(width, height, pixels, colors, filters, methods=None):
    """Encode a BGRA bytearray as a TLG6 stream.

    ``filters`` gives (chroma mode, 0=MED/1=AVG) per block in row-major order.
    ``methods`` is None (all Golomb), an int applied everywhere, or a list
    with one per-channel method list per block-row; verified against the
    reference decoders, the entropy method field is per block-row AND per
    channel.
    """
    assert len(pixels) == width * height * 4
    x_count = (width - 1) // BLOCK + 1
    y_count = (height - 1) // BLOCK + 1
    assert len(filters) == x_count * y_count, "need one (ft, minp) filter per block"
    if methods is None:
        methods = [[0] * colors for _ in range(y_count)]
    elif isinstance(methods, int):
        methods = [[methods] * colors for _ in range(y_count)]
    else:
        methods = [[method] * colors if isinstance(method, int) else list(method)
                   for method in methods]
    assert len(methods) == y_count, "need one per-channel method list per block-row"
    for row in methods:
        assert len(row) == colors, "need one method per channel"
        for method in row:
            if not 0 <= method <= 3:
                raise ValueError("Unsupported TLG6 entropy coding method: {}".format(method))
    out = bytearray(extract_xp3.TLG6)
    out.append(colors)
    out += bytes((0, 0, 0))
    out += struct.pack("<III", width, height, 0)

    streams = bytearray()
    max_bits = 0
    filter_bytes = bytearray()
    block_index = 0
    for y in range(0, height, BLOCK):
        bheight = min(BLOCK, height - y)
        per_channel = [[] for _ in range(colors)]
        for xp in range(x_count):
            bw = min(BLOCK, width - xp * BLOCK)
            ft, minp = filters[block_index]
            block_index += 1
            filter_bytes.append(((ft << 1) | minp) & 0xFF)
            chroma = CHROMA_MODES[ft]
            inverse = CHROMA_INVERSES[ft]
            blocks = [[0] * (bheight * bw) for _ in range(4)]
            for r in range(bheight):
                yy = y + r
                stream_row = r if xp % 2 == 0 else bheight - 1 - r
                for cc in range(bw):
                    x = xp * BLOCK + cc
                    pos = yy * width + x
                    deltas = []
                    for ch in range(colors):
                        pa = pixels[(pos - 1) * 4 + ch] if x > 0 else 0
                        pb = pixels[(pos - width) * 4 + ch] if yy > 0 else 0
                        pc = pixels[(pos - width - 1) * 4 + ch] if (yy > 0 and x > 0) else 0
                        deltas.append((pixels[pos * 4 + ch] - (_med(pa, pb, pc) if not minp else (pa + pb + 1) >> 1)) & 0xFF)
                    if colors == 1:
                        # krkrz forces chroma mode 0 for grayscale: only the
                        # blue (luma) delta is stored, green/red stay zero.
                        stored = [deltas[0], 0, 0]
                    else:
                        raw = deltas[0:3]
                        stored = [
                            (inverse[0][0] * raw[0] + inverse[0][1] * raw[1] + inverse[0][2] * raw[2]) & 0xFF,
                            (inverse[1][0] * raw[0] + inverse[1][1] * raw[1] + inverse[1][2] * raw[2]) & 0xFF,
                            (inverse[2][0] * raw[0] + inverse[2][1] * raw[1] + inverse[2][2] * raw[2]) & 0xFF,
                        ]
                    column = bw - 1 - cc if (r & 1) else cc
                    base = stream_row * bw + column
                    blocks[0][base] = _signed(stored[0])
                    blocks[1][base] = _signed(stored[1])
                    blocks[2][base] = _signed(stored[2])
                    if colors == 4:
                        blocks[3][base] = _signed(deltas[3])
            for ch in range(colors):
                per_channel[ch].extend(blocks[ch])
        for ch in range(colors):
            writer = BitWriter()
            method = methods[y // BLOCK][ch]
            if method == 0:
                bits = writer.put_channel(per_channel[ch])
            elif method == 1:
                bits = writer.put_channel_gamma(per_channel[ch])
            elif method == 2:
                bits = writer.put_channel_lzss(per_channel[ch])
            else:
                bits = writer.put_channel_raw(per_channel[ch])
            max_bits = max(max_bits, bits)
            streams += struct.pack("<I", bits | (method << 30))
            streams += bytes(writer.buf)

    out[23:27] = struct.pack("<I", max_bits)
    filter_data = bytearray()
    for start in range(0, len(filter_bytes), 8):
        filter_data.append(0)  # LZSS flag byte: eight literals
        filter_data.extend(filter_bytes[start:start + 8])
    out += struct.pack("<I", len(filter_data))
    out += filter_data
    out += streams
    return bytes(out)


def decode_pixels(content):
    image = extract_xp3.decode_tlg6(content)
    return image.tobytes(), image.size


def assert_round_trip(case, width, height, pixels, colors, filters, methods=None):
    content = encode_tlg6(width, height, pixels, colors, filters, methods)
    decoded, (got_width, got_height) = decode_pixels(content)
    assert (got_width, got_height) == (width, height), "{}: size mismatch".format(case)
    for i in range(width * height):
        blue, green, red, alpha = pixels[i * 4:i * 4 + 4]
        if colors == 1:
            expected = bytes((blue, blue, blue, 255))
        elif colors == 3:
            expected = bytes((red, green, blue, 255))
        else:
            expected = bytes((red, green, blue, alpha))
        got = decoded[i * 4:i * 4 + 4]
        assert got == expected, "{}: pixel {} got {} want {}".format(case, i, got.hex(), expected.hex())


def make_solid(width, height, bgra):
    return bytes(bgra) * (width * height)


def make_two_colors(width, height, first, second):
    pixels = bytearray()
    for y in range(height):
        for x in range(width):
            pixels += bytes(first if (x // 3 + y // 2) % 2 == 0 else second)
    return bytes(pixels)


def make_pseudo_random(width, height, seed, colors):
    pixels = bytearray()
    state = seed
    for _ in range(width * height):
        pixel = bytearray(4)
        for ch in range(4):
            state = (state * 1103515245 + 12345) & 0x7FFFFFFF
            if ch < colors or colors == 4:
                pixel[ch] = (state >> 16) & 0xFF
            else:
                pixel[ch] = 0
        pixels += pixel
    return bytes(pixels)


def test_golomb_channel_round_trip():
    values = [0] * 4 + [127, 127, 127, 127, -128, -1, 1, 0] + [0] * 7 + [100] * 3 + [-100] * 2 + [1, -1] * 11 + [0] * 5
    writer = BitWriter()
    bits = writer.put_channel(values)
    decoded = extract_xp3._tlg6_decode_golomb_channel(bytes(writer.buf), len(values))
    signed_decoded = [value - 256 if value >= 128 else value for value in decoded]
    assert signed_decoded == values, "golomb channel round trip failed"
    assert bits == writer.bit_length()
    # escape path: a large value right after zeros must use the escape form
    assert any(bytes(writer.buf)), "empty stream"
    return "golomb channel round trip incl. escape"


def test_solid_8x8_bgra():
    pixels = make_solid(8, 8, (30, 144, 200, 255))
    assert_round_trip("solid bgra", 8, 8, pixels, 4, [(0, 0)])
    return "solid 8x8 BGRA ok"


def test_two_colors_16x12_bgra():
    pixels = make_two_colors(16, 12, (10, 20, 200, 255), (250, 30, 40, 128))
    filters = [(0, 0), (1, 0), (2, 1), (9, 0)]
    assert_round_trip("two colors bgra", 16, 12, pixels, 4, filters)
    return "two colors 16x12 BGRA with MED/AVG ok"


def test_grayscale():
    pixels = bytearray()
    for y in range(9):
        for x in range(9):
            value = (x * 29 + y * 17) & 0xFF
            pixels += bytes((value, 0, 0, 0))
    filters = [(0, 0), (0, 1), (0, 0), (0, 1)]
    assert_round_trip("gray", 9, 9, bytes(pixels), 1, filters)
    return "grayscale 9x9 (both MED and AVG) ok"


def test_multiblock_20x19_bgr():
    pixels = make_pseudo_random(20, 19, 20261204, 3)
    filters = [(1, 0), (2, 0), (3, 1), (4, 0), (5, 1), (6, 0), (7, 1), (10, 0), (15, 1)]
    assert_round_trip("multiblock bgr", 20, 19, pixels, 3, filters)
    return "multi-block 20x19 BGR (9 blocks, partial edges) ok"


def test_stress_23x17_bgra():
    pixels = make_pseudo_random(23, 17, 987654321, 4)
    filters = [(0, 0), (8, 1), (11, 0), (12, 1), (13, 0), (14, 1), (0, 1), (9, 0), (15, 1)]
    assert_round_trip("stress bgra", 23, 17, pixels, 4, filters)
    return "stress 23x17 BGRA ok"


def test_gradient_33x9_bgr():
    pixels = bytearray()
    for y in range(9):
        for x in range(33):
            pixels += bytes(((x * 7) & 0xFF, (y * 31) & 0xFF, (x * 3 + y * 5) & 0xFF, 0))
    filters = [(0, 0), (1, 1), (2, 0), (3, 1), (4, 0)] * 2
    assert_round_trip("gradient bgr", 33, 9, bytes(pixels), 3, filters)
    return "gradient 33x9 BGR (mixed predictors) ok"


def test_gamma_channel_round_trip():
    values = [0] * 4 + [127, 127, 127, 127, -128, -1, 1, 0] + [0] * 7 + [100] * 3 + [-100] * 2 + [1, -1] * 11 + [0] * 5
    writer = BitWriter()
    bits = writer.put_channel_gamma(values)
    decoded = extract_xp3._tlg6_decode_gamma_channel(bytes(writer.buf), len(values))
    signed_decoded = [value - 256 if value >= 128 else value for value in decoded]
    assert signed_decoded == values, "gamma channel round trip failed"
    assert bits == writer.bit_length()
    return "gamma channel round trip ok"


def test_gamma_method_image():
    # MED and AVG predictors interleaved per block, entropy method 1
    pixels = bytearray()
    for y in range(9):
        for x in range(9):
            value = (x * 29 + y * 17) & 0xFF
            pixels += bytes((value, 0, 0, 0))
    assert_round_trip("gamma gray", 9, 9, bytes(pixels), 1,
                      [(0, 0), (0, 1), (0, 0), (0, 1)], 1)
    pixels = make_pseudo_random(12, 8, 20261205, 4)
    assert_round_trip("gamma bgra", 12, 8, pixels, 4, [(0, 0), (1, 1)], 1)
    return "gamma method (MED and AVG filters) ok"


def test_lzss_method_image():
    # solid image: long (overlapping) back references incl. the 273 cap;
    # random image: mostly literals and short matches
    pixels = make_solid(8, 8, (30, 144, 200, 255))
    assert_round_trip("solid lzss", 8, 8, pixels, 4, [(0, 0)], 2)
    pixels = make_pseudo_random(16, 12, 424242, 4)
    assert_round_trip("random lzss", 16, 12, pixels, 4,
                      [(0, 0), (1, 1), (2, 0), (3, 1)], 2)
    return "LZSS method (long runs + random literals) ok"


def test_raw_method_image():
    pixels = make_two_colors(16, 12, (10, 20, 200, 255), (250, 30, 40, 128))
    assert_round_trip("raw two colors", 16, 12, pixels, 4,
                      [(2, 0), (5, 1), (2, 1), (5, 0)], 3)
    return "raw method ok"


def test_mixed_methods_image():
    # verified: the entropy method field is per block-row AND per channel,
    # so a single file may mix all four methods
    pixels = make_pseudo_random(20, 19, 777777, 4)
    methods = [[0, 1, 2, 3], [3, 2, 1, 0], [1, 0, 3, 2]]
    assert_round_trip("mixed methods", 20, 19, pixels, 4,
                      [(1, 0), (2, 1), (3, 0), (4, 1), (5, 0), (6, 1),
                       (7, 0), (8, 1), (15, 0)], methods)
    return "mixed methods per block-row and channel ok"


def expect_call_value_error(case, function):
    try:
        function()
    except ValueError:
        return
    raise AssertionError("{}: expected ValueError".format(case))


def test_invalid_method():
    # the on-disk method field is only 2 bits wide, so values > 3 can only
    # reach the internal decoder; both sides must reject them
    for method in (4, 5, 7):
        expect_call_value_error(
            "decoder method {}".format(method),
            lambda m=method: extract_xp3._tlg6_decode_channel(b"\x00" * 8, 8, m))
    expect_call_value_error(
        "encoder method 4",
        lambda: encode_tlg6(8, 8, make_solid(8, 8, (5, 6, 7, 255)), 4, [(0, 0)], 4))
    return "invalid entropy methods rejected ok"


def test_tlg0_wrapper():
    pixels = make_solid(4, 4, (1, 2, 3, 255))
    payload = encode_tlg6(4, 4, pixels, 4, [(0, 0)])
    wrapped = b"TLG0.0\0sds\x1a" + struct.pack("<I", len(payload)) + payload
    decoded, size = decode_pixels(wrapped)
    assert size == (4, 4)
    assert decoded == bytes((3, 2, 1, 255)) * 16
    return "TLG0-wrapped TLG6 ok"


def expect_value_error(case, content):
    try:
        extract_xp3.decode_tlg6(content)
    except ValueError:
        return
    raise AssertionError("{}: expected ValueError".format(case))


def test_error_handling():
    expect_value_error("empty", b"")
    expect_value_error("garbage", b"TLG6.0\0raw\x1a" + bytes(range(40)))
    expect_value_error("tlg5 payload", b"TLG5.0\0raw\x1a" + bytes(30))
    expect_value_error("short header", extract_xp3.TLG6 + bytes(10))

    pixels = make_solid(8, 8, (5, 6, 7, 255))
    content = bytearray(encode_tlg6(8, 8, pixels, 4, [(0, 0)]))
    expect_value_error("truncated stream", bytes(content[:-5]))
    expect_value_error("truncated filter block", bytes(content[:40]))

    # nonzero data flag
    bad = bytearray(content)
    bad[12] = 1
    expect_value_error("data flag", bytes(bad))
    # entropy method field switched to 3 (raw): the stored byte count
    # (bit_length without the method bits) is far shorter than the raw
    # payload the channel requires
    bad = bytearray(content)
    position = 27
    filter_size = struct.unpack_from("<I", bad, position)[0]
    stream_start = position + 4 + filter_size
    bad[stream_start + 3] |= 0xC0
    expect_value_error("raw method truncated", bytes(bad))
    # huge filter size -> truncated
    bad = bytearray(content)
    struct.pack_into("<I", bad, 27, 0xFFFFFF)
    expect_value_error("filter size", bytes(bad))
    return "error handling (truncated/garbage/TLG5/flags) ok"


def main():
    cases = [
        test_golomb_channel_round_trip,
        test_gamma_channel_round_trip,
        test_solid_8x8_bgra,
        test_two_colors_16x12_bgra,
        test_grayscale,
        test_multiblock_20x19_bgr,
        test_stress_23x17_bgra,
        test_gradient_33x9_bgr,
        test_gamma_method_image,
        test_lzss_method_image,
        test_raw_method_image,
        test_mixed_methods_image,
        test_invalid_method,
        test_tlg0_wrapper,
        test_error_handling,
    ]
    failed = 0
    for case in cases:
        try:
            message = case()
            print("{}=ok ({})".format(case.__name__, message))
        except Exception as error:  # noqa: BLE001 - report and keep exit code
            failed += 1
            print("{}=FAILED: {}".format(case.__name__, error))
    if failed:
        print("{} case(s) failed".format(failed))
        return 1
    print("all {} cases passed".format(len(cases)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
