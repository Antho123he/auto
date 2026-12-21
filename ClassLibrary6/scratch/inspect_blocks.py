with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs", "r", encoding="utf-8") as f:
    text = f.read()

# 1. Body center block
idx = text.find("Vector3 bodyCenter = head.position - head.up * (0.26f * scale);")
print("--- Body Center Block ---")
print(repr(text[idx-50:idx+600]))

# 2. Ground block
idx = text.find("Vector3 rGroundCenter = headPos + right * (0.16f * scale);")
print("--- Ground Block ---")
print(repr(text[idx-200:idx+1200]))

# 3. Air block
idx = text.find("Vector3 trailHand = headPos + (reachRight ? -right : right) * (0.26f * scale)")
print("--- Air Block ---")
print(repr(text[idx-100:idx+1400]))
