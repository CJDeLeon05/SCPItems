"""SCP-3788's water and SCP-1068's whistle, cut from two CC0 recordings (Freesound 571210 by TRP, 486017 by craigsmith).

python sounds_3788.py <water raw> <whistle raw> <out dir>      raw = 24 kHz mono s16"""
import os, subprocess, sys
import numpy as np
from scipy.signal import butter, sosfiltfilt
SR = 24000; W, H, OUT = sys.argv[1:4]
rd = lambda p: np.frombuffer(open(p, "rb").read(), "<i2") / 32768
at = lambda x, a, b: x[int(a * SR):int(b * SR)].copy()
def save(n, x, peak):
    (np.clip(x / np.abs(x).max() * peak, -1, 1) * 32767).astype("<i2").tofile(os.path.join(OUT, n + ".pcm")); print(n, round(len(x) / SR, 2), "s rms", round(float((x / np.abs(x).max() * peak).std()), 3))
def fade(x, a, b):
    a, b = int(a * SR), int(b * SR); x[:a] *= np.linspace(0, 1, a); x[-b:] *= np.linspace(1, 0, b) ** 1.5; return x
w = sosfiltfilt(butter(4, 250, "high", fs=SR, output="sos"), rd(W))          # the room's rumble out
save("scp3788_squirt", fade(at(w, 7.15, 8.25), .01, .3), .85)                # two quick squirts, as they were

# The steady jet: overlapping pieces of the long squirt, evened out, wrapped round so it loops without a seam.
src = at(w, 2.28, 2.68); env = np.sqrt(np.convolve(src ** 2, np.ones(1200) / 1200, "same")) + 1e-4; src = src / env
n, g, rng = int(2.4 * SR), int(.16 * SR), np.random.default_rng(3788); out = np.zeros(n); win = np.sin(np.pi * (np.arange(g) + .5) / g)
for k in range(0, n, g // 2):
    s = rng.integers(0, len(src) - g); out[(k + np.arange(g)) % n] += src[s:s + g] * win
save("scp3788_spray", np.tanh(out / out.std() * .28), .8)

# The whistle alone (the bang after it left off), lowered from a 5 kHz squeal and drawn out to the motor's length.
h = at(sosfiltfilt(butter(4, 1500, "high", fs=SR, output="sos"), rd(H)), 1.5, 2.03)
p = subprocess.run(["ffmpeg", "-v", "error", "-f", "s16le", "-ar", str(int(SR * .5)), "-ac", "1", "-i", "-", "-af", "atempo=0.5", "-ar", str(SR), "-f", "s16le", "-"],
                   input=(h / np.abs(h).max() * 30000).astype("<i2").tobytes(), capture_output=True, check=True).stdout
save("scp1068_whistle", fade(np.frombuffer(p, "<i2") / 32768, .12, .5), .8)
