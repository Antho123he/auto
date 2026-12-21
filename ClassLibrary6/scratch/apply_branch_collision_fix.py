import os

plugin_path = r"c:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\Plugin.cs"

with open(plugin_path, "rb") as f:
    raw = f.read()

# Normalize any weird carriage returns (\r\r\n, \r\n, \r) to \n
content = raw.decode("utf-8").replace("\r", "")

# 1. Update CalculateBallisticLaunchVelocity
target1 = """\tpublic static Vector3 CalculateBallisticLaunchVelocity(Vector3 fromPos, Vector3 targetBranch, float scale)
\t{
\t\tVector3 toTarget = targetBranch - fromPos;
\t\tfloat dist = toTarget.magnitude;
\t\tVector3 dir = ((dist > 0.05f) ? (toTarget / dist) : Vector3.forward);
\t\tfloat speed = Mathf.Clamp(branchSpeed, 5.0f, 7.5f);
\t\tfloat tFlight = dist / speed;
\t\tfloat gravComp = Mathf.Clamp(0.5f * 9.81f * tFlight, 0f, 1.8f);
\t\tVector3 result = dir * speed + Vector3.up * gravComp;
\t\treturn result;
\t}"""

replace1 = """\tpublic static Vector3 CalculateBallisticLaunchVelocity(Vector3 fromPos, Vector3 targetBranch, float scale)
\t{
\t\tVector3 toTarget = targetBranch - fromPos;
\t\tfloat dist = toTarget.magnitude;
\t\tVector3 dir = ((dist > 0.05f) ? (toTarget / dist) : Vector3.forward);
\t\tfloat speed = branchSpeed;
\t\tfloat tFlight = dist / Mathf.Max(speed, 0.1f);
\t\tfloat gravComp = Mathf.Clamp(0.5f * 9.81f * tFlight, 0f, 1.8f);
\t\tVector3 result = dir * speed + Vector3.up * gravComp;
\t\treturn result;
\t}"""

assert content.count(target1) == 1, f"Target 1 count is {content.count(target1)}"
content = content.replace(target1, replace1, 1)

# 2. Update CheckPhysicalBranchContact (remove phantom mid-air spherecasts and ensure only real hand collision)
target2 = """\t\t// 2. Physical touch check: is either hand model physically touching a branch collider? (within 0.085m)
\t\tbool[] testHands = !lastBranchHandRight ? new bool[] { true, false } : new bool[] { false, true };
\t\tfor (int i = 0; i < testHands.Length; i++)
\t\t{
\t\t\tbool isRight = testHands[i];
\t\t\tVector3 handPos = isRight ? smoothedRightHandPos : smoothedLeftHandPos;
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
\t\t}"""

assert content.count(target2) == 1, f"Target 2 count is {content.count(target2)}"

idx2 = content.find(target2)
idx_end = content.find("private static void CreatePlatformIfNeeded", idx2)
assert idx_end != -1, "CreatePlatformIfNeeded not found after CheckPhysicalBranchContact"

replace2 = """\t\t// 2. Physical touch check: is either hand model physically touching a branch collider? (within 0.085m)
\t\tbool[] testHands = !lastBranchHandRight ? new bool[] { true, false } : new bool[] { false, true };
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

\t\treturn false;
\t}

\t"""

content = content[:idx2] + replace2 + content[idx_end:]

# 3. Update stuck unstick velocities in AutoBranch to directly respect branchSpeed
target3 = """\t\t\t\t\tcomponent.velocity = pushDir * Mathf.Clamp(branchSpeed * 0.85f, 3.8f, 6.2f) + Vector3.up * 1.5f;
\t\t\t\t\tClearGTPlayerStuckState();
\t\t\t\t\tcurrentLocomotionState = "Branch Unstick Pop";
\t\t\t\t}
\t\t\t\telse if (isImpeded && Physics.SphereCast(position, 0.35f * scale, forward, out var stuckHit, 0.65f * scale, num, QueryTriggerInteraction.Ignore) 
\t\t\t\t\t&& stuckHit.collider != null && !stuckHit.collider.transform.IsChildOf(GTPlayer.Instance.transform))
\t\t\t\t{
\t\t\t\t\tVector3 away = (stuckHit.normal + Vector3.up * 0.4f).normalized;
\t\t\t\t\tcomponent.velocity = away * Mathf.Clamp(branchSpeed * 0.65f, 2.5f, 4.5f);"""

