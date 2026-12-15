"""Shrinks assets/ into a packed copy that gets embedded in the DLL (run by the build; assets/ is never changed).

Each file keeps its name, so the code finds it as before; only what's inside changes:
  *.png   textures with no transparency become JPEG (Texture2D.LoadImage reads either). Kept as PNG: anything with
          an alpha channel, tiny ones, and the flat-colour palettes (an _albedo with no _normal next to it).
  *.pcm   16-bit mono sound becomes 4-bit IMA ADPCM: "ADP1", int sample count, int first sample, then the nibbles.
          A sound that comes out noticeably worse (noisy ones, like crackle: under MIN_SNR) is gzipped instead.
  *.mesh  gzipped.
Everything else is copied as it is. Only files newer than their packed copy are redone.

usage: python tools/pack_assets.py <assets dir> <packed dir>
"""
import gzip, io, math, os, shutil, struct, sys



STEPS = [7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
         107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
         876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871,
         5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623,
         27086, 29794, 32767]
INDEX = [-1, -1, -1, -1, 2, 4, 6, 8]
MIN_SNR = 20.0   # dB


def adpcm(pcm: bytes) -> bytes:
    n = len(pcm) // 2
    samples = struct.unpack("<%dh" % n, pcm[: n * 2])
    pred = samples[0] if n else 0
    idx = 0
    out = bytearray(struct.pack("<4sii", b"ADP1", n, pred))
    nib = []
    sig = err = 0
    for s in samples[1:]:
        step = STEPS[idx]
        diff = s - pred
        code = 0
        if diff < 0:
            code = 8
            diff = -diff
        delta = step >> 3
        if diff >= step: code |= 4; diff -= step; delta += step
        step >>= 1
        if diff >= step: code |= 2; diff -= step; delta += step
        step >>= 1
        if diff >= step: code |= 1; delta += step
        pred = pred - delta if code & 8 else pred + delta
        pred = -32768 if pred < -32768 else 32767 if pred > 32767 else pred
        idx += INDEX[code & 7]
        idx = 0 if idx < 0 else 88 if idx > 88 else idx
        nib.append(code)
        sig += s * s; err += (s - pred) * (s - pred)
    if err and 10 * math.log10(max(sig, 1) / err) < MIN_SNR:
        return gzip.compress(pcm, 9, mtime=0)
    if len(nib) % 2: nib.append(0)
    out += bytes(nib[i] | (nib[i + 1] << 4) for i in range(0, len(nib), 2))
    return bytes(out)


def texture(path: str, names: set) -> bytes:
    from PIL import Image  # Only needed when a texture actually needs repacking.
    raw = open(path, "rb").read()
    name = os.path.basename(path)
    im = Image.open(io.BytesIO(raw))
    palette = name.endswith("_albedo.png") and name[: -len("_albedo.png")] + "_normal.png" not in names
    if palette or im.mode not in ("RGB", "L") or max(im.size) <= 64:
        return raw
    if max(im.size) > 1024:
        im = im.resize((min(im.size[0], 1024), min(im.size[1], 1024)), Image.LANCZOS)
    buf = io.BytesIO()
    im.convert("RGB").save(buf, "JPEG", quality=95 if name.endswith("_normal.png") else 90, optimize=True)
    return buf.getvalue() if buf.tell() < len(raw) else raw


def main(src: str, dst: str):
    os.makedirs(dst, exist_ok=True)
    names = set(os.listdir(src))
    for stale in set(os.listdir(dst)) - names:
        os.remove(os.path.join(dst, stale))
    done = 0
    for name in sorted(names):
        s, d = os.path.join(src, name), os.path.join(dst, name)
        if os.path.exists(d) and os.path.getmtime(d) >= os.path.getmtime(s):
            continue
        if name.endswith(".png"): data = texture(s, names)
        elif name.endswith(".pcm"): data = adpcm(open(s, "rb").read())
        elif name.endswith(".mesh"): data = gzip.compress(open(s, "rb").read(), 9, mtime=0)
        else:
            shutil.copyfile(s, d); done += 1; continue
        with open(d, "wb") as f: f.write(data)
        done += 1
    print(f"pack_assets: {done} packed, {len(names) - done} up to date")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
