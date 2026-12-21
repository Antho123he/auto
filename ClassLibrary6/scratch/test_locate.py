with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs", "r", encoding="utf-8") as f:
    text = f.read()

# 1. Body block
idx_body = text.find("// Body & Torso Protection:")
end_body = text.find("if (isRight)", idx_body)
print("Body block length:", end_body - idx_body)

# 2. Ground block
idx_ground_on = text.find("if (onGround)")
start_ground = text.find("targetedNextBranch = Vector3.zero;", idx_ground_on)
end_ground_marker = text.find("// \u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550\u2550", start_ground)
end_ground = text.rfind("return;", start_ground, end_ground_marker) + len("return;")
print("Ground block length:", end_ground - start_ground)

# 3. Air block
start_air = text.find("// Trailing arm ALWAYS rests to the side and does not move:")
end_air_marker = text.find("SetHandPlacement(false, lAir, Quaternion.LookRotation(fwd, up), 0.85f);", start_air)
end_air = text.find("}", end_air_marker) + 1
print("Air block length:", end_air - start_air)