replace3 = """\t\t\t\t\tcomponent.velocity = pushDir * (branchSpeed * 0.85f) + Vector3.up * 1.5f;
\t\t\t\t\tClearGTPlayerStuckState();
\t\t\t\t\tcurrentLocomotionState = "Branch Unstick Pop";
\t\t\t\t}
\t\t\t\telse if (isImpeded && Physics.SphereCast(position, 0.35f * scale, forward, out var stuckHit, 0.65f * scale, num, QueryTriggerInteraction.Ignore) 
\t\t\t\t\t&& stuckHit.collider != null && !stuckHit.collider.transform.IsChildOf(GTPlayer.Instance.transform))
\t\t\t\t{
\t\t\t\t\tVector3 away = (stuckHit.normal + Vector3.up * 0.4f).normalized;
\t\t\t\t\tcomponent.velocity = away * (branchSpeed * 0.65f);"""

assert content.count(target3) == 1, f"Target 3 count is {content.count(target3)}"
content = content.replace(target3, replace3, 1)

# 4. Update branch surfing speed to use branchSpeed directly
target4 = """\t\t\t\t\t\tcomponent.velocity = Vector3.Lerp(component.velocity, branchFwd * Mathf.Clamp(branchSpeed * 0.75f, 4.5f, 6.5f), Time.deltaTime * 10f);"""
replace4 = """\t\t\t\t\t\tcomponent.velocity = Vector3.Lerp(component.velocity, branchFwd * branchSpeed, Time.deltaTime * 10f);"""
assert content.count(target4) == 1, f"Target 4 count is {content.count(target4)}"
content = content.replace(target4, replace4, 1)

# 5. Update branch swing launch vector and velocity application:
target5 = """\t\t\t\t\t\tVector3 vector3;
\t\t\t\t\t\tif (wantHeight)
\t\t\t\t\t\t{
\t\t\t\t\t\t\t// Explosive height gain off branch / under-branch pop
\t\t\t\t\t\t\tfloat pitchFactor = Mathf.Clamp01((gazePitch - 0.08f) / 0.55f);
\t\t\t\t\t\t\tfloat upSpeed = Mathf.Lerp(6.2f, 9.2f, pitchFactor) * Mathf.Clamp(branchSpeed / 6f, 0.9f, 1.4f);
\t\t\t\t\t\t\tfloat fwdSpeed = Mathf.Clamp(branchSpeed * 0.48f, 2.5f, 5.0f);
\t\t\t\t\t\t\tvector3 = Vector3.up * upSpeed + branchGazeHoriz * fwdSpeed;
\t\t\t\t\t\t}
\t\t\t\t\t\telse if (wantDive)
\t\t\t\t\t\t{
\t\t\t\t\t\t\t// Controlled downward dive / drop
\t\t\t\t\t\t\tfloat diveFactor = Mathf.Clamp01((-gazePitch - 0.12f) / 0.55f);
\t\t\t\t\t\t\tfloat downSpeed = Mathf.Lerp(3.2f, 6.8f, diveFactor);
\t\t\t\t\t\t\tfloat fwdSpeed = Mathf.Clamp(branchSpeed * 0.88f, 4.5f, 7.5f);
\t\t\t\t\t\t\tvector3 = -Vector3.up * downSpeed + branchGazeHoriz * fwdSpeed;
\t\t\t\t\t\t}
\t\t\t\t\t\telse
\t\t\t\t\t\t{
\t\t\t\t\t\t\t// Pure forward flat cruise across gaps
\t\t\t\t\t\t\tfloat flatSpeed = Mathf.Clamp(branchSpeed * 1.05f, 5.5f, 8.2f);
\t\t\t\t\t\t\tvector3 = branchGazeHoriz * flatSpeed + Vector3.up * 0.95f;
\t\t\t\t\t\t}"""

