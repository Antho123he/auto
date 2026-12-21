import os

plugin_path = r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\Plugin.cs"

with open(plugin_path, "rb") as f:
    raw = f.read()

content = raw.decode("utf-8").replace("\r", "")

# 1. In CheckPhysicalBranchContact: add underfoot branch detection
idx_test = content.find("bool[] testHands = !lastBranchHandRight ?")
assert idx_test != -1, "testHands not found"
idx_plat = content.find("private static void CreatePlatformIfNeeded", idx_test)
assert idx_plat != -1, "CreatePlatformIfNeeded not found"

replace_contact_section = """bool[] testHands = !lastBranchHandRight ? new bool[] { true, false } : new bool[] { false, true };
\t\tfor (int i = 0; i < testHands.Length; i++)
\t\t{
\t\t\tbool isRight = testHands[i];
\t\t\tVector3 handPos = isRight ? smoothedRightHandPos : smoothedLeftHandPos;
\t\t\tif (handPos == Vector3.zero) handPos = GetRealControllerWorldPos(isRight);
\t\t\tif (handPos == Vector3.zero) continue;

\t\t\tVector3 shoulder = position + (isRight ? right : -right) * (0.18f * num) - head.up * (0.08f * num);
\t\t\tif (Vector3.Distance(shoulder, handPos) > armLimit) continue;

\t\t\tCollider[] cols = Physics.OverlapSphere(handPos, 0.085f * num, surfaceMask, QueryTriggerInteraction.Ignore);
\t\t\tforeach (Collider collider in cols)
\t\t\t{
\t\t\t\tif (collider == null || collider.isTrigger || IsPlayerCollider(collider)) continue;
\t\t\t\tVector3 closest = SafeClosestPoint(collider, handPos);
\t\t\t\tif (Vector3.Distance(handPos, closest) <= 0.085f * num && (IsBranchOrWood(collider) || IsNearKnownBranch(closest)))
\t\t\t\t{
\t\t\t\t\tif (Time.time - lastSwungTimestamp > 0.15f || Vector3.Distance(closest, lastSwungTarget) > 0.25f * num)
\t\t\t\t\t{
\t\t\t\t\t\tbranchContact = closest;
\t\t\t\t\t\tbranchNormal = (handPos - closest).normalized;
\t\t\t\t\t\tif (branchNormal.sqrMagnitude < 0.01f) branchNormal = Vector3.up;
\t\t\t\t\t\tuseRightHand = isRight;
\t\t\t\t\t\tisOverhead = branchContact.y > position.y - 0.15f * num;
\t\t\t\t\t\treturn true;
\t\t\t\t\t}
\t\t\t\t}
\t\t\t}
\t\t}

\t\t// 3. Standing or crouched on a branch limb (underfoot detection)
\t\t// Strictly within 0.40m of hips, upward horizontal branch surface (normal.y > 0.35), and player not jumping upward!
\t\tRigidbody playerRb = GTPlayer.Instance.GetComponent<Rigidbody>();
\t\tbool notJumpingUp = playerRb == null || playerRb.velocity.y < 0.8f;
\t\tif (notJumpingUp)
\t\t{
\t\t\tVector3 probeOrigin = position - Vector3.up * (0.35f * num);
\t\t\tif (Physics.Raycast(probeOrigin, Vector3.down, out var downHit, 0.40f * num, surfaceMask, QueryTriggerInteraction.Ignore)
\t\t\t\t&& downHit.collider != null && !downHit.collider.isTrigger && !IsPlayerCollider(downHit.collider)
\t\t\t\t&& downHit.normal.y > 0.35f && (IsBranchOrWood(downHit.collider) || IsNearKnownBranch(downHit.point, 2.5f)))
\t\t\t{
\t\t\t\tif (Time.time - lastSwungTimestamp > 0.15f || Vector3.Distance(downHit.point, lastSwungTarget) > 0.25f * num)
\t\t\t\t{
\t\t\t\t\tbranchContact = downHit.point;
\t\t\t\t\tbranchNormal = downHit.normal;
\t\t\t\t\tuseRightHand = !lastBranchHandRight;
\t\t\t\t\tisOverhead = false;
\t\t\t\t\treturn true;
\t\t\t\t}
\t\t\t}
\t\t}

\t\treturn false;
\t}

\t"""

