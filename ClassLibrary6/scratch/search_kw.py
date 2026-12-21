with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs", "r", encoding="utf-8") as f:
    text = f.read()

keywords = ["InitStyles", "SetHandPlacement", "aimbotLockedPoint", "groundPoint.y", "Vector3 rAir ="]
for kw in keywords:
    pos = text.find(kw)
    print(f"{kw}: found at {pos}")