replace5 = """\t\t\t\t\t\tVector3 launchDir;
\t\t\t\t\t\tif (wantHeight)
\t\t\t\t\t\t{
\t\t\t\t\t\t\t// Explosive height gain off branch / under-branch pop
\t\t\t\t\t\t\tfloat pitchFactor = Mathf.Clamp01((gazePitch - 0.08f) / 0.55f);
\t\t\t\t\t\t\tlaunchDir = (Vector3.up * Mathf.Lerp(0.55f, 0.82f, pitchFactor) + branchGazeHoriz * Mathf.Lerp(0.85f, 0.55f, pitchFactor)).normalized;
\t\t\t\t\t\t}
\t\t\t\t\t\telse if (wantDive)
\t\t\t\t\t\t{
\t\t\t\t\t\t\t// Controlled downward dive / drop
\t\t\t\t\t\t\tfloat diveFactor = Mathf.Clamp01((-gazePitch - 0.12f) / 0.55f);
\t\t\t\t\t\t\tlaunchDir = (-Vector3.up * Mathf.Lerp(0.35f, 0.65f, diveFactor) + branchGazeHoriz * Mathf.Lerp(0.90f, 0.75f, diveFactor)).normalized;
\t\t\t\t\t\t}
\t\t\t\t\t\telse
\t\t\t\t\t\t{
\t\t\t\t\t\t\t// Pure forward flat cruise across gaps
\t\t\t\t\t\t\tlaunchDir = (branchGazeHoriz * 0.96f + Vector3.up * 0.28f).normalized;
\t\t\t\t\t\t}
\t\t\t\t\t\t// Full velocity magnitude is directly controlled by branchSpeed slider
\t\t\t\t\t\tVector3 vector3 = launchDir * branchSpeed;"""

assert content.count(target5) == 1, f"Target 5 count is {content.count(target5)}"
content = content.replace(target5, replace5, 1)

# 5b. Update propulsion impulse application during swing
target5b = """\t\t\t\t\t\t// Apply propulsion impulse only during active physical push off wood
\t\t\t\t\t\tif (component != null && num5 >= 0.08f && num5 <= 0.48f)
\t\t\t\t\t\t{
\t\t\t\t\t\t\tfloat impulseFactor = Mathf.Sin(((num5 - 0.08f) / 0.40f) * MathF.PI);
\t\t\t\t\t\t\tcomponent.velocity = Vector3.Lerp(component.velocity, vector3, Time.deltaTime * (26f + 16f * impulseFactor));
\t\t\t\t\t\t}"""

replace5b = """\t\t\t\t\t\t// Apply propulsion impulse only during active physical push off wood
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

assert content.count(target5b) == 1, f"Target 5b count is {content.count(target5b)}"
content = content.replace(target5b, replace5b, 1)

# 6. Update airborne branch approach, timed swing animation, and strict physical collision check
target6 = """\t\t\t\t// If no real branch collider is in reach or flight is far, smoothly track real controllers
\t\t\t\tif (!flag18 || num58 > 1.35f * scale)
\t\t\t\t{
\t\t\t\t\tSetHandPlacement(true, realR, realRotR, 0.95f);
\t\t\t\t\tSetHandPlacement(false, realL, realRotL, 0.95f);
\t\t\t\t}
\t\t\t\telse
\t\t\t\t{
\t\t\t\t\t// Approaching branch: reaching arm extends smoothly toward wood surface
\t\t\t\t\tfloat reachT = Mathf.Clamp01(1f - (num58 - 0.12f * scale) / (1.23f * scale));
\t\t\t\t\treachT = Mathf.SmoothStep(0f, 1f, reachT);
\t\t\t\t\tVector3 baseHandPos = (flag17 ? realR : realL);
\t\t\t\t\tQuaternion baseHandRot = (flag17 ? realRotR : realRotL);
\t\t\t\t\tVector3 worldPos24 = Vector3.Lerp(baseHandPos, vector45 + vector46 * 0.015f, reachT);
\t\t\t\t\tQuaternion b11 = Quaternion.LookRotation(forward, vector46);
\t\t\t\t\tQuaternion worldRot7 = Quaternion.Slerp(baseHandRot, b11, reachT);

\t\t\t\t\tVector3 otherHandPos = (flag17 ? realL : realR);
\t\t\t\t\tQuaternion otherHandRot = (flag17 ? realRotL : realRotR);

\t\t\t\t\tfloat dynamicGazeReach = Mathf.Clamp(num58 + 0.15f * scale, 0.25f * scale, 0.95f * scale);
\t\t\t\t\tSetHandPlacement(flag17, worldPos24, worldRot7, dynamicGazeReach);
\t\t\t\t\tSetHandPlacement(!flag17, otherHandPos, otherHandRot, 0.95f);

\t\t\t\t\t// Responsive Branch Reactivity: fast 1.55m detection envelope and low 0.08s swing latch delay
\t\t\t\t\tvar handClimber = flag17 ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
\t\t\t\t\tbool handPhysicallyColliding = handClimber.isColliding && handClimber.hitInfo.collider != null && IsBranchOrWood(handClimber.hitInfo.collider);
\t\t\t\t\tbool handTouchingSurface = false;
\t\t\t\t\tif (!handPhysicallyColliding && num58 <= 1.25f * scale)
\t\t\t\t\t{
\t\t\t\t\t\tVector3 checkHandPos = flag17 ? smoothedRightHandPos : smoothedLeftHandPos;
\t\t\t\t\t\tif (checkHandPos != Vector3.zero && Physics.CheckSphere(checkHandPos, 0.15f * scale, num, QueryTriggerInteraction.Ignore))
\t\t\t\t\t\t{
\t\t\t\t\t\t\tCollider[] touchingCols = Physics.OverlapSphere(checkHandPos, 0.15f * scale, num, QueryTriggerInteraction.Ignore);
\t\t\t\t\t\t\tforeach (Collider tc in touchingCols)
\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\tif (tc != null && !tc.isTrigger && !IsPlayerCollider(tc) && (IsBranchOrWood(tc) || IsNearKnownBranch(checkHandPos)))
\t\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\t\tVector3 cp = SafeClosestPoint(tc, checkHandPos);
\t\t\t\t\t\t\t\t\tif (lastSwungTarget != Vector3.zero && Vector3.Distance(cp, lastSwungTarget) < 0.95f * scale) continue;
\t\t\t\t\t\t\t\t\tif (Vector3.Distance(checkHandPos, cp) <= 0.14f * scale)
\t\t\t\t\t\t\t\t\t{
\t\t\t\t\t\t\t\t\t\thandTouchingSurface = true;
\t\t\t\t\t\t\t\t\t\tvector45 = cp;
\t\t\t\t\t\t\t\t\t\tvector46 = (checkHandPos - cp).normalized;
\t\t\t\t\t\t\t\t\t\tif (vector46.sqrMagnitude < 0.01f) vector46 = Vector3.up;
\t\t\t\t\t\t\t\t\t\tbreak;
\t\t\t\t\t\t\t\t\t}
\t\t\t\t\t\t\t\t}
\t\t\t\t\t\t\t}
\t\t\t\t\t\t}
\t\t\t\t\t}

