using System;
using System.IO;
using System.Globalization;
using TMPro;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StupidTemplate.Patches;

public partial class HarmonyPatches
{
    private static LocomotionRecorder? failureRecorder;
    private static bool diagnosticsEnabled = true;
    private static string diagnosticsError = "";
    private static float diagnosticsNextGroundProbe;
    private static bool diagnosticsGroundNear, diagnosticsGroundWood;
    private static float diagnosticsGroundDistance = -1f;
    private static DiagnosticHand diagnosticLeftCommand, diagnosticRightCommand;
    private static bool movementOverlayEnabled = true;
    private static TextMeshPro? movementOverlayText;
    private static GUIStyle? movementOverlayStyle;
    private static Material? movementOverlayMaterial;
    private static float movementOverlayNextCreate;
    private static string movementOverlayBody = "", movementOverlayError = "";
    private static float movementOverlayNextSample, movementOverlaySampleTime = float.NegativeInfinity;
    private static float movementGeometryUntil = float.NegativeInfinity, movementCatchUntil = float.NegativeInfinity;
    private static string movementGeometryReason = "", movementCatchReason = "";

    // Controller observations only: never place hands, scan physics, or change a plan.
    private static void NoteMovementGeometry(string reason)
    {
        movementGeometryReason = reason;
        movementGeometryUntil = Time.unscaledTime + 0.65f;
    }

    private static void NoteMovementCatchMiss()
    {
        movementOverlayNextSample = 0f;
        movementCatchReason = "released catch deadline expired";
        movementCatchUntil = Time.unscaledTime + 3f;
    }

    private static void ResetMovementOverlaySignals()
    {
        movementGeometryUntil = movementCatchUntil = float.NegativeInfinity;
        movementGeometryReason = movementCatchReason = movementOverlayBody = "";
        movementOverlaySampleTime = float.NegativeInfinity;
        movementOverlayNextSample = 0f;
    }

    private static DiagnosticHand OverlayHand(bool right, Vector3 head, float scale)
    {
        var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
        float reach = GetHandReach(right, scale);
        return new DiagnosticHand
        {
            contact = hand.isColliding, previousContact = hand.wasColliding,
            commandValid = (right ? rightSolverCommand : leftSolverCommand).valid,
            reach = reach, reachMargin = reach - Vector3.Distance(head, hand.GetLastPosition())
        };
    }

    private static void SampleMovementOverlay(bool active)
    {
        if (!movementOverlayEnabled || !active) return;
        float now = Time.unscaledTime;
        if (now < movementOverlayNextSample) return;
        movementOverlayNextSample = now + 0.1f;
        var head = GorillaTagger.Instance.headCollider.transform;
        float scale = GTPlayer.Instance.scale > 0.01f ? GTPlayer.Instance.scale : 1f;
        var status = MovementOverlayStatus.Classify(active, now, scale,
            OverlayHand(false, head.position, scale), OverlayHand(true, head.position, scale),
            movementGeometryUntil, movementCatchUntil);
        movementOverlayBody = status.Format(currentLocomotionState, movementGeometryReason, movementCatchReason,
            plannedBranchCatch.collider != null, HasReleasedBranchCatch, blockedHandCommands > 0,
            stalledContactTime > 0.18f || wallNoTravelTime > 0.18f);
        movementOverlaySampleTime = now;
    }

    private static bool MovementOverlayVisible()
        => GTPlayer.Instance != null && GorillaTagger.Instance != null && GorillaTagger.Instance.headCollider != null
            && MovementOverlayStatus.IsVisible(movementOverlayEnabled,
                ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton,
                Time.unscaledTime - movementOverlaySampleTime, movementOverlayBody.Length > 0);

    private void LateUpdate()
    {
        UpdateMovementOverlay();
    }

