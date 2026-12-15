"""Cut SCP-789-J's lid off its mesh so it can flap: python split_789_lid.py <assets dir>
Writes scp789j.mesh (the rest) and scp789j_lid.mesh (still in place, shut), and prints the hinge and yaw for Scp789J.cs. Run once, on convert_789.py's output."""
import os, shutil, struct, sys
import numpy as np
D = sys.argv[1]; b = open(os.path.join(D, "scp789j.mesh"), "rb").read(); n, m = struct.unpack("<ii", b[:8])
A = [np.frombuffer(b, "<f4", n * k, 8 + 4 * n * o).reshape(-1, k) for k, o in ((3, 0), (3, 3), (2, 6))]; I = np.frombuffer(b, "<i4", m, 8 + n * 32).reshape(-1, 3); P = A[0]
isl = (P[I][:, :, 1].min(1) > .515) & (P[I][:, :, 1].max(1) < .545) & (P[I][:, :, 2].min(1) > -.14)
assert isl.sum() == 80, isl.sum()
tank = P[P[:, 1] > .88]; c = tank[:, [0, 2]].mean(0)                # which way the toilet faces: across the tank's long side
w, v = np.linalg.eigh(np.cov((tank[:, [0, 2]] - c).T)); side = v[:, 1]; front = np.array([-side[1], side[0]])
L = P[np.unique(I[isl])]; lc = (L[:, [0, 2]].min(0) + L[:, [0, 2]].max(0)) / 2
if front @ (lc - c) < 0: front = -front
yaw = np.arctan2(front[0], front[1]); d = (L[:, [0, 2]]) @ front; s = L[:, [0, 2]] @ np.array([front[1], -front[0]])
h = front * (d.min() + .012) + np.array([front[1], -front[0]]) * (s.min() + s.max()) / 2; hinge = np.array([h[0], L[:, 1].min(), h[1]])
def write(name, tris):
    u, inv = np.unique(tris, return_inverse=True)
    with open(os.path.join(D, name + ".mesh"), "wb") as fh:
        fh.write(struct.pack("<ii", len(u), tris.size))
        for a in A: fh.write(a[u].astype("<f4").tobytes())
        fh.write(inv.reshape(-1).astype("<i4").tobytes())
write("scp789j_lid", I[isl]); write("scp789j", I[~isl])
for t in ("albedo", "normal"): shutil.copy(os.path.join(D, f"scp789j_{t}.png"), os.path.join(D, f"scp789j_lid_{t}.png"))
print("hinge", hinge.round(4), "yaw", np.degrees(yaw).round(2), "length", np.ptp(d).round(3), "width", np.ptp(s).round(3))