\t\t\t\t\tif ((handPhysicallyColliding || handTouchingSurface) && branchVaultCooldown <= 0f && !isBranchSwinging && Time.time - lastSwungTimestamp > 0.08f)
\t\t\t\t\t{
\t\t\t\t\t\tbranchVaultCooldown = 0.18f;
\t\t\t\t\t\tisBranchSwinging = true;
\t\t\t\t\t\tbranchSwingStartTime = Time.time;
\t\t\t\t\t\tbranchSwingContact = handPhysicallyColliding ? handClimber.hitPoint : vector45;
\t\t\t\t\t\tbranchSwingPush = handPhysicallyColliding ? handClimber.hitInfo.normal : vector46;
\t\t\t\t\t\tbranchSwingHandRight = flag17;
\t\t\t\t\t\tlastBranchHandRight = flag17;
\t\t\t\t\t\tPlayHandTap(flag17, 0, GetAuthenticTapVolume());
\t\t\t\t\t\ttry { GorillaTagger.Instance.StartVibration(flag17, 0.75f, 0.04f); } catch { }
\t\t\t\t\t\tlastSwungTarget = branchSwingContact;
\t\t\t\t\t\tlastSwungTimestamp = Time.time;
\t\t\t\t\t}
\t\t\t\t}
\t\t\t\treturn;"""

replace6 = """\t\t\t\t// If no real branch collider is in reach or flight is far, smoothly track real controllers
\t\t\t\tif (!flag18 || num58 > 1.8f * scale)
\t\t\t\t{
\t\t\t\t\tSetHandPlacement(true, realR, realRotR, 0.95f);
\t\t\t\t\tSetHandPlacement(false, realL, realRotL, 0.95f);
\t\t\t\t}
\t\t\t\telse
\t\t\t\t{
\t\t\t\t\t// Authentic timed swing kinematics:
\t\t\t\t\t// Arm winds up as player flies toward branch, then performs an authentic downward/forward strike arc right into the wood
\t\t\t\t\tVector3 windupOffset = Vector3.up * (0.24f * scale) - forward * (0.14f * scale) + (flag17 ? right : -right) * (0.08f * scale);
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
\t\t\t\t\t}
\t\t\t\t}
\t\t\t\treturn;"""

assert content.count(target6) == 1, f"Target 6 count is {content.count(target6)}"
content = content.replace(target6, replace6, 1)

# Write back with clean Windows CRLF line endings
content = content.replace("\n", "\r\n")

with open(plugin_path, "wb") as f:
    f.write(content.encode("utf-8"))

print(f"Plugin.cs successfully updated! New file size: {len(content)} characters.")
