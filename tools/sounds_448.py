"""SCP-448's payoff line and its sinister versions, cut from the recordings (see CREDITS.md).

python sounds_448.py <jack2.raw: the full recording, 24 kHz mono s16> <assets dir>
Writes scp448_weasel ("Pop! goes the weasel", the last line of the tune), scp448_weasel_low and scp448_scream_low."""
import sys
import numpy as np
from scipy.signal import resample_poly, butter, sosfilt, fftconvolve
SRC, A = sys.argv[1:3]
SR = 24000
load = lambda p: np.frombuffer(open(p, "rb").read(), "<i2").astype(float) / 32768
def save(n, x, peak):
    x = x / np.abs(x).max() * peak; k = int(.25 * SR); x[-k:] *= np.linspace(1, 0, k)
    (x * 32767).astype("<i2").tofile(f"{A}/{n}.pcm"); print(n, round(len(x) / SR, 2), "s")
def slow(x, semis, wow=0.0):
    """Played slower, so lower, like a tape or a spring running down, with a slow wobble."""
    r = 2 ** (-semis / 12); n = int(len(x) / r); t = np.arange(n) / SR
    rate = r * (1 + wow * np.sin(2 * np.pi * 1.7 * t) + wow * .5 * np.sin(2 * np.pi * 5.3 * t))
    return np.interp(np.cumsum(rate), np.arange(len(x)), x, right=0)
def room(x, secs, wet, seed=448):
    rng = np.random.default_rng(seed); n = int(secs * SR); ir = rng.standard_normal(n) * np.exp(-np.arange(n) / SR * 6.9 / secs)
    ir = sosfilt(butter(2, 2200, fs=SR, output="sos"), ir); ir /= np.sqrt((ir ** 2).sum())
    w = fftconvolve(x, ir); d = np.zeros(len(w)); d[:len(x)] = x
    return d + wet * w
def mix(*xs):
    o = np.zeros(max(len(x) for x in xs))
    for x in xs: o[:len(x)] += x
    return o

full = load(SRC)
line = full[int(22.33 * SR):].copy(); line[:60] *= np.linspace(0, 1, 60)
line[-1200:] *= np.linspace(1, .3, 1200)
save("scp448_weasel", room(line, .9, .25), .85)

low = slow(line, 7, .012)                                   # a fifth down
under = slow(line, 12.35, .02)                               # an octave and a bit under it, out of tune
back = room(low, 1.6, 1.0)[::-1][-int(.7 * SR):] * np.linspace(0, .5, int(.7 * SR)) ** 2   # breathing in before the first note
body = np.tanh(1.8 * mix(low, .7 * under))
save("scp448_weasel_low", room(np.r_[back, body], 2.2, .55), .9)

s = load(f"{A}/scp448_scream.pcm")
deep = mix(.75 * slow(s, 5, .01), .8 * slow(s, 12, .015), .25 * s)
t = np.arange(len(deep)) / SR
deep *= 1 + .25 * np.sin(2 * np.pi * 27 * t)                 # a growl
out = np.tanh(2 * room(deep, 1.4, .3) / np.abs(deep).max())[:int(3.4 * SR)]
out[-int(1.6 * SR):] *= np.linspace(1, 0, int(1.6 * SR)) ** 1.5
save("scp448_scream_low", out, .97)