    private static void UpdateMovementOverlay()
    {
        if (!MovementOverlayVisible())
        {
            if (movementOverlayText != null) movementOverlayText.gameObject.SetActive(false);
            return;
        }
        try
        {
            Transform head = GorillaTagger.Instance.headCollider.transform;
            if (movementOverlayText == null)
            {
                if (Time.unscaledTime < movementOverlayNextCreate) return;
                movementOverlayNextCreate = Time.unscaledTime + 1f;
                // Existing project reference; use the game's font, never download an asset.
                TMP_FontAsset font = TMP_Settings.defaultFontAsset;
                if (font == null)
                {
                    movementOverlayError = "VR overlay font unavailable; desktop overlay remains available.";
                    return;
                }
                var panel = new GameObject("AutoBranch Movement Diagnostics");
                panel.transform.SetParent(head, false);
                movementOverlayText = panel.AddComponent<TextMeshPro>();
                movementOverlayText.font = font;
                movementOverlayMaterial = new Material(font.material);
                if (movementOverlayMaterial.HasProperty("_OutlineWidth")) movementOverlayMaterial.SetFloat("_OutlineWidth", 0.18f);
                if (movementOverlayMaterial.HasProperty("_OutlineColor")) movementOverlayMaterial.SetColor("_OutlineColor", Color.black);
                if (movementOverlayMaterial.HasProperty("_ZTestMode")) movementOverlayMaterial.SetFloat("_ZTestMode", 8f);
                movementOverlayText.fontSharedMaterial = movementOverlayMaterial;
                movementOverlayText.sortingOrder = 32767;
                movementOverlayText.fontSize = 2.2f;
                movementOverlayText.alignment = TextAlignmentOptions.TopLeft;
                movementOverlayText.richText = false;
                movementOverlayText.textWrappingMode = TextWrappingModes.NoWrap;
                movementOverlayText.color = new Color(1f, 0.94f, 0.65f, 1f);
                movementOverlayText.rectTransform.pivot = new Vector2(0f, 1f);
                movementOverlayText.rectTransform.sizeDelta = new Vector2(0.95f, 0.38f);
                movementOverlayError = "";
            }
            if (movementOverlayText.transform.parent != head) movementOverlayText.transform.SetParent(head, false);
            // Counter parent scale: use player scale once, including resized rigs.
            float scale = GTPlayer.Instance.scale > 0.01f ? GTPlayer.Instance.scale : 1f;
            Vector3 parentScale = head.lossyScale;
            movementOverlayText.transform.localScale = new Vector3(scale / Mathf.Max(0.01f, Mathf.Abs(parentScale.x)),
                scale / Mathf.Max(0.01f, Mathf.Abs(parentScale.y)), scale / Mathf.Max(0.01f, Mathf.Abs(parentScale.z)));
            movementOverlayText.transform.position = head.position + head.rotation * (new Vector3(-0.42f, -0.18f, 1.3f) * scale);
            movementOverlayText.transform.rotation = head.rotation;
            if (movementOverlayText.text != movementOverlayBody) movementOverlayText.text = movementOverlayBody;
            movementOverlayText.gameObject.SetActive(true);
        }
        catch (Exception error)
        {
            movementOverlayError = "VR overlay unavailable: " + error.GetType().Name;
            DestroyMovementOverlay();
            // Only report changed failures; leave desktop diagnosis available.
            if (lastMovementOverlayError != movementOverlayError)
            {
                Debug.LogWarning("[AutoBranch Diagnostics] " + movementOverlayError);
                lastMovementOverlayError = movementOverlayError;
            }
        }
    }
    private static string lastMovementOverlayError = "";

    private static void DestroyMovementOverlay()
    {
        if (movementOverlayText != null) UnityEngine.Object.Destroy(movementOverlayText.gameObject);
        movementOverlayText = null;
        if (movementOverlayMaterial != null) UnityEngine.Object.Destroy(movementOverlayMaterial);
        movementOverlayMaterial = null;
    }

    private static void SetMovementOverlayEnabled(bool enabled)
    {
        movementOverlayEnabled = enabled;
        if (!enabled) DestroyMovementOverlay();
        else { movementOverlayNextSample = movementOverlayNextCreate = 0f; movementOverlayError = lastMovementOverlayError = ""; }
    }

