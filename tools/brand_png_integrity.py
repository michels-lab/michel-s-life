"""Fail closed on truncated PNG containers, not merely a pinned filename/hash."""
import struct
import zlib

def validate_png(data):
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("invalid PNG signature")
    pos = 8
    chunks = []
    idat = []
    while pos + 12 <= len(data):
        size, kind = struct.unpack_from(">I4s", data, pos)
        end = pos + 12 + size
        if end > len(data):
            raise ValueError(f"truncated PNG {kind!r}: declares {size} bytes")
        payload = data[pos+8:pos+8+size]
        expected, = struct.unpack_from(">I", data, pos+8+size)
        if zlib.crc32(kind + payload) & 0xffffffff != expected:
            raise ValueError(f"PNG CRC mismatch {kind!r}")
        chunks.append(kind)
        if kind == b"IHDR":
            if len(chunks) != 1 or size != 13:
                raise ValueError("invalid PNG header")
            width, height, depth, color, compression, filt, interlace = struct.unpack(">IIBBBBB", payload)
        elif kind == b"IDAT":
            idat.append(payload)
        elif kind == b"IEND":
            if size or end != len(data) or not idat or chunks[0] != b"IHDR":
                raise ValueError("incomplete PNG container")
            # The official studio mark is non-interlaced 8-bit RGBA. Reject
            # missing/partial rows even if a malformed PNG has correct CRCs.
            if not (0 < width <= 4096 and 0 < height <= 4096) or (depth,color,compression,filt,interlace) != (8,6,0,0,0):
                raise ValueError("official studio mark must be non-interlaced 8-bit RGBA")
            row = width * 4 + 1
            length = row * height
            decoder = zlib.decompressobj()
            pixels = decoder.decompress(b"".join(idat), length + 1)
            if len(pixels) != length or not decoder.eof or decoder.unused_data or decoder.unconsumed_tail:
                raise ValueError("incomplete PNG scanlines")
            if any(pixels[offset] > 4 for offset in range(0,length,row)):
                raise ValueError("invalid PNG filter")
            return width, height
        pos = end
    raise ValueError("PNG missing complete IEND")
