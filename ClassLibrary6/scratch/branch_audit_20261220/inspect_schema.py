"""Peek at the mocap JSON schema in one pass without loading 44 MB files twice."""
import json, os, sys, itertools

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ANIM = os.path.join(ROOT, "animations from player")


def shape(o, depth=0, key=""):
    pad = "  " * depth
    if isinstance(o, dict):
        keys = list(o.keys())
        print(f"{pad}{key}: dict({len(keys)}) keys={keys[:14]}")
        if depth < 3:
            for k in keys[:14]:
                shape(o[k], depth + 1, k)
    elif isinstance(o, list):
        print(f"{pad}{key}: list({len(o)})")
        if o and depth < 3:
            shape(o[0], depth + 1, key + "[0]")
            if len(o) > 1:
                shape(o[-1], depth + 1, key + "[-1]")
    else:
        s = repr(o)
        print(f"{pad}{key}: {type(o).__name__} = {s[:70]}")


for name in ["clip_alex_plat_tech_branching.json", "clip_videoplayback_tech_branching.json",
             "clip_dc_branching_yoshi.json", "rec_human_branching_20260923_180248.json",
             "screenshot_contact_analysis.json"]:
    p = os.path.join(ANIM, name)
    print("=" * 20, name, os.path.getsize(p))
    with open(p, "r", encoding="utf-8") as f:
        d = json.load(f)
    shape(d, 0, "root")
    if isinstance(d, dict) and "frames" in d or (isinstance(d, dict) and "samples" in d):
        pass
    print()

# BranchMocapDatabase.json: peek via chunk read (83 MB)
p = os.path.join(ROOT, "BranchMocapDatabase.json")
print("=" * 20, "BranchMocapDatabase.json", os.path.getsize(p))
with open(p, "r", encoding="utf-8") as f:
    head = f.read(3000)
print(head[:3000])
