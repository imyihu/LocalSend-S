import struct

from PIL import Image

src = r"C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-apple\build\localsend.ico"
dst = r"C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-apple\build\tray.ico"

im = Image.open(src)
im.size = (256, 256)
big = im.convert("RGBA")

sizes = [16, 20, 24, 32, 40, 48, 64]


def bmp_frame(img: Image.Image) -> bytes:
    """32bpp BMP 帧（含 AND mask），供 ICO 使用。"""
    img = img.convert("RGBA")
    w, h = img.size
    px = img.load()

    # 位图数据自下而上，BGRA
    xor = bytearray()
    for y in range(h - 1, -1, -1):
        for x in range(w):
            r, g, b, a = px[x, y]
            xor += bytes((b, g, r, a))

    # AND mask：行按 4 字节对齐，透明像素置 1
    row_bytes = ((w + 31) // 32) * 4
    mask = bytearray()
    for y in range(h - 1, -1, -1):
        bits = bytearray(row_bytes)
        for x in range(w):
            if px[x, y][3] < 128:
                bits[x // 8] |= 0x80 >> (x % 8)
        mask += bits

    header = struct.pack(
        "<IiiHHIIiiII",
        40,          # biSize
        w,           # biWidth
        h * 2,       # biHeight（XOR + AND）
        1,           # biPlanes
        32,          # biBitCount
        0,           # biCompression = BI_RGB
        len(xor) + len(mask),
        0, 0, 0, 0,
    )
    return bytes(header) + bytes(xor) + bytes(mask)


frames = [bmp_frame(big.resize((s, s), Image.LANCZOS)) for s in sizes]

header = struct.pack("<HHH", 0, 1, len(frames))
offset = 6 + 16 * len(frames)
entries = bytearray()
for s, data in zip(sizes, frames):
    entries += struct.pack(
        "<BBBBHHII",
        0 if s >= 256 else s,
        0 if s >= 256 else s,
        0, 0, 1, 32, len(data), offset,
    )
    offset += len(data)

with open(dst, "wb") as f:
    f.write(header + bytes(entries) + b"".join(frames))

print("written", dst)
chk = Image.open(dst)
print("sizes:", sorted(chk.info.get("sizes", [])))
for s in sizes:
    chk.size = (s, s)
    f = chk.convert("RGBA")
    p = f.load()
    print(s, "center", p[s // 2, s // 2], "corner", p[0, 0])
