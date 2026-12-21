import sys
sys.stdout.reconfigure(encoding='utf-8')
with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs", "r", encoding="utf-8") as f:
    text = f.read()

s_air = text.find('// 4. AIRBORNE BRANCH GAZE CATCHING')
s_idle = text.find('currentLocomotionState = "Idle";', s_air)
print("=== Airborne Start ===")
print(text[s_air:s_air+500])
print("=== Airborne End ===")
print(text[s_idle-600:s_idle])
