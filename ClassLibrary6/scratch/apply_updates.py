import re

plugin_path = r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\plugin.cs"
with open(plugin_path, "r", encoding="utf-8") as f:
    code = f.read()

# Normalize newlines for reliable replacement
code = code.replace("\r\n", "\n")

# 1. Restore static variables
static_target = """\t\tprivate void InitStyles()
\t\t{
\t\t\tif (stylesOk) return;
\t\t\tstylesOk = true;
\t\t\tstTitle   = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
\t\t\tstLabel   = new GUIStyle(GUI.skin.label) { fontSize = 11, normal   = { textColor = new Color(0.85f, 0.85f, 0.85f) } };
\t\t\tstValue   = new GUIStyle(GUI.skin.label) { fontSize = 10, alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(0.7f, 0.85f, 1f) } };
\t\t\tstStatus  = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
\t\t\tstSection = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold };
\t\t\tstBox     = new GUIStyle(GUI.skin.box)   { margin  = new RectOffset(0, 0, 2, 2) };
\t\tpublic static float targetedBranchLaunchAngle = 0.50f;"""

static_replacement = """\t\tprivate void InitStyles()
\t\t{
\t\t\tif (stylesOk) return;
\t\t\tstylesOk = true;
\t\t\tstTitle   = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
\t\t\tstLabel   = new GUIStyle(GUI.skin.label) { fontSize = 11, normal   = { textColor = new Color(0.85f, 0.85f, 0.85f) } };
\t\t\tstValue   = new GUIStyle(GUI.skin.label) { fontSize = 10, alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(0.7f, 0.85f, 1f) } };
\t\t\tstStatus  = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
\t\t\tstSection = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold };
\t\t\tstBox     = new GUIStyle(GUI.skin.box)   { margin  = new RectOffset(0, 0, 2, 2) };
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
\t\tpublic static float targetedBranchLaunchAngle = 0.50f;"""

if static_target in code:
    code = code.replace(static_target, static_replacement)
    print("Static variables restored.")
else:
    print("WARNING: static_target not found!")

# 2. SetHandPlacement: bypass bodyCenter pushout during isGroundRunning
body_target = """\t\t\t// Body & Torso Protection: only push out when hands are up near chest/head, NOT when reaching down to ground
\t\t\tVector3 bodyCenter = head.position - head.up * (0.26f * scale);
\t\t\tVector3 toHandBody = worldPos - bodyCenter;
\t\t\tif (worldPos.y > bodyCenter.y - (0.18f * scale))
\t\t\t{
\t\t\t\tVector3 toHandBodyHoriz = Vector3.ProjectOnPlane(toHandBody, head.up);
\t\t\t\tfloat minBodyDist = 0.26f * scale;
\t\t\t\tif (toHandBodyHoriz.magnitude < minBodyDist)
\t\t\t\t{
\t\t\t\t\tVector3 pushDir = toHandBodyHoriz.sqrMagnitude > 0.001f ? toHandBodyHoriz.normalized : (isRight ? head.right : -head.right);
\t\t\t\t\tworldPos = bodyCenter + pushDir * minBodyDist + Vector3.Project(toHandBody, head.up);
\t\t\t\t}
\t\t\t}"""

body_replacement = """\t\t\t// Body & Torso Protection: only push out when hands are up near chest/head, NOT when running on ground
\t\t\tif (!isGroundRunning)
\t\t\t{
\t\t\t\tVector3 bodyCenter = head.position - head.up * (0.26f * scale);
\t\t\t\tVector3 toHandBody = worldPos - bodyCenter;
\t\t\t\tif (worldPos.y > bodyCenter.y - (0.18f * scale))
\t\t\t\t{
\t\t\t\t\tVector3 toHandBodyHoriz = Vector3.ProjectOnPlane(toHandBody, head.up);
\t\t\t\t\tfloat minBodyDist = 0.26f * scale;
\t\t\t\t\tif (toHandBodyHoriz.magnitude < minBodyDist)
\t\t\t\t\t{
\t\t\t\t\t\tVector3 pushDir = toHandBodyHoriz.sqrMagnitude > 0.001f ? toHandBodyHoriz.normalized : (isRight ? head.right : -head.right);
\t\t\t\t\t\tworldPos = bodyCenter + pushDir * minBodyDist + Vector3.Project(toHandBody, head.up);
\t\t\t\t\t}
\t\t\t\t}
\t\t\t}"""

