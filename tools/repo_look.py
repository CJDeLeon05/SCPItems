"""Post-process the showcase renders to read like a REPO screenshot: rendered small and blown up blocky, glow round
the lights, a fringe of colour at the edges, heavy grain, a dark vignette, cold shadows and warm lights.
python repo_look.py <png dir> <jpg dir> [only id,id]"""
import glob, os, sys
import numpy as np
from PIL import Image, ImageFilter
src, dst = sys.argv[1:3]; os.makedirs(dst, exist_ok=True)
only = set(sys.argv[3].split(",")) if len(sys.argv) > 3 else None
rng = np.random.default_rng(7)
LOW = 240                                                          # REPO renders at a low resolution
for f in sorted(glob.glob(os.path.join(src, "*.png"))):
    if only and os.path.basename(f)[:-4] not in only: continue
    im = Image.open(f).convert("RGB")
    a = np.asarray(im.resize((LOW, LOW), Image.BILINEAR)).astype(np.float32) / 255
    # glow: bright parts bled out
    hi = np.clip(a - 0.55, 0, 1)
    glow = np.asarray(Image.fromarray((hi * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6))).astype(np.float32) / 255
    a = a + glow * np.array([1.0, 0.8, 0.6]) * 1.3
    # colour fringe
    a[:, :, 0] = np.roll(a[:, :, 0], 1, axis=1); a[:, :, 2] = np.roll(a[:, :, 2], -1, axis=1)
    lum = a.mean(2, keepdims=True)
    a = a + (1 - lum) * np.array([-0.012, 0.004, 0.03]) + lum * np.array([0.04, 0.012, -0.035])
    a = np.clip(a, 0, 1) ** 1.05 * 1.12
    sat = a.mean(2, keepdims=True); a = sat + (a - sat) * 1.18
    a = a + rng.normal(0, 0.025, a.shape[:2])[..., None] + rng.normal(0, 0.008, a.shape)
    y, x = np.mgrid[0:LOW, 0:LOW] / (LOW - 1) - 0.5
    a *= (1 - 0.55 * (x * x + y * y) ** 1.1)[..., None]
    out = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).resize((480, 480), Image.NEAREST)
    out.save(os.path.join(dst, os.path.basename(f)[:-4] + ".jpg"), quality=90)
