"""Thunderstore icon: the SCP Foundation emblem (after the SCP Wiki's logo, CC BY-SA 3.0), drawn from shapes.
python make_icon.py <out.png>"""
import math, sys
from PIL import Image, ImageDraw, ImageFont
S = 2048; C = S / 2; CY = S * 0.41          # the emblem sits high, the name goes under it
BG, FG = (12, 12, 14, 255), (236, 236, 236, 255)
im = Image.new("RGBA", (S, S), BG); d = ImageDraw.Draw(im)
def circle(r, fill): d.ellipse((C - r, CY - r, C + r, CY + r), fill=fill)
def pol(a, r): return (C + math.sin(a) * r, CY - math.cos(a) * r)
R = S * 0.35
circle(R, FG); circle(R * 0.80, BG)                         # the outer band
for k in range(3):                                          # three gaps in it, one per arrow
    a = math.radians(120 * k); w = math.radians(15)
    d.polygon([pol(a, 0), pol(a - w, R * 1.1), pol(a + w, R * 1.1)], fill=BG)
circle(R * 0.56, FG); circle(R * 0.47, BG)                  # the inner ring
for k in range(3):                                          # arrows from the band's gaps in to the inner ring
    a = math.radians(120 * k); w = math.radians(10.5)
    tip = pol(a, R * 0.54)
    d.polygon([tip, pol(a - w, R * 1.0), pol(a + w, R * 1.0)], fill=FG)
font = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", 205)
try: font.set_variation_by_name("Bold")
except Exception: pass
d.text((C, S * 0.885), "S.C.P. FOUNDATION", font=font, fill=FG, anchor="mm")
im.resize((256, 256), Image.LANCZOS).convert("RGB").save(sys.argv[1])