if body_target in code:
    code = code.replace(body_target, body_replacement)
    print("Body protection gated with !isGroundRunning.")
else:
    print("WARNING: body_target not found!")

# 3. AutoBranch start: reset isGroundRunning = false
scale_target = """\t\t\t\tRigidbody rb = GTPlayer.Instance.GetComponent<Rigidbody>();
\t\t\t\tif (rb == null) return;
\t\t\t\tfloat scale = GTPlayer.Instance.scale;"""

scale_replacement = """\t\t\t\tRigidbody rb = GTPlayer.Instance.GetComponent<Rigidbody>();
\t\t\t\tif (rb == null) return;
\t\t\t\tfloat scale = GTPlayer.Instance.scale;
\t\t\t\tisGroundRunning = false;"""

if scale_target in code:
    code = code.replace(scale_target, scale_replacement)
    print("Reset isGroundRunning at start of AutoBranch.")
else:
    print("WARNING: scale_target not found!")

# 4. Ground Locomotion: Right hand in front pulling in horizontally; Left hand going behind horizontally and downwards hitting ground
ground_target = """\t\t\t\t\ttargetedNextBranch = Vector3.zero;

\t\t\t\t\tVector3 slopeDir = Vector3.ProjectOnPlane(fwd, groundNormal).normalized;
\t\t\t\t\tfloat palmContactY = groundPoint.y + 0.015f * scale;

\t\t\t\t\tcurrentLocomotionState = "Synced Piston-BackPush Ground Run";

\t\t\t\t\tgroundStrokeTimer += Time.deltaTime * (5.5f * armSpeed);
\t\t\t\t\tfloat cycle = groundStrokeTimer % 1.0f;

\t\t\t\t\t// Alternating footstep audio on synced drive transitions
\t\t\t\t\tint currentStep = (int)(groundStrokeTimer * 2f);
\t\t\t\t\tif (currentStep != lastGroundStepCycle)
\t\t\t\t\t{
\t\t\t\t\t\tlastGroundStepCycle = currentStep;
\t\t\t\t\t\tPlayHandTap(currentStep % 2 == 0, 0);
\t\t\t\t\t}

\t\t\t\t\t// ── HORIZONTAL GROUND RUNNING: HANDS MOVE HORIZONTALLY ALONG TERRAIN (NO VERTICAL PLUNGE) ──
\t\t\t\t\tcurrentLocomotionState = "Horizontal Contour Ground Run";

\t\t\t\t\tVector3 rGroundCenter = headPos + right * (0.16f * scale);
\t\t\t\t\trGroundCenter.y = palmContactY;
\t\t\t\t\tVector3 lGroundCenter = headPos - right * (0.16f * scale);
\t\t\t\t\tlGroundCenter.y = palmContactY;

\t\t\t\t\tfloat horizSweepDist = 0.44f * scale;

\t\t\t\t\t// Right hand: drives horizontally backward along slopeDir in phase 1, glides horizontally forward in phase 2
\t\t\t\t\tVector3 rPos;
\t\t\t\t\tif (cycle < 0.5f)
\t\t\t\t\t{
\t\t\t\t\t\tfloat tDrive = cycle / 0.5f;
\t\t\t\t\t\trPos = Vector3.Lerp(rGroundCenter + slopeDir * horizSweepDist, rGroundCenter - slopeDir * horizSweepDist, Mathf.SmoothStep(0f, 1f, tDrive));
\t\t\t\t\t}
\t\t\t\t\telse
\t\t\t\t\t{
\t\t\t\t\t\tfloat tRecover = (cycle - 0.5f) / 0.5f;
\t\t\t\t\t\trPos = Vector3.Lerp(rGroundCenter - slopeDir * horizSweepDist, rGroundCenter + slopeDir * horizSweepDist, Mathf.SmoothStep(0f, 1f, tRecover));
\t\t\t\t\t}
\t\t\t\t\trPos += right * (Mathf.Sin(cycle * Mathf.PI * 2f) * 0.035f * scale);
\t\t\t\t\trPos.y = palmContactY;

\t\t\t\t\t// Left hand: strictly 180 degrees out-of-phase horizontal sweep along terrain plane
\t\t\t\t\tfloat lCycle = (cycle + 0.5f) % 1.0f;
\t\t\t\t\tVector3 lPos;
\t\t\t\t\tif (lCycle < 0.5f)
\t\t\t\t\t{
\t\t\t\t\t\tfloat tDriveL = lCycle / 0.5f;
\t\t\t\t\t\tlPos = Vector3.Lerp(lGroundCenter + slopeDir * horizSweepDist, lGroundCenter - slopeDir * horizSweepDist, Mathf.SmoothStep(0f, 1f, tDriveL));
\t\t\t\t\t}
\t\t\t\t\telse
\t\t\t\t\t{
\t\t\t\t\t\tfloat tRecoverL = (lCycle - 0.5f) / 0.5f;
\t\t\t\t\t\tlPos = Vector3.Lerp(lGroundCenter - slopeDir * horizSweepDist, lGroundCenter + slopeDir * horizSweepDist, Mathf.SmoothStep(0f, 1f, tRecoverL));
\t\t\t\t\t}
\t\t\t\t\tlPos -= right * (Mathf.Sin(lCycle * Mathf.PI * 2f) * 0.035f * scale);
\t\t\t\t\tlPos.y = palmContactY;

\t\t\t\t\tQuaternion rRot = Quaternion.LookRotation(fwd, groundNormal);
\t\t\t\t\tQuaternion lRot = Quaternion.LookRotation(fwd, groundNormal);

\t\t\t\t\t// Keep monkey low and glued as close to the ground as possible
\t\t\t\t\tVector3 targetGroundVel = slopeDir * Mathf.Min(groundSpeed, 6.4f);
\t\t\t\t\tif (slopeDir.y > 0.02f)
\t\t\t\t\t{
\t\t\t\t\t\ttargetGroundVel.y = groundSpeed * slopeDir.y * 0.55f;
\t\t\t\t\t}
\t\t\t\t\telse
\t\t\t\t\t{
\t\t\t\t\t\ttargetGroundVel.y = -1.4f; // Firm ground adhesion to prevent unwanted air hops
\t\t\t\t\t}
\t\t\t\t\trb.velocity = Vector3.Lerp(rb.velocity, targetGroundVel, Time.deltaTime * 22.0f);
\t\t\t\t\tif (rb.velocity.magnitude > 6.5f)
\t\t\t\t\t{
\t\t\t\t\t\trb.velocity = rb.velocity.normalized * 6.5f;
\t\t\t\t\t}

\t\t\t\t\tSetHandPlacement(true, rPos, rRot, 1.45f);
\t\t\t\t\tSetHandPlacement(false, lPos, lRot, 1.45f);
\t\t\t\t\treturn;"""

