"""SCP-504 flat art. python decals_504.py <Kenney Splat Pack PNG/Double (512px) dir> <decal dir> <assets dir>
- stencil_504.png (decal dir): "SCP-504" stencil for blender_504.py to paint on the crate.
- scp504_splat1..3.png (assets): tomato pulp splats for walls, from Kenney's Splat Pack (CC0), painted with seeds.
- scp504_screen.png (assets): the pulp over the screen of whoever got hit."""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SPL, DEC, OUT = sys.argv[1:4]
F = "C:/Windows/Fonts/"
rng = np.random.default_rng(504)

im = Image.new("RGBA", (1024, 256), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
d.text((512, 128), "SCP-504", font=ImageFont.truetype(F + "STENCIL.TTF", 160), fill=(255, 255, 255, 255), anchor="mm")
im.save(os.path.join(DEC, "stencil_504.png"))

def shape(n, size):
    a = Image.open(os.path.join(SPL, "splat%02d.png" % n)).convert("RGBA").split()[3]
    return a.resize((size, size), Image.LANCZOS)

def pulp(alpha, seeds=True, gloss=True):
    """Paint a splat silhouette as squashed tomato: dark skin red at the rim, wetter orange-red inside, seeds, shine."""
    s = alpha.size[0]
    A = np.asarray(alpha, dtype=np.float32) / 255
    inner = np.asarray(alpha.filter(ImageFilter.GaussianBlur(s / 28)), dtype=np.float32) / 255   # 1 deep inside, falls at the rim
    deep = np.clip((inner - 0.45) / 0.5, 0, 1)
    rim = np.array([120, 10, 6], np.float32); mid = np.array([196, 32, 14], np.float32); core = np.array([232, 74, 30], np.float32)
    col = rim + (mid - rim) * np.clip(inner * 1.6, 0, 1)[..., None]
    col = col + (core - col) * (deep ** 1.5)[..., None] * 0.8
    noise = np.asarray(Image.fromarray((rng.random((s // 24, s // 24)) * 255).astype(np.uint8)).resize((s, s), Image.BICUBIC), np.float32) / 255
    col *= (0.92 + 0.12 * noise)[..., None]
    img = Image.fromarray(np.dstack([np.clip(col, 0, 255), A * 255]).astype(np.uint8), "RGBA")
    over = Image.new("RGBA", img.size, (0, 0, 0, 0)); d = ImageDraw.Draw(over)   # drawn on top, then blended in
    if seeds:   # pale seeds in jelly, only well inside the pulp
        for _ in range(int(s * 0.12)):
            x, y = rng.integers(0, s, 2)
            if deep[y, x] < 0.35: continue
            r = s * rng.uniform(0.006, 0.011); ang = rng.uniform(0, np.pi)
            dx, dy = np.cos(ang) * r * 1.5, np.sin(ang) * r * 1.5
            d.ellipse((x - r * 2.2, y - r * 2.2, x + r * 2.2, y + r * 2.2), fill=(226, 96, 40, 200))       # jelly around it
            d.line((x - dx, y - dy, x + dx, y + dy), fill=(238, 214, 140, 255), width=max(2, int(r * 1.3)))
    if gloss:   # a few wet highlights
        for _ in range(5):
            x, y = rng.integers(s // 5, 4 * s // 5, 2)
            if deep[y, x] < 0.5: continue
            r = s * rng.uniform(0.01, 0.025)
            d.ellipse((x - r * 1.6, y - r, x + r * 1.6, y + r), fill=(255, 190, 160, 150))
    img.alpha_composite(over)
    # Keep the paint inside the silhouette.
    out = np.asarray(img).copy(); out[..., 3] = np.minimum(out[..., 3], (A * 255).astype(np.uint8)); return Image.fromarray(out, "RGBA")

for i, n in enumerate((19, 28, 2), 1):
    im = pulp(shape(n, 512)).resize((256, 256), Image.LANCZOS)
    A = np.asarray(im).astype(np.float32); A[..., :3] *= np.array([0.78, 0.6, 0.6])     # the same deeper red as on screen
    Image.fromarray(np.clip(A, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "scp504_splat%d.png" % i))

# Screen: one big splat a little off centre with drips running down, plus a couple of smaller ones.
S = 512
scr = Image.new("RGBA", (S, S), (0, 0, 0, 0))
big = shape(19, 400); drip = Image.new("L", (S, S), 0); dd = ImageDraw.Draw(drip)
for x0 in (190, 236, 300, 330):
    L = rng.integers(60, 150); w = rng.integers(10, 18)
    dd.rounded_rectangle((x0 - w // 2, 250, x0 + w // 2, 250 + L), radius=w // 2, fill=255)
    dd.ellipse((x0 - w * 0.8, 250 + L - w, x0 + w * 0.8, 250 + L + w * 0.6), fill=255)
mask = Image.new("L", (S, S), 0); mask.paste(big, (40, 20)); mask = Image.fromarray(np.maximum(np.asarray(mask), np.asarray(drip)))
scr.alpha_composite(pulp(mask))
for n, size, at in ((29, 140, (360, 330)), (2, 110, (20, 360))):
    m = Image.new("L", (S, S), 0); m.paste(shape(n, size), at); scr.alpha_composite(pulp(m, seeds=False))
# Over the screen it sits on top of the game's own darkness and grain, so it needs to be much darker and a little
# see-through, or it reads as a bright sticker: deep red, dim seeds, alpha softened.
A = np.asarray(scr).astype(np.float32)
lum = A[..., :3].mean(-1, keepdims=True)
A[..., :3] = (A[..., :3] * 0.6 + lum * 0.05) * np.array([0.62, 0.42, 0.42])
A[..., 3] *= 0.82
scr = Image.fromarray(np.clip(A, 0, 255).astype(np.uint8), "RGBA").filter(ImageFilter.GaussianBlur(1.2))
scr.save(os.path.join(OUT, "scp504_screen.png"))
print("wrote stencil_504, scp504_splat1-3, scp504_screen")
