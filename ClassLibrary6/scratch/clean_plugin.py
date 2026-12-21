with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs", "rb") as f:
    data = f.read()

clean_text = data.replace(b"\r\n", b"\n").decode("utf-8")

target = 'stBox     = new GUIStyle(GUI.skin.box)   { margin  = new RectOffset(0, 0, 2, 2) };\n\n\t\tpublic static float targetedBranchLaunchAngle = 0.50f;'
replacement = '''stBox     = new GUIStyle(GUI.skin.box)   { margin  = new RectOffset(0, 0, 2, 2) };
\t\t}

\t\tpublic static Vector3 aimbotLockedPoint = Vector3.zero;
\t\tpublic static Vector3 aimbotLockedNormal = Vector3.up;
\t\tpublic static bool isAimbotLocked = false;
\t\tpublic static bool aimbotHandIsRight = true;
\t\tpublic static float aimbotSwingTimer = 0f;
\t\tpublic static float aimbotSwingDuration = 0.20f;
\t\tpublic static Vector3 lastSwungTarget = Vector3.zero;
\t\tpublic static float lastSwungTimestamp = 0f;
\t\tpublic static float wallStrokeTimer = 0f;
\t\tpublic static float groundStrokeTimer = 0f;
\t\tpublic static bool isGroundRunning = false;
\t\tpublic static bool isBranchSwinging = false;
\t\tpublic static float branchSwingStartTime = 0f;
\t\tpublic static Vector3 branchSwingContact = Vector3.zero;
\t\tpublic static Vector3 branchSwingPush = Vector3.up;
\t\tpublic static bool branchSwingHandRight = true;
\t\tpublic static bool lastBranchHandRight = false;
\t\tpublic static Vector3 wallStrokeAnchor = Vector3.zero;
\t\tpublic static int lastWallStrokeIndex = -1;
\t\tpublic static Vector3 targetedNextBranch = Vector3.zero;
\t\tpublic static float targetedBranchReqSpeed = 6.0f;
\t\tpublic static float targetedBranchLaunchAngle = 0.50f;'''

if target in clean_text:
    clean_text = clean_text.replace(target, replacement)
    print("Replaced static variables successfully!")
else:
    print("Still not matching target directly!")

with open(r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs", "wb") as f:
    f.write(clean_text.replace("\n", "\r\n").encode("utf-8"))