ground_replacement = """\t\t\t\t\ttargetedNextBranch = Vector3.zero;

\t\t\t\t\tVector3 horizFwd = Vector3.ProjectOnPlane(fwd, Vector3.up).normalized;
\t\t\t\t\tif (horizFwd.sqrMagnitude < 0.01f) horizFwd = head.forward;

\t\t\t\t\tVector3 slopeDir = Vector3.ProjectOnPlane(fwd, groundNormal).normalized;
\t\t\t\t\tif (slopeDir.sqrMagnitude < 0.01f) slopeDir = horizFwd;

\t\t\t\t\tVector3 groundRight = Vector3.Cross(groundNormal, slopeDir).normalized;
\t\t\t\t\tif (Vector3.Dot(groundRight, head.right) < 0f) groundRight = -groundRight;

\t\t\t\t\tfloat palmContactY = groundPoint.y + 0.015f * scale;

\t\t\t\t\t// ── ACTUAL GROUND RUN (HORIZONTAL PULL-IN & DOWNWARD BACK HIT) ──
\t\t\t\t\t// Right hand: in front of monkey, pulls in horizontally (NOT downwards)
\t\t\t\t\t// Left hand: goes behind monkey horizontally and downwards so it hits the ground
\t\t\t\t\tcurrentLocomotionState = "Active Ground Run";
\t\t\t\t\tisGroundRunning = true;

\t\t\t\t\tgroundStrokeTimer += Time.deltaTime * (5.2f * armSpeed);
\t\t\t\t\tfloat cycle = groundStrokeTimer % 1.0f;

\t\t\t\t\tint currentStep = (int)groundStrokeTimer;
\t\t\t\t\tif (currentStep != lastGroundStepCycle)
\t\t\t\t\t{
\t\t\t\t\t\tlastGroundStepCycle = currentStep;
\t\t\t\t\t\tPlayHandTap(false, 0, 0.20f);
\t\t\t\t\t}

\t\t\t\t\t// 1. Right Hand: in front of monkey, pulls in horizontally (NOT downwards)
\t\t\t\t\tfloat rLevelY = headPos.y - (0.24f * scale);
\t\t\t\t\tVector3 rFront = headPos + slopeDir * (0.42f * scale) + groundRight * (0.10f * scale);
\t\t\t\t\trFront.y = rLevelY;
\t\t\t\t\tVector3 rBack = headPos + slopeDir * (0.06f * scale) + groundRight * (0.08f * scale);
\t\t\t\t\trBack.y = rLevelY;

\t\t\t\t\tVector3 rPos;
\t\t\t\t\tif (cycle < 0.50f)
\t\t\t\t\t{
\t\t\t\t\t\tfloat tPull = cycle / 0.50f;
\t\t\t\t\t\trPos = Vector3.Lerp(rFront, rBack, Mathf.SmoothStep(0f, 1f, tPull));
\t\t\t\t\t}
\t\t\t\t\telse
\t\t\t\t\t{
\t\t\t\t\t\tfloat tOut = (cycle - 0.50f) / 0.50f;
\t\t\t\t\t\trPos = Vector3.Lerp(rBack, rFront, Mathf.SmoothStep(0f, 1f, tOut));
\t\t\t\t\t}
\t\t\t\t\trPos.y = rLevelY; // Strictly horizontal, never downwards

\t\t\t\t\t// 2. Left Hand: goes behind horizontally and downwards so it hits the ground
\t\t\t\t\tVector3 lFront = headPos + slopeDir * (0.08f * scale) - groundRight * (0.12f * scale);
\t\t\t\t\tlFront.y = headPos.y - (0.24f * scale);
\t\t\t\t\tVector3 lBack = headPos - slopeDir * (0.38f * scale) - groundRight * (0.14f * scale);
\t\t\t\t\tlBack.y = palmContactY; // Hits the ground!

\t\t\t\t\tVector3 lPos;
\t\t\t\t\tif (cycle < 0.50f)
\t\t\t\t\t{
\t\t\t\t\t\tfloat tDrive = cycle / 0.50f;
\t\t\t\t\t\tfloat easeDrive = Mathf.SmoothStep(0f, 1f, tDrive);
\t\t\t\t\t\tlPos = Vector3.Lerp(lFront, lBack, easeDrive);
\t\t\t\t\t\tlPos.y = Mathf.Lerp(lFront.y, palmContactY, easeDrive);
\t\t\t\t\t}
\t\t\t\t\telse
\t\t\t\t\t{
\t\t\t\t\t\tfloat tRec = (cycle - 0.50f) / 0.50f;
\t\t\t\t\t\tfloat easeRec = Mathf.SmoothStep(0f, 1f, tRec);
\t\t\t\t\t\tlPos = Vector3.Lerp(lBack, lFront, easeRec);
\t\t\t\t\t\tlPos.y = Mathf.Lerp(palmContactY, lFront.y, easeRec);
\t\t\t\t\t}

\t\t\t\t\tQuaternion rRot = Quaternion.LookRotation(slopeDir, Vector3.up);
\t\t\t\t\tQuaternion lRot = Quaternion.LookRotation(slopeDir, groundNormal);

\t\t\t\t\tVector3 targetGroundVel = slopeDir * Mathf.Min(groundSpeed, 6.4f) + Vector3.down * 1.5f;
\t\t\t\t\trb.velocity = Vector3.Lerp(rb.velocity, targetGroundVel, Time.deltaTime * 24.0f);
\t\t\t\t\tif (rb.velocity.magnitude > 6.5f)
\t\t\t\t\t{
\t\t\t\t\t\trb.velocity = rb.velocity.normalized * 6.5f;
\t\t\t\t\t}

\t\t\t\t\tSetHandPlacement(true, rPos, rRot, 1.45f);
\t\t\t\t\tSetHandPlacement(false, lPos, lRot, 1.45f);
\t\t\t\t\treturn;"""