content = content[:idx_test] + replace_contact_section + content[idx_plat:]

# 2. In AutoBranch(): remove phantom unstick velocity pushes
target_unstick = """\t\t\tstuckCheckTimer += Time.deltaTime;
\t\t\tif (stuckCheckTimer >= 0.12f)
\t\t\t{
\t\t\t\tstuckCheckTimer = 0f;
\t\t\t\t// Responsive Branch Unstick Animation: detects if player body or hands are stuck in close foliage/bark
\t\t\t\tbool isImpeded = (component.velocity.sqrMagnitude < 0.35f && lastPlayerPos != Vector3.zero && Vector3.Distance(position, lastPlayerPos) < 0.05f);
\t\t\t\tCollider[] nearStuckCols = Physics.OverlapSphere(position - up * (0.15f * scale), 0.52f * scale, num, QueryTriggerInteraction.Ignore);
\t\t\t\tCollider woodBlocker = null;
\t\t\t\tforeach (var c in nearStuckCols)
\t\t\t\t{
\t\t\t\t\tif (c != null && !c.isTrigger && !IsPlayerCollider(c) && (IsBranchOrWood(c) || IsNearKnownBranch(c.transform.position, 2.5f)))
\t\t\t\t\t{
\t\t\t\t\t\twoodBlocker = c;
\t\t\t\t\t\tbreak;
\t\t\t\t\t}
\t\t\t\t}

\t\t\t\tif (isImpeded && woodBlocker != null)
\t\t\t\t{
\t\t\t\t\tVector3 cp = SafeClosestPoint(woodBlocker, position);
\t\t\t\t\tVector3 pushDir = (position - cp).normalized;
\t\t\t\t\tif (pushDir.sqrMagnitude < 0.01f) pushDir = (forward + Vector3.up * 0.5f).normalized;
\t\t\t\t\t
\t\t\t\t\t// Reactive Unstick Animation: hands rapidly tuck and pop off the blocking limb
\t\t\t\t\tVector3 unstickHandR = position + right * (0.15f * scale) - up * (0.12f * scale) - pushDir * (0.18f * scale);
\t\t\t\t\tVector3 unstickHandL = position - right * (0.15f * scale) - up * (0.12f * scale) - pushDir * (0.18f * scale);
\t\t\t\t\tSetHandPlacement(true, unstickHandR, Quaternion.LookRotation(pushDir, Vector3.up), 0.85f);
\t\t\t\t\tSetHandPlacement(false, unstickHandL, Quaternion.LookRotation(pushDir, Vector3.up), 0.85f);
\t\t\t\t\tPlayHandTap(true, 0, 0.065f);
\t\t\t\t\tPlayHandTap(false, 0, 0.065f);

\t\t\t\t\tcomponent.velocity = pushDir * (branchSpeed * 0.85f) + Vector3.up * 1.5f;
\t\t\t\t\tClearGTPlayerStuckState();
\t\t\t\t\tcurrentLocomotionState = "Branch Unstick Pop";
\t\t\t\t}
\t\t\t\telse if (isImpeded && Physics.SphereCast(position, 0.35f * scale, forward, out var stuckHit, 0.65f * scale, num, QueryTriggerInteraction.Ignore) 
\t\t\t\t\t&& stuckHit.collider != null && !stuckHit.collider.transform.IsChildOf(GTPlayer.Instance.transform))
\t\t\t\t{
\t\t\t\t\tVector3 away = (stuckHit.normal + Vector3.up * 0.4f).normalized;
\t\t\t\t\tcomponent.velocity = away * (branchSpeed * 0.65f);
\t\t\t\t\tClearGTPlayerStuckState();
\t\t\t\t}
\t\t\t\tlastPlayerPos = position;
\t\t\t}"""