    private static void DrawMovementOverlay()
    {
        if (!MovementOverlayVisible()) return;
        if (movementOverlayStyle == null)
        {
            movementOverlayStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft,
                fontSize = 13, richText = false, wordWrap = false, padding = new RectOffset(10, 10, 8, 8) };
            movementOverlayStyle.normal.textColor = new Color(1f, 0.94f, 0.65f, 1f);
        }
        float width = Mathf.Min(620f, Screen.width - 16f);
        Rect area = new Rect(Mathf.Max(8f, Screen.width - width - 8f), 8f, width, 178f);
        GUI.Box(area, movementOverlayBody, movementOverlayStyle);
    }

    private static DiagnosticVector DV(Vector3 value) => new DiagnosticVector(value.x, value.y, value.z);

    private static void InitializeLocomotionDiagnostics()
    {
        if (failureRecorder != null) return;
        try
        {
            // Per-user writable directory: do not require administrator access to Program Files.
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoBranch", "Diagnostics");
            failureRecorder = new LocomotionRecorder(folder, typeof(HarmonyPatches).Assembly.ManifestModule.ModuleVersionId.ToString("N"));
            diagnosticsError = "";
            Debug.Log("[AutoBranch Diagnostics] Local recorder ready: " + folder);
        }
        catch (Exception error) { DiagnosticsFailed(error); }
    }

    private static void DiagnosticsFailed(Exception error)
    {
        string message = error.GetType().Name + ": " + error.Message;
        if (diagnosticsError != message) Debug.LogWarning("[AutoBranch Diagnostics] " + message);
        diagnosticsError = message;
    }

    private static void BeginDiagnosticCommands()
    {
        diagnosticLeftCommand = diagnosticRightCommand = default;
    }

    private static void NoteDiagnosticPlacement(bool right, Vector3 requested, Vector3 command, bool blocked)
    {
        if (!diagnosticsEnabled || failureRecorder == null) return;
        try
        {
            DiagnosticHand value = right ? diagnosticRightCommand : diagnosticLeftCommand;
            value.commands++;
            value.requested = DV(requested); value.command = DV(command);
            value.placementBlocked |= blocked;
            if (right) diagnosticRightCommand = value; else diagnosticLeftCommand = value;
        }
        catch (Exception error) { DiagnosticsFailed(error); }
    }

    private static void NoteDiagnosticConsumption(bool right, Vector3 resolved, Vector3 applied, bool blocked, Vector3 trackingOffset)
    {
        if (!diagnosticsEnabled || failureRecorder == null) return;
        try
        {
            DiagnosticHand value = right ? diagnosticRightCommand : diagnosticLeftCommand;
            var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
            Collider? collider = hand.lastHitInfo.collider;
            value.beforeContact = hand.isColliding; value.beforePrevious = hand.wasColliding;
            value.beforeCollider = collider != null && !IsPlayerCollider(collider) ? collider.GetInstanceID() : 0;
            value.beforePalm = DV(resolved); value.beforeNormal = DV(hand.lastHitInfo.normal);
            value.applied = DV(applied); value.bodyStep = DV(resolved - applied); value.trackingOffset = DV(trackingOffset);
            value.consumed = true; value.solverBlocked |= blocked;
            if (right) diagnosticRightCommand = value; else diagnosticLeftCommand = value;
        }
        catch (Exception error) { DiagnosticsFailed(error); }
    }

    private static DiagnosticHand SnapshotHand(bool right, Vector3 head, float scale)
    {
        var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
        var command = right ? rightSolverCommand : leftSolverCommand;
        DiagnosticHand result = right ? diagnosticRightCommand : diagnosticLeftCommand;
        Collider? collider = hand.lastHitInfo.collider;
        if (collider != null && IsPlayerCollider(collider)) collider = null; // Never record another rig's name.
        result.contact = hand.isColliding; result.previousContact = hand.wasColliding; result.sliding = hand.isSliding;
        result.collider = collider != null ? collider.GetInstanceID() : 0;
        result.surface = collider != null ? collider.name : "none";
        result.material = collider != null && collider.sharedMaterial != null ? collider.sharedMaterial.name : "none";
        result.wood = collider != null && (hand.isColliding || hand.wasColliding) && IsBranchTravelSurface(collider, hand.lastHitInfo.point, scale);
        result.palm = DV(hand.GetLastPosition()); result.point = DV(hand.lastHitInfo.point); result.normal = DV(hand.lastHitInfo.normal);
        result.commandValid = command.valid;
        result.intent = DV(command.intent); result.transfer = command.transfer; result.trackingSupport = command.trackingSupport;
        result.reach = GetHandReach(right, scale);
        result.reachMargin = result.reach - Vector3.Distance(head, hand.GetLastPosition());
        result.commandReachMargin = command.valid ? result.reach - Vector3.Distance(head, command.palm) : result.reach;
        return result;
    }

    private static void CaptureLocomotionDiagnostics(bool active)
    {
        if (!diagnosticsEnabled || failureRecorder == null || (!active && !failureRecorder.NeedsCapture)) return;
        try
        {
            var player = GTPlayer.Instance;
            var head = GorillaTagger.Instance.headCollider.transform;
            float scale = player.scale > 0.01f ? player.scale : 1f;
            if (Time.unscaledTime >= diagnosticsNextGroundProbe)
            {
                diagnosticsNextGroundProbe = Time.unscaledTime + 0.1f;
                bool found = Physics.Raycast(head.position, Vector3.down, out var ground, 1.5f * scale, ContactMask, QueryTriggerInteraction.Ignore)
                    && !IsPlayerCollider(ground.collider);
                diagnosticsGroundDistance = found ? ground.distance : -1f;
                diagnosticsGroundWood = found && IsBranchTravelSurface(ground.collider, ground.point, scale);
                diagnosticsGroundNear = found && ground.distance <= 1.15f * scale;
            }
            string mode = doubleWallLeft != null ? "double_wall" : wallStrokeCollider != null ? "wall"
                : branchWrapCollider != null ? "branch_wrap" : isBranchSwinging ? "branch_push_or_release"
                : HasReleasedBranchCatch ? "branch_flight" : IsGroundTransitionActive || IsWallTransitionActive ? "transition"
                : isGroundRunning ? "ground" : "contact_or_air";
            bool climbing = doubleWallLeft != null || wallStrokeCollider != null && Mathf.Abs(contactTravelIntent.y) > 0.35f;
            failureRecorder.Capture(new LocomotionSnapshot
            {
                time = Time.unscaledTime, dt = Time.unscaledDeltaTime, frame = Time.frameCount, scale = scale,
                active = active, scene = SceneManager.GetActiveScene().name, mode = mode,
                state = currentLocomotionState, notice = contactMotionNotice,
                head = DV(head.position), rig = DV(player.transform.position), gaze = DV(head.forward), intent = DV(contactTravelIntent),
                motion = DV(observedDepartureVelocity), contactMotion = DV(observedContactVelocity),
                left = SnapshotHand(false, head.position, scale), right = SnapshotHand(true, head.position, scale),
                stroke = strokeCommanded, blocked = blockedHandCommands, stalled = stalledContactTime, noTravel = wallNoTravelTime,
                climbing = climbing, recovering = wallRecovering, wallRight = wallActiveRight,
                wallCollider = wallStrokeCollider != null ? wallStrokeCollider.GetInstanceID() : 0,
                doubleLeft = doubleWallLeft != null ? doubleWallLeft.GetInstanceID() : 0,
                doubleRight = doubleWallRight != null ? doubleWallRight.GetInstanceID() : 0,
                transitionCollider = transitionContactCollider != null ? transitionContactCollider.GetInstanceID() : 0,
                groundNear = diagnosticsGroundNear, groundWood = diagnosticsGroundWood, groundDistance = diagnosticsGroundDistance,
                branchesEnabled = enableBranches, wallsEnabled = enableWalls, doubleWallsEnabled = enableDoubleWalls, groundEnabled = enableGround,
                groundSpeed = groundSpeed, wallSpeed = wallRunSpeed, scaleSpeed = wallScaleSpeed, branchSpeed = branchSpeed, armSpeed = armSpeed,
                plan = new DiagnosticCatch
                {
                    planned = plannedBranchCatch.collider != null, swinging = isBranchSwinging, releasing = branchReleasing,
                    activeRight = branchSwingHandRight, needsReplant = branchNeedsReplant, wrapPhase = branchWrapPhase,
                    sourceCollider = branchSwingCollider != null ? branchSwingCollider.GetInstanceID() : 0,
                    catchCollider = plannedBranchCatch.collider != null ? plannedBranchCatch.collider.GetInstanceID() : 0,
                    surface = plannedBranchCatch.collider != null ? plannedBranchCatch.collider.name : "none",
                    target = DV(lockedBranchTarget), point = DV(plannedBranchCatch.point), normal = DV(plannedBranchCatch.normal),
                    palm = DV(plannedBranchCatch.palm), arrival = DV(plannedBranchCatch.arrival), launch = DV(branchLaunchDirection),
                    flight = plannedBranchCatch.flight, deadlineRemaining = branchCatchDeadline > 0f ? branchCatchDeadline - Time.time : 0f,
                    pushElapsed = branchPushElapsed, lostContact = branchLostContactTime, supportElapsed = branchSupportElapsed
                }
            });
        }
        catch (Exception error) { DiagnosticsFailed(error); }
    }

    public static void RecordLocomotionException(Exception error)
    {
        if (!diagnosticsEnabled) return;
        try
        {
            // Stack methods identify the code path; omit the message and source paths,
            // which may contain local account names or unrelated player content.
            var stack = new System.Diagnostics.StackTrace(error, false);
            string methods = error.GetType().FullName ?? error.GetType().Name;
            foreach (var frame in stack.GetFrames() ?? Array.Empty<System.Diagnostics.StackFrame>())
            {
                var method = frame.GetMethod();
                if (method != null) methods += " | " + method.DeclaringType?.FullName + "." + method.Name;
            }
            failureRecorder?.RecordException(methods);
        }
        catch (Exception diagnosticError) { DiagnosticsFailed(diagnosticError); }
    }

    private static void SaveLocomotionReport()
    {
        InitializeLocomotionDiagnostics();
        failureRecorder?.Mark("user marked problem (F8 / Save report)");
        if (failureRecorder != null) diagnosticsError = "Report requested. Wait a moment, then Copy latest report.";
    }

    private static void DrawLocomotionDiagnostics()
    {
        bool overlay = GUILayout.Toggle(movementOverlayEnabled, " Movement diagnostic overlay (headset + desktop, F7)");
        if (overlay != movementOverlayEnabled) SetMovementOverlayEnabled(overlay);
        GUILayout.Label("Geometry = controller could not verify a route. Reach = measured palm at arm limit. Catch = released deadline missed. Observations, not a proven freeze cause.", stValue);
        if (movementOverlayError.Length > 0) GUILayout.Label(movementOverlayError, stValue);
        bool enabled = GUILayout.Toggle(diagnosticsEnabled, " Local failure recorder (automatic while B is held)");
        if (enabled != diagnosticsEnabled)
        {
            diagnosticsEnabled = enabled;
            diagnosticsError = "";
            if (enabled) InitializeLocomotionDiagnostics();
            else failureRecorder?.EndSession("recorder_disabled_by_user", Time.unscaledTime);
        }
        GUILayout.Label(diagnosticsError.Length > 0 ? diagnosticsError : failureRecorder?.Status ?? "Recorder not initialized", stValue);
        GUILayout.Label("Local folder: " + (failureRecorder?.DirectoryPath ?? "%LOCALAPPDATA%/AutoBranch/Diagnostics"), stValue);
        if (GUILayout.Button("Save problem report (F8)", GUILayout.Height(22f))) SaveLocomotionReport();
        if (GUILayout.Button("Copy latest report", GUILayout.Height(22f)))
        {
            string report = failureRecorder?.LatestReport ?? "";
            if (report.Length > 0) { GUIUtility.systemCopyBuffer = report; diagnosticsError = ""; }
            else diagnosticsError = "No report ready yet. Hold B, reproduce, press F8, then wait a moment.";
        }
        GUILayout.Label("Automatic events are suspected symptoms, not proof of a cause. No upload. Review before sharing.", stValue);
    }

    private static void StopLocomotionDiagnostics()
    {
        DestroyMovementOverlay();
        ResetMovementOverlaySignals();
        movementOverlayNextCreate = 0f;
        movementOverlayError = lastMovementOverlayError = "";
        try { failureRecorder?.Dispose(); }
        catch (Exception error) { DiagnosticsFailed(error); }
        finally { failureRecorder = null; }
    }
}

