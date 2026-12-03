"""3-X single shot from SL (Northwood Studios, CC BY-SA 3.0): 3x_single_shot is 2.3 s of silence then the bang;
3x_single_action is the charge whine over those 2.3 s plus the mechanism. Mixed, then split at the bang:
x3_charge (the whine, played while the gun charges) and x3_shot (the bang). The bang is normalised to 0.95, the whine to 0.5.

python make_x3.py <3x_single_shot.wav> <3x_single_action.wav> <assets dir>"""
import sys, wave, numpy as np
R = 24000
def load(path):
    w = wave.open(path); fr = w.getframerate(); ch = w.getnchannels()
    x = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(float).reshape(-1, ch).mean(1) / 32768
    t = np.arange(0, len(x) / fr, 1 / R); return np.interp(t, np.arange(len(x)) / fr, x)
shot, act = load(sys.argv[1]), load(sys.argv[2])
n = max(len(shot), len(act)); mix = np.pad(shot, (0, n - len(shot))) + 0.6 * np.pad(act, (0, n - len(act)))
mix *= 0.95 / abs(mix).max()
cut = int(2.22 * R)
def fade(x, i, o):
    x = x.copy(); x[:i] *= np.linspace(0, 1, i); x[-o:] *= np.linspace(1, 0, o); return x
charge = fade(mix[:cut], int(0.005 * R), int(0.02 * R))
charge *= 0.5 / abs(charge).max()   # the whine is quiet next to the bang; lift it so it carries in REPO
bang = fade(mix[cut:cut + int(1.9 * R)], int(0.005 * R), int(0.25 * R))
for name, x in (("x3_charge", charge), ("x3_shot", bang)):
    (x * 32767).astype('<i2').tofile(f"{sys.argv[3]}/{name}.pcm")
    print(name, round(len(x) / R, 2), "s, peak", round(float(abs(x).max()), 2))