replace_unstick = """\t\t\tstuckCheckTimer += Time.deltaTime;
\t\t\tif (stuckCheckTimer >= 0.5f)
\t\t\t{
\t\t\t\tstuckCheckTimer = 0f;
\t\t\t\tClearGTPlayerStuckState();
\t\t\t\tlastPlayerPos = position;
\t\t\t}"""

assert content.count(target_unstick) == 1, f"target_unstick count is {content.count(target_unstick)}"
content = content.replace(target_unstick, replace_unstick, 1)

# 3. In isBranchSwinging: smooth realistic propulsion push during swing follow-through (no instant teleport velocity)
target_push = """\t\t\t\t\t\t// Apply propulsion impulse only during active physical push off wood
\t\t\t\t\t\tif (component != null && num5 >= 0.04f && num5 <= 0.48f)
\t\t\t\t\t\t{
\t\t\t\t\t\t\tfloat impulseFactor = Mathf.Sin(((num5 - 0.04f) / 0.44f) * MathF.PI);
\t\t\t\t\t\t\tif (num5 <= 0.15f)
\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\tcomponent.velocity = vector3;
\t\t\t\t\t\t\t}
\t\t\t\t\t\t\telse
\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\tcomponent.velocity = Vector3.Lerp(component.velocity, vector3, Time.deltaTime * (28f + 16f * impulseFactor));
\t\t\t\t\t\t\t}
\t\t\t\t\t\t}"""

replace_push = """\t\t\t\t\t\t// Apply propulsion impulse only during active physical push off wood
\t\t\t\t\t\tif (component != null && num5 >= 0.06f && num5 <= 0.50f)
\t\t\t\t\t\t{
\t\t\t\t\t\t\tfloat impulseFactor = Mathf.Sin(((num5 - 0.06f) / 0.44f) * MathF.PI);
\t\t\t\t\t\t\tcomponent.velocity = Vector3.Lerp(component.velocity, vector3, Time.deltaTime * (32f + 18f * impulseFactor));
\t\t\t\t\t\t}"""

assert content.count(target_push) == 1, f"target_push count is {content.count(target_push)}"
content = content.replace(target_push, replace_push, 1)

# 4. In Ground/Terrain section: Allow Ground-to-Tree Branch Launch even if Ground Sprinting toggle is OFF
target_ground = """\t\t\t// ── TERRAIN-MATCHING GROUND RUNNING ENGINE (VR VIEW TERRAIN LOOK-AHEAD) ──
\t\t\tVector3 gazeHoriz = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
\t\t\tif (gazeHoriz.sqrMagnitude < 0.01f) gazeHoriz = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

\t\t\tbool isGrounded = false;
\t\t\tVector3 groundPt = Vector3.zero;
\t\t\tVector3 groundNorm = Vector3.up;
\t\t\tCollider groundCol = null;

\t\t\tif (enableGround)"""