/// <summary>Pure presentation model; testable without Unity scene/physics or a recorder.</summary>
public struct MovementOverlayStatus
{
    public bool active, geometry, catchMiss, leftExhausted, rightExhausted;
    public float leftMargin, rightMargin;

    public static MovementOverlayStatus Classify(bool active, float now, float scale, DiagnosticHand left,
        DiagnosticHand right, float geometryUntil, float catchUntil)
    {
        return new MovementOverlayStatus
        {
            active = active, geometry = active && now < geometryUntil, catchMiss = active && now < catchUntil,
            leftExhausted = active && AtReachLimit(left, scale), rightExhausted = active && AtReachLimit(right, scale),
            leftMargin = left.reachMargin, rightMargin = right.reachMargin
        };
    }

    private static bool AtReachLimit(DiagnosticHand hand, float scale)
        => scale > 0.01f && !float.IsNaN(scale) && !float.IsInfinity(scale)
            && hand.reach > 0f && !float.IsNaN(hand.reach) && !float.IsInfinity(hand.reach)
            && !float.IsNaN(hand.reachMargin) && !float.IsInfinity(hand.reachMargin)
            && (hand.contact || hand.previousContact || hand.commandValid) && hand.reachMargin <= 0.03f * scale;

    public static bool IsVisible(bool enabled, bool active, float age, bool hasText)
        => enabled && active && age >= 0f && age <= 0.5f && hasText;

