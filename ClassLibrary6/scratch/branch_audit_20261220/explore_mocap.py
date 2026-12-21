import json, os, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
ANIM = os.path.join(ROOT, "animations from player")


def load(name):
    with open(os.path.join(ANIM, name), "r", encoding="utf-8") as f:
        d = json.load(f)
    fr = d["Frames"]
    n = len(fr)
    t = np.array([x["TimeOffset"] for x in fr], dtype=float)
    def vec(k):
        return np.array([[x[k]["x"], x[k]["y"], x[k]["z"]] for x in fr], dtype=float)
    out = dict(t=t, head=vec("HeadPos"), look=vec("LookDir"), L=vec("LeftHandPos"), R=vec("RightHandPos"))
    for k in ("LeftTouchingWood", "RightTouchingWood"):
        if k in fr[0]:
            out[k] = np.array([bool(x[k]) for x in fr])
    for k in ("BranchDist", "TreeDist"):
        if k in fr[0]:
            out[k] = np.array([float(x[k]) for x in fr])
    if "Velocity" in fr[0]:
        out["vel"] = vec("Velocity")
    out["meta"] = d
    return out


def frame_local(look):
    up = np.array([0.0, 1.0, 0.0])
    f = look.copy(); f[:, 1] = 0.0
    nrm = np.linalg.norm(f, axis=1, keepdims=True)
    bad = nrm[:, 0] < 1e-3
    f = np.where(nrm > 1e-3, f / np.maximum(nrm, 1e-9), np.array([0, 0, 1.0]))
    f[bad] = np.array([0, 0, 1.0])
    r = np.cross(up, f)
    return f, r


def analyze(name, verbose=False):
    d = load(name)
    t, head, look = d["t"], d["head"], d["look"]
    n = len(t)
    dt = np.gradient(t); dt = np.maximum(dt, 1e-4)
    f, r = frame_local(look)
    print("=" * 90)
    print(name, "frames", n, "dur %.2f" % (t[-1] - t[0]), "fps", d["meta"].get("FPS"))
    for side in ("L", "R"):
        rel = d[side] - head
        loc = np.stack([np.einsum("ij,ij->i", rel, r), rel[:, 1], np.einsum("ij,ij->i", rel, f)], axis=1)
        wvel = np.linalg.norm(np.gradient(d[side], axis=0) / dt[:, None], axis=1)
        rvel = np.linalg.norm(np.gradient(rel, axis=0) / dt[:, None], axis=1)
        uz = np.gradient(loc[:, 2]) / dt
        reach = np.linalg.norm(rel, axis=1)
        flag = d.get("LeftTouchingWood" if side == "L" else "RightTouchingWood")
        if flag is not None and flag.any():
            print(f" {side}: flag True {flag.sum()}/{n}  | wood: wvel med {np.median(wvel[flag]):.2f} p90 {np.percentile(wvel[flag],90):.2f} uz med {np.median(uz[flag]):+.2f} | free: wvel med {np.median(wvel[~flag]):.2f} p90 {np.percentile(wvel[~flag],90):.2f} uz med {np.median(uz[~flag]):+.2f} p10 {np.percentile(uz[~flag],10):+.2f} p90 {np.percentile(uz[~flag],90):+.2f}")
        print(f" {side}: reach med {np.median(reach):.2f} p95 {np.percentile(reach,95):.2f} max {reach.max():.2f} | loc z med {np.median(loc[:,2]):+.2f} min {loc[:,2].min():+.2f} max {loc[:,2].max():+.2f} | y med {np.median(loc[:,1]):+.2f} [{loc[:,1].min():+.2f},{loc[:,1].max():+.2f}] | x med {np.median(loc[:,0]):+.2f} [{loc[:,0].min():+.2f},{loc[:,0].max():+.2f}]")
        print(f"      wvel med {np.median(wvel):.2f} p95 {np.percentile(wvel,95):.2f} | rvel med {np.median(rvel):.2f} p95 {np.percentile(rvel,95):.2f} | uz p10 {np.percentile(uz,10):+.2f} p50 {np.median(uz):+.2f} p90 {np.percentile(uz,90):+.2f}")
    hs = np.linalg.norm(np.gradient(head, axis=0) / dt[:, None], axis=1)
    print(f" head speed med {np.median(hs):.2f} p95 {np.percentile(hs,95):.2f} max {hs.max():.2f}")
    if verbose:
        step = max(1, n // 60)
        for i in range(0, n, step):
            relL = d["L"][i] - head[i]; relR = d["R"][i] - head[i]
            lL = np.array([relL @ r[i], relL[1], relL @ f[i]]); lR = np.array([relR @ r[i], relR[1], relR @ f[i]])
            fl = d.get("LeftTouchingWood"); fr_ = d.get("RightTouchingWood")
            fs = ""
            if fl is not None:
                fs = f" woodL={int(fl[i])} woodR={int(fr_[i])}"
            print(f"  t={t[i]:6.2f} L=({lL[0]:+.2f},{lL[1]:+.2f},{lL[2]:+.2f}) R=({lR[0]:+.2f},{lR[1]:+.2f},{lR[2]:+.2f}) hspd={hs[i]:4.1f}{fs}")


if __name__ == "__main__":
    for nm in sys.argv[1:]:
        analyze(nm, verbose=True)
