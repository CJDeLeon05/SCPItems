"""Post-process the showcase renders to read like a REPO screenshot: rendered small and blown up blocky, a little
film grain, a dark vignette, crushed blacks with a cold tint and warm highlights. Writes 480 px JPEGs for the README.
python repo_look.py <png dir> <jpg dir>"""
import glob, os, sys
import numpy as np
from PIL import Image
src, dst = sys.argv[1:3]; os.makedirs(dst, exist_ok=True)
rng = np.random.default_rng(7)
for f in sorted(glob.glob(os.path.join(src, "*.png"))):
    im = Image.open(f).convert("RGB")
    small = im.resize((240, 240), Image.BILINEAR)                  # REPO's low render resolution
    a = np.asarray(small).astype(np.float32) / 255
    a = np.clip((a - 0.03) / 0.97, 0, 1) ** 1.08                   # crush the blacks a bit
    lum = a.mean(2, keepdims=True)
    a = a + (0.5 - lum) * np.array([-0.02, 0.0, 0.035]) * 2 * (1 - lum) + lum * np.array([0.03, 0.01, -0.03])   # cold shadows, warm lights
    a = a * 1.08 + rng.normal(0, 0.022, a.shape[:2])[..., None]   # grain
    y, x = np.mgrid[0:240, 0:240] / 239 - 0.5
    a *= (1 - 0.55 * (x * x + y * y) ** 1.2)[..., None]            # vignette
    out = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).resize((480, 480), Image.NEAREST)
    out.save(os.path.join(dst, os.path.basename(f)[:-4] + ".jpg"), quality=88)