replace_ground = """\t\t\t// ── TERRAIN-MATCHING GROUND RUNNING ENGINE (VR VIEW TERRAIN LOOK-AHEAD) ──
\t\t\tVector3 gazeHoriz = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
\t\t\tif (gazeHoriz.sqrMagnitude < 0.01f) gazeHoriz = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

\t\t\t// Ground check for branch launching (allows jumping up into trees even if Ground Sprint is disabled)
\t\t\tbool isNearGroundFloor = Physics.Raycast(position - up * (0.25f * scale), Vector3.down, out var gFloorHit, 1.25f * scale, num, QueryTriggerInteraction.Ignore)
\t\t\t\t&& gFloorHit.collider != null && !IsPlayerCollider(gFloorHit.collider) && gFloorHit.normal.y > 0.35f;

\t\t\tif (isNearGroundFloor && enableBranches && targetedNextBranch != Vector3.zero && (forward.y > 0.15f || (targetedNextBranch - position).y > 1.1f * scale))
\t\t\t{
\t\t\t\tcurrentLocomotionState = "Ground-to-Tree Branch Launch";
\t\t\t\tVector3 launchVel = CalculateBallisticLaunchVelocity(position, targetedNextBranch, scale);
\t\t\t\tcomponent.velocity = Vector3.Lerp(component.velocity, launchVel, Time.deltaTime * 18f);

\t\t\t\tgroundStrokeTimer += Time.deltaTime * (6f * armSpeed);
\t\t\t\tfloat gCycleFloor = groundStrokeTimer % 1f;
\t\t\t\tBuildGroundStrokePose(true, gCycleFloor, transform, position, gazeHoriz, scale, 0.95f, num, out var rPosF, out var rRotF);
\t\t\t\tBuildGroundStrokePose(false, (gCycleFloor + 0.5f) % 1f, transform, position, gazeHoriz, scale, 0.95f, num, out var lPosF, out var lRotF);
\t\t\t\tSetHandPlacement(true, rPosF, rRotF, 0.95f);
\t\t\t\tSetHandPlacement(false, lPosF, lRotF, 0.95f);
\t\t\t\treturn;
\t\t\t}

\t\t\tbool isGrounded = false;
\t\t\tVector3 groundPt = Vector3.zero;
\t\t\tVector3 groundNorm = Vector3.up;
\t\t\tCollider groundCol = null;

\t\t\tif (enableGround)"""

assert content.count(target_ground) == 1, f"target_ground count is {content.count(target_ground)}"
content = content.replace(target_ground, replace_ground, 1)

