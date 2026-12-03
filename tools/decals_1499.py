"""Draws the two decal images blender_1499.py paints onto the gas mask: the stencilled number for the filter and the
Foundation inventory tag. Plain Python + Pillow:  python decals_1499.py <out dir>"""
import os, sys
from PIL import Image, ImageDraw, ImageFont

out = sys.argv[1]; os.makedirs(out, exist_ok=True)
F = "C:/Windows/Fonts/"

# Stencil: white letters on transparent, painted on the front of the filter can.
im = Image.new("RGBA", (1024, 256), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
f = ImageFont.truetype(F + "STENCIL.TTF", 150)
d.text((512, 128), "SCP-1499", font=f, fill=(255, 255, 255, 255), anchor="mm")
im.save(os.path.join(out, "stencil_1499.png"))

# Tag: a cream card, red band, string hole on the left, typed text. The bottom-right 32 px stay plain cream for the
# card's back and edges.
W, H = 1024, 576
im = Image.new("RGB", (W, H), (226, 216, 190)); d = ImageDraw.Draw(im)
d.rectangle((0, 0, W, 110), fill=(150, 32, 36))
d.text((W // 2 + 30, 56), "SCP FOUNDATION", font=ImageFont.truetype(F + "arialbd.ttf", 64), fill=(240, 232, 214), anchor="mm")
d.ellipse((34, 250, 96, 312), fill=(40, 34, 30), outline=(170, 150, 110), width=8)
typ = ImageFont.truetype(F + "courbd.ttf", 44)
d.text((140, 160), "ITEM #:", font=typ, fill=(40, 36, 34))
d.text((140, 205), "SCP-1499", font=ImageFont.truetype(F + "courbd.ttf", 118), fill=(28, 26, 26))
d.text((140, 345), "CONTAINMENT: LOCKER 1499-A", font=typ, fill=(40, 36, 34))
d.line((140, 420, W - 60, 420), fill=(120, 110, 96), width=3)
d.text((140, 440), "DO NOT WEAR", font=ImageFont.truetype(F + "arialbd.ttf", 70), fill=(150, 32, 36))
d.rectangle((6, 6, W - 7, H - 7), outline=(180, 168, 140), width=6)
im.save(os.path.join(out, "tag_1499.png"))
print("decals written to", out)
