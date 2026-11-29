"""python -I tools/make_icon.py
Draws release/icon.png (256x256): a body tag stamped UNCLAIMED, with a couple of flies. Original; no game art."""
import os, random
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "release", "icon.png")
K = 4                       # drawn 4 times the size, then shrunk
N = 256 * K
def font(size, names=("consolab.ttf", "courbd.ttf", "DejaVuSansMono-Bold.ttf")):
    for n in names:
        try: return ImageFont.truetype(n, size * K)
        except OSError: pass
    raise SystemExit("no monospaced font found")
def centred(d, x, y, text, f, fill):
    l, t, r, b = d.textbbox((0, 0), text, font=f)
    d.text((x * K - (l + r) / 2, y * K - (t + b) / 2), text, font=f, fill=fill)

rng = random.Random(937)
img = Image.new("RGBA", (N, N), (8, 9, 12, 255))
glow = Image.new("RGBA", (N, N), (0, 0, 0, 0))
ImageDraw.Draw(glow).ellipse([30 * K, 40 * K, 226 * K, 236 * K], fill=(196, 92, 32, 70))
img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(34 * K)))

# the tag, drawn straight and then turned
tag = Image.new("RGBA", (N, N), (0, 0, 0, 0))
d = ImageDraw.Draw(tag)
paper, edge, ink = (216, 196, 150, 255), (120, 98, 62, 255), (48, 40, 32, 255)
shape = [(88, 44), (168, 44), (190, 72), (190, 226), (66, 226), (66, 72)]
d.polygon([(x * K, y * K) for x, y in shape], fill=paper)
d.line([(x * K, y * K) for x, y in shape + shape[:1]], fill=edge, width=3 * K, joint="curve")
for _ in range(260):        # worn paper
    x, y = rng.uniform(70, 186), rng.uniform(76, 222)
    d.ellipse([x * K, y * K, (x + rng.uniform(.5, 1.8)) * K, (y + rng.uniform(.5, 1.8)) * K], fill=(150, 126, 84, rng.randint(40, 110)))
d.ellipse([116 * K, 52 * K, 140 * K, 76 * K], fill=(164, 76, 40, 255))
d.ellipse([121 * K, 57 * K, 135 * K, 71 * K], fill=(8, 9, 12, 255))
centred(d, 128, 97, "CREW", font(25), ink)
for y, length in ((121, 96), (139, 96), (157, 60)):
    d.line([(80 * K, y * K), ((80 + length) * K, y * K)], fill=(48, 40, 32, 150), width=2 * K)
d.text((82 * K, 105 * K), "NAME", font=font(10), fill=(48, 40, 32, 200))
centred(d, 128, 212, "No. 937", font(13), (48, 40, 32, 220))

stamp = Image.new("RGBA", (N, N), (0, 0, 0, 0))
s = ImageDraw.Draw(stamp)
red = (176, 30, 28, 235)
s.rounded_rectangle([58 * K, 152 * K, 198 * K, 188 * K], radius=5 * K, outline=red, width=4 * K)
centred(s, 128, 170, "UNCLAIMED", font(24), red)
tag.alpha_composite(stamp.rotate(9, center=(128 * K, 170 * K), resample=Image.BICUBIC))
tag = tag.rotate(-8, center=(128 * K, 64 * K), resample=Image.BICUBIC)

shadow = Image.new("RGBA", (N, N), (0, 0, 0, 0))
shadow.paste((0, 0, 0, 190), (5 * K, 7 * K), tag.getchannel("A"))
img.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(6 * K)))
img.alpha_composite(tag)

d = ImageDraw.Draw(img)     # the string, through the hole and off the top
d.line([(128 * K, 64 * K), (119 * K, 40 * K), (134 * K, 18 * K), (126 * K, -4 * K)], fill=(206, 198, 180, 255), width=3 * K, joint="curve")
for x, y, turn in ((40, 70, -25), (216, 112, 35), (30, 176, 60)):
    fly = Image.new("RGBA", (28 * K, 28 * K), (0, 0, 0, 0))
    f = ImageDraw.Draw(fly)
    f.ellipse([3 * K, 8 * K, 14 * K, 15 * K], fill=(190, 205, 215, 120))
    f.ellipse([14 * K, 8 * K, 25 * K, 15 * K], fill=(190, 205, 215, 120))
    f.ellipse([11 * K, 9 * K, 17 * K, 21 * K], fill=(92, 104, 88, 255))
    f.ellipse([11.5 * K, 6 * K, 16.5 * K, 11 * K], fill=(150, 48, 40, 255))
    fly = fly.rotate(turn, resample=Image.BICUBIC)
    img.alpha_composite(fly, (int((x - 14) * K), int((y - 14) * K)))

os.makedirs(os.path.dirname(OUT), exist_ok=True)
img.convert("RGB").resize((256, 256), Image.LANCZOS).save(OUT, optimize=True)
print("saved", os.path.getsize(OUT) // 1024, "KB")