    private static string Margin(float margin)
        => float.IsNaN(margin) || float.IsInfinity(margin) ? "unknown" : (margin * 100f).ToString("F1", CultureInfo.InvariantCulture) + "cm";

    private static string Short(string value)
        => string.IsNullOrEmpty(value) ? "none" : (value.Length > 70 ? value.Substring(0, 67) + "..." : value).Replace('\n', ' ').Replace('\r', ' ');

    public string Format(string state, string geometryReason, string catchReason, bool planned, bool released, bool blocked, bool stalled)
    {
        if (!active) return "Movement diagnostics: idle (hold B)";
        return "MOVEMENT DIAGNOSTICS  |  F7 hide  |  F8 report\n"
            + "Geometry: " + (geometry ? "UNREACHABLE / " + Short(geometryReason) : "no route failure observed") + "\n"
            + "Arm reach: " + (leftExhausted || rightExhausted ? "EXHAUSTED " + (leftExhausted ? "L " : "") + (rightExhausted ? "R" : "") : "available")
            + " | margin L " + Margin(leftMargin) + " / R " + Margin(rightMargin) + "\n"
            + "Branch catch: " + (catchMiss ? "FAILED (recent) / " + Short(catchReason) : released ? "in flight / awaiting real contact" : planned ? "planned / not released" : "no active plan") + "\n"
            + "State: " + Short(state) + "\n"
            + "Safety: " + (blocked ? "command refused" : "no refusal this frame") + (stalled ? " | stalled; cause unconfirmed" : "") + "\n"
            + "Observed limits, not a proven cause of frozen arms.";
    }
}