if ground_target in code:
    code = code.replace(ground_target, ground_replacement)
    print("Ground locomotion replaced with horizontal right hand pull-in and downward left hand hit.")
else:
    print("WARNING: ground_target not found!")

# 5. Airborne Locomotion: ZERO FROZEN IDLE, ALWAYS ACTIVE
air_target = """\t\t\t\t\t// Trailing arm ALWAYS rests to the side and does not move:
\t\t\t\t\tVector3 trailHand = headPos + (reachRight ? -right : right) * (0.26f * scale) - up * (0.38f * scale) + fwd * (0.02f * scale);
\t\t\t\t\tQuaternion trailRot = Quaternion.LookRotation(fwd, up);

\t\t\t\t\t// Lead arm: continuous, natural preparatory reach throughout flight so arm motion is always visible!
\t\t\t\t\tVector3 leadRest = headPos + (reachRight ? right : -right) * (0.26f * scale) - up * (0.36f * scale) + fwd * (0.04f * scale);
\t\t\t\t\tVector3 branchTargetPoint = catchPoint - surfaceNorm * 0.012f;

\t\t\t\t\t// Smooth continuous approach curve mapped from 4.2m down to wood contact
\t\t\t\t\tfloat tApproach = Mathf.Clamp01(1.0f - (distToCatch / (4.2f * scale)));
\t\t\t\t\tfloat smoothApproach = Mathf.SmoothStep(0f, 1f, tApproach);
\t\t\t\t\tVector3 leadHand = Vector3.Lerp(leadRest, branchTargetPoint, smoothApproach);
\t\t\t\t\t// Organic parabolic lift during approach arc so movement is living and clear
\t\t\t\t\tfloat flightArc = Mathf.Sin(smoothApproach * Mathf.PI) * (0.07f * scale);
\t\t\t\t\tleadHand += Vector3.up * flightArc;

\t\t\t\t\tQuaternion leadRot = Quaternion.Slerp(Quaternion.LookRotation(fwd, up), Quaternion.LookRotation(horizDir, surfaceNorm), smoothApproach);

\t\t\t\t\tSetHandPlacement(reachRight, leadHand, leadRot, 1.45f);
\t\t\t\t\tSetHandPlacement(!reachRight, trailHand, trailRot, 0.85f);
\t\t\t\t}
\t\t\t\telse
\t\t\t\t{
\t\t\t\t\t// Generic airborne ready pose: arms rest naturally to the side
\t\t\t\t\tVector3 rAir = headPos + right * (0.26f * scale) - up * (0.38f * scale) + fwd * (0.02f * scale);
\t\t\t\t\tVector3 lAir = headPos - right * (0.26f * scale) - up * (0.38f * scale) + fwd * (0.02f * scale);
\t\t\t\t\tSetHandPlacement(true, rAir, Quaternion.LookRotation(fwd, up), 0.85f);
\t\t\t\t\tSetHandPlacement(false, lAir, Quaternion.LookRotation(fwd, up), 0.85f);
\t\t\t\t}"""

