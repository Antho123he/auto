with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs", "r", encoding="utf-8") as f:
    text = f.read()

print("Body center in text:", "Vector3 bodyCenter = head.position - head.up * (0.26f * scale);" in text)
print("rGroundCenter in text:", "Vector3 rGroundCenter = headPos + right * (0.16f * scale);" in text)
print("trailHand in text:", "Vector3 trailHand = headPos + (reachRight ? -right : right) * (0.26f * scale)" in text)
print("rAir in text:", "Vector3 rAir = headPos + right * (0.26f * scale)" in text)
