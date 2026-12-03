"""SCP-914's dial plate: an aged brass plate with tick marks and the five settings on an arc above the knob,
ROUGH on the left through VERY FINE on the right (as you face the machine). The knob is built in code.

python make_914_dial.py <assets dir>
Writes scp914_dial_albedo.png, 512 x 384. The knob's centre is at (256, 256); 1 px = 0.48 m / 512."""
import math, sys
from PIL import Image, ImageDraw, ImageFont

W, H, CX, CY = 512, 384, 256, 256
im = Image.new("RGB", (W, H), (38, 34, 28))
d = ImageDraw.Draw(im)
# Plate: a brass face with a dark rim.
d.rounded_rectangle([6, 6, W - 7, H - 7], radius=28, fill=(150, 118, 62), outline=(70, 55, 30), width=10)
d.rounded_rectangle([22, 22, W - 23, H - 23], radius=20, outline=(112, 86, 42), width=3)
# Knob well.
d.ellipse([CX - 92, CY - 92, CX + 92, CY + 92], fill=(60, 48, 30), outline=(40, 32, 20), width=4)
font = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", 40)
names = ["ROUGH", "COARSE", "1:1", "FINE", "VERY FINE"]
for i, name in enumerate(names):
    a = math.radians(180 - 45 * i)               # left, up-left, up, up-right, right
    ux, uy = math.cos(a), -math.sin(a)
    d.line([CX + ux * 100, CY + uy * 100, CX + ux * 140, CY + uy * 140], fill=(25, 20, 14), width=10)
    tx, ty = CX + ux * 175, CY + uy * 175
    if i in (0, 4):                              # the side ones sit under their tick, clear of the knob
        tx, ty = CX + ux * 168, CY + 52
        name = name.replace(" ", chr(10))
    d.multiline_text((tx, ty), name, font=font, fill=(22, 18, 12), anchor="mm", align="center", spacing=2)
im.save(sys.argv[1] + "/scp914_dial_albedo.png")
print("ok")
