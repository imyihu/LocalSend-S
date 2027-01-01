import struct, io
from PIL import Image

SRC = r"C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-apple\build\icon-1024.png"
ICO = r"C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-apple\build\localsend.ico"
LOGO = r"C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-apple\build\logo.png"

img = Image.open(SRC).convert("RGBA")

# titlebar logo (2x for crisp scaling)
lg = img.resize((40, 40), Image.LANCZOS)
lg.save(LOGO, "PNG")

def dib_bytes(im):
    # BGRA bottom-up + AND mask (4-byte aligned rows)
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

sizes = [16, 24, 32, 40, 48, 64, 128, 256]
entries = []
blobs = []
for s in sizes:
    im = img.resize((s, s), Image.LANCZOS)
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

with open(ICO, "wb") as f:
    f.write(struct.pack("<HHH", 0, 1, len(sizes)))
    f.write(dir_entries)
    for blob in blobs:
        f.write(blob)
print("ico ok", ICO, sum(len(b) for b in blobs) + 6 + 16 * len(sizes))
