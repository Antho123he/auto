import glob, os, sys
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "animations from player"))
for p in sorted(glob.glob("*.json")):
    n = 0
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 22), b""):
            n += chunk.count(b'"TimeOffset"')
    print(f"{n:7d} frames  {os.path.getsize(p)/1e6:7.2f} MB  {p}")