# 5. In Airborne section: Authentically time the arm swing and collision so arm visibly swings and hits before applying velocity
target_air_swing = """\t\t\t\t\tVector3 windupOffset = Vector3.up * (0.24f * scale) - forward * (0.14f * scale) + (flag17 ? right : -right) * (0.08f * scale);
\t\t\t\t\tVector3 windupPos = vector44 + windupOffset;
\t\t\t\t\tVector3 baseHandPos = (flag17 ? realR : realL);
\t\t\t\t\tQuaternion baseHandRot = (flag17 ? realRotR : realRotL);

\t\t\t\t\tVector3 worldPos24;
\t\t\t\t\tQuaternion worldRot7;

\t\t\t\t\tif (num58 > 0.85f * scale)
\t\t\t\t\t{
\t\t\t\t\t\t// Windup / cocking phase as player approaches
\t\t\t\t\t\tfloat prepT = Mathf.Clamp01((1.8f * scale - num58) / (0.95f * scale));
\t\t\t\t\t\tprepT = Mathf.SmoothStep(0f, 1f, prepT);
\t\t\t\t\t\tworldPos24 = Vector3.Lerp(baseHandPos, windupPos, prepT);
\t\t\t\t\t\tworldRot7 = Quaternion.Slerp(baseHandRot, Quaternion.LookRotation(forward, Vector3.up), prepT);
\t\t\t\t\t}
\t\t\t\t\telse
\t\t\t\t\t{
\t\t\t\t\t\t// Active downward & forward strike stroke toward branch impact point
\t\t\t\t\t\tfloat strikeT = Mathf.Clamp01(1f - (num58 - 0.08f * scale) / (0.77f * scale));
\t\t\t\t\t\tstrikeT = Mathf.SmoothStep(0f, 1f, strikeT);
\t\t\t\t\t\tworldPos24 = Vector3.Lerp(windupPos, vector45 + vector46 * (0.015f * scale), strikeT);
\t\t\t\t\t\tworldRot7 = Quaternion.Slerp(Quaternion.LookRotation(forward, Vector3.up), Quaternion.LookRotation(forward, vector46), strikeT);
\t\t\t\t\t}

\t\t\t\t\tVector3 otherHandPos = (flag17 ? realL : realR);
\t\t\t\t\tQuaternion otherHandRot = (flag17 ? realRotL : realRotR);

\t\t\t\t\tfloat dynamicGazeReach = Mathf.Clamp(num58 + 0.15f * scale, 0.25f * scale, 0.95f * scale);
\t\t\t\t\tSetHandPlacement(flag17, worldPos24, worldRot7, dynamicGazeReach);
\t\t\t\t\tSetHandPlacement(!flag17, otherHandPos, otherHandRot, 0.95f);

\t\t\t\t\t// Physical Collision Check: ONLY hit and apply velocity on ACTUAL contact with the branch collider!
\t\t\t\t\tvar handClimber = flag17 ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
\t\t\t\t\tbool handPhysicallyColliding = handClimber.isColliding && handClimber.hitInfo.collider != null && (IsBranchOrWood(handClimber.hitInfo.collider) || IsNearKnownBranch(handClimber.hitPoint));
\t\t\t\t\tbool handTouchingSurface = false;
\t\t\t\t\tVector3 hitPoint = vector45;
\t\t\t\t\tVector3 hitNormal = vector46;

\t\t\t\t\tif (handPhysicallyColliding)
\t\t\t\t\t{
\t\t\t\t\t\thandTouchingSurface = true;
\t\t\t\t\t\thitPoint = handClimber.hitPoint;
\t\t\t\t\t\thitNormal = handClimber.hitInfo.normal;
\t\t\t\t\t}
\t\t\t\t\telse if (num58 <= 0.65f * scale)
\t\t\t\t\t{
\t\t\t\t\t\tVector3 checkHandPos = flag17 ? smoothedRightHandPos : smoothedLeftHandPos;
\t\t\t\t\t\tif (checkHandPos != Vector3.zero)
\t\t\t\t\t\t{
\t\t\t\t\t\t\tCollider[] touchingCols = Physics.OverlapSphere(checkHandPos, 0.075f * scale, num, QueryTriggerInteraction.Ignore);
\t\t\t\t\t\t\tforeach (Collider tc in touchingCols)
\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\tif (tc != null && !tc.isTrigger && !IsPlayerCollider(tc) && (IsBranchOrWood(tc) || IsNearKnownBranch(checkHandPos)))
\t\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\t\tVector3 cp = SafeClosestPoint(tc, checkHandPos);
\t\t\t\t\t\t\t\t\tif (lastSwungTarget != Vector3.zero && Vector3.Distance(cp, lastSwungTarget) < 0.35f * scale) continue;
\t\t\t\t\t\t\t\t\tif (Vector3.Distance(checkHandPos, cp) <= 0.075f * scale)
\t\t\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\t\t\thandTouchingSurface = true;
\t\t\t\t\t\t\t\t\t\thitPoint = cp;
\t\t\t\t\t\t\t\t\t\thitNormal = (checkHandPos - cp).normalized;
\t\t\t\t\t\t\t\t\t\tif (hitNormal.sqrMagnitude < 0.01f) hitNormal = Vector3.up;
\t\t\t\t\t\t\t\t\t\tbreak;
\t\t\t\t\t\t\t\t\t}
\t\t\t\t\t\t\t\t}
\t\t\t\t\t\t\t}
\t\t\t\t\t\t}
\t\t\t\t\t}

\t\t\t\t\tif (handTouchingSurface && branchVaultCooldown <= 0f && !isBranchSwinging && Time.time - lastSwungTimestamp > 0.12f)
\t\t\t\t\t{
\t\t\t\t\t\tbranchVaultCooldown = 0.20f;
\t\t\t\t\t\tisBranchSwinging = true;
\t\t\t\t\t\tbranchSwingStartTime = Time.time;
\t\t\t\t\t\tbranchSwingContact = hitPoint;
\t\t\t\t\t\tbranchSwingPush = hitNormal;
\t\t\t\t\t\tbranchSwingHandRight = flag17;
\t\t\t\t\t\tlastBranchHandRight = flag17;
\t\t\t\t\t\tPlayHandTap(flag17, 0, GetAuthenticTapVolume());
\t\t\t\t\t\ttry { GorillaTagger.Instance.StartVibration(flag17, 0.85f, 0.04f); } catch { }
\t\t\t\t\t\tlastSwungTarget = branchSwingContact;
\t\t\t\t\t\tlastSwungTimestamp = Time.time;
\t\t\t\t\t}"""

