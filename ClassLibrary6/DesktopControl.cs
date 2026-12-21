using GorillaLocomotion;
using GorillaNetworking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StupidTemplate.Patches;

/// <summary>
/// PC (no headset) helper. It only gives you a body: mouse look + WASD + hop.
/// Your arms are moved by the auto player. PC has no "B" button, so the auto player is
/// switched on with Left Shift (hold) or the "Auto player" latch on the PC / Room page.
/// Turn desktop mode on from the PC / Room page (Tab / F1 / Insert opens the window).
/// </summary>
public static class DesktopControl
{
	public static bool Enabled { get; private set; }
	public static bool GuiOpen;

	/// <summary>Latched B button for the auto player.</summary>
	public static bool AutoLatched;
	public static bool AutoHeld => Enabled && (AutoLatched
		|| (!GuiOpen && Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed));

	public static float MouseSensitivity = 0.12f;
	public static float WalkSpeed = 4.5f;
	public static float HopSpeed = 4.8f;

	public static string RoomCode = "";
	public static string RoomStatus = "";

	private static float yaw, pitch;
	private static bool grounded;

	public static bool Grounded => grounded;

	/// <summary>Called right before the auto player reads its input, so it sees B pressed.</summary>
	public static void PressAutoButton()
	{
		if (AutoHeld && ControllerInputPoller.instance != null)
			ControllerInputPoller.instance.rightControllerSecondaryButton = true;
	}

	public static void SetEnabled(bool on)
	{
		if (on == Enabled) return;
		Enabled = on;
		if (on)
		{
			Transform cam = CameraTransform();
			if (cam != null)
			{
				Vector3 e = cam.eulerAngles;
				yaw = e.y;
				pitch = e.x > 180f ? e.x - 360f : e.x;
			}
		}
		else
		{
			AutoLatched = false;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
	}

	public static void JoinRoom(string code)
	{
		try
		{
			code = (code ?? "").Trim().ToUpperInvariant();
			if (code.Length == 0) { RoomStatus = "Type a room code first."; return; }
			if (PhotonNetworkController.Instance == null) { RoomStatus = "Not connected to the game's network yet."; return; }
			PhotonNetworkController.Instance.AttemptToJoinSpecificRoom(code, JoinType.Solo);
			RoomStatus = "Joining " + code + "...";
		}
		catch (System.Exception e)
		{
			RoomStatus = "Join failed: " + e.Message;
			Debug.LogException(e);
		}
	}

	public static void LeaveRoom()
	{
		try
		{
			if (NetworkSystem.Instance == null) { RoomStatus = "No network system."; return; }
			NetworkSystem.Instance.ReturnToSinglePlayer();
			RoomStatus = "Left room.";
		}
		catch (System.Exception e)
		{
			RoomStatus = "Leave failed: " + e.Message;
			Debug.LogException(e);
		}
	}

	public static string CurrentRoomText()
	{
		try
		{
			if (NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom)
				return "In room: " + NetworkSystem.Instance.RoomName + " (" + NetworkSystem.Instance.RoomPlayerCount + " players)";
		}
		catch { }
		return "Not in a room";
	}

	public static void Tick()
	{
		AIBranchBot.CheckHotkey();
		if (!Enabled) return;
		Keyboard kb = Keyboard.current;
		Mouse mouse = Mouse.current;
		GTPlayer player = GTPlayer.Instance;
		GorillaTagger tagger = GorillaTagger.Instance;
		if (kb == null || mouse == null || player == null || tagger == null || tagger.headCollider == null) return;

		Transform head = CameraTransform() ?? tagger.headCollider.transform;
		float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
		float scale = Mathf.Max(0.01f, player.scale);

		grounded = IsStanding(head.position, scale);

		bool input = !GuiOpen && !AIBranchBot.Enabled;
		Cursor.lockState = input ? CursorLockMode.Locked : CursorLockMode.None;
		Cursor.visible = !input;

		if (AIBranchBot.Enabled)
		{
			AIBranchBot.Tick(head, dt, scale, ref yaw, ref pitch);
		}
		else if (input)
		{
			Vector2 d = mouse.delta.ReadValue();
			yaw += d.x * MouseSensitivity;
			pitch = Mathf.Clamp(pitch - d.y * MouseSensitivity, -89f, 89f);
		}
		Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
		head.rotation = look;
		tagger.headCollider.transform.rotation = look;

		// Walk/hop only on real ground and only while the auto player is NOT driving.
		Rigidbody body = player.GetComponent<Rigidbody>();
		if (input && body != null && !body.isKinematic && grounded && !AutoHeld)
		{
			Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
			Vector3 right = Vector3.Cross(Vector3.up, fwd);
			Vector3 wish = Vector3.zero;
			if (kb.wKey.isPressed) wish += fwd;
			if (kb.sKey.isPressed) wish -= fwd;
			if (kb.dKey.isPressed) wish += right;
			if (kb.aKey.isPressed) wish -= right;
			Vector3 v = body.linearVelocity;
			Vector3 horiz = new Vector3(v.x, 0f, v.z);
			Vector3 target = wish.sqrMagnitude > 0.01f ? wish.normalized * WalkSpeed * scale : Vector3.zero;
			horiz = Vector3.MoveTowards(horiz, target, 30f * scale * dt);
			v.x = horiz.x;
			v.z = horiz.z;
			if (kb.spaceKey.wasPressedThisFrame) v.y = Mathf.Max(v.y, HopSpeed * scale);
			body.linearVelocity = v;
		}
	}

	// Raycast down but ignore the player's own colliders, otherwise the body always counts as "ground".
	private static bool IsStanding(Vector3 headPos, float scale)
	{
		RaycastHit[] hits = Physics.RaycastAll(headPos, Vector3.down, 1.9f * scale, ~0, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < hits.Length; i++)
		{
			Collider c = hits[i].collider;
			if (c == null) continue;
			if (c.GetComponentInParent<GTPlayer>() != null) continue;
			if (c.GetComponentInParent<GorillaTagger>() != null) continue;
			if (c.GetComponentInParent<VRRig>() != null) continue;
			return true;
		}
		return false;
	}

	private static Transform CameraTransform()
	{
		Camera cam = Camera.main;
		return cam != null ? cam.transform : null;
	}
}
