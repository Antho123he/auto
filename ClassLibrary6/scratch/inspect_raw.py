with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs", "rb") as f:
    raw = f.read()

print("File size:", len(raw))
print("Sample raw:", repr(raw[11700:12000]))