replace_air_swing = """\t\t\t\t\tVector3 windupOffset = Vector3.up * (0.28f * scale) - forward * (0.16f * scale) + (flag17 ? right : -right) * (0.08f * scale);
\t\t\t\t\tVector3 windupPos = vector44 + windupOffset;
\t\t\t\t\tVector3 baseHandPos = (flag17 ? realR : realL);
\t\t\t\t\tQuaternion baseHandRot = (flag17 ? realRotR : realRotL);

\t\t\t\t\tVector3 worldPos24;
\t\t\t\t\tQuaternion worldRot7;
\t\t\t\t\tfloat strikeT = 0f;

\t\t\t\t\tif (num58 > 0.65f * scale)
\t\t\t\t\t{
\t\t\t\t\t\t// Phase 1: High windup / cocking phase as player flies toward branch
\t\t\t\t\t\tfloat prepT = Mathf.Clamp01((1.8f * scale - num58) / (1.15f * scale));
\t\t\t\t\t\tprepT = Mathf.SmoothStep(0f, 1f, prepT);
\t\t\t\t\t\tworldPos24 = Vector3.Lerp(baseHandPos, windupPos, prepT);
\t\t\t\t\t\tworldRot7 = Quaternion.Slerp(baseHandRot, Quaternion.LookRotation(forward, Vector3.up), prepT);
\t\t\t\t\t}
\t\t\t\t\telse
\t\t\t\t\t{
\t\t\t\t\t\t// Phase 2: Active rapid downswing arc striking directly toward the branch limb
\t\t\t\t\t\tstrikeT = Mathf.Clamp01(1f - (num58 - 0.05f * scale) / (0.60f * scale));
\t\t\t\t\t\tstrikeT = Mathf.SmoothStep(0f, 1f, strikeT);
\t\t\t\t\t\tworldPos24 = Vector3.Lerp(windupPos, vector45 + vector46 * (0.015f * scale), strikeT);
\t\t\t\t\t\tworldRot7 = Quaternion.Slerp(Quaternion.LookRotation(forward, Vector3.up), Quaternion.LookRotation(forward, vector46), strikeT);
\t\t\t\t\t}

\t\t\t\t\tVector3 otherHandPos = (flag17 ? realL : realR);
\t\t\t\t\tQuaternion otherHandRot = (flag17 ? realRotL : realRotR);

\t\t\t\t\tfloat dynamicGazeReach = Mathf.Clamp(num58 + 0.15f * scale, 0.25f * scale, 0.95f * scale);
\t\t\t\t\tSetHandPlacement(flag17, worldPos24, worldRot7, dynamicGazeReach);
\t\t\t\t\tSetHandPlacement(!flag17, otherHandPos, otherHandRot, 0.95f);

\t\t\t\t\t// Strict Physical Impact: ONLY register the hit when the downswing reaches the branch!
\t\t\t\t\tvar handClimber = flag17 ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
\t\t\t\t\tbool handPhysicallyColliding = handClimber.isColliding && handClimber.hitInfo.collider != null && (IsBranchOrWood(handClimber.hitInfo.collider) || IsNearKnownBranch(handClimber.hitPoint));
\t\t\t\t\tbool handTouchingSurface = false;
\t\t\t\t\tVector3 hitPoint = vector45;
\t\t\t\t\tVector3 hitNormal = vector46;

\t\t\t\t\tif (handPhysicallyColliding)
\t\t\t\t\t{
\t\t\t\t\t\thandTouchingSurface = true;
\t\t\t\t\t\thitPoint = handClimber.hitPoint;
\t\t\t\t\t\thitNormal = handClimber.hitInfo.normal;
\t\t\t\t\t}
\t\t\t\t\telse if (num58 <= 0.38f * scale && strikeT >= 0.80f)
\t\t\t\t\t{
\t\t\t\t\t\tVector3 checkHandPos = flag17 ? smoothedRightHandPos : smoothedLeftHandPos;
\t\t\t\t\t\tif (checkHandPos != Vector3.zero)
\t\t\t\t\t\t{
\t\t\t\t\t\t\tCollider[] touchingCols = Physics.OverlapSphere(checkHandPos, 0.08f * scale, num, QueryTriggerInteraction.Ignore);
\t\t\t\t\t\t\tforeach (Collider tc in touchingCols)
\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\tif (tc != null && !tc.isTrigger && !IsPlayerCollider(tc) && (IsBranchOrWood(tc) || IsNearKnownBranch(checkHandPos)))
\t\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\t\tVector3 cp = SafeClosestPoint(tc, checkHandPos);
\t\t\t\t\t\t\t\t\tif (lastSwungTarget != Vector3.zero && Vector3.Distance(cp, lastSwungTarget) < 0.35f * scale) continue;
\t\t\t\t\t\t\t\t\tif (Vector3.Distance(checkHandPos, cp) <= 0.08f * scale)
\t\t\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\t\t\thandTouchingSurface = true;
\t\t\t\t\t\t\t\t\t\thitPoint = cp;
\t\t\t\t\t\t\t\t\t\thitNormal = (checkHandPos - cp).normalized;
\t\t\t\t\t\t\t\t\t\tif (hitNormal.sqrMagnitude < 0.01f) hitNormal = Vector3.up;
\t\t\t\t\t\t\t\t\t\tbreak;
\t\t\t\t\t\t\t\t\t}
\t\t\t\t\t\t\t\t}
\t\t\t\t\t\t\t}
\t\t\t\t\t\t}
\t\t\t\t\t}

\t\t\t\t\tif (handTouchingSurface && branchVaultCooldown <= 0f && !isBranchSwinging && Time.time - lastSwungTimestamp > 0.12f)
\t\t\t\t\t{
\t\t\t\t\t\tbranchVaultCooldown = 0.20f;
\t\t\t\t\t\tisBranchSwinging = true;
\t\t\t\t\t\tbranchSwingStartTime = Time.time;
\t\t\t\t\t\tbranchSwingContact = hitPoint;
\t\t\t\t\t\tbranchSwingPush = hitNormal;
\t\t\t\t\t\tbranchSwingHandRight = flag17;
\t\t\t\t\t\tlastBranchHandRight = flag17;
\t\t\t\t\t\tPlayHandTap(flag17, 0, GetAuthenticTapVolume());
\t\t\t\t\t\ttry { GorillaTagger.Instance.StartVibration(flag17, 0.85f, 0.04f); } catch { }
\t\t\t\t\t\tlastSwungTarget = branchSwingContact;
\t\t\t\t\t\tlastSwungTimestamp = Time.time;
\t\t\t\t\t}"""

assert content.count(target_air_swing) == 1, f"target_air_swing count is {content.count(target_air_swing)}"
content = content.replace(target_air_swing, replace_air_swing, 1)

# Write back
content = content.replace("\n", "\r\n")

with open(plugin_path, "wb") as f:
    f.write(content.encode("utf-8"))

print(f"Plugin.cs successfully updated! Length: {len(content)}")