air_replacement = """\t\t\t\t\t// ── ALWAYS-ACTIVE AIRBORNE KINEMATICS (ZERO FROZEN IDLE) ──
\t\t\t\t\t// Both controller transforms continuously pump and swim through the air in active alternating cadence
\t\t\t\t\tfloat airFreq = 4.2f * armSpeed;
\t\t\t\t\tfloat rAirCycle = Time.time * airFreq;
\t\t\t\t\tfloat lAirCycle = rAirCycle + Mathf.PI; // 180 deg out-of-phase

\t\t\t\t\tVector3 flightDir = (rb != null && rb.velocity.sqrMagnitude > 1.2f) ? Vector3.Lerp(fwd, rb.velocity.normalized, 0.40f).normalized : fwd;

\t\t\t\t\t// Dynamic undulating reach & lift
\t\t\t\t\tfloat rStroke = Mathf.Sin(rAirCycle) * (0.16f * scale);
\t\t\t\t\tfloat rLift = Mathf.Cos(rAirCycle) * (0.07f * scale);
\t\t\t\t\tVector3 rAirActive = headPos + right * (0.18f * scale) + flightDir * (0.16f * scale + rStroke) - up * (0.26f * scale - rLift);

\t\t\t\t\tfloat lStroke = Mathf.Sin(lAirCycle) * (0.16f * scale);
\t\t\t\t\tfloat lLift = Mathf.Cos(lAirCycle) * (0.07f * scale);
\t\t\t\t\tVector3 lAirActive = headPos - right * (0.18f * scale) + flightDir * (0.16f * scale + lStroke) - up * (0.26f * scale - lLift);

\t\t\t\t\tQuaternion rAirRot = Quaternion.LookRotation(flightDir + right * (Mathf.Sin(rAirCycle) * 0.15f), up);
\t\t\t\t\tQuaternion lAirRot = Quaternion.LookRotation(flightDir - right * (Mathf.Sin(lAirCycle) * 0.15f), up);

\t\t\t\t\t// Lead arm: smoothly reaches for the branch while trailing arm stays in active flight motion (never static!)
\t\t\t\t\tVector3 branchTargetPoint = catchPoint - surfaceNorm * 0.012f;
\t\t\t\t\tfloat tApproach = Mathf.Clamp01(1.0f - (distToCatch / (4.2f * scale)));
\t\t\t\t\tfloat smoothApproach = Mathf.SmoothStep(0f, 1f, tApproach);
\t\t\t\t\tfloat flightArc = Mathf.Sin(smoothApproach * Mathf.PI) * (0.07f * scale);

\t\t\t\t\tVector3 leadHand = Vector3.Lerp(reachRight ? rAirActive : lAirActive, branchTargetPoint, smoothApproach) + Vector3.up * flightArc;
\t\t\t\t\tQuaternion leadRot = Quaternion.Slerp(reachRight ? rAirRot : lAirRot, Quaternion.LookRotation(horizDir, surfaceNorm), smoothApproach);
\t\t\t\t\tVector3 trailHand = reachRight ? lAirActive : rAirActive;
\t\t\t\t\tQuaternion trailRot = reachRight ? lAirRot : rAirRot;

\t\t\t\t\tSetHandPlacement(reachRight, leadHand, leadRot, 1.45f);
\t\t\t\t\tSetHandPlacement(!reachRight, trailHand, trailRot, 1.15f);
\t\t\t\t}
\t\t\t\telse
\t\t\t\t{
\t\t\t\t\t// Generic airborne flight stride: both arms actively swim/pump in alternating 180° cadence (NEVER frozen!)
\t\t\t\t\tfloat airFreq = 4.2f * armSpeed;
\t\t\t\t\tfloat rAirCycle = Time.time * airFreq;
\t\t\t\t\tfloat lAirCycle = rAirCycle + Mathf.PI;

\t\t\t\t\tVector3 flightDir = (rb != null && rb.velocity.sqrMagnitude > 1.2f) ? Vector3.Lerp(fwd, rb.velocity.normalized, 0.40f).normalized : fwd;

\t\t\t\t\tfloat rStroke = Mathf.Sin(rAirCycle) * (0.16f * scale);
\t\t\t\t\tfloat rLift = Mathf.Cos(rAirCycle) * (0.07f * scale);
\t\t\t\t\tVector3 rAirActive = headPos + right * (0.18f * scale) + flightDir * (0.16f * scale + rStroke) - up * (0.26f * scale - rLift);

\t\t\t\t\tfloat lStroke = Mathf.Sin(lAirCycle) * (0.16f * scale);
\t\t\t\t\tfloat lLift = Mathf.Cos(lAirCycle) * (0.07f * scale);
\t\t\t\t\tVector3 lAirActive = headPos - right * (0.18f * scale) + flightDir * (0.16f * scale + lStroke) - up * (0.26f * scale - lLift);

\t\t\t\t\tQuaternion rAirRot = Quaternion.LookRotation(flightDir + right * (Mathf.Sin(rAirCycle) * 0.15f), up);
\t\t\t\t\tQuaternion lAirRot = Quaternion.LookRotation(flightDir - right * (Mathf.Sin(lAirCycle) * 0.15f), up);

\t\t\t\t\tSetHandPlacement(true, rAirActive, rAirRot, 1.15f);
\t\t\t\t\tSetHandPlacement(false, lAirActive, lAirRot, 1.15f);
\t\t\t\t}"""

if air_target in code:
    code = code.replace(air_target, air_replacement)
    print("Airborne locomotion replaced with always-active alternating kinematics.")
else:
    print("WARNING: air_target not found!")

# Write back with CRLF
with open(plugin_path, "w", encoding="utf-8") as f:
    f.write(code.replace("\n", "\r\n"))

print("plugin.cs updated successfully.")
