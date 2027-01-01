import os
from PIL import Image, ImageDraw, ImageChops

B = r"C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-apple\build"
SRC = r"C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-android\icon-new-1024.png"
LOGO = os.path.join(B, "logo.png")

TEAL = (0x0B, 0x98, 0x8F)
R_DISC = 0.94      # 纯青色圆盘 + 白色箭头，透明背景

S = 256
base = Image.open(SRC).convert("RGBA")
glyph = base.crop(base.getbbox())

d = int(round(S * R_DISC))
off = (S - d) // 2
circle = Image.new("L", (S, S), 0)
ImageDraw.Draw(circle).ellipse([off, off, off + d - 1, off + d - 1], fill=255)

arrow = Image.new("L", (S, S), 0)
g = glyph.resize((d, d), Image.LANCZOS).split()[3]
arrow.paste(g, (off, off))
holes = ImageChops.multiply(circle, ImageChops.invert(arrow))

out = Image.new("RGBA", (S, S), TEAL + (255,))
out.putalpha(ImageChops.multiply(circle, arrow))
white = Image.new("RGBA", (S, S), (255, 255, 255, 255))
white.putalpha(holes)
out.alpha_composite(white)
out.save(LOGO, "PNG")
print("logo ok", LOGO, out.size)
