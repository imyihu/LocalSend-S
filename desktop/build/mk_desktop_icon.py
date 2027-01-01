import os, io, struct
from PIL import Image, ImageDraw, ImageChops

B = r"C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-apple\build"
SRC = r"C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-android\icon-new-1024.png"
OUT_PNG = os.path.join(B, "icon-circle-1024.png")
OUT_ICO = os.path.join(B, "localsend.ico")
PREVIEW = os.path.join(B, "icon-preview-circle.png")

TEAL = (0x0B, 0x98, 0x8F)
R_DISC = 0.94      # 青色圆盘直径占画布 94%，透明背景、无白色底块

base = Image.open(SRC).convert("RGBA")
glyph = base.crop(base.getbbox())


def render(size):
    """纯青色圆盘 + 白色双向箭头（透明背景，无白色底块）"""
    ss = 4                                  # 超采样
    big = size * ss
    d = max(1, int(round(big * R_DISC)))
    off = (big - d) // 2

    circle = Image.new("L", (big, big), 0)
    ImageDraw.Draw(circle).ellipse([off, off, off + d - 1, off + d - 1], fill=255)

    # 原图里箭头是镂空：取 alpha，用它的补集当白色箭头
    arrow = Image.new("L", (big, big), 0)
    g = glyph.resize((d, d), Image.LANCZOS).split()[3]
    arrow.paste(g, (off, off))
    holes = ImageChops.multiply(circle, ImageChops.invert(arrow))

    teal = Image.new("RGBA", (big, big), TEAL + (255,))
    teal.putalpha(ImageChops.multiply(circle, arrow))
    white = Image.new("RGBA", (big, big), (255, 255, 255, 255))
    white.putalpha(holes)
    teal.alpha_composite(white)

    if size != big:
        teal = teal.resize((size, size), Image.LANCZOS)
    return teal


render(1024).save(OUT_PNG, "PNG")
print("png ok", OUT_PNG)


def dib_bytes(im):
    w, h = im.size
    px = im.load()
    rows = []
    for y in range(h - 1, -1, -1):
        row = bytearray()
        for x in range(w):
            r, g, b, a = px[x, y]
            row += bytes((b, g, r, a))
        rows.append(bytes(row))
    xor = b"".join(rows)
    mask_row = (w + 31) // 32 * 4
    mask = b""
    for y in range(h - 1, -1, -1):
        bits = bytearray(mask_row)
        for x in range(w):
            if px[x, y][3] < 128:
                bits[x // 8] |= 0x80 >> (x % 8)
        mask += bytes(bits)
    hdr = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, len(xor) + len(mask), 0, 0, 0, 0)
    return hdr + xor + mask


sizes = [16, 24, 32, 40, 48, 64, 96, 128, 256]
blobs = []
for s in sizes:
    im = render(s)
    if s <= 64:
        blobs.append(dib_bytes(im))
    else:
        bio = io.BytesIO()
        im.save(bio, "PNG", optimize=True)
        blobs.append(bio.getvalue())

offset = 6 + 16 * len(sizes)
dir_entries = b""
for s, blob in zip(sizes, blobs):
    w = 0 if s >= 256 else s
    dir_entries += struct.pack("<BBBBHHII", w, w, 0, 0, 1, 32, len(blob), offset)
    offset += len(blob)

with open(OUT_ICO, "wb") as f:
    f.write(struct.pack("<HHH", 0, 1, len(sizes)))
    f.write(dir_entries)
    for blob in blobs:
        f.write(blob)
print("ico ok", OUT_ICO, os.path.getsize(OUT_ICO))

# 预览：256/64/48/32/16 并排，浅底与深底各一行（深底模拟任务栏）
sizes_prev = [256, 64, 48, 32, 16]
pad = 24
W = sum(sizes_prev) + pad * (len(sizes_prev) + 1)
rowH = max(sizes_prev) + pad * 2
canvas = Image.new("RGB", (W, rowH * 2), (255, 255, 255))
canvas.paste(Image.new("RGB", (W, rowH), (32, 32, 34)), (0, rowH))
for row in range(2):
    x = pad
    for s in sizes_prev:
        im = render(s)
        y = row * rowH + (rowH - s) // 2
        canvas.paste(im, (x, y), im)
        x += s + pad
canvas = canvas.resize((W * 2, rowH * 4), Image.LANCZOS)
canvas.save(PREVIEW, "PNG")
print("preview ok", PREVIEW, canvas.size)
