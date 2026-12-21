using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using GorillaLocomotion;
using Newtonsoft.Json;
using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StupidTemplate.Patches;

[Description("Player Tracker")]
[BepInPlugin("com.Tracker.fys", "Fys Player Tracker", "1.0.0")]
public partial class HarmonyPatches : BaseUnityPlugin
{
	public enum PracticeMotionProfile
	{
		Balanced,
		Momentum,
		Technical,
		Flow
	}

	private struct MotionTuning
	{
		public float cadence;

		public float groundSpeedCap;

		public float groundReach;

		public float wallSpeedCap;

		public float wallUpBias;

		public MotionTuning(float cadence, float groundSpeedCap, float groundReach, float wallSpeedCap, float wallUpBias)
		{
			this.cadence = cadence;
			this.groundSpeedCap = groundSpeedCap;
			this.groundReach = groundReach;
			this.wallSpeedCap = wallSpeedCap;
			this.wallUpBias = wallUpBias;
		}
	}

	[Serializable]
	public class BranchJsonNode
	{
		public string name = "";

		public BranchJsonPos position = new BranchJsonPos();
	}

	[Serializable]
	public class BranchJsonPos
	{
		public float x = 0f;

		public float y = 0f;

		public float z = 0f;
	}

	[Serializable]
	public class Vec3Json
	{
		public float x = 0f;

		public float y = 0f;

		public float z = 0f;
	}

	[Serializable]
	public class PlayerMocapFrame
	{
		public float TimeOffset;
		public Vec3Json HeadPos;
		public Vec3Json LookDir;
		public Vec3Json LeftHandPos;
		public Vec3Json RightHandPos;
		public Vec3Json LeftHandRelHead;
		public Vec3Json RightHandRelHead;
		public Vec3Json Velocity;
		public string NearestBranchName;
		public Vec3Json NearestBranchPos;
		public float BranchDist;
		public float TreeDist;
		public bool LeftTouchingWood;
		public bool RightTouchingWood;
		public string LocomotionState;
	}

	[Serializable]
	public class PlayerMocapClip
	{
		public string ClipName = "recording";
		public string RecordedAt = "";
		public float Duration = 0f;
		public int FPS = 72;
		public List<PlayerMocapFrame> Frames = new List<PlayerMocapFrame>();
	}

	public static bool isRecording = false;
	public static float recordingStartTime = 0f;
	public static PlayerMocapClip currentRecordingClip = new PlayerMocapClip();
	public static string lastRecordingNotice = "Ready to record (VR: Press Y or click below)";
	private static bool leftSecondaryWasPressed = false;
	public static List<BranchJsonNode> allBranchNodes = new List<BranchJsonNode>();
	private static Vector2 guiScroll = Vector2.zero;

	public static bool showGui = false;

	public static Rect winRect = new Rect(30f, 30f, 370f, 650f);

	private static bool stylesOk = false;

	private static GUIStyle stTitle = null!;

	private static GUIStyle stLabel = null!;

	private static GUIStyle stValue = null!;

	private static GUIStyle stStatus = null!;

	private static GUIStyle stSection = null!;

	private static GUIStyle stBox = null!;

	private static GUIStyle stTabActive = null!;

	private static GUIStyle stTabInactive = null!;

	// ── MECHANIC TOGGLES (GENERAL PAGE) ──
	public static bool enableBranches = true;
	public static bool enableBranchAssist = false;
	public static bool enableDcBranch = false;
	public static float dcRearAngle = 100f;
	public static float dcSpeedThreshold = 14f;
	public static float dcDuration = 0.2f;
	public static float dcDriftIntensity = 1.6f;
	public static bool dcUseAcceleration = true;
	public static float dcAccelThreshold = 1200f;
	private static float airborneSwingTimer = 0f;
	public static bool enableWalls = true;
	public static bool enableSlipSlap = true;
	public static bool enableDoubleWalls = true;
	public static bool useDoubleWallOffsets = true;
	public static float doubleWallDetectionRadius = 4.6f;
	public static float doubleWallReachOffset = 0.04f;
	public static bool enableGround = true;

	// ── GUI TAB NAVIGATION (0: General, 1: Ground / Walls, 2: Double Walls / Branches) ──
	public static int currentGuiTab = 0;

	/// <summary>
	/// Branch Speed controls hand strokes and the optional contact-gated assist's
	/// desired gaze speed. Assisted launch is capped by native maxJumpSpeed and
	/// fires once per actual wood-contact episode, never continuously in air.
	/// </summary>
	public static float branchSpeed = 12.6f;

	/// <summary>Where the slider sits between its 2 and 14 limits.</summary>
	private static float BranchSpeedT => Mathf.InverseLerp(2f, 14f, Mathf.Clamp(branchSpeed, 2f, 14f));

	/// <summary>Metres (before player scale) the planted hand sweeps across the wood on
	/// each stroke. Longer sweep over real bark = more natural push.</summary>
	public static float BranchStrokeReach => Mathf.Lerp(0.42f, 0.76f, BranchSpeedT);

	/// <summary>Seconds per hand stroke. Higher Branch Speed = faster cadence.</summary>
	public static float BranchStrokeCadence => Mathf.Lerp(0.40f, 0.20f, BranchSpeedT);

	public static float wallScaleSpeed = 9.2f;

	public static float wallRunSpeed = 8.6f;

	public static float groundSpeed = 8.5f;

	public static float armSpeed = 1f;

	public static float boxJumpForce = 6.8f;

	public static float redWallReboundForce = 0f;

	public static float wallAdhesion = 0.15f;

	public static float smoothing = 14f;

	public static bool antiStuckEnabled = true;

	public static bool useCitrusGroundRun = true;

	public static bool groundDominantHandRight = true;

	public static ContactStroke.DoubleWallStyle doubleWallStyle = ContactStroke.DoubleWallStyle.Elevator;

	public static bool privatePracticeMode = false;

	public static PracticeMotionProfile practiceMotionProfile = PracticeMotionProfile.Balanced;

	public static float boxJumpCooldown = 0f;

	public static float redWallCooldown = 0f;

	public static float doubleWallCooldown = 0f;

	public static bool doubleWallNextIsRight = false;

	public static float branchVaultCooldown = 0f;

	public static float treeBranchHitOffCooldown = 0f;

	public static float stuckCheckTimer = 0f;

	public static Vector3 lastPlayerPos = Vector3.zero;

	public static string currentLocomotionState = "Idle";

	public static bool leftPrimaryWasPressed = false;

	public static int lastWallStrokeCycle = -1;

	public static int lastDoubleWallCycle = -1;

	public static int lastGroundStepCycle = -1;

	public static Vector3 smoothedRightHandPos = Vector3.zero;
	public static Vector3 smoothedLeftHandPos = Vector3.zero;
	public static Quaternion smoothedRightHandRot = Quaternion.identity;
	public static Quaternion smoothedLeftHandRot = Quaternion.identity;
	public static bool handSmoothingInitialized = false;

	public static List<Vector3> activePathNodes = new List<Vector3>();

	public static bool showBranchPathLines = true;

	public static Vector3 aimbotLockedPoint = Vector3.zero;

	public static Vector3 aimbotLockedNormal = Vector3.up;

	public static bool isAimbotLocked = false;

	public static bool aimbotHandIsRight = true;

	public static float aimbotSwingTimer = 0f;

	public static float aimbotSwingDuration = 0.2f;

	public static Vector3 lastSwungTarget = Vector3.zero;

	public static float lastSwungTimestamp = 0f;

	public static float wallStrokeTimer = 0f;

	public static float groundStrokeTimer = 0f;

	public static float slipSlapTimer = 0f;

	public static int lastSlipSlapCycle = -1;

	public static float doubleWallTimer = 0f;

	public static int lastDoubleWallIndex = -1;

	public static float branchSurfTimer = 0f;

	public static bool isGroundRunning = false;

	public static bool isBranchSwinging = false;

	public static float branchSwingStartTime = 0f;

	public static Vector3 branchSwingContact = Vector3.zero;

	public static Vector3 branchSwingPush = Vector3.up;

	public static bool branchSwingHandRight = true;

	public static bool lastBranchHandRight = false;

	public static Vector3 wallStrokeAnchor = Vector3.zero;

	public static int lastWallStrokeIndex = -1;

	public static Vector3 targetedNextBranch = Vector3.zero;

	public static bool playerDetectionEnabled = true;

	public static bool autoJukingEnabled = true;

	public static bool autoTaggingEnabled = true;

	public static bool autoChillSpotEnabled = false;

	public static bool cutOffPredictionEnabled = true;

	public static bool tagFlickArmEnabled = true;

	public static bool showTacticalOverlayLines = true;

	public static VRRig currentTargetRig = null;

	public static VRRig currentThreatRig = null;

	public static VRRig secondaryThreatRig = null;

	public static float distToThreat = 999f;

	public static float distToSecondaryThreat = 999f;

	public static float distToTarget = 999f;

	public static float jukeCooldown = 0f;

	public static bool isBeingChasedNow = false;

	public static bool isCutOffPinchDetected = false;

	public static Vector3 tacticalSteeringGaze = Vector3.zero;

	public static Vector3 activeChillSpotBranch = Vector3.zero;

	public static bool tagFlickActiveThisFrame = false;

	public static bool tagFlickRightArm = true;

	public static Vector3 tagFlickWorldPos = Vector3.zero;

	public static Quaternion tagFlickWorldRot = Quaternion.identity;

	public static float tagFlickCycleTimer = 0f;

	public static int trackedLobbyCount = 0;

	public static int trackedInfectedCount = 0;

	public static int trackedSurvivorCount = 0;

	public class TrackedLobbyPlayer
	{
		public VRRig rig = null!;
		public string playerName = "";
		public bool isTagged;
		public Vector3 position;
		public Vector3 moveRate;
		public Vector3 acceleration;
		public Vector3 predictedPosition;
		public Vector3 headForward;
		public Vector3 leftHandPos;
		public Quaternion leftHandRot;
		public Vector3 leftHandVel;
		public Vector3 rightHandPos;
		public Quaternion rightHandRot;
		public Vector3 rightHandVel;
		public bool leftHandHitting;
		public bool rightHandHitting;
		public float hitCadenceHz;
		public int hitCount;
		public float lastHitTime;
		public float lastSampleTime;
		public bool isChasingLocal;
	}

	public static readonly Dictionary<int, TrackedLobbyPlayer> lobbyTracker = new Dictionary<int, TrackedLobbyPlayer>();

	private static FieldInfo fiStuckLeft = null;

	private static FieldInfo fiStuckRight = null;

	private static bool stuckFieldsCached = false;

	public static List<Vector3> allBranches = new List<Vector3>();

	public static bool branchesLoaded = false;

	private static LineRenderer? branchPathLine = null;

	private static GameObject? branchPathObj = null;

	private static LineRenderer? branchHitMarkerLine = null;

	private static GameObject? branchHitMarkerObj = null;

	private static LineRenderer? chaserTrajectoryLine = null;

	private static GameObject? chaserTrajectoryObj = null;

	private static LineRenderer? cutOffPinchLine = null;

	private static GameObject? cutOffPinchObj = null;

	private static LineRenderer? interceptPointLine = null;

	private static GameObject? interceptPointObj = null;

	private static LineRenderer? chillSpotPerchLine = null;

	private static GameObject? chillSpotPerchObj = null;

	private static GameObject wallPlatformLeft = null;

	private static GameObject wallPlatformRight = null;

	private static BoxCollider wallPlatformLeftCol = null;

	private static BoxCollider wallPlatformRightCol = null;

	public static Vector3[] TreeBranchOffsets = new Vector3[1698]
	{
		new Vector3(-82.30447f, 5.968529f, -46.82239f),
		new Vector3(-83.77034f, 7.743529f, -51.13522f),
		new Vector3(-82.93429f, 9.398529f, -47.11207f),
		new Vector3(-81.47529f, 8.804529f, -50.47844f),
		new Vector3(-85.17393f, 11.04953f, -50.25286f),
		new Vector3(-80.96718f, 11.94753f, -46.70892f),
		new Vector3(-80.78124f, 13.09453f, -51.41465f),
		new Vector3(-83.41969f, 15.35353f, -51.13312f),
		new Vector3(-82.34131f, 15.14353f, -51.48169f),
		new Vector3(-80.99036f, 16.02153f, -50.87964f),
		new Vector3(-79.72859f, 17.13753f, -48.45874f),
		new Vector3(-84.63441f, 17.14653f, -47.63836f),
		new Vector3(-84.38835f, 21.11453f, -48.40464f),
		new Vector3(-63.15419f, 6.025943f, -49.52284f),
		new Vector3(-58.95905f, 7.874783f, -51.73923f),
		new Vector3(-62.95973f, 9.598631f, -50.21825f),
		new Vector3(-59.25748f, 8.979921f, -49.27071f),
		new Vector3(-60.09724f, 11.31831f, -53.03792f),
		new Vector3(-63.05117f, 12.25367f, -48.12871f),
		new Vector3(-58.1805f, 13.44838f, -48.71068f),
		new Vector3(-58.90359f, 15.80136f, -51.37822f),
		new Vector3(-58.36787f, 15.58262f, -50.32631f),
		new Vector3(-58.76514f, 16.49715f, -48.83785f),
		new Vector3(-61.04786f, 17.65957f, -47.14228f),
		new Vector3(-62.69776f, 17.66895f, -52.0534f),
		new Vector3(-61.86916f, 21.80202f, -51.92622f),
		new Vector3(-44.30555f, 2.920716f, -66.11544f),
		new Vector3(-41.68658f, 5.250255f, -71.48949f),
		new Vector3(-44.62488f, 7.422303f, -66.96739f),
		new Vector3(-40.15449f, 6.642728f, -68.75668f),
		new Vector3(-43.81005f, 9.589102f, -71.96408f),
		new Vector3(-43.16405f, 10.76765f, -64.77399f),
		new Vector3(-38.64256f, 12.27299f, -68.98792f),
		new Vector3(-41.36172f, 15.23774f, -71.16351f),
		new Vector3(-40.03458f, 14.96213f, -70.49193f),
		new Vector3(-39.33181f, 16.11443f, -68.68251f),
		new Vector3(-40.39283f, 17.57909f, -65.26035f),
		new Vector3(-45.72309f, 17.5909f, -69.02885f),
		new Vector3(-44.78569f, 22.79857f, -69.51566f),
		new Vector3(-43.14882f, 5.494888f, -42.62029f),
		new Vector3(-39.41689f, 7.089929f, -40.93867f),
		new Vector3(-42.57234f, 8.577137f, -42.85639f),
		new Vector3(-41.25561f, 8.04336f, -39.83378f),
		new Vector3(-39.13585f, 10.06075f, -42.40173f),
		new Vector3(-44.04337f, 10.8677f, -41.8114f),
		new Vector3(-41.06619f, 11.89842f, -38.80379f),
		new Vector3(-39.63328f, 13.92839f, -40.70961f),
		new Vector3(-40.06555f, 13.73968f, -39.78749f),
		new Vector3(-41.28941f, 14.52866f, -39.26921f),
		new Vector3(-43.65339f, 15.53151f, -39.92482f),
		new Vector3(-41.18414f, 15.5396f, -43.6505f),
		new Vector3(-40.83164f, 19.1053f, -43.01898f),
		new Vector3(-56.51942f, 4.036837f, -76.52419f),
		new Vector3(-51.77613f, 6.237837f, -73.45737f),
		new Vector3(-55.68406f, 8.290037f, -76.72695f),
		new Vector3(-54.51342f, 7.553477f, -72.33065f),
		new Vector3(-51.08984f, 10.33728f, -75.39523f),
		new Vector3(-57.9073f, 11.4508f, -75.60583f),
		new Vector3(-54.46822f, 12.87308f, -70.88625f),
		new Vector3(-52.11877f, 15.67424f, -73.18968f),
		new Vector3(-52.89942f, 15.41384f, -72.02113f),
		new Vector3(-54.67641f, 16.50256f, -71.56743f),
		new Vector3(-57.76582f, 17.8864f, -72.95126f),
		new Vector3(-53.62576f, 17.89756f, -77.52294f),
		new Vector3(-53.27559f, 22.81788f, -76.58841f),
		new Vector3(-68.02914f, 5.386815f, -61.58509f),
		new Vector3(-73.67141f, 7.587814f, -61.3224f),
		new Vector3(-68.59091f, 9.640015f, -60.93442f),
		new Vector3(-72.09946f, 8.903455f, -63.83062f),
		new Vector3(-73.10307f, 11.68725f, -59.34673f),
		new Vector3(-67.43393f, 12.80077f, -63.13921f),
		new Vector3(-72.97603f, 14.22305f, -64.97952f),
		new Vector3(-73.54828f, 17.02421f, -61.73941f),
		new Vector3(-73.59258f, 16.76381f, -63.14404f),
		new Vector3(-72.4106f, 17.85254f, -64.54635f),
		new Vector3(-69.09246f, 19.23637f, -65.21671f),
		new Vector3(-69.80274f, 19.24753f, -59.09006f),
		new Vector3(-70.631f, 24.16785f, -59.6468f),
		new Vector3(-37.03019f, 6.372369f, -59.31695f),
		new Vector3(-31.32135f, 8.60887f, -59.90919f),
		new Vector3(-36.49785f, 10.69417f, -60.00948f),
		new Vector3(-32.77127f, 9.945728f, -57.27388f),
		new Vector3(-32.01198f, 12.77443f, -61.88067f),
		new Vector3(-37.54431f, 13.90591f, -57.70596f),
		new Vector3(-31.81567f, 15.35113f, -56.15894f),
		new Vector3(-31.42219f, 18.19747f, -59.47902f),
		new Vector3(-31.29616f, 17.93287f, -58.05661f),
		new Vector3(-32.41431f, 19.03915f, -56.56574f),
		new Vector3(-35.74181f, 20.44531f, -55.69411f),
		new Vector3(-35.37494f, 20.45665f, -61.95053f),
		new Vector3(-34.50254f, 25.45633f, -61.43353f),
		new Vector3(-42.19753f, 5.38853f, -47.01577f),
		new Vector3(-44.138f, 7.163529f, -51.13692f),
		new Vector3(-42.85588f, 8.818529f, -47.23296f),
		new Vector3(-41.78375f, 8.224529f, -50.74176f),
		new Vector3(-45.43374f, 10.46953f, -50.10266f),
		new Vector3(-40.85595f, 11.36753f, -47.05304f),
		new Vector3(-41.19912f, 12.51453f, -51.74992f),
		new Vector3(-43.78933f, 14.77353f, -51.17417f),
		new Vector3(-42.75686f, 14.56353f, -51.64153f),
		new Vector3(-41.34689f, 15.44153f, -51.19484f),
		new Vector3(-39.8215f, 16.55753f, -48.93077f),
		new Vector3(-44.60432f, 16.56653f, -47.56519f),
		new Vector3(-44.44577f, 20.53453f, -48.35425f),
		new Vector3(-70.00735f, 8.00665f, -47.91351f),
		new Vector3(-76.42206f, 10.77991f, -44.83089f),
		new Vector3(-70.33854f, 13.36568f, -46.88226f),
		new Vector3(-75.83377f, 12.43762f, -48.51394f),
		new Vector3(-74.79018f, 15.9452f, -42.81927f),
		new Vector3(-70.08215f, 17.34824f, -50.00907f),
		new Vector3(-77.41609f, 19.14031f, -49.41488f),
		new Vector3(-76.48456f, 22.66977f, -45.37518f),
		new Vector3(-77.22749f, 22.34167f, -46.98249f),
		new Vector3(-76.54703f, 23.71346f, -49.19087f),
		new Vector3(-73.02861f, 25.4571f, -51.60204f),
		new Vector3(-70.836f, 25.47116f, -44.14648f),
		new Vector3(-72.07074f, 31.67076f, -44.38442f),
		new Vector3(-52.65341f, 4.515944f, -51.47882f),
		new Vector3(-47.9175f, 6.364784f, -51.76634f),
		new Vector3(-52.18929f, 8.088633f, -52.03199f),
		new Vector3(-49.20808f, 7.469922f, -49.64101f),
		new Vector3(-48.41827f, 9.808313f, -53.41901f),
		new Vector3(-53.13492f, 10.74367f, -50.16644f),
		new Vector3(-48.45821f, 11.93839f, -48.68643f),
		new Vector3(-48.01597f, 14.29136f, -51.41462f),
		new Vector3(-47.96212f, 14.07262f, -50.23538f),
		new Vector3(-48.93826f, 14.98715f, -49.04355f),
		new Vector3(-51.71727f, 16.14957f, -48.44117f),
		new Vector3(-51.19331f, 16.15895f, -53.595f),
		new Vector3(-60.63f, 11.24f, -77.46f),
		new Vector3(-59.45f, 11.55f, -76.35f),
		new Vector3(-56.61f, 10.61f, -77.53f),
		new Vector3(-60.17f, 13.22f, -84.34f),
		new Vector3(-58.46f, 13.37f, -84.49f),
		new Vector3(-56.71f, 14.63f, -84.37f),
		new Vector3(-55f, 15.7f, -84.34f),
		new Vector3(-52.94f, 16.5f, -84.34f),
		new Vector3(-51.36f, 11.92f, -78.37f),
		new Vector3(-49.86f, 12.17f, -78.11f),
		new Vector3(-48.32f, 12.25f, -78.34f),
		new Vector3(-46.8f, 12.32f, -78.71f),
		new Vector3(-48.48f, 11.33f, -80.29f),
		new Vector3(-47.67f, 9.92f, -80.21f),
		new Vector3(-46.46f, 8.77f, -79.69f),
		new Vector3(-43.71f, 7.64f, -78.62f),
		new Vector3(-42.19f, 7.7f, -79.28f),
		new Vector3(-40.35f, 7.76f, -79.26f),
		new Vector3(-44.41f, 7.83f, -83.29f),
		new Vector3(-45.48f, 8.13f, -83.84f),
		new Vector3(-46.6f, 7.81f, -84.44f),
		new Vector3(-44.6f, 8.82f, -77.34f),
		new Vector3(-43.86f, 8.67f, -75.97f),
		new Vector3(-43.07f, 8.39f, -74.65f),
		new Vector3(-42.05f, 8.05f, -73.21f),
		new Vector3(-41.09f, 8.35f, -71.8f),
		new Vector3(-44.34f, 10.4f, -74.44f),
		new Vector3(-44.66f, 9.86f, -75.62f),
		new Vector3(-44.42f, 9.96f, -73.37f),
		new Vector3(-42.79f, 9.7f, -70.34f),
		new Vector3(-42.2f, 10.49f, -69.4f),
		new Vector3(-43.45f, 10.75f, -69.09f),
		new Vector3(-44.66f, 10.79f, -68.38f),
		new Vector3(-45.62f, 10.95f, -67.51f),
		new Vector3(-46.41f, 11.04f, -66.62f),
		new Vector3(-47.71f, 10.76f, -66.12f),
		new Vector3(-42.46f, 10.9f, -67.54f),
		new Vector3(-43.05f, 11.17f, -66.26f),
		new Vector3(-43.66f, 10.86f, -63.1f),
		new Vector3(-44.84f, 10.55f, -61.49f),
		new Vector3(-44.93f, 10.19f, -63.05f),
		new Vector3(-46.5f, 6.32f, -64.54f),
		new Vector3(-45.46f, 6.07f, -63.65f),
		new Vector3(-44.58f, 6.32f, -62.72f),
		new Vector3(-43.69f, 6.56f, -61.81f),
		new Vector3(-42.84f, 6.68f, -60.79f),
		new Vector3(-50.99f, 4.41f, -51.3f),
		new Vector3(-53.97f, 4.48f, -52.43f),
		new Vector3(-46.16f, 2.98f, -65.21f),
		new Vector3(-43.3f, 3.01f, -67.61f),
		new Vector3(-43.47f, 3.37f, -65.94f),
		new Vector3(-45.06f, 3.42f, -66.35f),
		new Vector3(-46.93f, 3.35f, -65.82f),
		new Vector3(-41.3f, 4.18f, -59.87f),
		new Vector3(-39.67f, 4.31f, -59.54f),
		new Vector3(-38.69f, 6.44f, -60.45f),
		new Vector3(-37.81f, 6.61f, -59.71f),
		new Vector3(-35.48f, 6.45f, -59.29f),
		new Vector3(-61.93f, 6.1f, -49.87f),
		new Vector3(-64.96f, 6.14f, -49.88f),
		new Vector3(-63.01f, 3.48f, -48.58f),
		new Vector3(-62.73f, 4.63f, -48.24f),
		new Vector3(-62.62f, 6.18f, -47.6f),
		new Vector3(-61.94f, 8.19f, -46.82f),
		new Vector3(-62.57f, 8.78f, -46.42f),
		new Vector3(-61.79f, 9.4f, -46.36f),
		new Vector3(-62.47f, 9.91f, -46.02f),
		new Vector3(-61.74f, 10.39f, -45.95f),
		new Vector3(-62.66f, 2.95f, -48.75f),
		new Vector3(-62.51f, 4.04f, -48.36f),
		new Vector3(-62.36f, 5.03f, -48f),
		new Vector3(-62.95f, 5.55f, -47.64f),
		new Vector3(-62.88f, 6.64f, -47.22f),
		new Vector3(-62.14f, 7.17f, -47.19f),
		new Vector3(-62.77f, 7.68f, -46.86f),
		new Vector3(-61.59f, 11.38f, -45.57f),
		new Vector3(-62.33f, 10.93f, -45.63f),
		new Vector3(-62.21f, 11.89f, -45.32f),
		new Vector3(-61.38f, 12.48f, -45.11f),
		new Vector3(-62.07f, 12.98f, -44.83f),
		new Vector3(-61.32f, 13.6f, -44.8f),
		new Vector3(-61.63f, 13.99f, -44.37f),
		new Vector3(-60.69f, 15.75f, -45.2f),
		new Vector3(-59.68f, 17.32f, -44.95f),
		new Vector3(-60.77f, 16.75f, -44.67f),
		new Vector3(-62.12f, 16.05f, -44.44f),
		new Vector3(-63.44f, 15.35f, -44.07f),
		new Vector3(-63.96f, 14.94f, -43.05f),
		new Vector3(-63.57f, 14.94f, -41.71f),
		new Vector3(-63.04f, 14.95f, -40.19f),
		new Vector3(-61.84f, 15.6f, -40.23f),
		new Vector3(-59.2f, 17.45f, -43.79f),
		new Vector3(-58.8f, 17.38f, -42.27f),
		new Vector3(-58.91f, 17.11f, -40.97f),
		new Vector3(-59.95f, 16.56f, -40.73f),
		new Vector3(-58.94f, 14.69f, -42.95f),
		new Vector3(-44.89f, 7.25f, -44.65f),
		new Vector3(-45.61f, 7.13f, -45.34f),
		new Vector3(-46.46f, 6.93f, -46.23f),
		new Vector3(-47.22f, 7.17f, -47.16f),
		new Vector3(-47.78f, 7.37f, -47.88f),
		new Vector3(-48.52f, 7.53f, -48.7f),
		new Vector3(-54.28f, 10.55f, -42.63f),
		new Vector3(-55.48f, 10.99f, -42.06f),
		new Vector3(-56.62f, 10.52f, -41.6f),
		new Vector3(-60.89f, 9.52f, -40.47f),
		new Vector3(-51.59f, 9.31f, -38.81f),
		new Vector3(-52.67f, 9.49f, -38.62f),
		new Vector3(-53.88f, 9.59f, -38.61f),
		new Vector3(-55.05f, 9.52f, -38.98f),
		new Vector3(-60.26f, 10.36f, -39.33f),
		new Vector3(-59.9f, 10.36f, -38.19f),
		new Vector3(-59.33f, 10.08f, -37.16f),
		new Vector3(-60.35f, 11.76f, -36.74f),
		new Vector3(-58.65f, 9.75f, -35.86f),
		new Vector3(-57.9f, 9.92f, -34.59f),
		new Vector3(-61.35f, 11.84f, -41.04f),
		new Vector3(-60.1f, 11.76f, -41.06f),
		new Vector3(-61.4f, 12.95f, -40f),
		new Vector3(-62.72f, 13.12f, -40.14f),
		new Vector3(-64.04f, 12.96f, -40.05f),
		new Vector3(-65.55f, 12.64f, -40.45f),
		new Vector3(-61.59f, 10.37f, -41.11f),
		new Vector3(-62.42f, 11.39f, -41.64f),
		new Vector3(-63.25f, 12.59f, -41.82f),
		new Vector3(-50.09f, 7.41f, -37.96f),
		new Vector3(-48.76f, 7.52f, -37.45f),
		new Vector3(-47.84f, 7.68f, -36.63f),
		new Vector3(-47.07f, 7.75f, -35.4f),
		new Vector3(-51.09f, 10.66f, -39.56f),
		new Vector3(-51.23f, 10.65f, -40.65f),
		new Vector3(-51.69f, 10.42f, -41.83f),
		new Vector3(-52.11f, 10.16f, -43.2f),
		new Vector3(-52.59f, 9.93f, -44.35f),
		new Vector3(-53.02f, 10.1f, -45.4f),
		new Vector3(-53.78f, 10.19f, -46.72f),
		new Vector3(-50.58f, 12.34f, -42.7f),
		new Vector3(-51.47f, 12.73f, -38.01f),
		new Vector3(-52.5f, 13.03f, -37.64f),
		new Vector3(-53.4f, 13.03f, -36.67f),
		new Vector3(-54.64f, 13.2f, -35.92f),
		new Vector3(-56.21f, 13.18f, -35.46f),
		new Vector3(-49.74f, 13.92f, -38.38f),
		new Vector3(-48.44f, 14.07f, -38.17f),
		new Vector3(-47.1f, 13.89f, -38.27f),
		new Vector3(-50.45f, 10.19f, -37.62f),
		new Vector3(-49.54f, 10.84f, -37.17f),
		new Vector3(-48.8f, 11.74f, -36.54f),
		new Vector3(-48.13f, 13.12f, -36.26f),
		new Vector3(-45.75f, 13.83f, -37.93f),
		new Vector3(-44.41f, 13.69f, -37.32f),
		new Vector3(-51.14f, 15.46f, -39.78f),
		new Vector3(-51.3f, 15.3f, -40.88f),
		new Vector3(-51.92f, 14.9f, -42.35f),
		new Vector3(-52.55f, 15.12f, -43.75f),
		new Vector3(-51.93f, 17.12f, -38.71f),
		new Vector3(-53.22f, 17.96f, -39.01f),
		new Vector3(-54.5f, 18.83f, -39.33f),
		new Vector3(-55.85f, 19.34f, -40.12f),
		new Vector3(-52.87f, 17.41f, -40.81f),
		new Vector3(-51.79f, 18.55f, -42.28f),
		new Vector3(-51.11f, 18.2f, -40.75f),
		new Vector3(-50.79f, 18.17f, -39.54f),
		new Vector3(-50.09f, 19f, -39.07f),
		new Vector3(-49.4f, 19.4f, -39.78f),
		new Vector3(-48.24f, 19.41f, -40.4f),
		new Vector3(-47.04f, 19.92f, -40.98f),
		new Vector3(-50.83f, 19.37f, -37.85f),
		new Vector3(-50.83f, 19.6f, -36.71f),
		new Vector3(-50.59f, 19.39f, -35.54f),
		new Vector3(-50.63f, 19.22f, -34.47f),
		new Vector3(-50.74f, 19f, -33.36f),
		new Vector3(-50.72f, 22.49f, -38.19f),
		new Vector3(-51.04f, 23.08f, -37.57f),
		new Vector3(-51.11f, 23.53f, -36.48f),
		new Vector3(-51.37f, 23.94f, -35.54f),
		new Vector3(-51.72f, 24.43f, -34.63f),
		new Vector3(-50.76f, 27.38f, -38.5f),
		new Vector3(-41.52f, 22.38f, -41.26f),
		new Vector3(-59.4f, 16.77f, -37.27f),
		new Vector3(-60.01f, 16.49f, -38.37f),
		new Vector3(-60.44f, 16.5f, -39.28f),
		new Vector3(-61.05f, 17.16f, -39.69f),
		new Vector3(-61.77f, 17.47f, -38.95f),
		new Vector3(-62.65f, 17.61f, -38.19f),
		new Vector3(-63.62f, 18.09f, -37.7f),
		new Vector3(-60.53f, 20.3f, -40.85f),
		new Vector3(-60.47f, 20.94f, -42f),
		new Vector3(-60.22f, 21.38f, -43.19f),
		new Vector3(-60.6f, 23.35f, -40.23f),
		new Vector3(-59.65f, 15.66f, -39.98f),
		new Vector3(-58.72f, 16.08f, -40.05f),
		new Vector3(-57.57f, 16.97f, -39.95f),
		new Vector3(-56.29f, 17.42f, -39.45f),
		new Vector3(-69.53f, 8.47f, -69.77f),
		new Vector3(-69.5f, 8.44f, -70.87f),
		new Vector3(-67.75f, 11.29f, -79.08f),
		new Vector3(-66.69f, 11.3f, -78.62f),
		new Vector3(-65.54f, 11.09f, -78.35f),
		new Vector3(-64.21f, 10.37f, -78.41f),
		new Vector3(-67.98f, 13.14f, -79.36f),
		new Vector3(-64.78f, 14.57f, -78.74f),
		new Vector3(-64.48f, 14.84f, -77.64f),
		new Vector3(-64.23f, 15.35f, -76.72f),
		new Vector3(-63.8f, 16.38f, -75.85f),
		new Vector3(-63.49f, 17.43f, -75.14f),
		new Vector3(-62.96f, 18.36f, -73.91f),
		new Vector3(-62.6f, 19.11f, -72.89f),
		new Vector3(-56.6f, 18.03f, -73.17f),
		new Vector3(-55.31f, 17.55f, -73.69f),
		new Vector3(-54.55f, 16.52f, -73.31f),
		new Vector3(-54.77f, 16.71f, -72.44f),
		new Vector3(-54.49f, 17.01f, -69.74f),
		new Vector3(-59.62f, 18.56f, -72.65f),
		new Vector3(-58.45f, 18.05f, -72.82f),
		new Vector3(-60.44f, 8.88f, -81.86f),
		new Vector3(-61.26f, 9.09f, -82.7f),
		new Vector3(-61.35f, 12.94f, -84.33f),
		new Vector3(-62.53f, 21.26f, -86.29f),
		new Vector3(-62.18f, 21.06f, -85.19f),
		new Vector3(-61.85f, 21.07f, -84.22f),
		new Vector3(-62.18f, 21.01f, -82.92f),
		new Vector3(-62.41f, 21.04f, -81.65f),
		new Vector3(-62.68f, 21.1f, -80.42f),
		new Vector3(-63.4f, 21.12f, -79.55f),
		new Vector3(-64.55f, 21.18f, -79.22f),
		new Vector3(-65.76f, 21.12f, -79.21f),
		new Vector3(-67.11f, 21.06f, -79.56f),
		new Vector3(-68.43f, 21f, -79.93f),
		new Vector3(-69.29f, 21.12f, -81.14f),
		new Vector3(-69.87f, 21.24f, -82.72f),
		new Vector3(-69.98f, 21.16f, -83.87f),
		new Vector3(-70.01f, 20.9f, -85.31f),
		new Vector3(-69.66f, 20.8f, -86.63f),
		new Vector3(-68.38f, 21.19f, -87.02f),
		new Vector3(-67.38f, 21.45f, -87.41f),
		new Vector3(-66.24f, 21.59f, -87.6f),
		new Vector3(-65.04f, 21.55f, -87.49f),
		new Vector3(-63.68f, 21.4f, -87.3f),
		new Vector3(-70.03f, 14.96f, -84.01f),
		new Vector3(-70.99f, 15.24f, -84.35f),
		new Vector3(-72.17f, 15.29f, -84.65f),
		new Vector3(-73.3f, 15.66f, -84.9f),
		new Vector3(-74.25f, 16.39f, -85.28f),
		new Vector3(-75.15f, 17.21f, -85.63f),
		new Vector3(-76.33f, 17.78f, -85.91f),
		new Vector3(-77.81f, 18.37f, -86.33f),
		new Vector3(-69.57f, 15.69f, -81.39f),
		new Vector3(-70.38f, 16.34f, -80.95f),
		new Vector3(-71.27f, 17.12f, -80.65f),
		new Vector3(-72.15f, 17.8f, -80.12f),
		new Vector3(-72.86f, 18.16f, -79.26f),
		new Vector3(-73.52f, 18.56f, -78.37f),
		new Vector3(-74.19f, 18.85f, -77.36f),
		new Vector3(-74.81f, 19.11f, -76.43f),
		new Vector3(-75.61f, 19.57f, -75.59f),
		new Vector3(-76.46f, 20.16f, -75.01f),
		new Vector3(-77.27f, 20.69f, -74.43f),
		new Vector3(-78.06f, 21.19f, -73.59f),
		new Vector3(-78.67f, 21.81f, -72.88f),
		new Vector3(-63.21f, 9.84f, -79.56f),
		new Vector3(-71.05f, 2.96f, -78.4f),
		new Vector3(-69.93f, 3.52f, -77.92f),
		new Vector3(-68.12f, 4.47f, -77.27f),
		new Vector3(-66.14f, 5.6f, -77.08f),
		new Vector3(-64.36f, 6.57f, -77.59f),
		new Vector3(-62.93f, 7.42f, -78.47f),
		new Vector3(-61.8f, 7.92f, -79.36f),
		new Vector3(-60.71f, 8.51f, -80.36f),
		new Vector3(-48.69f, 6.8f, -79.09f),
		new Vector3(-47.29f, 6.89f, -79.23f),
		new Vector3(-46.01f, 6.95f, -79.07f),
		new Vector3(-44.71f, 6.92f, -79f),
		new Vector3(-43.55f, 6.87f, -78.89f),
		new Vector3(-46.02f, 5.41f, -78.94f),
		new Vector3(-47.16f, 5.57f, -79.26f),
		new Vector3(-48.06f, 5.63f, -79.6f),
		new Vector3(-48.85f, 5.66f, -80.15f),
		new Vector3(-49.46f, 5.65f, -80.83f),
		new Vector3(-53.48f, 2.89f, -84.69f),
		new Vector3(-52.41f, 3.69f, -83.97f),
		new Vector3(-51.02f, 4.61f, -83.01f),
		new Vector3(-49.76f, 5.5f, -82.16f),
		new Vector3(-48.56f, 6.31f, -81.38f),
		new Vector3(-47.89f, 6.92f, -80.46f),
		new Vector3(-50.05f, 6.47f, -78.76f),
		new Vector3(-50.95f, 5.82f, -79.45f),
		new Vector3(-52.18f, 4.9f, -80.41f),
		new Vector3(-53.38f, 4.12f, -81.19f),
		new Vector3(-54.56f, 3.25f, -82.08f),
		new Vector3(-47.59f, 6.89f, -77.95f),
		new Vector3(-47.69f, 6.91f, -76.89f),
		new Vector3(-47.86f, 6.9f, -75.65f),
		new Vector3(-43.56f, 6.87f, -77.79f),
		new Vector3(-43.69f, 6.88f, -76.77f),
		new Vector3(-43.84f, 6.96f, -75.34f),
		new Vector3(-49.45f, 6.5f, -72.09f),
		new Vector3(-50.55f, 6.61f, -73.07f),
		new Vector3(-53.25f, 6.35f, -73.55f),
		new Vector3(-54.43f, 7.01f, -75.09f),
		new Vector3(-54.86f, 7.62f, -75.82f),
		new Vector3(-56.16f, 9.61f, -77.25f),
		new Vector3(-56.99f, 11.75f, -75.42f),
		new Vector3(-56.13f, 11.77f, -75.17f),
		new Vector3(-54.88f, 11.45f, -74.48f),
		new Vector3(-47.12f, 10.77f, -75.87f),
		new Vector3(-48.23f, 10.62f, -75.71f),
		new Vector3(-49.32f, 10.75f, -75.84f),
		new Vector3(-50.18f, 10.62f, -75.67f),
		new Vector3(-52.35f, 10.57f, -74.69f),
		new Vector3(-53.85f, 10.04f, -74.53f),
		new Vector3(-54.33f, 13.39f, -73.37f),
		new Vector3(-54.57f, 13.4f, -72.21f),
		new Vector3(-54.42f, 12.74f, -69.56f),
		new Vector3(-54.24f, 13f, -68.07f),
		new Vector3(-53.61f, 12.24f, -68.72f),
		new Vector3(-52.7f, 12.09f, -68.37f),
		new Vector3(-51.61f, 12.1f, -67.82f),
		new Vector3(-50.72f, 12.36f, -67.44f),
		new Vector3(-50.08f, 12.64f, -67.02f),
		new Vector3(-48.99f, 12.65f, -66.05f),
		new Vector3(-48.03f, 12.25f, -65.03f),
		new Vector3(-48.2f, 9.27f, -65.11f),
		new Vector3(-48.74f, 9.66f, -64.2f),
		new Vector3(-48.96f, 9.79f, -63.24f),
		new Vector3(-49.03f, 9.78f, -62.23f),
		new Vector3(-49.31f, 9.9f, -61.13f),
		new Vector3(-49.74f, 9.92f, -60.15f),
		new Vector3(-50.45f, 9.76f, -59.14f),
		new Vector3(-50.35f, 6.83f, -51.43f),
		new Vector3(-51f, 7.45f, -51.89f),
		new Vector3(-52.54f, 8.89f, -52.11f),
		new Vector3(-53.22f, 9.94f, -52.18f),
		new Vector3(-42.51f, 5.32f, -48.72f),
		new Vector3(-42.42f, 5.45f, -47.83f),
		new Vector3(-42.51f, 5.48f, -45.65f),
		new Vector3(-43.76f, 5.6f, -43.64f),
		new Vector3(-41.96f, 5.58f, -41.84f),
		new Vector3(-48.6f, 9.1f, -47.24f),
		new Vector3(-57.76f, 4.67f, -59.09f),
		new Vector3(-57.94f, 4.67f, -61f),
		new Vector3(-58.04f, 4.66f, -62.85f),
		new Vector3(-58.32f, 4.77f, -64.56f),
		new Vector3(-58.67f, 4.94f, -66.36f),
		new Vector3(-59.99f, 5.88f, -66.23f),
		new Vector3(-61.22f, 6.72f, -66.11f),
		new Vector3(-62.46f, 7.56f, -66.1f),
		new Vector3(-63.74f, 6.67f, -66.04f),
		new Vector3(-65.22f, 5.6f, -65.91f),
		new Vector3(-66.74f, 4.51f, -65.75f),
		new Vector3(-66.6f, 4.56f, -64.39f),
		new Vector3(-66.45f, 4.61f, -63.04f),
		new Vector3(-66.24f, 4.69f, -61.12f),
		new Vector3(-67.05f, 5.6f, -61.07f),
		new Vector3(-66.38f, 5.48f, -60.36f),
		new Vector3(-66.23f, 4.61f, -59.72f),
		new Vector3(-66.12f, 4.59f, -58.55f),
		new Vector3(-65.14f, 5.28f, -58.32f),
		new Vector3(-64.22f, 5.92f, -58.43f),
		new Vector3(-63.44f, 6.48f, -58.56f),
		new Vector3(-62.27f, 7.29f, -58.55f),
		new Vector3(-61.55f, 7.37f, -58.64f),
		new Vector3(-60.57f, 6.64f, -58.62f),
		new Vector3(-59.7f, 6.04f, -58.71f),
		new Vector3(-58.66f, 5.32f, -58.78f),
		new Vector3(-69.61f, 5.45f, -61.69f),
		new Vector3(-70.62f, 5.11f, -62.25f),
		new Vector3(-57.16f, 6.55f, -70.5f),
		new Vector3(-55.91f, 6.43f, -70.01f),
		new Vector3(-54.63f, 6.2f, -69.48f),
		new Vector3(-53.54f, 6.34f, -68.83f),
		new Vector3(-52.43f, 6.58f, -68.27f),
		new Vector3(-51.65f, 8.02f, -68.58f),
		new Vector3(-51.37f, 6.78f, -67.78f),
		new Vector3(-50.21f, 6.98f, -67.18f),
		new Vector3(-49.11f, 7.02f, -66.16f),
		new Vector3(-51.38f, 9.08f, -69.57f),
		new Vector3(-50.85f, 10.09f, -70.17f),
		new Vector3(-54.13f, 7.83f, -73.65f),
		new Vector3(-54.56f, 7.68f, -71.12f),
		new Vector3(-54.47f, 7.44f, -69.85f),
		new Vector3(-54.34f, 7.23f, -68.66f),
		new Vector3(-54.32f, 6.92f, -67.15f),
		new Vector3(-54.16f, 7.07f, -66.17f),
		new Vector3(-54.03f, 7.27f, -65.05f),
		new Vector3(-53.74f, 7.25f, -63.91f),
		new Vector3(-55.17f, 8.82f, -69.85f),
		new Vector3(-56.18f, 10.02f, -69.54f),
		new Vector3(-56.8f, 10.81f, -69.69f),
		new Vector3(-48.91f, 5.31f, -65.39f),
		new Vector3(-49.76f, 5.66f, -64.85f),
		new Vector3(-50.32f, 5.62f, -63.83f),
		new Vector3(-51.47f, 5.82f, -62.99f),
		new Vector3(-52.76f, 5.75f, -62.53f),
		new Vector3(-47.75f, 5.97f, -65.45f),
		new Vector3(-47.01f, 6.61f, -65.22f),
		new Vector3(-46.07f, 7.23f, -65.54f),
		new Vector3(-45.42f, 7.82f, -65.64f),
		new Vector3(-44.81f, 8.58f, -65.66f),
		new Vector3(-44.14f, 9.9f, -65.9f),
		new Vector3(-45.69f, 10.27f, -65.48f),
		new Vector3(-45.35f, 9.38f, -66.2f),
		new Vector3(-44.99f, 8.2f, -66.71f),
		new Vector3(-43.96f, 6.93f, -67.64f),
		new Vector3(-43.46f, 6.39f, -68.48f),
		new Vector3(-42.72f, 5.68f, -68.61f),
		new Vector3(-41.81f, 5.13f, -69.49f),
		new Vector3(-41.49f, 5.45f, -70.37f),
		new Vector3(-41.36f, 5.63f, -72.88f),
		new Vector3(-40.55f, 5.49f, -74.07f),
		new Vector3(-37.24f, 6.55f, -74.49f),
		new Vector3(-38.52f, 6.47f, -75.12f),
		new Vector3(-39.7f, 6.27f, -75.29f),
		new Vector3(-39.22f, 7.39f, -75.84f),
		new Vector3(-38.94f, 7.76f, -76.59f),
		new Vector3(-37.8f, 6.41f, -75.34f),
		new Vector3(-37.81f, 6.49f, -76.46f),
		new Vector3(-38.24f, 6.42f, -77.37f),
		new Vector3(-38.49f, 6.12f, -78.43f),
		new Vector3(-38.16f, 6.67f, -79.13f),
		new Vector3(-37.84f, 7.42f, -80.09f),
		new Vector3(-37.55f, 8.31f, -80.9f),
		new Vector3(-37.55f, 9.27f, -81.4f),
		new Vector3(-38.41f, 4.7f, -79.48f),
		new Vector3(-38.22f, 4.86f, -80.56f),
		new Vector3(-37.62f, 4.87f, -81.74f),
		new Vector3(-36.12f, 4.39f, -74.77f),
		new Vector3(-35.36f, 4.38f, -75.28f),
		new Vector3(-34.18f, 4.37f, -75.46f),
		new Vector3(-34.35f, 2.46f, -69.46f),
		new Vector3(-35.19f, 2.62f, -69.15f),
		new Vector3(-36.25f, 2.66f, -68.68f),
		new Vector3(-37.41f, 2.66f, -68.83f),
		new Vector3(-30.45f, 4.58f, -72.97f),
		new Vector3(-31.49f, 4.68f, -72.37f),
		new Vector3(-32.23f, 4.53f, -71.45f),
		new Vector3(-32.79f, 4.42f, -70.27f),
		new Vector3(-32.62f, 5.66f, -69.37f),
		new Vector3(-31.71f, 5.68f, -68.77f),
		new Vector3(-30.56f, 5.46f, -68.46f),
		new Vector3(-29.51f, 5.27f, -68.2f),
		new Vector3(-28.53f, 5.06f, -67.87f),
		new Vector3(-27.61f, 5f, -67.59f),
		new Vector3(-26.64f, 5.2f, -67.37f),
		new Vector3(-25.44f, 5.24f, -67.2f),
		new Vector3(-30.41f, 6.49f, -67.86f),
		new Vector3(-30.54f, 7.86f, -66.79f),
		new Vector3(-31.02f, 6.98f, -69.88f),
		new Vector3(-30.37f, 6.81f, -68.59f),
		new Vector3(-29.98f, 6.9f, -67.35f),
		new Vector3(-29.6f, 7.16f, -66.35f),
		new Vector3(-29.2f, 7.33f, -65.17f),
		new Vector3(-28.98f, 7.31f, -64.01f),
		new Vector3(-29.34f, 6.18f, -63.71f),
		new Vector3(-30.21f, 6.4f, -63.66f),
		new Vector3(-31.65f, 6.54f, -63.59f),
		new Vector3(-32.54f, 6.47f, -64.01f),
		new Vector3(-28.13f, 4.75f, -63.23f),
		new Vector3(-27.33f, 4.83f, -62.79f),
		new Vector3(-26.38f, 4.96f, -61.97f),
		new Vector3(-25.88f, 4.95f, -61.17f),
		new Vector3(-29.02f, 8.07f, -66.55f),
		new Vector3(-28.11f, 9.37f, -66.91f),
		new Vector3(-28.69f, 6.75f, -63.05f),
		new Vector3(-28.06f, 7.31f, -62.56f),
		new Vector3(-27.34f, 8.01f, -62.06f),
		new Vector3(-26.71f, 9.23f, -61.8f),
		new Vector3(-23.99f, 9.72f, -62.68f),
		new Vector3(-24.88f, 9.85f, -63.11f),
		new Vector3(-26.04f, 9.88f, -63.36f),
		new Vector3(-27.23f, 10.06f, -63.25f),
		new Vector3(-28.41f, 9.82f, -63.57f),
		new Vector3(-29.15f, 8.87f, -63.39f),
		new Vector3(-29.97f, 9.18f, -63.02f),
		new Vector3(-30.81f, 9.21f, -62.17f),
		new Vector3(-31.96f, 9.35f, -61.44f),
		new Vector3(-33.1f, 9.32f, -61.15f),
		new Vector3(-28.77f, 8.81f, -60.26f),
		new Vector3(-29.94f, 8.96f, -60.3f),
		new Vector3(-33.3f, 8.36f, -58.91f),
		new Vector3(-32.12f, 8.81f, -59.18f),
		new Vector3(-34.39f, 9.3f, -59.64f),
		new Vector3(-34.42f, 6.11f, -58.92f),
		new Vector3(-35.49f, 10.15f, -59.8f),
		new Vector3(-37.18f, 11.99f, -60.14f),
		new Vector3(-37.81f, 13.13f, -60.17f),
		new Vector3(-36.45f, 14.27f, -58.35f),
		new Vector3(-38.48f, 13.99f, -57.48f),
		new Vector3(-39.58f, 14.01f, -57.25f),
		new Vector3(-41.02f, 13.68f, -57.46f),
		new Vector3(-40.7f, 13.23f, -56.52f),
		new Vector3(-41.6f, 13.72f, -58.61f),
		new Vector3(-46.42f, 13.62f, -59.55f),
		new Vector3(-45.33f, 13.21f, -59.42f),
		new Vector3(-44.42f, 12.71f, -59.57f),
		new Vector3(-43.27f, 11.83f, -59.79f),
		new Vector3(-43.75f, 11.98f, -60.29f),
		new Vector3(-44.54f, 12.07f, -61.09f),
		new Vector3(-37.52f, 9.03f, -61.16f),
		new Vector3(-38.65f, 9.24f, -61.19f),
		new Vector3(-39.8f, 9.22f, -60.9f),
		new Vector3(-40.85f, 9.43f, -60.28f),
		new Vector3(-41.96f, 9.18f, -60.14f),
		new Vector3(-39.55f, 8.67f, -59.29f),
		new Vector3(-40.1f, 7.73f, -59.16f),
		new Vector3(-40.84f, 6.83f, -59.33f),
		new Vector3(-41.88f, 6.2f, -59.5f),
		new Vector3(-45.63f, 5.78f, -58.96f),
		new Vector3(-44.55f, 5.84f, -59.08f),
		new Vector3(-43.72f, 5.75f, -59.57f),
		new Vector3(-42.72f, 5.5f, -59.99f),
		new Vector3(-43.66f, 7.65f, -62.97f),
		new Vector3(-42.43f, 8.26f, -59.43f),
		new Vector3(-43.18f, 8.57f, -58.74f),
		new Vector3(-43.6f, 8.55f, -57.58f),
		new Vector3(-44.21f, 8.72f, -56.7f),
		new Vector3(-45.12f, 8.6f, -56.11f),
		new Vector3(-43.02f, 7.1f, -50.1f),
		new Vector3(-44.91f, 7.38f, -52.51f),
		new Vector3(-45.79f, 6.53f, -52.06f),
		new Vector3(-46.85f, 6.69f, -52.11f),
		new Vector3(-49.16f, 6.37f, -51.11f),
		new Vector3(-49.62f, 7.69f, -50.59f),
		new Vector3(-48.22f, 8.13f, -47.85f),
		new Vector3(-42.91f, 8.34f, -48.09f),
		new Vector3(-42.9f, 7.57f, -49.08f),
		new Vector3(-42.74f, 9.95f, -46.59f),
		new Vector3(-42.45f, 10.78f, -46.14f),
		new Vector3(-41.3f, 8.21f, -40.7f),
		new Vector3(-41.12f, 8.07f, -38.66f),
		new Vector3(-41.32f, 8.83f, -38.05f),
		new Vector3(-42.37f, 10.09f, -37.72f),
		new Vector3(-40.73f, 7.77f, -37.05f),
		new Vector3(-40.45f, 7.61f, -35.81f),
		new Vector3(-40.06f, 7.9f, -34.43f),
		new Vector3(-40.84f, 6.99f, -40.98f),
		new Vector3(-40.25f, 7.22f, -40.78f),
		new Vector3(-38.35f, 7.37f, -40.78f),
		new Vector3(-37.48f, 7.25f, -40.22f),
		new Vector3(-35.94f, 5.52f, -45.19f),
		new Vector3(-35.41f, 5.33f, -46.22f),
		new Vector3(-34.75f, 5.52f, -47.39f),
		new Vector3(-34.12f, 5.74f, -48.47f),
		new Vector3(-33.18f, 4.98f, -48.76f),
		new Vector3(-32.23f, 5.11f, -47.9f),
		new Vector3(-31.89f, 5.21f, -46.92f),
		new Vector3(-33.15f, 5.6f, -49.93f),
		new Vector3(-33.32f, 6.18f, -50.72f),
		new Vector3(-33.5f, 7.2f, -51.3f),
		new Vector3(-30.37f, 7.16f, -48.14f),
		new Vector3(-31.2f, 7.18f, -48.66f),
		new Vector3(-32.03f, 7.08f, -48.89f),
		new Vector3(-32.8f, 7.03f, -49.13f),
		new Vector3(-33.73f, 7.56f, -49.69f),
		new Vector3(-34.17f, 7.69f, -50.49f),
		new Vector3(-34.81f, 7.58f, -51.22f),
		new Vector3(-35.22f, 7.44f, -52.37f),
		new Vector3(-32.66f, 8.11f, -55.43f),
		new Vector3(-33.1f, 8.43f, -54.43f),
		new Vector3(-33.46f, 7.82f, -53.37f),
		new Vector3(-41.28f, 8.32f, -51.55f),
		new Vector3(-40.76f, 8.12f, -52.55f),
		new Vector3(-40.23f, 7.97f, -53.41f),
		new Vector3(-39.67f, 7.71f, -54.42f),
		new Vector3(-39.28f, 7.88f, -55.38f),
		new Vector3(-38.79f, 8f, -56.57f),
		new Vector3(-40.37f, 9.21f, -52.26f),
		new Vector3(-39.49f, 10.22f, -51.89f),
		new Vector3(-42.43f, 11.4f, -49.06f),
		new Vector3(-41.91f, 11.69f, -48.03f),
		new Vector3(-40.14f, 11.44f, -45.91f),
		new Vector3(-39.72f, 11.19f, -44.57f),
		new Vector3(-36.49f, 10.34f, -43.12f),
		new Vector3(-37.75f, 10.36f, -43.02f),
		new Vector3(-40.15f, 10.18f, -41.71f),
		new Vector3(-42.23f, 10.94f, -41.31f),
		new Vector3(-42.92f, 11.15f, -41.9f),
		new Vector3(-45.3f, 10.91f, -42.21f),
		new Vector3(-46.34f, 10.73f, -42.9f),
		new Vector3(-43.27f, 10.19f, -43.28f),
		new Vector3(-41.42f, 7.76f, -41.94f),
		new Vector3(-42.88f, 9.53f, -43.21f),
		new Vector3(-42.1f, 8.23f, -42.27f),
		new Vector3(-31.31f, 13.12f, -62.8f),
		new Vector3(-30.5f, 13.17f, -63.68f),
		new Vector3(-29.49f, 13.05f, -64.4f),
		new Vector3(-32.5f, 13.01f, -60.59f),
		new Vector3(-33.61f, 12.44f, -59.24f),
		new Vector3(-33.34f, 10.17f, -58.28f),
		new Vector3(-32.3f, 10.1f, -56.52f),
		new Vector3(-31.38f, 9.87f, -55.54f),
		new Vector3(-30.55f, 9.74f, -54.74f),
		new Vector3(-29.84f, 9.46f, -53.93f),
		new Vector3(-28.97f, 9.34f, -53.11f),
		new Vector3(-28.14f, 9.57f, -52.18f),
		new Vector3(-27.24f, 9.69f, -51.35f),
		new Vector3(-26.38f, 9.57f, -50.89f),
		new Vector3(-31.66f, 11.18f, -54.99f),
		new Vector3(-32.2f, 12.31f, -54.07f),
		new Vector3(-28.8f, 14.25f, -62.95f),
		new Vector3(-28.83f, 14.39f, -61.97f),
		new Vector3(-28.62f, 14.16f, -60.64f),
		new Vector3(-28.75f, 13.94f, -59.48f),
		new Vector3(-27.84f, 14.25f, -64.4f),
		new Vector3(-26.94f, 14.26f, -64.95f),
		new Vector3(-25.74f, 14.68f, -65.57f),
		new Vector3(-29.39f, 13.48f, -66.31f),
		new Vector3(-29.06f, 13.32f, -65.18f),
		new Vector3(-48.21f, 8.94f, -73.14f),
		new Vector3(-48.73f, 10.35f, -71.21f),
		new Vector3(-49.35f, 12.02f, -69.01f),
		new Vector3(-44.92f, 8.6f, -72.87f),
		new Vector3(-45.25f, 9.46f, -71.58f),
		new Vector3(-45.8f, 10.74f, -69.88f),
		new Vector3(-46.32f, 12.33f, -67.72f),
		new Vector3(-46.4f, 13.58f, -65.65f),
		new Vector3(-46.8f, 13.6f, -63.75f),
		new Vector3(-47.27f, 13.6f, -62.02f),
		new Vector3(-50.04f, 13.61f, -62.29f),
		new Vector3(-51.5f, 13.64f, -62.82f),
		new Vector3(-51.04f, 13.6f, -64.35f),
		new Vector3(-50.86f, 13.61f, -65.37f),
		new Vector3(-50.37f, 13.66f, -66.7f),
		new Vector3(-48.18f, 12.76f, -59.99f),
		new Vector3(-48.57f, 12.42f, -58.42f),
		new Vector3(-49.21f, 12.6f, -56.64f),
		new Vector3(-49.75f, 13.17f, -54.87f),
		new Vector3(-51.58f, 13.52f, -54.67f),
		new Vector3(-51.28f, 12.92f, -55.97f),
		new Vector3(-50.82f, 12.49f, -57.66f),
		new Vector3(-50.42f, 12.58f, -58.87f),
		new Vector3(-49.76f, 12.9f, -60.98f),
		new Vector3(-49.78f, 13.59f, -53.79f),
		new Vector3(-48.81f, 13.64f, -53.48f),
		new Vector3(-47.71f, 13.6f, -52.94f),
		new Vector3(-48.06f, 13.6f, -52f),
		new Vector3(-48.57f, 13.6f, -50.27f),
		new Vector3(-49.09f, 13.64f, -49.06f),
		new Vector3(-50.1f, 13.6f, -49.36f),
		new Vector3(-51.09f, 13.6f, -49.75f),
		new Vector3(-52.34f, 13.59f, -50.1f),
		new Vector3(-52.92f, 13.58f, -50.74f),
		new Vector3(-52.52f, 13.58f, -52.14f),
		new Vector3(-52.09f, 13.6f, -53.41f),
		new Vector3(-41.09f, 14.33f, -63.85f),
		new Vector3(-42.47f, 14.35f, -63.79f),
		new Vector3(-43.88f, 14.34f, -63.71f),
		new Vector3(-44.44f, 14.34f, -62.75f),
		new Vector3(-44.39f, 14.36f, -61.42f),
		new Vector3(-44.34f, 14.34f, -59.88f),
		new Vector3(-43.19f, 14.35f, -59.39f),
		new Vector3(-40.5f, 14.34f, -59.46f),
		new Vector3(-39.97f, 14.35f, -60.71f),
		new Vector3(-40.08f, 14.36f, -62.36f),
		new Vector3(-40.12f, 14.33f, -63.74f),
		new Vector3(-35.56f, 14.4f, -57.39f),
		new Vector3(-34.25f, 14.41f, -57.9f),
		new Vector3(-32.68f, 14.41f, -58.79f),
		new Vector3(-31.78f, 14.4f, -59.34f),
		new Vector3(-32.35f, 14.4f, -60.53f),
		new Vector3(-32.99f, 14.4f, -61.75f),
		new Vector3(-33.67f, 14.39f, -62.96f),
		new Vector3(-34.94f, 14.4f, -62.53f),
		new Vector3(-35.87f, 14.39f, -61.99f),
		new Vector3(-37.26f, 14.41f, -61.35f),
		new Vector3(-37.02f, 14.43f, -60.03f),
		new Vector3(-28.72f, 14.06f, -65.1f),
		new Vector3(-29.97f, 14.06f, -62.86f),
		new Vector3(-31.29f, 14.09f, -63.95f),
		new Vector3(-30.42f, 14.06f, -65.1f),
		new Vector3(-29.87f, 14.07f, -65.95f),
		new Vector3(-35.04f, 12.53f, -66.07f),
		new Vector3(-35.78f, 12.55f, -66.94f),
		new Vector3(-36.41f, 12.53f, -67.79f),
		new Vector3(-37.27f, 12.56f, -68.87f),
		new Vector3(-37.23f, 12.52f, -69.82f),
		new Vector3(-36.24f, 12.53f, -70.51f),
		new Vector3(-35.28f, 12.51f, -71.28f),
		new Vector3(-34.27f, 12.53f, -71.99f),
		new Vector3(-33.61f, 12.53f, -71.1f),
		new Vector3(-32.89f, 12.52f, -70.17f),
		new Vector3(-32.1f, 12.54f, -69.07f),
		new Vector3(-32.26f, 12.54f, -68.23f),
		new Vector3(-33.16f, 12.54f, -67.46f),
		new Vector3(-34.05f, 12.56f, -66.81f),
		new Vector3(-37.95f, 11.39f, -72.15f),
		new Vector3(-38.68f, 11.37f, -73.34f),
		new Vector3(-39.2f, 11.4f, -74.39f),
		new Vector3(-38.24f, 11.38f, -75.11f),
		new Vector3(-37.16f, 11.43f, -75.76f),
		new Vector3(-37.1f, 11.4f, -72.65f),
		new Vector3(-36.1f, 11.42f, -73.37f),
		new Vector3(-36.39f, 11.44f, -74.66f),
		new Vector3(-37.47f, 11.73f, -74.93f),
		new Vector3(-36.95f, 12.37f, -75.33f),
		new Vector3(-37f, 12.52f, -76.58f),
		new Vector3(-36.89f, 12.84f, -77.68f),
		new Vector3(-33.46f, 3.96f, -49.86f),
		new Vector3(-33.62f, 4f, -50.93f),
		new Vector3(-33.42f, 3.99f, -51.87f),
		new Vector3(-37.26f, 15.62f, -39.2f),
		new Vector3(-37.97f, 15.25f, -39.91f),
		new Vector3(-39f, 14.67f, -40.42f),
		new Vector3(-40.95f, 13.57f, -41f),
		new Vector3(-41.38f, 12.28f, -40.38f),
		new Vector3(-41.27f, 12.28f, -39.76f),
		new Vector3(-40.89f, 11.88f, -37.61f),
		new Vector3(-40.56f, 11.97f, -36.68f),
		new Vector3(-40.79f, 15.27f, -45.4f),
		new Vector3(-41.82f, 15.22f, -40.8f),
		new Vector3(-42.4f, 15.53f, -40.53f),
		new Vector3(-44.93f, 16.04f, -39.5f),
		new Vector3(-41.14f, 15.72f, -42.24f),
		new Vector3(-41.13f, 18.41f, -41.6f),
		new Vector3(-40.92f, 18.89f, -42.19f),
		new Vector3(-40.13f, 19.77f, -44.14f),
		new Vector3(-43.1f, 16.63f, -49.14f),
		new Vector3(-43.89f, 16.84f, -48.58f),
		new Vector3(-45.99f, 16.26f, -46.57f),
		new Vector3(-41.57f, 14.51f, -40.28f),
		new Vector3(-60.1f, 9.18f, -49.84f),
		new Vector3(-58.56f, 9.1f, -48.74f),
		new Vector3(-57.52f, 8.96f, -48.36f),
		new Vector3(-56.22f, 8.63f, -47.67f),
		new Vector3(-55.04f, 8.48f, -47.12f),
		new Vector3(-53.45f, 8.79f, -46.53f),
		new Vector3(-57.63f, 9.96f, -47.73f),
		new Vector3(-58.03f, 11.37f, -46.73f),
		new Vector3(-60.51f, 11.09f, -50.69f),
		new Vector3(-60.22f, 11.43f, -51.63f),
		new Vector3(-59.86f, 11.57f, -53.96f),
		new Vector3(-59.34f, 11.62f, -55.12f),
		new Vector3(-58.87f, 11.66f, -56.07f),
		new Vector3(-60.02f, 7.72f, -50.4f),
		new Vector3(-59.37f, 8.03f, -50.83f),
		new Vector3(-58.13f, 8.18f, -52.37f),
		new Vector3(-57.11f, 7.89f, -52.95f),
		new Vector3(-59.94f, 13.89f, -49.66f),
		new Vector3(-59.14f, 13.89f, -49.14f),
		new Vector3(-57.22f, 13.32f, -48.17f),
		new Vector3(-56.39f, 13.5f, -47.84f),
		new Vector3(-55.6f, 13.55f, -47.65f),
		new Vector3(-60.96f, 12.29f, -49.77f),
		new Vector3(-62.07f, 12.54f, -49.23f),
		new Vector3(-63.97f, 12.34f, -47.44f),
		new Vector3(-65.21f, 12.13f, -46.89f),
		new Vector3(-61.11f, 17.72f, -50.5f),
		new Vector3(-61.76f, 17.95f, -51.33f),
		new Vector3(-63.51f, 17.54f, -52.99f),
		new Vector3(-64.21f, 17.39f, -53.75f),
		new Vector3(-59.87f, 15.46f, -50.64f),
		new Vector3(-58.11f, 16.71f, -51.69f),
		new Vector3(-57.02f, 17.28f, -52.24f),
		new Vector3(-55.93f, 17.68f, -52.5f),
		new Vector3(-59.87f, 16.56f, -49.41f),
		new Vector3(-57.84f, 16.68f, -48.39f),
		new Vector3(-57.05f, 16.95f, -48.1f),
		new Vector3(-60.75f, 17.36f, -49.39f),
		new Vector3(-60.73f, 17.76f, -48.55f),
		new Vector3(-61.57f, 18.26f, -45.72f),
		new Vector3(-60.92f, 21.06f, -50.62f),
		new Vector3(-61.16f, 21.57f, -51.28f),
		new Vector3(-62.29f, 22.25f, -52.81f),
		new Vector3(-47.67f, 17.18f, -65.44f),
		new Vector3(-47f, 17.45f, -64.29f),
		new Vector3(-46.3f, 17.39f, -63.8f),
		new Vector3(-45.43f, 17.24f, -63.01f),
		new Vector3(-44.47f, 16.72f, -61.66f),
		new Vector3(-42.11f, 16.34f, -59.43f),
		new Vector3(-41.76f, 16.94f, -57.89f),
		new Vector3(-48.96f, 14.47f, -65.34f),
		new Vector3(-49.64f, 14.67f, -64.79f),
		new Vector3(-50.75f, 14.8f, -65.62f),
		new Vector3(-52.02f, 15.05f, -66.2f),
		new Vector3(-50.41f, 15.3f, -64.3f),
		new Vector3(-51.29f, 16.06f, -63.91f),
		new Vector3(-52.15f, 16.55f, -63.52f),
		new Vector3(-52.02f, 15.05f, -66.2f),
		new Vector3(-53.26f, 16.91f, -63.19f),
		new Vector3(-54.29f, 17.4f, -63.08f),
		new Vector3(-48.69f, 15.69f, -66.25f),
		new Vector3(-49.61f, 15.96f, -67.05f),
		new Vector3(-51f, 15.78f, -67.69f),
		new Vector3(-52.34f, 16.3f, -68.3f),
		new Vector3(-48.17f, 16.7f, -66.57f),
		new Vector3(-48.13f, 17.11f, -67.44f),
		new Vector3(-47.94f, 17.22f, -68.23f),
		new Vector3(-47.56f, 17.24f, -69.29f),
		new Vector3(-46.96f, 17.9f, -70.9f),
		new Vector3(-47.32f, 17.47f, -70.13f),
		new Vector3(-47.86f, 21.11f, -65.2f),
		new Vector3(-47.61f, 21.74f, -64.42f),
		new Vector3(-46.85f, 22.11f, -63.6f),
		new Vector3(-46.41f, 22.55f, -62.76f),
		new Vector3(-46.09f, 23.06f, -61.77f),
		new Vector3(-48.2f, 26.58f, -65.87f),
		new Vector3(-60.71f, 25.61f, -50.11f),
		new Vector3(-73.72f, 37.39f, -47.15f),
		new Vector3(-50.14f, 24.11f, -50.91f),
		new Vector3(-42.66f, 24.2f, -49.38f),
		new Vector3(-71f, 28.71f, -62.28f),
		new Vector3(-33.97f, 30.07f, -58.8f),
		new Vector3(-42.17f, 27.59f, -68.62f),
		new Vector3(-54.48f, 27.32f, -74.29f),
		new Vector3(-33.69f, 22.1f, -69.64f),
		new Vector3(-28.79f, 20.57f, -63.51f),
		new Vector3(-45.3f, 26.18f, -78.69f),
		new Vector3(-44.86f, 10.9f, -79.23f),
		new Vector3(-44.08f, 11.2f, -79.75f),
		new Vector3(-43.47f, 11.23f, -80.54f),
		new Vector3(-42.77f, 11.25f, -81.48f),
		new Vector3(-41.9f, 11.45f, -82.18f),
		new Vector3(-40.6f, 11.27f, -82.91f),
		new Vector3(-38.65f, 9.89f, -79.54f),
		new Vector3(-38.78f, 10.05f, -80.48f),
		new Vector3(-39.15f, 9.85f, -81.33f),
		new Vector3(-39.39f, 9.83f, -82.47f),
		new Vector3(-39.26f, 9.55f, -83.58f),
		new Vector3(-44.9f, 13.81f, -78.06f),
		new Vector3(-44.45f, 13.83f, -76.84f),
		new Vector3(-43.98f, 13.51f, -76.13f),
		new Vector3(-43.51f, 13.28f, -75.3f),
		new Vector3(-42.79f, 13.44f, -74.43f),
		new Vector3(-42.12f, 13.41f, -73.56f),
		new Vector3(-44.28f, 15.5f, -78.84f),
		new Vector3(-43.46f, 15.69f, -78.89f),
		new Vector3(-42.89f, 16.18f, -78.73f),
		new Vector3(-42.04f, 16.91f, -78.67f),
		new Vector3(-41.51f, 17.16f, -78.72f),
		new Vector3(-40.01f, 17.64f, -78.3f),
		new Vector3(-43.32f, 15.76f, -77.84f),
		new Vector3(-42.66f, 15.89f, -76.74f),
		new Vector3(-43.46f, 17.01f, -75.09f),
		new Vector3(-44.01f, 16.59f, -76.03f),
		new Vector3(-44.63f, 16.66f, -76.85f),
		new Vector3(-45.12f, 16.54f, -78.02f),
		new Vector3(-45.71f, 17.4f, -78.06f),
		new Vector3(-46.12f, 17.77f, -77.46f),
		new Vector3(-46.71f, 17.87f, -76.82f),
		new Vector3(-47.53f, 17.92f, -76.01f),
		new Vector3(-48.63f, 18.42f, -75.15f),
		new Vector3(-46.55f, 17.53f, -83.91f),
		new Vector3(-46.32f, 17.58f, -83.03f),
		new Vector3(-46.31f, 17.81f, -82.21f),
		new Vector3(-46.11f, 17.94f, -81.26f),
		new Vector3(-45.62f, 18.12f, -80.45f),
		new Vector3(-45.47f, 17.85f, -79.22f),
		new Vector3(-45.33f, 21.16f, -79.06f),
		new Vector3(-45.18f, 21.86f, -79.9f),
		new Vector3(-45.4f, 22.25f, -80.93f),
		new Vector3(-45.22f, 22.67f, -82.22f),
		new Vector3(-62.43f, 18.44f, -81.75f),
		new Vector3(-61.45f, 18.67f, -81.18f),
		new Vector3(-60.35f, 19.2f, -80.63f),
		new Vector3(-58.81f, 19.99f, -79.48f),
		new Vector3(-57.69f, 20.56f, -78.84f),
		new Vector3(-56.28f, 20.53f, -78.5f),
		new Vector3(-54.76f, 20.45f, -78.18f),
		new Vector3(-53.4f, 20.48f, -77.98f),
		new Vector3(-51.96f, 20.24f, -77.79f),
		new Vector3(-50.56f, 20.11f, -77.65f),
		new Vector3(-48.99f, 20f, -77.45f),
		new Vector3(-47.9f, 20.29f, -76.83f),
		new Vector3(-46.72f, 20.62f, -76.29f),
		new Vector3(-45.53f, 20.89f, -75.8f),
		new Vector3(-43.94f, 21.03f, -75.37f),
		new Vector3(-42.24f, 21.19f, -74.98f),
		new Vector3(-42.98f, 21.01f, -75.44f),
		new Vector3(-50.03f, 19.9f, -78.25f),
		new Vector3(-51.86f, 20.32f, -78.42f),
		new Vector3(-61.87f, 18.31f, -82.55f),
		new Vector3(-61.08f, 18.48f, -82.14f),
		new Vector3(-60.06f, 18.93f, -81.53f),
		new Vector3(-59.18f, 19.53f, -80.99f),
		new Vector3(-58.16f, 19.99f, -80.33f),
		new Vector3(-57.27f, 20.47f, -79.73f),
		new Vector3(-55.77f, 20.45f, -79.28f),
		new Vector3(-53.71f, 20.45f, -78.81f),
		new Vector3(-47.13f, 15.77f, -76.58f),
		new Vector3(-46.02f, 15.77f, -76.15f),
		new Vector3(-44.87f, 15.79f, -75.87f),
		new Vector3(-46.98f, 15.75f, -77.76f),
		new Vector3(-46.53f, 15.77f, -79.2f),
		new Vector3(-45.76f, 15.78f, -78.87f),
		new Vector3(-44.47f, 15.77f, -76.7f),
		new Vector3(-44.07f, 15.78f, -78.05f),
		new Vector3(-45.12f, 14.34f, -79.3f),
		new Vector3(-41.58f, 14.92f, -70.14f),
		new Vector3(-41.91f, 14.71f, -69.16f),
		new Vector3(-40.93f, 16.07f, -71.63f),
		new Vector3(-40.5f, 16.84f, -72.75f),
		new Vector3(-39.16f, 17.67f, -74.54f),
		new Vector3(-39.94f, 17.22f, -73.62f),
		new Vector3(-37.36f, 16.67f, -69.11f),
		new Vector3(-38.33f, 16.27f, -68.85f),
		new Vector3(-40.13f, 16.34f, -68.48f),
		new Vector3(-41.12f, 16.14f, -68.58f),
		new Vector3(-41.8f, 17.02f, -68.04f),
		new Vector3(-41.34f, 17.52f, -67.28f),
		new Vector3(-40.84f, 17.7f, -66.42f),
		new Vector3(-40.11f, 17.92f, -64.25f),
		new Vector3(-39.74f, 18.24f, -63.35f),
		new Vector3(-41.44f, 14.65f, -81.05f),
		new Vector3(-40.7f, 14.28f, -80.4f),
		new Vector3(-39.96f, 14.24f, -79.73f),
		new Vector3(-39.17f, 13.92f, -79.08f),
		new Vector3(-37.82f, 14.29f, -79.01f),
		new Vector3(-36.89f, 14.33f, -79.41f),
		new Vector3(-35.93f, 14.14f, -79.86f),
		new Vector3(-34.76f, 13.93f, -80.14f),
		new Vector3(-38.33f, 14.09f, -74.86f),
		new Vector3(-38.15f, 13.79f, -75.85f),
		new Vector3(-38.24f, 13.35f, -76.65f),
		new Vector3(-38.25f, 12.74f, -77.32f),
		new Vector3(-38.5f, 12.38f, -78.23f),
		new Vector3(-39f, 12.63f, -77.35f),
		new Vector3(-39.79f, 12.76f, -76.64f),
		new Vector3(-39.11f, 13.24f, -78.64f),
		new Vector3(-39.89f, 13.36f, -78.24f),
		new Vector3(-40.73f, 13.39f, -77.47f),
		new Vector3(-41.12f, 13.63f, -77f),
		new Vector3(-39.14f, 7.31f, -78.47f),
		new Vector3(-39.92f, 7.33f, -78.11f),
		new Vector3(-40.86f, 7.1f, -77.21f),
		new Vector3(-41.23f, 8.16f, -77.58f),
		new Vector3(-41.68f, 6.93f, -76.63f),
		new Vector3(-42.69f, 6.78f, -75.71f),
		new Vector3(-43.68f, 7f, -74.73f),
		new Vector3(-38.17f, 8.85f, -78.58f),
		new Vector3(-37.7f, 9.12f, -78.05f),
		new Vector3(-36.7f, 9.21f, -77.46f),
		new Vector3(-35.97f, 9.25f, -76.96f),
		new Vector3(-35.3f, 9.26f, -76.28f),
		new Vector3(-34.65f, 9.37f, -75.52f),
		new Vector3(-36.57f, 8.78f, -74.87f),
		new Vector3(-36.03f, 8.88f, -75.24f),
		new Vector3(-35.56f, 8.81f, -76.04f),
		new Vector3(-34.91f, 8.74f, -76.95f),
		new Vector3(-33.67f, 8.64f, -77.86f),
		new Vector3(-41.78f, 10.86f, -76.4f),
		new Vector3(-40.93f, 10.75f, -77.22f),
		new Vector3(-40.03f, 11.04f, -77.86f),
		new Vector3(-39.14f, 11.13f, -78.37f),
		new Vector3(-38.21f, 16.82f, -78.97f),
		new Vector3(-37.38f, 17.32f, -78.92f),
		new Vector3(-36.44f, 17.8f, -79.15f),
		new Vector3(-35.49f, 18.2f, -79.11f),
		new Vector3(-38.48f, 20.58f, -78.81f),
		new Vector3(-36.37f, 6.09f, -74.3f),
		new Vector3(-35.72f, 6.6f, -74.64f),
		new Vector3(-34.9f, 7.48f, -74.95f),
		new Vector3(-34.5f, 8.3f, -75.25f),
		new Vector3(-32.72f, 8.19f, -75.89f),
		new Vector3(-33.04f, 8.11f, -74.86f),
		new Vector3(-33.39f, 8.16f, -74.05f),
		new Vector3(-33.47f, 7.98f, -72.82f),
		new Vector3(-33.34f, 8.03f, -71.55f),
		new Vector3(-33.66f, 7.66f, -70.23f),
		new Vector3(-33.95f, 6.08f, -69.82f),
		new Vector3(-34.54f, 5.97f, -69.65f),
		new Vector3(-35.27f, 6.07f, -69.55f),
		new Vector3(-36.03f, 6.46f, -69.4f),
		new Vector3(-36.42f, 6.97f, -69.3f),
		new Vector3(-37.07f, 8.19f, -68.8f),
		new Vector3(-36.89f, 6.39f, -69.25f),
		new Vector3(-38.17f, 6.63f, -69.01f),
		new Vector3(-39.11f, 6.78f, -68.85f),
		new Vector3(-41.28f, 6.88f, -68.79f),
		new Vector3(-37.52f, 7.34f, -68.81f),
		new Vector3(-37.1f, 8.74f, -67.76f),
		new Vector3(-37.04f, 10.15f, -66.6f),
		new Vector3(-38.21f, 8.7f, -65.57f),
		new Vector3(-34.24f, 8.86f, -69.12f),
		new Vector3(-35.01f, 9.04f, -68.56f),
		new Vector3(-35.62f, 8.9f, -67.61f),
		new Vector3(-36.37f, 8.83f, -66.69f),
		new Vector3(-37.14f, 8.76f, -66.15f),
		new Vector3(-37.28f, 5.67f, -73.99f),
		new Vector3(-37.74f, 5.76f, -73.18f),
		new Vector3(-38.38f, 5.83f, -72.32f),
		new Vector3(-36.72f, 7.94f, -74.05f),
		new Vector3(-36.96f, 8.18f, -73.13f),
		new Vector3(-36.67f, 8.14f, -72.2f),
		new Vector3(-36.77f, 8.26f, -71.19f),
		new Vector3(-37.14f, 8.2f, -70.4f),
		new Vector3(-32.95f, 6.3f, -70.05f),
		new Vector3(-32.17f, 6.4f, -70.29f),
		new Vector3(-31.26f, 6.28f, -70.76f),
		new Vector3(-32.41f, 12.17f, -70.92f),
		new Vector3(-31.72f, 12.87f, -71.37f),
		new Vector3(-30.96f, 13.72f, -72f),
		new Vector3(-29.28f, 14.21f, -72.86f),
		new Vector3(-32.75f, 10.38f, -69.41f),
		new Vector3(-31.95f, 10.4f, -68.95f),
		new Vector3(-30.98f, 10.06f, -68.65f),
		new Vector3(-29.92f, 9.84f, -68.28f),
		new Vector3(-28.82f, 9.95f, -68.06f),
		new Vector3(-35.74f, 18.9f, -72.41f),
		new Vector3(-33.94f, 17.44f, -70.1f),
		new Vector3(-34.47f, 18.04f, -70.75f),
		new Vector3(-35.07f, 18.34f, -71.44f),
		new Vector3(-36.37f, 15.04f, -74.04f),
		new Vector3(-35.4f, 15.63f, -73.15f),
		new Vector3(-36.84f, 18f, -74.58f),
		new Vector3(-33.45f, 13.96f, -68.71f),
		new Vector3(-33.37f, 14.24f, -67.73f),
		new Vector3(-33.62f, 14.29f, -66.44f),
		new Vector3(-33.84f, 14.78f, -65.25f),
		new Vector3(-30.19f, 13.47f, -68.25f),
		new Vector3(-31.26f, 13.02f, -68.66f),
		new Vector3(-32.95f, 12.98f, -69.29f),
		new Vector3(-39.64f, 12.76f, -68.79f),
		new Vector3(-41f, 12.79f, -68.82f),
		new Vector3(-34.11f, 14.3f, -70.34f),
		new Vector3(-36.04f, 14.26f, -71.35f),
		new Vector3(-36.87f, 14.24f, -72.02f),
		new Vector3(-38.55f, 12.01f, -72.88f),
		new Vector3(-39.31f, 12.32f, -72.29f),
		new Vector3(-42.97f, 17.67f, -68.72f),
		new Vector3(-44.5f, 17.95f, -69.16f),
		new Vector3(-33.41f, 15.37f, -49.29f),
		new Vector3(-32.78f, 13f, -49.67f),
		new Vector3(-31.75f, 13.42f, -50.19f),
		new Vector3(-33.5f, 9.6f, -48.02f),
		new Vector3(-33.21f, 9.44f, -48.78f),
		new Vector3(-32.48f, 10.4f, -47.34f),
		new Vector3(-32.26f, 10.83f, -46.33f),
		new Vector3(-34.2f, 10.11f, -48.44f),
		new Vector3(-34.01f, 10.49f, -49.72f),
		new Vector3(-35.71f, 10.95f, -49.98f),
		new Vector3(-32.85f, 9.94f, -48.05f),
		new Vector3(-33.18f, 10.79f, -49.57f),
		new Vector3(-32.28f, 10.78f, -50.35f),
		new Vector3(-31.41f, 10.57f, -51.03f),
		new Vector3(-34.76f, 10.78f, -49.48f),
		new Vector3(-33.87f, 8.52f, -48.65f),
		new Vector3(-34.39f, 8.34f, -47.9f),
		new Vector3(-35.04f, 8.24f, -46.82f),
		new Vector3(-35.7f, 6.28f, -47.67f),
		new Vector3(-54.77f, 3.81f, -74.81f),
		new Vector3(-55.31f, 4.12f, -75.59f),
		new Vector3(-57.21f, 3.68f, -77.89f),
		new Vector3(-40.16f, 9.57f, -75.41f),
		new Vector3(-39.22f, 9.5f, -75.21f),
		new Vector3(-38f, 9.8f, -74.9f),
		new Vector3(-33.51f, 19.05f, -57.93f),
		new Vector3(-31.62f, 19.28f, -55.65f),
		new Vector3(-30.97f, 19.56f, -55.15f),
		new Vector3(-30.42f, 19.3f, -59.51f),
		new Vector3(-28.86f, 20.06f, -59.7f),
		new Vector3(-27.53f, 20.56f, -59.43f),
		new Vector3(-32.86f, 17.78f, -59.15f),
		new Vector3(-34.7f, 20.82f, -60.92f),
		new Vector3(-34.26f, 20.54f, -59.6f),
		new Vector3(-35.87f, 20.3f, -63.4f),
		new Vector3(-36.29f, 20.11f, -64.52f),
		new Vector3(-34.26f, 20f, -58.1f),
		new Vector3(-34.7f, 20.57f, -57.02f),
		new Vector3(-36.86f, 21.21f, -54.45f),
		new Vector3(-33.18f, 15.89f, -57.98f),
		new Vector3(-32.72f, 15.89f, -57.1f),
		new Vector3(-31.08f, 15.2f, -55.23f),
		new Vector3(-30.12f, 15.43f, -54.35f),
		new Vector3(-29.43f, 15.43f, -53.82f),
		new Vector3(-32.8f, 13.15f, -53.73f),
		new Vector3(-47.49f, 10.17f, -54.62f),
		new Vector3(-46.22f, 10.06f, -55.5f),
		new Vector3(-50.68f, 10.81f, -50.74f),
		new Vector3(-52.01f, 11.06f, -50.67f),
		new Vector3(-54.61f, 10.75f, -49.87f),
		new Vector3(-56.17f, 10.53f, -50.01f),
		new Vector3(-50.48f, 15.84f, -50.32f),
		new Vector3(-50.79f, 16.21f, -49.58f),
		new Vector3(-52.69f, 16.77f, -47.52f),
		new Vector3(-50.57f, 16.45f, -52.66f),
		new Vector3(-50.34f, 16.23f, -51.6f),
		new Vector3(-47.05f, 15.31f, -51.43f),
		new Vector3(-45.71f, 15.86f, -51.43f),
		new Vector3(-44.3f, 16.05f, -52.38f),
		new Vector3(-44.74f, 16.52f, -53.94f),
		new Vector3(-42.12f, 15.41f, -50.05f),
		new Vector3(-43.16f, 14.48f, -50.06f),
		new Vector3(-41.89f, 16.27f, -49.41f),
		new Vector3(-41.04f, 16.66f, -49.33f),
		new Vector3(-38.56f, 17.18f, -48.45f),
		new Vector3(-50.22f, 19.55f, -51.48f),
		new Vector3(-50.21f, 20.07f, -52.39f),
		new Vector3(-50.52f, 20.7f, -54.04f),
		new Vector3(-43.13f, 19.7f, -49.23f),
		new Vector3(-43.86f, 20.31f, -48.9f),
		new Vector3(-45.29f, 20.87f, -47.99f),
		new Vector3(-49.75f, 14.98f, -50.32f),
		new Vector3(-48.1f, 15.25f, -48.09f),
		new Vector3(-34.09f, 25.19f, -60.42f),
		new Vector3(-33.96f, 24.53f, -59.46f),
		new Vector3(-34.5f, 26.33f, -63.27f),
		new Vector3(-43.72f, 22.48f, -69.27f),
		new Vector3(-42.8f, 21.88f, -68.88f),
		new Vector3(-46.14f, 23.47f, -70.39f),
		new Vector3(-76.86f, 16.54f, -38.14f),
		new Vector3(-76.46f, 16.27f, -39.06f),
		new Vector3(-75.77f, 16.41f, -39.98f),
		new Vector3(-75.18f, 16.35f, -41.34f),
		new Vector3(-74.77f, 16.22f, -44.42f),
		new Vector3(-74.26f, 15.89f, -45.54f),
		new Vector3(-72.91f, 17.46f, -47.82f),
		new Vector3(-71.78f, 17.71f, -48.43f),
		new Vector3(-70.98f, 17.72f, -48.98f),
		new Vector3(-69.29f, 17.42f, -50.6f),
		new Vector3(-68f, 17.52f, -51.34f),
		new Vector3(-66.29f, 17.05f, -51.81f),
		new Vector3(-73.21f, 11.45f, -46.62f),
		new Vector3(-72.59f, 12.06f, -46.36f),
		new Vector3(-71.49f, 12.77f, -46.77f),
		new Vector3(-69.69f, 14.52f, -47f),
		new Vector3(-68.97f, 16.04f, -47.28f),
		new Vector3(-68.17f, 16.79f, -47.51f),
		new Vector3(-74.87f, 12.74f, -47.59f),
		new Vector3(-76.86f, 12.6f, -49.24f),
		new Vector3(-78.09f, 12.34f, -49.79f),
		new Vector3(-80.3f, 11.99f, -50.96f),
		new Vector3(-81.81f, 11.71f, -51.76f),
		new Vector3(-82.78f, 11.79f, -52.19f),
		new Vector3(-83.92f, 12.06f, -52.76f),
		new Vector3(-85.29f, 12.02f, -53.15f),
		new Vector3(-82.01f, 13.53f, -49.97f),
		new Vector3(-81.16f, 13.48f, -50.72f),
		new Vector3(-80.13f, 12.99f, -52.25f),
		new Vector3(-79.42f, 13.18f, -53.38f),
		new Vector3(-78.54f, 13.18f, -52.16f),
		new Vector3(-79.22f, 12.16f, -50.33f),
		new Vector3(-78.36f, 13.29f, -50.43f),
		new Vector3(-78.17f, 14.25f, -51.03f),
		new Vector3(-77.77f, 15.62f, -52.19f),
		new Vector3(-77.34f, 16.31f, -52.55f),
		new Vector3(-74.83f, 19.82f, -47.83f),
		new Vector3(-62.48f, 6.08f, -49.73f),
		new Vector3(-63.99f, 6.22f, -49.63f),
		new Vector3(-61.07f, 5.77f, -50f),
		new Vector3(-44.13f, 10.04f, -62.34f),
		new Vector3(-43.63f, 10.23f, -61.72f),
		new Vector3(-42.89f, 10.43f, -60.84f),
		new Vector3(-43.03f, 8.72f, -63.45f),
		new Vector3(-36.42f, 12.49f, -74.28f),
		new Vector3(-35.76f, 12.65f, -73.88f),
		new Vector3(-35.03f, 12.5f, -73.58f),
		new Vector3(-34.36f, 12.38f, -73.09f),
		new Vector3(-33.65f, 12.22f, -72.6f),
		new Vector3(-35.05f, 14.44f, -70.82f),
		new Vector3(-35.39f, 14.37f, -70.2f),
		new Vector3(-30.19f, 10.83f, -67.74f),
		new Vector3(-29.84f, 10.78f, -67.14f),
		new Vector3(-29.58f, 10.69f, -66.39f),
		new Vector3(-29.33f, 10.93f, -65.64f),
		new Vector3(-29f, 11.11f, -64.84f),
		new Vector3(-28.93f, 11.1f, -64.02f),
		new Vector3(-30.34f, 9.19f, -62.56f),
		new Vector3(-31.25f, 9.27f, -61.73f),
		new Vector3(-29.62f, 12.43f, -63.62f),
		new Vector3(-30.18f, 12.62f, -63.83f),
		new Vector3(-30.91f, 13.34f, -64.03f),
		new Vector3(-31.63f, 13.77f, -64.2f),
		new Vector3(-32.46f, 14.03f, -64.58f),
		new Vector3(-33.03f, 14.36f, -64.96f),
		new Vector3(-42.22f, 12.99f, -50.27f),
		new Vector3(-41.68f, 12.94f, -50.77f),
		new Vector3(-40.77f, 12.45f, -52.45f),
		new Vector3(-40.43f, 12.51f, -53.18f),
		new Vector3(-40.09f, 12.61f, -53.97f),
		new Vector3(-43.18f, 10.24f, -49.59f),
		new Vector3(-43.9f, 10.51f, -49.8f),
		new Vector3(-44.59f, 10.64f, -50.06f),
		new Vector3(-46.18f, 10.67f, -50.27f),
		new Vector3(-46.86f, 10.8f, -50.53f),
		new Vector3(-47.49f, 10.75f, -50.92f),
		new Vector3(-48.22f, 10.76f, -51.41f),
		new Vector3(-49.79f, 9.62f, -51.52f),
		new Vector3(-49.32f, 9.83f, -51.96f),
		new Vector3(-48.88f, 10.01f, -52.43f),
		new Vector3(-48.63f, 10f, -52.95f),
		new Vector3(-48.06f, 10.03f, -53.96f),
		new Vector3(-46.75f, 10.07f, -55.14f),
		new Vector3(-61.09f, 8.35f, -50.52f),
		new Vector3(-61.73f, 8.92f, -50.56f),
		new Vector3(-62.4f, 9.35f, -50.27f),
		new Vector3(-63.37f, 10.27f, -50.2f),
		new Vector3(-63.65f, 10.89f, -50.11f),
		new Vector3(-64.02f, 11.5f, -49.96f),
		new Vector3(-66.94f, 8.36f, -47.29f),
		new Vector3(-67.56f, 8.06f, -47.27f),
		new Vector3(-68.23f, 8.19f, -47.49f),
		new Vector3(-68.8f, 8.25f, -47.79f),
		new Vector3(-69.44f, 8.25f, -47.89f),
		new Vector3(-70.64f, 8f, -47.78f),
		new Vector3(-71.15f, 8.07f, -47.68f),
		new Vector3(-71.87f, 8.19f, -47.39f),
		new Vector3(-72.73f, 7.83f, -47.3f),
		new Vector3(-72.09f, 12.32f, -46.45f),
		new Vector3(-72.28f, 14.48f, -47.21f),
		new Vector3(-69.22f, 15.32f, -47.14f),
		new Vector3(-73.98f, 15.59f, -46.34f),
		new Vector3(-74.59f, 16.05f, -45.14f),
		new Vector3(-74.89f, 16.22f, -43.25f),
		new Vector3(-74.93f, 16.22f, -42.25f),
		new Vector3(-75.37f, 19.8f, -48.23f),
		new Vector3(-76.06f, 19.8f, -48.81f),
		new Vector3(-78.22f, 19.1f, -49.89f),
		new Vector3(-78.94f, 18.98f, -50.31f),
		new Vector3(-79.75f, 19.15f, -50.71f),
		new Vector3(-80.58f, 19.31f, -51.04f),
		new Vector3(-81.54f, 19.2f, -51.23f),
		new Vector3(-75.98f, 23.92f, -48.92f),
		new Vector3(-75.3f, 23.9f, -48.56f),
		new Vector3(-74.53f, 23.66f, -47.81f),
		new Vector3(-77.4f, 23.76f, -49.61f),
		new Vector3(-78.07f, 24.07f, -49.97f),
		new Vector3(-78.78f, 24.31f, -50.25f),
		new Vector3(-73.67f, 24.9f, -48.17f),
		new Vector3(-73.7f, 25.32f, -48.93f),
		new Vector3(-73.73f, 25.61f, -49.6f),
		new Vector3(-73.47f, 25.58f, -50.39f),
		new Vector3(-72.75f, 25.72f, -52.31f),
		new Vector3(-73.25f, 25.56f, -50.97f),
		new Vector3(-72.44f, 26.01f, -53f),
		new Vector3(-72.23f, 26.34f, -53.61f),
		new Vector3(-72.07f, 26.12f, -54.52f),
		new Vector3(-74.63f, 22.06f, -46.63f),
		new Vector3(-75.23f, 22.23f, -46.24f),
		new Vector3(-75.82f, 22.41f, -45.87f),
		new Vector3(-76.23f, 22.43f, -46.26f),
		new Vector3(-76.59f, 22.54f, -46.61f),
		new Vector3(-78.67f, 22.81f, -47.7f),
		new Vector3(-77.95f, 22.47f, -47.32f),
		new Vector3(-77.11f, 23.58f, -45.18f),
		new Vector3(-77.62f, 24f, -44.89f),
		new Vector3(-78.22f, 24.46f, -44.54f),
		new Vector3(-78.82f, 24.78f, -44.2f),
		new Vector3(-79.68f, 25.01f, -44.02f),
		new Vector3(-80.53f, 25.22f, -43.84f),
		new Vector3(-81.53f, 25.86f, -43.67f),
		new Vector3(-73.18f, 25.53f, -46.64f),
		new Vector3(-72.84f, 25.66f, -46.07f),
		new Vector3(-72.37f, 25.83f, -45.43f),
		new Vector3(-71.86f, 25.86f, -44.97f),
		new Vector3(-71.32f, 25.74f, -44.57f),
		new Vector3(-70.28f, 25.53f, -43.63f),
		new Vector3(-69.7f, 25.45f, -42.93f),
		new Vector3(-69.31f, 25f, -42.07f),
		new Vector3(-68.75f, 25f, -41.59f),
		new Vector3(-69.48f, 25.18f, -42.5f),
		new Vector3(-68.23f, 25.12f, -41.27f),
		new Vector3(-73.51f, 30.27f, -46.66f),
		new Vector3(-73.33f, 30.74f, -46.13f),
		new Vector3(-73.05f, 31.22f, -45.59f),
		new Vector3(-72.6f, 31.45f, -45.05f),
		new Vector3(-71.74f, 32.19f, -43.76f),
		new Vector3(-71.54f, 32.37f, -42.97f),
		new Vector3(-71.3f, 32.74f, -42.28f),
		new Vector3(-79.13f, 17.33f, -48.1f),
		new Vector3(-78.44f, 17.72f, -47.75f),
		new Vector3(-80.37f, 17.22f, -48.8f),
		new Vector3(-81.26f, 17.09f, -49.08f),
		new Vector3(-82.04f, 16.68f, -49.23f),
		new Vector3(-82.06f, 15.97f, -49.68f),
		new Vector3(-81.68f, 16.1f, -50.09f),
		new Vector3(-81.25f, 16.19f, -50.44f),
		new Vector3(-80.55f, 16.09f, -51.47f),
		new Vector3(-80.19f, 16.51f, -52.19f),
		new Vector3(-82.76f, 14.94f, -49.78f),
		new Vector3(-83.09f, 15.12f, -50.38f),
		new Vector3(-83.47f, 15.84f, -51.46f),
		new Vector3(-82.8f, 15.24f, -51.02f),
		new Vector3(-81.8f, 15.41f, -52.24f),
		new Vector3(-83.72f, 16.3f, -52.08f),
		new Vector3(-84.03f, 16.73f, -52.88f),
		new Vector3(-84.11f, 17.15f, -54.19f),
		new Vector3(-84.12f, 16.95f, -53.61f),
		new Vector3(-82.92f, 17.15f, -49.03f),
		new Vector3(-83.5f, 17.32f, -48.64f),
		new Vector3(-84.08f, 17.38f, -48.16f),
		new Vector3(-85.38f, 17.11f, -47.14f),
		new Vector3(-86.2f, 16.76f, -46.72f),
		new Vector3(-82.96f, 20.36f, -48.97f),
		new Vector3(-83.61f, 20.82f, -48.98f),
		new Vector3(-84.99f, 21.5f, -48.21f),
		new Vector3(-85.89f, 21.84f, -48.08f),
		new Vector3(-82.14f, 11.98f, -48.84f),
		new Vector3(-81.96f, 12.12f, -48.21f),
		new Vector3(-81.72f, 12.3f, -47.56f),
		new Vector3(-81.31f, 12.17f, -47.13f),
		new Vector3(-80.59f, 12.02f, -46.11f),
		new Vector3(-80.37f, 12.04f, -45.51f),
		new Vector3(-80.23f, 11.94f, -44.92f),
		new Vector3(-80.02f, 11.8f, -44f),
		new Vector3(-74.64f, 10.51f, -46.8f),
		new Vector3(-75.15f, 10.79f, -46.45f),
		new Vector3(-75.75f, 11.01f, -46.07f),
		new Vector3(-76.11f, 11f, -45.51f),
		new Vector3(-77.01f, 11.1f, -44.3f),
		new Vector3(-77.6f, 11.23f, -43.84f),
		new Vector3(-78.23f, 11.16f, -43.57f),
		new Vector3(-78.81f, 11.04f, -43.42f),
		new Vector3(-79.34f, 11.04f, -43.21f),
		new Vector3(-79.73f, 11.31f, -42.8f),
		new Vector3(-83.03f, 10.84f, -49.48f),
		new Vector3(-83.49f, 11.05f, -49.86f),
		new Vector3(-84.02f, 11.25f, -50.13f),
		new Vector3(-84.51f, 11.24f, -50.21f),
		new Vector3(-85.68f, 11.26f, -50.5f),
		new Vector3(-86.26f, 11.34f, -50.75f),
		new Vector3(-86.67f, 11.38f, -50.97f),
		new Vector3(-87.12f, 11.31f, -51.42f),
		new Vector3(-87.53f, 11.25f, -51.85f),
		new Vector3(-88.11f, 11.47f, -52.01f),
		new Vector3(-82.74f, 8.11f, -48.96f),
		new Vector3(-83.04f, 8.58f, -48.58f),
		new Vector3(-83f, 8.95f, -47.95f),
		new Vector3(-82.87f, 9.29f, -47.49f),
		new Vector3(-82.97f, 9.97f, -46.76f),
		new Vector3(-82.91f, 10.58f, -46.46f),
		new Vector3(-82.77f, 11.22f, -46.06f),
		new Vector3(-82.07f, 8.99f, -49.93f),
		new Vector3(-80.92f, 8.93f, -51.05f),
		new Vector3(-80.57f, 8.8f, -51.63f),
		new Vector3(-80.38f, 8.73f, -52.01f),
		new Vector3(-80.07f, 8.63f, -52.4f),
		new Vector3(-79.74f, 8.53f, -52.91f),
		new Vector3(-79.35f, 8.4f, -53.38f),
		new Vector3(-79f, 8.28f, -53.94f),
		new Vector3(-78.73f, 8.39f, -54.43f),
		new Vector3(-78.45f, 8.47f, -54.84f),
		new Vector3(-78.18f, 8.56f, -55.24f),
		new Vector3(-77.99f, 8.62f, -55.66f),
		new Vector3(-77.74f, 8.55f, -56.27f),
		new Vector3(-79.99f, 9.66f, -51.81f),
		new Vector3(-79.42f, 10.19f, -51.59f),
		new Vector3(-78.95f, 10.93f, -51.34f),
		new Vector3(-78.32f, 11.28f, -50.75f),
		new Vector3(-82.75f, 7.63f, -49.97f),
		new Vector3(-83.05f, 7.9f, -50.57f),
		new Vector3(-84.2f, 7.99f, -51.79f),
		new Vector3(-84.41f, 7.99f, -52.46f),
		new Vector3(-84.72f, 7.94f, -53.26f),
		new Vector3(-82.35f, 5.78f, -48.76f),
		new Vector3(-82.55f, 6.04f, -48.17f),
		new Vector3(-82.36f, 6.02f, -47.41f),
		new Vector3(-82.38f, 6.14f, -46.26f),
		new Vector3(-82.69f, 6.08f, -45.72f),
		new Vector3(-82.87f, 6.1f, -45.18f),
		new Vector3(-80.95f, 11.71f, -51.18f),
		new Vector3(-82.45f, 24.77f, -49.24f),
		new Vector3(-75.78f, 18.89f, -55.94f),
		new Vector3(-75.04f, 18.89f, -56.06f),
		new Vector3(-74.4f, 18.88f, -56.15f),
		new Vector3(-73.66f, 18.89f, -56.3f),
		new Vector3(-72.85f, 18.89f, -56.43f),
		new Vector3(-72f, 18.87f, -56.54f),
		new Vector3(-71.11f, 18.9f, -56.73f),
		new Vector3(-70.35f, 18.9f, -56.9f),
		new Vector3(-69.45f, 18.89f, -53.68f),
		new Vector3(-70.19f, 18.91f, -53.48f),
		new Vector3(-70.99f, 18.88f, -53.37f),
		new Vector3(-71.72f, 18.88f, -53.25f),
		new Vector3(-72.52f, 18.88f, -53.11f),
		new Vector3(-73.11f, 18.88f, -52.99f),
		new Vector3(-73.87f, 18.86f, -52.89f),
		new Vector3(-74.38f, 18.88f, -52.79f),
		new Vector3(-75.02f, 18.88f, -52.62f),
		new Vector3(-56.58f, 4.77f, -53.22f),
		new Vector3(-56.19f, 4.96f, -54.01f),
		new Vector3(-55.18f, 4.94f, -53.32f),
		new Vector3(-55.71f, 4.78f, -52.45f),
		new Vector3(-56.36f, 4.77f, -52.57f),
		new Vector3(-70.34f, 23.41f, -61.21f),
		new Vector3(-70.66f, 25.21f, -57.7f),
		new Vector3(-70.65f, 24.73f, -58.26f),
		new Vector3(-70.45f, 24.65f, -58.96f),
		new Vector3(-70.79f, 23.93f, -60.53f),
		new Vector3(-71.01f, 23.51f, -61.2f),
		new Vector3(-70.94f, 22.93f, -61.87f),
		new Vector3(-67.27f, 20.87f, -60.23f),
		new Vector3(-68.2f, 20.83f, -59.64f),
		new Vector3(-69.13f, 20.83f, -59.11f),
		new Vector3(-70.08f, 20.81f, -58.43f),
		new Vector3(-71.06f, 20.84f, -57.91f),
		new Vector3(-71.61f, 20.81f, -58.81f),
		new Vector3(-72.07f, 20.82f, -59.69f),
		new Vector3(-72.56f, 20.85f, -60.47f),
		new Vector3(-73.14f, 20.82f, -61.32f),
		new Vector3(-72.9f, 20.82f, -61.92f),
		new Vector3(-72.04f, 20.84f, -62.47f),
		new Vector3(-71.29f, 20.85f, -62.78f),
		new Vector3(-70.74f, 20.83f, -63.22f),
		new Vector3(-70.09f, 20.84f, -63.67f),
		new Vector3(-69.35f, 20.82f, -63.86f),
		new Vector3(-69.08f, 20.83f, -63.17f),
		new Vector3(-68.66f, 20.84f, -62.54f),
		new Vector3(-68.28f, 20.84f, -61.9f),
		new Vector3(-67.78f, 20.8f, -61.07f),
		new Vector3(-70.83f, 19.27f, -61.79f),
		new Vector3(-70.64f, 19.41f, -61.11f),
		new Vector3(-70.48f, 19.55f, -60.56f),
		new Vector3(-70.23f, 19.55f, -59.92f),
		new Vector3(-69.57f, 19.3f, -58.58f),
		new Vector3(-69.38f, 19.22f, -57.96f),
		new Vector3(-69.28f, 18.94f, -57.12f),
		new Vector3(-68.92f, 18.92f, -56.34f),
		new Vector3(-77.4f, 19.33f, -62.02f),
		new Vector3(-76.73f, 19.02f, -61.91f),
		new Vector3(-75.99f, 18.85f, -61.78f),
		new Vector3(-75.46f, 18.67f, -61.75f),
		new Vector3(-74.71f, 18.26f, -61.81f),
		new Vector3(-74.15f, 17.87f, -61.85f),
		new Vector3(-72.9f, 16.83f, -61.92f),
		new Vector3(-72.2f, 16.65f, -62.07f),
		new Vector3(-71.6f, 16.54f, -62.21f),
		new Vector3(-73.16f, 16.9f, -62.45f),
		new Vector3(-74.45f, 17.14f, -64.17f),
		new Vector3(-71.31f, 19.48f, -61.66f),
		new Vector3(-70.81f, 20.13f, -60.4f),
		new Vector3(-70.21f, 19.63f, -62.03f),
		new Vector3(-69.33f, 20.44f, -60.98f),
		new Vector3(-70.72f, 18.77f, -62.9f),
		new Vector3(-70.5f, 19.05f, -63.48f),
		new Vector3(-70.16f, 19.38f, -64.15f),
		new Vector3(-69.65f, 19.33f, -64.64f),
		new Vector3(-68.57f, 19.52f, -65.77f),
		new Vector3(-67.95f, 20f, -66.4f),
		new Vector3(-71.41f, 17.81f, -62.89f),
		new Vector3(-71.82f, 18.04f, -63.7f),
		new Vector3(-72.95f, 17.91f, -65.28f),
		new Vector3(-73.66f, 18.34f, -65.92f),
		new Vector3(-71.6f, 14.76f, -62.78f),
		new Vector3(-71.91f, 14.76f, -63.43f),
		new Vector3(-72.23f, 14.76f, -64.15f),
		new Vector3(-72.58f, 14.57f, -64.57f),
		new Vector3(-73.42f, 14.21f, -65.53f),
		new Vector3(-73.88f, 14.1f, -66.11f),
		new Vector3(-74.42f, 14.25f, -66.7f),
		new Vector3(-74.96f, 14.35f, -67.22f),
		new Vector3(-70.49f, 12.83f, -62.36f),
		new Vector3(-69.89f, 12.97f, -62.33f),
		new Vector3(-69.28f, 13.09f, -62.36f),
		new Vector3(-68.71f, 13.19f, -62.51f),
		new Vector3(-68.11f, 13.06f, -62.84f),
		new Vector3(-66.98f, 12.89f, -63.26f),
		new Vector3(-66.46f, 12.9f, -63.38f),
		new Vector3(-65.88f, 12.89f, -63.45f),
		new Vector3(-65.53f, 12.89f, -63.5f),
		new Vector3(-64.81f, 12.71f, -63.33f),
		new Vector3(-64.18f, 12.58f, -63.25f),
		new Vector3(-63.42f, 12.73f, -63.38f),
		new Vector3(-71.37f, 11.38f, -61.72f),
		new Vector3(-71.8f, 11.57f, -61.42f),
		new Vector3(-72.17f, 11.72f, -61.07f),
		new Vector3(-72.61f, 11.92f, -60.59f),
		new Vector3(-72.87f, 11.92f, -60.04f),
		new Vector3(-73.47f, 11.92f, -58.86f),
		new Vector3(-74f, 12.1f, -58.27f),
		new Vector3(-74.36f, 12.12f, -57.72f),
		new Vector3(-75.56f, 11.97f, -57.16f),
		new Vector3(-76.15f, 12.2f, -56.5f),
		new Vector3(-70.73f, 8.07f, -61.71f),
		new Vector3(-70.39f, 8.6f, -61.29f),
		new Vector3(-69.83f, 8.95f, -61.2f),
		new Vector3(-69.15f, 9.39f, -61.2f),
		new Vector3(-68.25f, 10.28f, -60.81f),
		new Vector3(-67.65f, 11.27f, -60.83f),
		new Vector3(-67.07f, 12.14f, -60.77f),
		new Vector3(-71.84f, 7.43f, -62.16f),
		new Vector3(-72.49f, 7.69f, -62.16f),
		new Vector3(-73.02f, 7.76f, -61.89f),
		new Vector3(-74.39f, 7.86f, -61.19f),
		new Vector3(-75.01f, 7.95f, -61.02f),
		new Vector3(-75.72f, 7.82f, -61.09f),
		new Vector3(-76.44f, 7.84f, -61.02f),
		new Vector3(-71.58f, 9.13f, -63.04f),
		new Vector3(-72.31f, 9.14f, -64.22f),
		new Vector3(-72.69f, 9.03f, -64.68f),
		new Vector3(-73.1f, 8.94f, -65.21f),
		new Vector3(-73.72f, 8.75f, -65.9f),
		new Vector3(-74.16f, 8.62f, -66.45f),
		new Vector3(-74.75f, 8.47f, -67.08f),
		new Vector3(-75.07f, 8.33f, -67.58f),
		new Vector3(-75.6f, 8.29f, -68.23f),
		new Vector3(-76.18f, 8.48f, -68.87f),
		new Vector3(-76.65f, 8.55f, -69.37f),
		new Vector3(-77.21f, 8.62f, -69.82f),
		new Vector3(-78f, 8.53f, -70.47f),
		new Vector3(-73.32f, 9.64f, -66.01f),
		new Vector3(-72.93f, 10.36f, -66.34f),
		new Vector3(-72.54f, 11.07f, -66.9f),
		new Vector3(-71.92f, 12.05f, -67.29f),
		new Vector3(-69.55f, 8.59f, -70.21f),
		new Vector3(-70.12f, 5.34f, -61.83f),
		new Vector3(-69.09f, 5.46f, -61.67f),
		new Vector3(-68.55f, 5.43f, -61.72f),
		new Vector3(-67.65f, 5.56f, -61.41f),
		new Vector3(-75.71f, 4.35f, -59.12f),
		new Vector3(-75.71f, 5.28f, -58.56f),
		new Vector3(-75.65f, 6.13f, -58.08f),
		new Vector3(-75.47f, 7.16f, -57.51f),
		new Vector3(-75.31f, 8.29f, -56.84f),
		new Vector3(-71.67f, 4.04f, -60.05f),
		new Vector3(-71.61f, 5f, -59.44f),
		new Vector3(-71.55f, 6.06f, -58.9f),
		new Vector3(-71.37f, 7.29f, -58.12f),
		new Vector3(-71.39f, 6.81f, -58.47f),
		new Vector3(-71.31f, 7.91f, -57.8f),
		new Vector3(-71.23f, 8.56f, -57.39f),
		new Vector3(-76.09f, 8.4f, -55.75f),
		new Vector3(-76.08f, 11.45f, -55.94f),
		new Vector3(-76.53f, 15.03f, -56.65f),
		new Vector3(-76.12f, 14.98f, -55.87f),
		new Vector3(-76.11f, 17.65f, -55.9f),
		new Vector3(-76.13f, 4.16f, -56.03f),
		new Vector3(-75.13f, 3.7f, -52.68f),
		new Vector3(-75.12f, 5.31f, -52.69f),
		new Vector3(-75.18f, 7.69f, -52.57f),
		new Vector3(-75.11f, 11.36f, -52.66f),
		new Vector3(-75.09f, 13.74f, -52.61f),
		new Vector3(-75.09f, 16.33f, -52.58f),
		new Vector3(-75.21f, 17.91f, -52.63f),
		new Vector3(-74.03f, 8.45f, -52.09f),
		new Vector3(-74.01f, 7.71f, -51.68f),
		new Vector3(-73.95f, 7.02f, -51.28f),
		new Vector3(-73.87f, 6.12f, -50.76f),
		new Vector3(-73.75f, 5.25f, -50.25f),
		new Vector3(-73.64f, 4.21f, -49.65f),
		new Vector3(-73.52f, 3.14f, -49.08f),
		new Vector3(-69.4f, 3.6f, -50.08f),
		new Vector3(-69.59f, 4.33f, -50.46f),
		new Vector3(-69.71f, 5.13f, -50.96f),
		new Vector3(-69.8f, 6.17f, -51.5f),
		new Vector3(-69.83f, 7.15f, -52.11f),
		new Vector3(-69.91f, 7.82f, -52.47f),
		new Vector3(-69.99f, 8.81f, -53.04f),
		new Vector3(-69.22f, 3.12f, -53.75f),
		new Vector3(-70.24f, 4.01f, -56.97f),
		new Vector3(-70.18f, 6.43f, -56.97f),
		new Vector3(-70.24f, 9.02f, -56.99f),
		new Vector3(-70.27f, 9.74f, -56.92f),
		new Vector3(-70.17f, 11.2f, -57.01f),
		new Vector3(-70.2f, 13.03f, -56.96f),
		new Vector3(-70.25f, 14.1f, -56.93f),
		new Vector3(-70.31f, 15.78f, -56.92f),
		new Vector3(-70.29f, 18.45f, -56.99f),
		new Vector3(-69.22f, 18.23f, -53.7f),
		new Vector3(-69.23f, 15.75f, -53.72f),
		new Vector3(-69.17f, 10.8f, -53.7f),
		new Vector3(-69.24f, 12.99f, -53.79f),
		new Vector3(-69.26f, 9.07f, -53.7f),
		new Vector3(-69.25f, 6.24f, -53.65f),
		new Vector3(-70.24f, 14.06f, -85.96f),
		new Vector3(-70.94f, 14.14f, -87.02f),
		new Vector3(-71.77f, 14.13f, -88.6f),
		new Vector3(-72.57f, 14.28f, -89.88f),
		new Vector3(-70.41f, 14.2f, -90.18f),
		new Vector3(-69.83f, 14.23f, -89.09f),
		new Vector3(-68.99f, 14.15f, -87.32f),
		new Vector3(-64.33f, 14.55f, -91.91f),
		new Vector3(-64.18f, 14.38f, -90.78f),
		new Vector3(-64.26f, 14.05f, -89.26f),
		new Vector3(-64.34f, 13.85f, -88.07f),
		new Vector3(-62.75f, 13.8f, -87.05f),
		new Vector3(-62.43f, 13.86f, -87.78f),
		new Vector3(-62.17f, 14.01f, -88.88f),
		new Vector3(-62.2f, 14.15f, -90.01f),
		new Vector3(-62.3f, 14.35f, -91.27f)
	};

	public static Vector3[] TreeStumpOffsets = new Vector3[26]
	{
		new Vector3(-62.874f, 3.29f, -48.598f),
		new Vector3(-60.584f, 5.27f, -40.251f),
		new Vector3(-73.811f, 2.945f, -47.065f),
		new Vector3(-54.37f, 0.195f, -74.3f),
		new Vector3(-50.091f, 1.425f, -51.045f),
		new Vector3(-41.367f, 2.945f, -41.26f),
		new Vector3(-42.242f, -1.195f, -68.657f),
		new Vector3(-38.486f, 2.455f, -78.861f),
		new Vector3(-82.551f, 3.035f, -49.305f),
		new Vector3(-33.641f, -0.565f, -69.775f),
		new Vector3(-50.761f, 4.305f, -38.465f),
		new Vector3(-48.181f, -0.565f, -65.685f),
		new Vector3(-42.228f, 1.805f, -59.971f),
		new Vector3(-71.071f, 1.545f, -62.145f),
		new Vector3(-60.641f, 2.935f, -50.185f),
		new Vector3(-33.499f, 2.455f, -49.28f),
		new Vector3(-42.721f, 2.455f, -49.455f),
		new Vector3(-33.911f, 2.455f, -58.925f),
		new Vector3(-45.292f, 2.185f, -78.705f),
		new Vector3(-28.775f, 2.455f, -63.53f),
		new Vector3(-36.811f, 2.455f, -74.485f),
		new Vector3(-60.015f, 12.927f, -84.4f),
		new Vector3(-63.254f, 17.2f, -82.556f),
		new Vector3(-71.4f, 14.971f, -84.436f),
		new Vector3(-60.573f, 11.182f, -39.958f),
		new Vector3(-64.828f, 13.935f, -78.614f)
	};

	public static Vector3[] PlatformOffsets = new Vector3[18]
	{
		new Vector3(-58.927f, 17.366f, -43.27f),
		new Vector3(-63.555f, 2.809f, -63.545f),
		new Vector3(-49.752f, 13.446f, -58.034f),
		new Vector3(-62.144f, 2.162f, -62.332f),
		new Vector3(-48.492f, 6.919f, -79.567f),
		new Vector3(-48.392f, 13.607f, -66.365f),
		new Vector3(-70.287f, 20.75f, -60.952f),
		new Vector3(-37.576f, 11.32f, -73.922f),
		new Vector3(-45.7f, 6.795f, -77.12f),
		new Vector3(-42.207f, 14.255f, -61.586f),
		new Vector3(-50.38f, 13.508f, -51.76f),
		new Vector3(-29.521f, 14.004f, -64.092f),
		new Vector3(-34.688f, 12.435f, -68.994f),
		new Vector3(-48.881f, 13.508f, -64.177f),
		new Vector3(-34.656f, 14.303f, -60.212f),
		new Vector3(-45.645f, 15.704f, -77.463f),
		new Vector3(-56.075f, 5.18f, -53.075f),
		new Vector3(-67.395f, 11.268f, -79.6f)
	};

	/// <summary>
	/// Double Wall Offsets: Exact world coordinates for Forest double walls ("verticalwall (1)" North &amp; "verticalwall" South)
	/// extracted from forest_mesh_dump.json across height bands, so double walls are immediately recognized
	/// and never misclassified as single-wall or trunk scaling.
	/// </summary>
	public static Vector3[] DoubleWallOffsets = new Vector3[16]
	{
		// Low band (Y = 3.0m) - North & South opposing corridor faces
		new Vector3(-72.16f, 3.0f, -50.98f),
		new Vector3(-73.19f, 3.0f, -58.61f),
		new Vector3(-74.20f, 3.0f, -51.20f),
		new Vector3(-75.20f, 3.0f, -58.80f),
		// Mid-low band (Y = 6.5m) - North & South opposing corridor faces
		new Vector3(-72.16f, 6.5f, -50.98f),
		new Vector3(-73.19f, 6.5f, -58.61f),
		new Vector3(-70.50f, 6.5f, -50.50f),
		new Vector3(-71.50f, 6.5f, -58.10f),
		// Mid-high band (Y = 10.5m) - North & South opposing corridor faces
		new Vector3(-72.16f, 10.5f, -50.98f),
		new Vector3(-73.19f, 10.5f, -58.61f),
		new Vector3(-74.20f, 10.5f, -51.20f),
		new Vector3(-75.20f, 10.5f, -58.80f),
		// Upper band (Y = 14.5m to 17.5m) - North & South opposing corridor faces
		new Vector3(-72.16f, 14.5f, -50.98f),
		new Vector3(-73.19f, 14.5f, -58.61f),
		new Vector3(-72.16f, 17.5f, -50.98f),
		new Vector3(-73.19f, 17.5f, -58.61f)
	};

	/// <summary>Inward corridor normals paired with each entry in <see cref="DoubleWallOffsets"/>.</summary>
	public static Vector3[] DoubleWallOffsetNormals = new Vector3[16]
	{
		Vector3.back,
		Vector3.forward,
		Vector3.back,
		Vector3.forward,
		Vector3.back,
		Vector3.forward,
		Vector3.back,
		Vector3.forward,
		Vector3.back,
		Vector3.forward,
		Vector3.back,
		Vector3.forward,
		Vector3.back,
		Vector3.forward,
		Vector3.back,
		Vector3.forward
	};

	/// <summary>Labels for each entry in <see cref="DoubleWallOffsets"/>.</summary>
	public static string[] DoubleWallOffsetNames = new string[16]
	{
		"DoubleWall_North_Low_Center",
		"DoubleWall_South_Low_Center",
		"DoubleWall_North_Low_West",
		"DoubleWall_South_Low_West",
		"DoubleWall_North_MidLow_Center",
		"DoubleWall_South_MidLow_Center",
		"DoubleWall_North_MidLow_East",
		"DoubleWall_South_MidLow_East",
		"DoubleWall_North_MidHigh_Center",
		"DoubleWall_South_MidHigh_Center",
		"DoubleWall_North_MidHigh_West",
		"DoubleWall_South_MidHigh_West",
		"DoubleWall_North_High_Center",
		"DoubleWall_South_High_Center",
		"DoubleWall_North_Top_Center",
		"DoubleWall_South_Top_Center"
	};

	public static Vector3 LastBranch = Vector3.zero;

	public static Vector3 LastBranch2 = Vector3.zero;

	public static float last = 0f;

	public static float last2 = 0f;

	private void OnEnable()
	{
		InitializeLocomotionDiagnostics();
		Menu.ApplyHarmonyPatches();
	}

	private void OnDisable()
	{
		StopLocomotionDiagnostics();
		Menu.RemoveHarmonyPatches();
		isBranchSwinging = false;
		ResetContactStrokes();
		DisableWallPlatforms();
		HideBranchPathVisualizer();
	}

	private void Update()
	{
		try
		{
			if (Keyboard.current != null && (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.f1Key.wasPressedThisFrame || Keyboard.current.insertKey.wasPressedThisFrame))
			{
				showGui = !showGui;
			}
			if (Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame) SetMovementOverlayEnabled(!movementOverlayEnabled);
			if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) SaveLocomotionReport();
			if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
			{
				ToggleRecording();
			}
		}
		catch
		{
		}

		if (GorillaTagger.Instance == null || GTPlayer.Instance == null)
		{
			return;
		}

		DesktopControl.GuiOpen = showGui;
		try { DesktopControl.Tick(); }
		catch (Exception desktopError) { Debug.LogException(desktopError); }

		try
		{
			if (ControllerInputPoller.instance != null && ControllerInputPoller.instance.leftControllerPrimaryButton)
			{
				if (!leftPrimaryWasPressed)
				{
					showGui = !showGui;
					leftPrimaryWasPressed = true;
				}
			}
			else
			{
				leftPrimaryWasPressed = false;
			}

			// VR Controller: Left Controller Secondary Button ('Y') toggles Mocap Recording
			if (ControllerInputPoller.instance != null && ControllerInputPoller.instance.leftControllerSecondaryButton)
			{
				if (!leftSecondaryWasPressed)
				{
					leftSecondaryWasPressed = true;
					ToggleRecording();
				}
			}
			else
			{
				leftSecondaryWasPressed = false;
			}

			if (isRecording)
			{
				SampleRecordingFrame();
			}

			if (boxJumpCooldown > 0f)
			{
				boxJumpCooldown -= Time.deltaTime;
			}
			if (redWallCooldown > 0f)
			{
				redWallCooldown -= Time.deltaTime;
			}
			if (doubleWallCooldown > 0f)
			{
				doubleWallCooldown -= Time.deltaTime;
			}
			if (branchVaultCooldown > 0f)
			{
				branchVaultCooldown -= Time.deltaTime;
			}
			if (treeBranchHitOffCooldown > 0f)
			{
				treeBranchHitOffCooldown -= Time.deltaTime;
			}
			// Hands are driven immediately before GTPlayer.LateUpdate by Menu's Harmony prefix.
		}
		catch
		{
		}
	}

	public static float GetAuthenticTapVolume()
	{
		try
		{
			if (GorillaTagger.Instance != null && GorillaTagger.Instance.handTapVolume > 0.01f)
			{
				return Mathf.Clamp(GorillaTagger.Instance.handTapVolume * 0.4f, 0.035f, 0.075f);
			}
		}
		catch
		{
		}
		return 0.06f;
	}

	public static int GetSurfaceSoundIndex(Collider? col)
	{
		if (col == null)
		{
			return 0;
		}
		if (IsBranchOrWood(col))
		{
			return 0;
		}
		string text2 = col.name.ToLower();
		if (text2.Contains("wood") || text2.Contains("tree") || text2.Contains("stump") || text2.Contains("branch") || text2.Contains("log") || text2.Contains("plank") || text2.Contains("board") || text2.Contains("ground") || text2.Contains("grass") || text2.Contains("dirt") || text2.Contains("floor") || text2.Contains("terrain"))
		{
			return 0;
		}
		try
		{
			GorillaSurfaceOverride gorillaSurfaceOverride = col.GetComponent<GorillaSurfaceOverride>();
			if (gorillaSurfaceOverride == null)
			{
				gorillaSurfaceOverride = col.GetComponentInParent<GorillaSurfaceOverride>();
			}
			if (gorillaSurfaceOverride != null && gorillaSurfaceOverride.overrideIndex >= 0)
			{
				return gorillaSurfaceOverride.overrideIndex;
			}
			if (GTPlayer.Instance != null && GTPlayer.Instance.materialData != null && GTPlayer.Instance.materialData.Count > 0)
			{
				Renderer renderer = col.GetComponent<Renderer>() ?? col.GetComponentInParent<Renderer>();
				if (renderer != null && renderer.sharedMaterial != null)
				{
					string text = renderer.sharedMaterial.name.ToLower();
					for (int i = 0; i < GTPlayer.Instance.materialData.Count; i++)
					{
						GTPlayer.MaterialData materialData = GTPlayer.Instance.materialData[i];
						if (!string.IsNullOrEmpty(materialData.matName) && text.Contains(materialData.matName.ToLower()))
						{
							return i;
						}
					}
				}
			}
		}
		catch
		{
		}
		if (text2.Contains("stone") || text2.Contains("rock") || text2.Contains("cave") || text2.Contains("wall") || text2.Contains("mountain") || text2.Contains("cliff"))
		{
			return 1;
		}
		if (text2.Contains("metal") || text2.Contains("slide") || text2.Contains("girder"))
		{
			return 2;
		}
		if (text2.Contains("ice") || text2.Contains("slip") || text2.Contains("crystal"))
		{
			return 3;
		}
		return 0;
	}

	public static void PlayHandTap(bool isLeft, int soundType = 0, float volume = -1f)
	{
		// Silenced: NO audio playback or RPC sounds sent
		try
		{
			if (GorillaTagger.Instance != null)
			{
				GorillaTagger.Instance.StartVibration(!isLeft, GorillaTagger.Instance.tapHapticStrength * 0.35f, 0.035f);
			}
		}
		catch
		{
		}
	}

	private void OnGUI()
	{
		DrawMovementOverlay();
		if (AIBranchBot.Enabled)
		{
			GUI.color = Color.white;
			GUI.backgroundColor = new Color(0.08f, 0.12f, 0.16f, 0.88f);
			GUI.Box(new Rect(14f, 14f, 340f, 82f), "");
			GUI.Label(new Rect(24f, 20f, 320f, 20f), "AI BRANCH BOT [ON]  (Press F6 to stop)");
			GUI.Label(new Rect(24f, 40f, 320f, 20f), "State: " + AIBranchBot.Status);
			GUI.Label(new Rect(24f, 60f, 320f, 20f),
				$"Streak: {AIBranchBot.CurrentStreakSec:F1}s (Best {AIBranchBot.BestStreakSec:F1}s) | Chain: {AIBranchBot.CurrentChainHits} (Best {AIBranchBot.BestChainHits}) | Falls: {AIBranchBot.TotalGroundFalls}");
		}
		if (!showGui || GorillaTagger.Instance == null || GTPlayer.Instance == null)
		{
			return;
		}
		try
		{
			InitStyles();
			GUI.backgroundColor = new Color(0.12f, 0.12f, 0.15f, 0.95f);
			winRect.width = 370f;
			winRect.height = 640f;
			winRect = GUI.Window(999, winRect, DrawGuiWindow, "AutoBranch & Mocap Studio");
			winRect.width = 370f;
			winRect.height = 640f;
		}
		catch
		{
		}
	}

	private void DrawDesktopPage()
	{
		GUILayout.Label("PC controls (no headset)", stSection ?? stLabel);
		bool on = GUILayout.Toggle(DesktopControl.Enabled, " Desktop mode (WASD + mouse look)");
		if (on != DesktopControl.Enabled) DesktopControl.SetEnabled(on);
		GUILayout.Label("Close this window (Tab / F1 / Insert) to play. Mouse look locks while it is closed.", stLabel);
		GUILayout.Label(DesktopControl.Enabled ? (DesktopControl.Grounded ? "State: standing" : "State: airborne (no walking/hopping)") : "State: off", stValue);
		GUILayout.Label("Mouse sens " + DesktopControl.MouseSensitivity.ToString("0.00"), stLabel);
		DesktopControl.MouseSensitivity = GUILayout.HorizontalSlider(DesktopControl.MouseSensitivity, 0.03f, 0.4f);
		GUILayout.Label("Walk speed " + DesktopControl.WalkSpeed.ToString("0.0"), stLabel);
		DesktopControl.WalkSpeed = GUILayout.HorizontalSlider(DesktopControl.WalkSpeed, 1f, 9f);
		DesktopControl.AutoLatched = GUILayout.Toggle(DesktopControl.AutoLatched, " Auto player ON (same as holding B)");
		GUILayout.Label("Auto player moves your arms. Hold Left Shift = auto on (walking is disabled while it drives).", stLabel);
		GUILayout.Space(6f);
		HLine();
		GUILayout.Label("AI Branching Bot (Live Benchmark)", stSection ?? stLabel);
		bool botOn = GUILayout.Toggle(AIBranchBot.Enabled, " AI Branch Bot ON (Hotkey: F6)");
		if (botOn != AIBranchBot.Enabled) AIBranchBot.SetEnabled(botOn);
		GUILayout.Label("Bot steers head + holds Auto to stay on branches as long as possible (pure mod, no hacks).", stLabel);
		GUILayout.Label("Bot: " + AIBranchBot.Status, stValue);
		GUILayout.Label(
			$"Streak: {AIBranchBot.CurrentStreakSec:F1}s (Best: {AIBranchBot.BestStreakSec:F1}s) | Chain: {AIBranchBot.CurrentChainHits} (Best: {AIBranchBot.BestChainHits}) | Falls: {AIBranchBot.TotalGroundFalls}",
			stValue);
		if (GUILayout.Button("Reset Bot Stats", GUILayout.Height(24f))) AIBranchBot.ResetStats();
		GUILayout.Space(6f);
		HLine();
		GUILayout.Label("Keys: WASD walk, Space hop, mouse look, Left Shift = auto player, F6 = AI Bot", stLabel);
		GUILayout.Space(6f);
		HLine();
		GUILayout.Label("Room joiner (private code)", stSection ?? stLabel);
		GUILayout.Label(DesktopControl.CurrentRoomText(), stValue);
		DesktopControl.RoomCode = GUILayout.TextField(DesktopControl.RoomCode ?? "", 12);
		GUILayout.BeginHorizontal();
		if (GUILayout.Button("Join room", GUILayout.Height(26f))) DesktopControl.JoinRoom(DesktopControl.RoomCode);
		if (GUILayout.Button("Leave room", GUILayout.Height(26f))) DesktopControl.LeaveRoom();
		GUILayout.EndHorizontal();
		if (!string.IsNullOrEmpty(DesktopControl.RoomStatus)) GUILayout.Label(DesktopControl.RoomStatus, stLabel);
	}

	private void DrawGuiWindow(int id)
	{
		try
		{
			if (GorillaTagger.Instance == null || GTPlayer.Instance == null)
			{
				GUILayout.Label("Waiting for Gorilla Tag...", stLabel);
				return;
			}
			if (!stylesOk || stTitle == null)
			{
				InitStyles();
				if (!stylesOk || stTitle == null) return;
			}
			guiScroll = GUILayout.BeginScrollView(guiScroll, GUILayout.Width(350f), GUILayout.Height(590f));
			GUILayout.Space(2f);
			GUILayout.BeginHorizontal();
			GUILayout.Label("AutoBranch & Mocap Studio", stTitle);
			GUILayout.FlexibleSpace();
			bool flag = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton;
			if (stStatus != null && stStatus.normal != null)
			{
				stStatus.normal.textColor = (flag ? new Color(0.35f, 0.95f, 0.5f) : new Color(0.6f, 0.6f, 0.6f));
			}
			GUILayout.Label(flag ? "● AUTO ACTIVE (B)" : "● READY (B)", stStatus);
			GUILayout.EndHorizontal();
			GUILayout.Space(2f);
			HLine();
			GUILayout.Space(2f);

			// LIVE PROOF STRIP: the count of artificial body forces this mod declined.
			// The number climbing while your speed still comes only from your hands is
			// the point: every would-be push is re-evaluated each frame and dropped.
			// stStatus is recoloured here after the header used it, same idiom as stSection.
			if (stStatus != null && stStatus.normal != null)
			{
				stStatus.normal.textColor = new Color(0.35f, 0.95f, 0.5f);
			}
			GUILayout.Label(NaturalMotionStripHeadline(), stStatus);
			GUILayout.Label(NaturalMotionStripDetail(), stValue);
			GUILayout.Space(2f);

			// ── 3-PAGE TAB SELECTOR ──
			GUILayout.BeginHorizontal();
			if (GUILayout.Button("General", currentGuiTab == 0 ? stTabActive : stTabInactive, GUILayout.Height(26f)))
			{
				currentGuiTab = 0;
			}
			if (GUILayout.Button("Ground / Walls", currentGuiTab == 1 ? stTabActive : stTabInactive, GUILayout.Height(26f)))
			{
				currentGuiTab = 1;
			}
			if (GUILayout.Button("Double / Branches", currentGuiTab == 2 ? stTabActive : stTabInactive, GUILayout.Height(26f)))
			{
				currentGuiTab = 2;
			}
			if (GUILayout.Button("PC / Room", currentGuiTab == 3 ? stTabActive : stTabInactive, GUILayout.Height(26f)))
			{
				currentGuiTab = 3;
			}
			GUILayout.EndHorizontal();
			GUILayout.Space(4f);
			HLine();
			GUILayout.Space(4f);

			if (currentGuiTab == 3)
			{
				DrawDesktopPage();
			}

			if (currentGuiTab == 0)
			{
				// ══════════════════════════════════════════════════
				// ── PAGE 0: GENERAL PAGE ──
				// ══════════════════════════════════════════════════
				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(0.35f, 0.95f, 0.5f);
				}
				GUILayout.Label("MECHANIC MASTER TOGGLES", stSection);
				GUILayout.Label("Enable/disable mechanics when turning on the mod (B):", stLabel);
				GUILayout.Space(2f);

				enableBranches = GUILayout.Toggle(enableBranches, " Branches (Gaze Hit-Off / Catch)");
				enableWalls = GUILayout.Toggle(enableWalls, " Walls (Tree Scaling, Slip-Slap, Plats)");
				enableDoubleWalls = GUILayout.Toggle(enableDoubleWalls, " Double Walls (Side-to-Side Bounce)");
				enableGround = GUILayout.Toggle(enableGround, " Ground (Terrain-Matching Sprint)");

				GUILayout.Space(4f);
				HLine();
				GUILayout.Space(4f);

				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(0.4f, 0.9f, 1f);
				}
				GUILayout.Label("LIVE TELEMETRY SUMMARY", stSection);
				Transform headTr = GorillaTagger.Instance?.headCollider != null ? GorillaTagger.Instance.headCollider.transform : null;
				Vector3 hPos = headTr != null ? headTr.position : Vector3.zero;
				Rigidbody playerRb = GTPlayer.Instance?.GetComponent<Rigidbody>();
				Vector3 pVel = playerRb != null ? playerRb.velocity : Vector3.zero;
				float pSpeed = pVel.magnitude;
				GUILayout.Label($"Pos: ({hPos.x:F2}, {hPos.y:F2}, {hPos.z:F2})", stValue);
				GUILayout.Label($"Velocity: {pSpeed:F2} m/s", stValue);
				GUILayout.Label("Locomotion State: " + currentLocomotionState, stValue);
				DrawLocomotionDiagnostics();
				GUILayout.Label("Gaze Branch Target: " + ((targetedNextBranch != Vector3.zero) ? $"LOCKED ΔY {targetedNextBranch.y - hPos.y:+0.00;-0.00;0.00}m" : "SEARCHING GAZE"), stValue);

				GUILayout.Space(4f);
				HLine();
				GUILayout.Space(4f);

				// ── MOVEMENT POLICY / CONTACT-GATED ASSIST ──
				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(0.35f, 0.95f, 0.5f);
				}
				GUILayout.Label("CONTACT MOVEMENT / BRANCH ASSIST", stSection);
				GUILayout.Label("Optional branch assist sets capped gaze velocity once after real native hand contact. No airborne thrust, wall assist, disabled collisions or proximity launches.", stLabel);
				GUILayout.Label($"Body forces refused this session: {NaturalMotion.RefusedBodyForces}", stValue);
				if (NaturalMotion.RefusedBodyForces > 0)
				{
					GUILayout.Label($"  last site: {NaturalMotion.LastRefusedSite}", stValue);
					GUILayout.Label($"  last declined push: {NaturalMotion.LastRefusedMagnitude:F2} m/s, {NaturalMotion.SecondsSinceLastRefusal:F1}s ago", stValue);
				}
				GUILayout.Label($"Branch assists: {NaturalMotion.BranchAssists} | last commanded speed: {NaturalMotion.LastBranchAssistSpeed:F2} m/s", stValue);
				GUILayout.Label($"  hands on wood: {HandContactSummary()}", stValue);
				GUILayout.Label($"  current native body speed: {PlayerSpeed():F2} m/s", stValue);
				if (NaturalMotion.RefusedBodyForces > 0)
				{
					GUILayout.Label("Refusals by site:", stValue);
					GUILayout.Label(RefusalBreakdownText(), stLabel);
				}
				if (GUILayout.Button("Reset movement counters", GUILayout.Height(22f)))
				{
					NaturalMotion.ResetCounters();
				}

				GUILayout.Space(4f);
				HLine();
				GUILayout.Space(4f);

				// ── HUMAN MOCAP ANIMATION RECORDER ──
				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(1f, 0.45f, 0.45f);
				}
				GUILayout.Label("HUMAN MOCAP RECORDER", stSection);
				if (isRecording)
				{
					float recElapsed = Time.time - recordingStartTime;
					int frameCount = (currentRecordingClip != null && currentRecordingClip.Frames != null) ? currentRecordingClip.Frames.Count : 0;
					GUI.color = Color.red;
					GUILayout.Label($"● RECORDING ACTIVE [{recElapsed:F1}s] ({frameCount} frames)", stTitle);
					GUI.color = new Color(1f, 0.3f, 0.3f);
					if (GUILayout.Button("■ STOP & SAVE MOCAP CLIP (VR: Press Y / PC: R)", GUILayout.Height(28f)))
					{
						StopAndSaveRecording();
					}
					GUI.color = Color.white;
				}
				else
				{
					GUILayout.Label(lastRecordingNotice, stValue);
					GUI.color = new Color(0.2f, 0.85f, 0.4f);
					if (GUILayout.Button("● START RECORDING (VR: Press Y / PC: R)", GUILayout.Height(28f)))
					{
						StartRecording();
					}
					GUI.color = Color.white;
				}

				GUILayout.Space(4f);
				HLine();
				GUILayout.Space(4f);

				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(0.4f, 0.9f, 1f);
				}
				GUILayout.Label("JUKE, TAG, PREDICTION & LOBBY TRACKER", stSection);
				string roleStatus = "Lobby Scanning...";
				VRRig myRig = GorillaTagger.Instance?.offlineVRRig ?? VRRig.LocalRig;
				if (myRig != null)
				{
					bool isTagged = IsRigInfectedOrTagged(myRig);
					if (isTagged)
					{
						roleStatus = (currentTargetRig != null) 
							? $"🔥 TAGGER: Chasing Prey @ {distToTarget:F1}m" + (tagFlickActiveThisFrame ? " [FLICKING ARM]" : "")
							: $"🔥 TAGGER: Scanning ({trackedSurvivorCount} Survivors)";
					}
					else
					{
						if (isCutOffPinchDetected)
							roleStatus = $"⚠️ CUT-OFF PINCH! 2+ Chasers ({distToThreat:F1}m & {distToSecondaryThreat:F1}m) -> EVADING";
						else if (isBeingChasedNow && currentThreatRig != null)
							roleStatus = $"🏃 BEING CHASED: Threat @ {distToThreat:F1}m -> RUNNING AWAY";
						else if (activeChillSpotBranch != Vector3.zero)
							roleStatus = $"🌲 SAFE / CHILLING: High Spot ({activeChillSpotBranch.y - (GorillaTagger.Instance?.headCollider != null ? GorillaTagger.Instance.headCollider.transform.position.y : 0f):+0.0;-0.0;0.0}m)";
						else
							roleStatus = $"🏃 SURVIVOR: Clear ({trackedInfectedCount} Tagged / {trackedLobbyCount} Lobby)";
					}
				}
				GUILayout.Label(roleStatus, stValue);
				GUILayout.Label($"Lobby Tracked: {trackedLobbyCount} players | Tagged: {trackedInfectedCount} | Safe: {trackedSurvivorCount}", stLabel);
				playerDetectionEnabled = GUILayout.Toggle(playerDetectionEnabled, " Lobby Movement, Controller & Hit Tracker");
				autoTaggingEnabled = GUILayout.Toggle(autoTaggingEnabled, " Auto-Chase & Tag Prediction (When Tagged)");
				tagFlickArmEnabled = GUILayout.Toggle(tagFlickArmEnabled, " One-Arm Tag Flick Reach (Extend Arm to Tag)");
				autoJukingEnabled = GUILayout.Toggle(autoJukingEnabled, " Auto-Run & Evade Chasers (When Survivor)");
				cutOffPredictionEnabled = GUILayout.Toggle(cutOffPredictionEnabled, " Multi-Tagger Cut-Off / Pinch Prediction");
				autoChillSpotEnabled = GUILayout.Toggle(autoChillSpotEnabled, " Auto-Find Safe High Chill Spot When Unchased");
				showTacticalOverlayLines = GUILayout.Toggle(showTacticalOverlayLines, " 3D Tactical Overlay (Chasers, Cut-Off, Intercept & Perch)");

				GUILayout.Space(4f);
				HLine();
				GUILayout.Space(4f);

				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(0.85f, 0.55f, 1f);
				}
				GUILayout.Label("HUMAN MOTION REALISM", stSection);
				GUILayout.Label("Minimum-jerk limb arcs, muscle-spring inertia, wrist pronation/follow-through, physiological tremor and stride variance.", stLabel);
				ContactStroke.HumanWristBiomechanics = GUILayout.Toggle(ContactStroke.HumanWristBiomechanics, " Anatomical Wrist Pronation & Follow-Through");
				ContactStroke.HumanMotionVariance = Slider("Human Variance", ContactStroke.HumanMotionVariance, 0f, 2f);
				GUILayout.Label(ContactStroke.HumanMotionVariance < 0.05f
					? "  Variance 0: clinical / synthetic limb motion"
					: "  Variance > 0: tremor, breathing sway & cadence drift enabled", stValue);
			}
			else if (currentGuiTab == 1)
			{
				// ══════════════════════════════════════════════════
				// ── PAGE 1: GROUND / WALLS ──
				// ══════════════════════════════════════════════════
				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(0.35f, 0.95f, 0.5f);
				}
				GUILayout.Label("GROUND MECHANICS (VR GAZE TERRAIN MATCH)", stSection);
				enableGround = GUILayout.Toggle(enableGround, " Ground Running Enabled");
				groundSpeed = Slider("Ground Sprint", groundSpeed, 2f, 14f);
				groundDominantHandRight = GUILayout.Toggle(groundDominantHandRight, " Dominant Front Scoop Hand: " + (groundDominantHandRight ? "Right (Front Scoop) / Left (Back Drive)" : "Left (Front Scoop) / Right (Back Drive)"));
				useCitrusGroundRun = GUILayout.Toggle(useCitrusGroundRun, " Ground Contact Recovery Strokes");
				antiStuckEnabled = GUILayout.Toggle(antiStuckEnabled, " Anti-Stuck Mesh Assist");

				GUILayout.Space(4f);
				HLine();
				GUILayout.Space(4f);

				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(1f, 0.8f, 0.3f);
				}
				GUILayout.Label("WALL MECHANICS (SCALING & SLIP-SLAP)", stSection);
				enableWalls = GUILayout.Toggle(enableWalls, " Wall & Trunk Mechanics Enabled");
				enableSlipSlap = GUILayout.Toggle(enableSlipSlap, " Slip-Slap Mechanics (Fast Wall Slap / Red Walls)");
				wallScaleSpeed = Slider("Wall Scaling", wallScaleSpeed, 2f, 14f);
				wallRunSpeed = Slider("Wall Running", wallRunSpeed, 2f, 14f);
				armSpeed = Slider("Arm/Hand Speed", armSpeed, 0.4f, 3f);
				boxJumpForce = Slider("Box Jump Force", boxJumpForce, 2f, 12f);
				redWallReboundForce = Slider("Slip-Wall Rebound", redWallReboundForce, 0f, 6.3f);
				smoothing = Slider("Smoothing", smoothing, 4f, 25f);

				GUILayout.Space(4f);
				HLine();
				GUILayout.Space(4f);

				Transform headTr = GorillaTagger.Instance?.headCollider != null ? GorillaTagger.Instance.headCollider.transform : null;
				Vector3 hPos = headTr != null ? headTr.position : Vector3.zero;
				float pScale = GTPlayer.Instance != null ? GTPlayer.Instance.scale : 1f;
				int pMask = ~LayerMask.GetMask("Player", "GorillaPlayer", "Ignore Raycast");
				var trInfo = GetNearestTreeTrunkInfo(hPos, pScale, pMask);
				string trunkText = (trInfo.dist >= 0f) ? $"{trInfo.trunkName} @ {trInfo.dist:F2}m (Pt: {trInfo.trunkPoint.x:F1}, {trInfo.trunkPoint.y:F1}, {trInfo.trunkPoint.z:F1})" : "None within 4.8m";
				GUILayout.Label($"Tree Trunk: {trunkText}", stValue);
			}
			else if (currentGuiTab == 2)
			{
				// ══════════════════════════════════════════════════
				// ── PAGE 2: DOUBLE WALLS / BRANCHES ──
				// ══════════════════════════════════════════════════
				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(0.4f, 0.9f, 1f);
				}
				GUILayout.Label("DOUBLE WALLS MECHANICS & DOUBLE WALL OFFSETS", stSection);
				enableDoubleWalls = GUILayout.Toggle(enableDoubleWalls, " Double Walls Enabled");
				useDoubleWallOffsets = GUILayout.Toggle(useDoubleWallOffsets, " Double Wall Offsets (Immediate Corridor Recognition)");
				doubleWallDetectionRadius = Slider("DW Offset Radius", doubleWallDetectionRadius, 2.0f, 7.5f);
				doubleWallReachOffset = Slider("DW Reach Offset", doubleWallReachOffset, 0.0f, 0.16f);
				doubleWallStyle = ContactStroke.DoubleWallStyle.Elevator;
				GUILayout.Label("Motion: Unified Circular Downward-Pushing Climb (All Other Motions Removed)", stLabel);
				Transform dwHeadTr = GorillaTagger.Instance?.headCollider != null ? GorillaTagger.Instance.headCollider.transform : null;
				Vector3 dwPos = dwHeadTr != null ? dwHeadTr.position : Vector3.zero;
				var dwInfo = GetNearestDoubleWallOffsetInfo(dwPos);
				GUILayout.Label($"Double Wall Offsets ({DoubleWallOffsets.Length} pts): {dwInfo.wallName} @ {dwInfo.dist:F2}m", stValue);

				GUILayout.Space(4f);
				HLine();
				GUILayout.Space(4f);

				if (stSection != null && stSection.normal != null)
				{
					stSection.normal.textColor = new Color(0.35f, 0.95f, 0.5f);
				}
				GUILayout.Label("BRANCHES & MESH NAVIGATION", stSection);
				enableBranches = GUILayout.Toggle(enableBranches, " Branch Gaze Hit-Off Enabled");
				enableBranchAssist = GUILayout.Toggle(enableBranchAssist, " Branch contact launch assist (one-shot)");
				enableDcBranch = GUILayout.Toggle(enableDcBranch, " Unknown's DC Branch Mod (Rear Cone Drift Lock)");
				branchSpeed = Slider("Branch Speed", branchSpeed, 2f, 14f);
				if (enableDcBranch)
				{
					dcRearAngle = Slider("DC Rear Angle", dcRearAngle, 10f, 180f);
					dcSpeedThreshold = Slider("DC Speed Thresh", dcSpeedThreshold, 0.5f, 30f);
					dcDuration = Slider("DC Duration", dcDuration, 0.05f, 1.5f);
					dcDriftIntensity = Slider("DC Drift Dist", dcDriftIntensity, 0f, 3f);
					dcUseAcceleration = GUILayout.Toggle(dcUseAcceleration, " DC Require Acceleration");
					if (dcUseAcceleration)
					{
						dcAccelThreshold = Slider("DC Accel Thresh", dcAccelThreshold, 0f, 4000f);
					}
				}
				GUILayout.Label(enableBranchAssist ? "Assist ON: real hand contact required; native speed cap applies" : "Assist OFF: hand strokes only", stValue);
				GUILayout.Label(enableDcBranch ? "DC Branch: rear-cone velocity/accel drift lock + fast branch catch" : "Standard branch hit active", stValue);
				GUILayout.Label($"  -> {BranchStrokeReach * 100f:F0} cm hand sweep, {BranchStrokeCadence:F2}s per stroke", stValue);
				showBranchPathLines = GUILayout.Toggle(showBranchPathLines, " Show Branch Path Lines");

				Transform headTr = GorillaTagger.Instance?.headCollider != null ? GorillaTagger.Instance.headCollider.transform : null;
				Vector3 hPos = headTr != null ? headTr.position : Vector3.zero;
				var brInfo = GetNearestBranchInfo(hPos);
				float brDy = brInfo.dist >= 0f ? (brInfo.branchPoint.y - hPos.y) : 0f;
				GUILayout.Label($"Nearest Branch: {brInfo.branchName}", stValue);
				GUILayout.Label($"  Pt: ({brInfo.branchPoint.x:F2}, {brInfo.branchPoint.y:F2}, {brInfo.branchPoint.z:F2}) | Dist: {brInfo.dist:F2}m (ΔY: {brDy:F2}m)", stValue);
				GUILayout.Label("Gaze Branch Target: " + ((targetedNextBranch != Vector3.zero) ? $"LOCKED ΔY {targetedNextBranch.y - hPos.y:+0.00;-0.00;0.00}m" : "SEARCHING GAZE"), stValue);
			}

			GUILayout.Space(4f);
			HLine();
			GUILayout.Space(4f);

			practiceMotionProfile = (PracticeMotionProfile)GUILayout.Toolbar((int)practiceMotionProfile, new string[4] { "Balanced", "Momentum", "Technical", "Flow" });
			GUILayout.Space(4f);
			GUILayout.BeginHorizontal();
			if (GUILayout.Button("Momentum preset", GUILayout.Height(22f)))
			{
				practiceMotionProfile = PracticeMotionProfile.Momentum;
				groundSpeed = 6.1f;
				branchSpeed = 7.5f;
				wallScaleSpeed = 7.2f;
				wallRunSpeed = 6.8f;
				armSpeed = 1.15f;
				boxJumpForce = 7.2f;
				redWallReboundForce = 5.8f;
				wallAdhesion = 0.18f;
				smoothing = 16f;
				antiStuckEnabled = true;
				privatePracticeMode = true;
			}
			if (GUILayout.Button("Reset Defaults", GUILayout.Height(22f)))
			{
				branchSpeed = 7.2f;
				wallScaleSpeed = 7f;
				wallRunSpeed = 6.4f;
				groundSpeed = 5.8f;
				armSpeed = 1f;
				boxJumpForce = 6.8f;
				redWallReboundForce = 0f;
				wallAdhesion = 0.15f;
				smoothing = 14f;
				antiStuckEnabled = true;
				enableBranches = true;
				enableWalls = true;
				enableDoubleWalls = true;
				enableGround = true;
				practiceMotionProfile = PracticeMotionProfile.Balanced;
			}
			GUILayout.EndHorizontal();
			GUILayout.Space(4f);
			GUILayout.Label("Tab / F1 / VR (X) to toggle GUI | VR (Y) / PC (R) Mocap", stValue);
			GUILayout.EndScrollView();
			GUI.DragWindow(new Rect(0f, 0f, 370f, 24f));
		}
		catch
		{
		}
	}

	private float Slider(string label, float val, float min, float max)
	{
		GUILayout.BeginHorizontal();
		if (stLabel != null) GUILayout.Label(label, stLabel, GUILayout.Width(115f));
		else GUILayout.Label(label, GUILayout.Width(115f));
		val = GUILayout.HorizontalSlider(val, min, max);
		if (stValue != null) GUILayout.Label(val.ToString("F1"), stValue, GUILayout.Width(35f));
		else GUILayout.Label(val.ToString("F1"), GUILayout.Width(35f));
		GUILayout.EndHorizontal();
		GUILayout.Space(1f);
		return val;
	}

	private void HLine()
	{
		if (stBox != null)
		{
			GUILayout.Box("", stBox, GUILayout.ExpandWidth(expand: true), GUILayout.Height(1f));
		}
	}

	/// <summary>Headline for the always-visible proof strip: how many artificial body
	/// forces this mod has declined, i.e. pushes you never received.</summary>
	private static string NaturalMotionStripHeadline()
	{
		return $"BRANCH ASSIST {(enableBranchAssist ? "ON" : "OFF")}: {NaturalMotion.BranchAssists} | OTHER FORCES REFUSED: {NaturalMotion.RefusedBodyForces}";
	}

	/// <summary>Second line of the strip: where the last refusal came from, so the
	/// count is attributable instead of a mystery number.</summary>
	private static string NaturalMotionStripDetail()
	{
		if (NaturalMotion.RefusedBodyForces == 0)
		{
			return "branch assist requires real hand contact; ground/walls unassisted";
		}
		return $"last: {NaturalMotion.LastRefusedSite} ({NaturalMotion.SecondsSinceLastRefusal:F1}s ago) - legacy force refused";
	}

	private static int cachedRefusalBreakdownCount = -1;
	private static string cachedRefusalBreakdown = "";

	/// <summary>Per-site refusal lines, rebuilt only when a new refusal arrives. OnGUI
	/// runs several times per frame, so the panel must not allocate while it renders.</summary>
	private static string RefusalBreakdownText()
	{
		if (cachedRefusalBreakdownCount == NaturalMotion.RefusedBodyForces)
		{
			return cachedRefusalBreakdown;
		}
		StringBuilder builder = new StringBuilder();
		foreach (KeyValuePair<string, int> refusal in NaturalMotion.RefusalBreakdown())
		{
			builder.Append(refusal.Key).Append(": ").Append(refusal.Value).Append('\n');
		}
		cachedRefusalBreakdownCount = NaturalMotion.RefusedBodyForces;
		cachedRefusalBreakdown = builder.ToString();
		return cachedRefusalBreakdown;
	}

	/// <summary>Which hands are on real wood right now. Real hand contact is the only
	/// input this mod is allowed to turn into movement.</summary>
	private static string HandContactSummary()
	{
		try
		{
			if (GTPlayer.Instance == null)
			{
				return "no player";
			}
			bool right = GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider != null && IsBranchOrWood(GTPlayer.Instance.RightHand.lastHitInfo.collider);
			bool left = GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider != null && IsBranchOrWood(GTPlayer.Instance.LeftHand.lastHitInfo.collider);
			if (right && left)
			{
				return "BOTH on wood";
			}
			if (right)
			{
				return "RIGHT on wood";
			}
			if (left)
			{
				return "LEFT on wood";
			}
			return "neither (mid-air)";
		}
		catch
		{
			return "unavailable";
		}
	}

	/// <summary>Current player body speed, read only. The mod never writes it, so this
	/// number is produced entirely by your hands - the paired evidence for the refusal
	/// count shown above it.</summary>
	private static float PlayerSpeed()
	{
		if (GTPlayer.Instance == null)
		{
			return 0f;
		}
		Rigidbody playerRb = GTPlayer.Instance.GetComponent<Rigidbody>();
		return playerRb != null ? playerRb.linearVelocity.magnitude : 0f;
	}

	private void InitStyles()
	{
		if (!stylesOk && GUI.skin != null && GUI.skin.label != null && GUI.skin.box != null)
		{
			try
			{
				stylesOk = true;
				stTitle = new GUIStyle(GUI.skin.label)
				{
					fontSize = 13,
					fontStyle = FontStyle.Bold,
					normal = 
					{
						textColor = Color.white
					}
				};
				stLabel = new GUIStyle(GUI.skin.label)
				{
					fontSize = 11,
					normal = 
					{
						textColor = new Color(0.85f, 0.85f, 0.85f)
					}
				};
				stValue = new GUIStyle(GUI.skin.label)
				{
					fontSize = 10,
					alignment = TextAnchor.MiddleRight,
					normal = 
					{
						textColor = new Color(0.7f, 0.85f, 1f)
					}
				};
				stStatus = new GUIStyle(GUI.skin.label)
				{
					fontSize = 11,
					fontStyle = FontStyle.Bold,
					alignment = TextAnchor.MiddleRight
				};
				stSection = new GUIStyle(GUI.skin.label)
				{
					fontSize = 11,
					fontStyle = FontStyle.Bold
				};
				stBox = new GUIStyle(GUI.skin.box)
				{
					margin = new RectOffset(0, 0, 2, 2)
				};
				stTabActive = new GUIStyle(GUI.skin.button)
				{
					fontSize = 10,
					fontStyle = FontStyle.Bold,
					normal = { textColor = new Color(0.35f, 0.95f, 0.5f) }
				};
				stTabInactive = new GUIStyle(GUI.skin.button)
				{
					fontSize = 10,
					fontStyle = FontStyle.Normal,
					normal = { textColor = new Color(0.75f, 0.75f, 0.75f) }
				};
			}
			catch
			{
				stylesOk = false;
			}
		}
	}

	private static MotionTuning GetMotionTuning()
	{
		return practiceMotionProfile switch
		{
			PracticeMotionProfile.Momentum => new MotionTuning(5.45f, 6.15f, 1.1f, 6.1f, 0.42f), 
			PracticeMotionProfile.Technical => new MotionTuning(4.7f, 5.45f, 0.88f, 5.55f, 0.34f), 
			PracticeMotionProfile.Flow => new MotionTuning(5.05f, 5.8f, 0.98f, 5.85f, 0.38f), 
			_ => new MotionTuning(4.95f, 5.7f, 1f, 5.7f, 0.36f), 
		};
	}

	private static float GetBranchTransitionCooldown()
	{
		return practiceMotionProfile switch
		{
			PracticeMotionProfile.Momentum => 0.045f, 
			PracticeMotionProfile.Technical => 0.105f, 
			PracticeMotionProfile.Flow => 0.065f, 
			_ => 0.08f, 
		};
	}

	private static bool IsPrivatePracticeAllowed()
	{
		return true;
	}

	public static void ClearGTPlayerStuckState()
	{
		if (GTPlayer.Instance == null)
		{
			return;
		}
		try
		{
			GTPlayer.Instance.tempFreezeLeftHandEnableTime = 0.0;
			GTPlayer.Instance.tempFreezeRightHandEnableTime = 0.0;
			if (!stuckFieldsCached)
			{
				stuckFieldsCached = true;
				Type typeFromHandle = typeof(GTPlayer);
				fiStuckLeft = typeFromHandle.GetField("stuckLeft", BindingFlags.Instance | BindingFlags.NonPublic);
				fiStuckRight = typeFromHandle.GetField("stuckRight", BindingFlags.Instance | BindingFlags.NonPublic);
			}
			if (fiStuckLeft != null)
			{
				fiStuckLeft.SetValue(GTPlayer.Instance, false);
			}
			if (fiStuckRight != null)
			{
				fiStuckRight.SetValue(GTPlayer.Instance, false);
			}
		}
		catch
		{
		}
	}

	public static void EnsureBranchesLoaded()
	{
		if (branchesLoaded)
		{
			return;
		}
		branchesLoaded = true;
		try
		{
			if (TreeBranchOffsets != null && TreeBranchOffsets.Length != 0)
			{
				for (int i = 0; i < TreeBranchOffsets.Length; i++)
				{
					allBranches.Add(TreeBranchOffsets[i]);
					allBranchNodes.Add(new BranchJsonNode { name = $"Branch_{i}", position = new BranchJsonPos { x = TreeBranchOffsets[i].x, y = TreeBranchOffsets[i].y, z = TreeBranchOffsets[i].z } });
				}
			}
			if (TreeStumpOffsets != null && TreeStumpOffsets.Length != 0)
			{
				for (int j = 0; j < TreeStumpOffsets.Length; j++)
				{
					allBranches.Add(TreeStumpOffsets[j]);
					allBranchNodes.Add(new BranchJsonNode { name = $"Stump_{j}", position = new BranchJsonPos { x = TreeStumpOffsets[j].x, y = TreeStumpOffsets[j].y, z = TreeStumpOffsets[j].z } });
				}
			}
			if (PlatformOffsets != null && PlatformOffsets.Length != 0)
			{
				for (int k = 0; k < PlatformOffsets.Length; k++)
				{
					allBranches.Add(PlatformOffsets[k]);
					allBranchNodes.Add(new BranchJsonNode { name = $"Platform_{k}", position = new BranchJsonPos { x = PlatformOffsets[k].x, y = PlatformOffsets[k].y, z = PlatformOffsets[k].z } });
				}
			}
			string[] array = new string[7]
			{
				Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "branch_offsets.json"),
				Path.Combine(Paths.PluginPath, "branch_offsets.json"),
				Path.Combine(Application.dataPath, "..", "BepInEx", "plugins", "branch_offsets.json"),
				"C:\\Program Files\\Meta Horizon\\Software\\Software\\another-axiom-gorilla-tag\\BepInEx\\plugins\\branch_offsets.json",
				"C:\\Program Files (x86)\\Steam\\steamapps\\common\\Gorilla Tag\\BepInEx\\plugins\\branch_offsets.json",
				"c:\\Users\\awilk\\RiderProjects\\ClassLibrary6\\ClassLibrary6\\branch_offsets.json",
				"c:\\Users\\awilk\\RiderProjects\\ClassLibrary6\\branch_offsets.json"
			};
			string text = null;
			string[] array2 = array;
			foreach (string text2 in array2)
			{
				if (!string.IsNullOrEmpty(text2) && File.Exists(text2))
				{
					text = text2;
					break;
				}
			}
			if (text == null)
			{
				return;
			}
			string value = File.ReadAllText(text);
			List<BranchJsonNode> list = JsonConvert.DeserializeObject<List<BranchJsonNode>>(value);
			if (list == null || list.Count <= 0)
			{
				return;
			}
			foreach (BranchJsonNode item in list)
			{
				if (item != null && item.position != null)
				{
					allBranches.Add(new Vector3(item.position.x, item.position.y, item.position.z));
					allBranchNodes.Add(item);
				}
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("Branch load: " + ex.Message);
		}
	}

	public static (string wallName, Vector3 wallPoint, float dist) GetNearestDoubleWallOffsetInfo(Vector3 playerPos)
	{
		if (DoubleWallOffsets == null || DoubleWallOffsets.Length == 0)
		{
			return ("None", Vector3.zero, -1f);
		}
		float minDist = float.MaxValue;
		int bestIdx = -1;
		for (int i = 0; i < DoubleWallOffsets.Length; i++)
		{
			float d = Vector3.Distance(playerPos, DoubleWallOffsets[i]);
			if (d < minDist)
			{
				minDist = d;
				bestIdx = i;
			}
		}
		if (bestIdx >= 0)
		{
			string name = (DoubleWallOffsetNames != null && bestIdx < DoubleWallOffsetNames.Length)
				? DoubleWallOffsetNames[bestIdx]
				: $"DoubleWall_#{bestIdx}";
			return (name, DoubleWallOffsets[bestIdx], minDist);
		}
		return ("None", Vector3.zero, -1f);
	}

	public static (string branchName, Vector3 branchPoint, float dist) GetNearestBranchInfo(Vector3 playerPos)
	{
		EnsureBranchesLoaded();
		if (allBranches == null || allBranches.Count == 0)
		{
			return ("None", Vector3.zero, -1f);
		}
		float minDist = float.MaxValue;
		int bestIdx = -1;
		for (int i = 0; i < allBranches.Count; i++)
		{
			float d = Vector3.Distance(playerPos, allBranches[i]);
			if (d < minDist)
			{
				minDist = d;
				bestIdx = i;
			}
		}
		if (bestIdx >= 0)
		{
			string name = (bestIdx < allBranchNodes.Count && !string.IsNullOrEmpty(allBranchNodes[bestIdx].name)) 
				? allBranchNodes[bestIdx].name 
				: $"Branch_#{bestIdx}";
			return (name, allBranches[bestIdx], minDist);
		}
		return ("None", Vector3.zero, -1f);
	}

	public static (string trunkName, Vector3 trunkPoint, float dist) GetNearestTreeTrunkInfo(Vector3 playerPos, float scale, int mask)
	{
		Collider[] cols = Physics.OverlapSphere(playerPos, 4.8f * scale, mask, QueryTriggerInteraction.Ignore);
		float minDist = float.MaxValue;
		string nearestName = "None within 4.8m";
		Vector3 nearestPt = Vector3.zero;
		foreach (Collider col in cols)
		{
			if (col == null || col.isTrigger || (GTPlayer.Instance != null && col.transform.IsChildOf(GTPlayer.Instance.transform))) continue;
			if (IsBranchOrWood(col))
			{
				Vector3 closest = SafeClosestPoint(col, playerPos);
				float d = Vector3.Distance(playerPos, closest);
				if (d < minDist)
				{
					minDist = d;
					nearestName = col.name;
					nearestPt = closest;
				}
			}
		}
		return (nearestName, nearestPt, (minDist < float.MaxValue) ? minDist : -1f);
	}

	public static void ToggleRecording()
	{
		if (isRecording)
		{
			StopAndSaveRecording();
		}
		else
		{
			StartRecording();
		}
	}

	public static void StartRecording()
	{
		isRecording = true;
		recordingStartTime = Time.time;
		currentRecordingClip = new PlayerMocapClip
		{
			ClipName = "rec_human_branching_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"),
			RecordedAt = DateTime.Now.ToString("s"),
			FPS = 72,
			Frames = new List<PlayerMocapFrame>()
		};
		lastRecordingNotice = "Recording in progress... (VR: Press Y to stop)";
		GorillaTagger.Instance?.StartVibration(forLeftController: true, 0.7f, 0.15f);
		Debug.Log("[AutoBranch Mocap] Started recording human motion.");
	}

	public static void SampleRecordingFrame()
	{
		if (GTPlayer.Instance == null || GorillaTagger.Instance == null || GorillaTagger.Instance.headCollider == null) return;
		Transform head = GorillaTagger.Instance.headCollider.transform;
		Vector3 headPos = head.position;
		Vector3 lookDir = head.forward;
		float scale = GTPlayer.Instance.scale;
		int mask = ~LayerMask.GetMask("Player", "GorillaPlayer", "Ignore Raycast");

		Vector3 lHandPos = (GorillaTagger.Instance.leftHandTransform != null) ? GorillaTagger.Instance.leftHandTransform.position : headPos;
		Vector3 rHandPos = (GorillaTagger.Instance.rightHandTransform != null) ? GorillaTagger.Instance.rightHandTransform.position : headPos;

		Vector3 lRel = lHandPos - headPos;
		Vector3 rRel = rHandPos - headPos;

		Rigidbody rb = GTPlayer.Instance.GetComponent<Rigidbody>();
		Vector3 vel = (rb != null) ? rb.velocity : Vector3.zero;

		var brInfo = GetNearestBranchInfo(headPos);
		var trInfo = GetNearestTreeTrunkInfo(headPos, scale, mask);

		bool lTouch = (GTPlayer.Instance.LeftHand.isColliding && IsBranchOrWood(GTPlayer.Instance.LeftHand.lastHitInfo.collider))
			|| (brInfo.dist >= 0f && Vector3.Distance(lHandPos, brInfo.branchPoint) < 0.45f * scale)
			|| (trInfo.dist >= 0f && Vector3.Distance(lHandPos, trInfo.trunkPoint) < 0.40f * scale);
		bool rTouch = (GTPlayer.Instance.RightHand.isColliding && IsBranchOrWood(GTPlayer.Instance.RightHand.lastHitInfo.collider))
			|| (brInfo.dist >= 0f && Vector3.Distance(rHandPos, brInfo.branchPoint) < 0.45f * scale)
			|| (trInfo.dist >= 0f && Vector3.Distance(rHandPos, trInfo.trunkPoint) < 0.40f * scale);

		PlayerMocapFrame frame = new PlayerMocapFrame
		{
			TimeOffset = Time.time - recordingStartTime,
			HeadPos = new Vec3Json { x = headPos.x, y = headPos.y, z = headPos.z },
			LookDir = new Vec3Json { x = lookDir.x, y = lookDir.y, z = lookDir.z },
			LeftHandPos = new Vec3Json { x = lHandPos.x, y = lHandPos.y, z = lHandPos.z },
			RightHandPos = new Vec3Json { x = rHandPos.x, y = rHandPos.y, z = rHandPos.z },
			LeftHandRelHead = new Vec3Json { x = lRel.x, y = lRel.y, z = lRel.z },
			RightHandRelHead = new Vec3Json { x = rRel.x, y = rRel.y, z = rRel.z },
			Velocity = new Vec3Json { x = vel.x, y = vel.y, z = vel.z },
			NearestBranchName = brInfo.branchName,
			NearestBranchPos = new Vec3Json { x = brInfo.branchPoint.x, y = brInfo.branchPoint.y, z = brInfo.branchPoint.z },
			BranchDist = brInfo.dist,
			TreeDist = trInfo.dist,
			LeftTouchingWood = lTouch,
			RightTouchingWood = rTouch,
			LocomotionState = currentLocomotionState
		};

		currentRecordingClip.Frames.Add(frame);
	}

	public static void StopAndSaveRecording()
	{
		isRecording = false;
		currentRecordingClip.Duration = Time.time - recordingStartTime;
		if (currentRecordingClip.Frames == null || currentRecordingClip.Frames.Count == 0)
		{
			lastRecordingNotice = "Recording stopped (0 frames captured)";
			return;
		}

		try
		{
			string json = JsonConvert.SerializeObject(currentRecordingClip, Formatting.Indented);
			string fileName = currentRecordingClip.ClipName + ".json";

			List<string> targetDirs = new List<string>
			{
				@"C:\Users\awilk\RiderProjects\ClassLibrary6\animations from player",
				@"C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\plugins\animations from player",
				@"C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\animations from player"
			};

			try
			{
				string plugDir = Path.Combine(Paths.PluginPath, "animations from player");
				if (!targetDirs.Contains(plugDir)) targetDirs.Add(plugDir);
			}
			catch { }

			string savedTarget = "";
			foreach (string dir in targetDirs)
			{
				try
				{
					if (!Directory.Exists(dir))
					{
						Directory.CreateDirectory(dir);
					}
					string fullPath = Path.Combine(dir, fileName);
					File.WriteAllText(fullPath, json);
					if (string.IsNullOrEmpty(savedTarget))
					{
						savedTarget = fullPath;
					}
				}
				catch { }
			}

			lastRecordingNotice = $"Saved: {fileName} ({currentRecordingClip.Frames.Count} frames, {currentRecordingClip.Duration:F1}s)";
			GorillaTagger.Instance?.StartVibration(forLeftController: true, 0.9f, 0.25f);
			Debug.Log("[AutoBranch Mocap] " + lastRecordingNotice + " -> " + savedTarget);
		}
		catch (Exception ex)
		{
			lastRecordingNotice = "Save error: " + ex.Message;
			Debug.LogError("[AutoBranch Mocap] Error saving clip: " + ex);
		}
	}

	private static void EnsurePathRenderer()
	{
		if (branchPathLine != null && branchHitMarkerLine != null)
		{
			return;
		}
		try
		{
			if (branchPathLine == null)
			{
				branchPathObj = new GameObject("AutoBranch_PathVisualizer");
				UnityEngine.Object.DontDestroyOnLoad(branchPathObj);
				branchPathLine = branchPathObj.AddComponent<LineRenderer>();
				branchPathLine.startWidth = 0.055f;
				branchPathLine.endWidth = 0.025f;
				branchPathLine.material = new Material(Shader.Find("Sprites/Default"));
				branchPathLine.startColor = new Color(0.2f, 1f, 0.55f, 0.95f);
				branchPathLine.endColor = new Color(0.1f, 0.85f, 1f, 0.7f);
				branchPathLine.useWorldSpace = true;
				branchPathLine.positionCount = 0;
				branchPathLine.enabled = false;
			}
			if (branchHitMarkerLine == null)
			{
				branchHitMarkerObj = new GameObject("AutoBranch_HitMarkerVisualizer");
				UnityEngine.Object.DontDestroyOnLoad(branchHitMarkerObj);
				branchHitMarkerLine = branchHitMarkerObj.AddComponent<LineRenderer>();
				branchHitMarkerLine.startWidth = 0.05f;
				branchHitMarkerLine.endWidth = 0.025f;
				branchHitMarkerLine.material = new Material(Shader.Find("Sprites/Default"));
				branchHitMarkerLine.startColor = new Color(1f, 0.82f, 0.15f, 0.95f);
				branchHitMarkerLine.endColor = new Color(1f, 0.3f, 0.1f, 0.85f);
				branchHitMarkerLine.useWorldSpace = true;
				branchHitMarkerLine.positionCount = 0;
				branchHitMarkerLine.enabled = false;
			}
		}
		catch
		{
		}
	}

	public static void UpdateBranchPathVisualizer(Vector3 startPos, Vector3 fwd, float scale, Vector3 currentBranch)
	{
		EnsurePathRenderer();
		if (branchPathLine == null)
		{
			return;
		}
		List<Vector3> stepNodes = new List<Vector3>();
		stepNodes.Add(startPos);
		if (AIBranchBot.Enabled && AIBranchBot.CurrentTarget != Vector3.zero)
		{
			stepNodes.Add(AIBranchBot.CurrentTarget);
			if (AIBranchBot.NextScoutTarget != Vector3.zero)
			{
				stepNodes.Add(AIBranchBot.NextScoutTarget);
				Vector3 thirdHop = GetGazeTargetedBranch(AIBranchBot.NextScoutTarget,
					(AIBranchBot.NextScoutTarget - AIBranchBot.CurrentTarget).normalized, scale, AIBranchBot.NextScoutTarget);
				if (thirdHop != Vector3.zero) stepNodes.Add(thirdHop);
			}
		}
		else
		{
			Vector3 headPos = startPos;
			Vector3 excludeBranchPos = currentBranch;
			for (int i = 0; i < 4; i++)
			{
				Vector3 gazeTargetedBranch = i == 0
					? GetCommittedBranchTarget(GetGazeTargetedBranch(headPos, fwd, scale, excludeBranchPos))
					: GetGazeTargetedBranch(headPos, fwd, scale, excludeBranchPos);
				if (gazeTargetedBranch == Vector3.zero)
					break;
				stepNodes.Add(gazeTargetedBranch);
				excludeBranchPos = gazeTargetedBranch;
				headPos = gazeTargetedBranch;
			}
		}
		activePathNodes.Clear();
		activePathNodes.AddRange(stepNodes);
		if (stepNodes.Count <= 1)
		{
			branchPathLine.positionCount = 0;
			branchPathLine.enabled = false;
			if (branchHitMarkerLine != null)
			{
				branchHitMarkerLine.positionCount = 0;
				branchHitMarkerLine.enabled = false;
			}
			return;
		}
		// Render real parabolic Gorilla Tag jump arcs between each branch step instead of straight "flying" laser lines!
		List<Vector3> arcPoints = new List<Vector3>();
		const int arcSteps = 8;
		for (int s = 0; s < stepNodes.Count - 1; s++)
		{
			Vector3 p0 = stepNodes[s];
			Vector3 p1 = stepNodes[s + 1];
			float hopDist = Vector3.Distance(p0, p1);
			float arcHeight = Mathf.Clamp(hopDist * 0.26f, 0.35f * scale, 1.35f * scale);
			int startStep = s == 0 ? 0 : 1;
			for (int k = startStep; k <= arcSteps; k++)
			{
				float t = k / (float)arcSteps;
				Vector3 pt = Vector3.Lerp(p0, p1, t) + Vector3.up * (arcHeight * 4f * t * (1f - t));
				arcPoints.Add(pt);
			}
		}
		branchPathLine.positionCount = arcPoints.Count;
		branchPathLine.SetPositions(arcPoints.ToArray());
		branchPathLine.enabled = showBranchPathLines;
		Vector3 vector = AIBranchBot.Enabled && AIBranchBot.CurrentTarget != Vector3.zero
			? AIBranchBot.CurrentTarget
			: ((targetedNextBranch != Vector3.zero) ? targetedNextBranch : ((stepNodes.Count > 1) ? stepNodes[1] : Vector3.zero));
		if (branchHitMarkerLine != null && vector != Vector3.zero)
		{
			List<Vector3> list3 = new List<Vector3>();
			float num5 = 1.15f * scale;
			list3.Add(vector);
			list3.Add(vector + Vector3.up * num5);
			float num6 = (0.28f + Mathf.Sin(Time.time * 6.5f) * 0.05f) * scale;
			int num7 = 16;
			for (int l = 0; l <= num7; l++)
			{
				float f = (float)((l % num7) * (Math.PI * 2f / num7));

				Vector3 item2 = vector + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num6;
				list3.Add(item2);
			}
			list3.Add(vector + Vector3.forward * (num6 * 1.35f));
			list3.Add(vector - Vector3.forward * (num6 * 1.35f));
			list3.Add(vector);
			list3.Add(vector + Vector3.right * (num6 * 1.35f));
			list3.Add(vector - Vector3.right * (num6 * 1.35f));
			branchHitMarkerLine.positionCount = list3.Count;
			branchHitMarkerLine.SetPositions(list3.ToArray());
			branchHitMarkerLine.enabled = showBranchPathLines;
		}
	}

	public static void HideBranchPathVisualizer()
	{
		if (branchPathLine != null && branchPathLine.enabled)
		{
			branchPathLine.positionCount = 0;
			branchPathLine.enabled = false;
		}
		if (branchHitMarkerLine != null && branchHitMarkerLine.enabled)
		{
			branchHitMarkerLine.positionCount = 0;
			branchHitMarkerLine.enabled = false;
		}
		HideTacticalOverlayVisualizer();
	}

	private static void EnsureTacticalOverlayRenderer()
	{
		try
		{
			if (chaserTrajectoryLine == null)
			{
				chaserTrajectoryObj = new GameObject("AutoBranch_ChaserTrajectoryOverlay");
				UnityEngine.Object.DontDestroyOnLoad(chaserTrajectoryObj);
				chaserTrajectoryLine = chaserTrajectoryObj.AddComponent<LineRenderer>();
				chaserTrajectoryLine.startWidth = 0.048f;
				chaserTrajectoryLine.endWidth = 0.022f;
				chaserTrajectoryLine.material = new Material(Shader.Find("Sprites/Default"));
				chaserTrajectoryLine.startColor = new Color(1f, 0.18f, 0.18f, 0.92f);
				chaserTrajectoryLine.endColor = new Color(1f, 0.55f, 0.1f, 0.82f);
				chaserTrajectoryLine.useWorldSpace = true;
				chaserTrajectoryLine.positionCount = 0;
				chaserTrajectoryLine.enabled = false;
			}
			if (cutOffPinchLine == null)
			{
				cutOffPinchObj = new GameObject("AutoBranch_CutOffPinchOverlay");
				UnityEngine.Object.DontDestroyOnLoad(cutOffPinchObj);
				cutOffPinchLine = cutOffPinchObj.AddComponent<LineRenderer>();
				cutOffPinchLine.startWidth = 0.052f;
				cutOffPinchLine.endWidth = 0.026f;
				cutOffPinchLine.material = new Material(Shader.Find("Sprites/Default"));
				cutOffPinchLine.startColor = new Color(1f, 0.1f, 0.85f, 0.95f);
				cutOffPinchLine.endColor = new Color(0.25f, 1f, 0.65f, 0.9f);
				cutOffPinchLine.useWorldSpace = true;
				cutOffPinchLine.positionCount = 0;
				cutOffPinchLine.enabled = false;
			}
			if (interceptPointLine == null)
			{
				interceptPointObj = new GameObject("AutoBranch_InterceptPointOverlay");
				UnityEngine.Object.DontDestroyOnLoad(interceptPointObj);
				interceptPointLine = interceptPointObj.AddComponent<LineRenderer>();
				interceptPointLine.startWidth = 0.045f;
				interceptPointLine.endWidth = 0.025f;
				interceptPointLine.material = new Material(Shader.Find("Sprites/Default"));
				interceptPointLine.startColor = new Color(1f, 0.88f, 0.15f, 0.95f);
				interceptPointLine.endColor = new Color(1f, 0.35f, 0.1f, 0.88f);
				interceptPointLine.useWorldSpace = true;
				interceptPointLine.positionCount = 0;
				interceptPointLine.enabled = false;
			}
			if (chillSpotPerchLine == null)
			{
				chillSpotPerchObj = new GameObject("AutoBranch_ChillSpotPerchOverlay");
				UnityEngine.Object.DontDestroyOnLoad(chillSpotPerchObj);
				chillSpotPerchLine = chillSpotPerchObj.AddComponent<LineRenderer>();
				chillSpotPerchLine.startWidth = 0.045f;
				chillSpotPerchLine.endWidth = 0.022f;
				chillSpotPerchLine.material = new Material(Shader.Find("Sprites/Default"));
				chillSpotPerchLine.startColor = new Color(0.15f, 0.95f, 1f, 0.92f);
				chillSpotPerchLine.endColor = new Color(0.2f, 1f, 0.45f, 0.85f);
				chillSpotPerchLine.useWorldSpace = true;
				chillSpotPerchLine.positionCount = 0;
				chillSpotPerchLine.enabled = false;
			}
		}
		catch { }
	}

	public static void HideTacticalOverlayVisualizer()
	{
		if (chaserTrajectoryLine != null && chaserTrajectoryLine.enabled)
		{
			chaserTrajectoryLine.positionCount = 0;
			chaserTrajectoryLine.enabled = false;
		}
		if (cutOffPinchLine != null && cutOffPinchLine.enabled)
		{
			cutOffPinchLine.positionCount = 0;
			cutOffPinchLine.enabled = false;
		}
		if (interceptPointLine != null && interceptPointLine.enabled)
		{
			interceptPointLine.positionCount = 0;
			interceptPointLine.enabled = false;
		}
		if (chillSpotPerchLine != null && chillSpotPerchLine.enabled)
		{
			chillSpotPerchLine.positionCount = 0;
			chillSpotPerchLine.enabled = false;
		}
	}

	public static void UpdateTacticalOverlayVisualizer(Vector3 headPos, Vector3 myVel, float scale, bool amITagged)
	{
		if (!showTacticalOverlayLines || !playerDetectionEnabled)
		{
			HideTacticalOverlayVisualizer();
			return;
		}
		EnsureTacticalOverlayRenderer();

		// 1. Tracked chaser trajectories (curPos -> 0.25s -> 0.50s -> 0.75s predicted path)
		if (chaserTrajectoryLine != null)
		{
			List<Vector3> chaserPts = new List<Vector3>();
			if (!amITagged)
			{
				if (currentThreatRig != null && lobbyTracker.TryGetValue(currentThreatRig.GetInstanceID(), out var tr1))
				{
					Vector3 p0 = tr1.position + Vector3.up * (0.15f * scale);
					Vector3 p1 = ContactStroke.PredictPlayerFuturePosition(tr1.position, tr1.moveRate, tr1.acceleration, 0.25f) + Vector3.up * (0.15f * scale);
					Vector3 p2 = ContactStroke.PredictPlayerFuturePosition(tr1.position, tr1.moveRate, tr1.acceleration, 0.50f) + Vector3.up * (0.15f * scale);
					chaserPts.Add(p0);
					chaserPts.Add(p1);
					chaserPts.Add(p2);
					if (secondaryThreatRig != null && lobbyTracker.TryGetValue(secondaryThreatRig.GetInstanceID(), out var tr2))
					{
						Vector3 q0 = tr2.position + Vector3.up * (0.15f * scale);
						Vector3 q1 = ContactStroke.PredictPlayerFuturePosition(tr2.position, tr2.moveRate, tr2.acceleration, 0.25f) + Vector3.up * (0.15f * scale);
						Vector3 q2 = ContactStroke.PredictPlayerFuturePosition(tr2.position, tr2.moveRate, tr2.acceleration, 0.50f) + Vector3.up * (0.15f * scale);
						chaserPts.Add(p1);
						chaserPts.Add(p0);
						chaserPts.Add(q0);
						chaserPts.Add(q1);
						chaserPts.Add(q2);
					}
				}
			}
			else if (currentTargetRig != null && lobbyTracker.TryGetValue(currentTargetRig.GetInstanceID(), out var prey))
			{
				Vector3 p0 = prey.position + Vector3.up * (0.15f * scale);
				Vector3 p1 = ContactStroke.PredictPlayerFuturePosition(prey.position, prey.moveRate, prey.acceleration, 0.25f) + Vector3.up * (0.15f * scale);
				Vector3 p2 = ContactStroke.PredictPlayerFuturePosition(prey.position, prey.moveRate, prey.acceleration, 0.50f) + Vector3.up * (0.15f * scale);
				chaserPts.Add(p0);
				chaserPts.Add(p1);
				chaserPts.Add(p2);
			}
			if (chaserPts.Count >= 2)
			{
				chaserTrajectoryLine.positionCount = chaserPts.Count;
				chaserTrajectoryLine.SetPositions(chaserPts.ToArray());
				chaserTrajectoryLine.enabled = true;
			}
			else
			{
				chaserTrajectoryLine.positionCount = 0;
				chaserTrajectoryLine.enabled = false;
			}
		}

		// 2. Cut-off pinch vectors & escape vector
		if (cutOffPinchLine != null)
		{
			if (!amITagged && isCutOffPinchDetected && currentThreatRig != null && secondaryThreatRig != null
				&& lobbyTracker.TryGetValue(currentThreatRig.GetInstanceID(), out var trA)
				&& lobbyTracker.TryGetValue(secondaryThreatRig.GetInstanceID(), out var trB))
			{
				Vector3 myFuture = ContactStroke.PredictPlayerFuturePosition(headPos, myVel, Vector3.zero, 0.55f);
				Vector3 aFuture = ContactStroke.PredictPlayerFuturePosition(trA.position, trA.moveRate, Vector3.zero, 0.55f);
				Vector3 bFuture = ContactStroke.PredictPlayerFuturePosition(trB.position, trB.moveRate, Vector3.zero, 0.55f);
				Vector3 escapeTip = headPos + tacticalSteeringGaze.normalized * (3.2f * scale);
				Vector3[] pinchPts = new Vector3[7]
				{
					trA.position,
					aFuture,
					myFuture,
					bFuture,
					trB.position,
					headPos,
					escapeTip
				};
				cutOffPinchLine.positionCount = pinchPts.Length;
				cutOffPinchLine.SetPositions(pinchPts);
				cutOffPinchLine.enabled = true;
			}
			else
			{
				cutOffPinchLine.positionCount = 0;
				cutOffPinchLine.enabled = false;
			}
		}

		// 3. Predicted intercept point marker (target intercept when tagged, or primary chaser predicted intercept when survivor)
		if (interceptPointLine != null)
		{
			Vector3 interceptPt = Vector3.zero;
			if (amITagged && currentTargetRig != null && lobbyTracker.TryGetValue(currentTargetRig.GetInstanceID(), out var targetInfo))
			{
				float lead = Mathf.Clamp(distToTarget / Mathf.Max(4f, branchSpeed * scale) * 0.55f, 0.06f, 0.55f);
				interceptPt = ContactStroke.PredictPlayerFuturePosition(targetInfo.position, targetInfo.moveRate, targetInfo.acceleration, lead);
			}
			else if (!amITagged && currentThreatRig != null && lobbyTracker.TryGetValue(currentThreatRig.GetInstanceID(), out var threatInfo))
			{
				interceptPt = threatInfo.predictedPosition;
			}
			if (interceptPt != Vector3.zero)
			{
				List<Vector3> ring = new List<Vector3>();
				ring.Add(headPos - Vector3.up * (0.18f * scale));
				ring.Add(interceptPt);
				float rad = (0.32f + Mathf.Sin(Time.time * 7f) * 0.05f) * scale;
				int segs = 12;
				for (int s = 0; s <= segs; s++)
				{
					float ang = (float)(s % segs) * (Mathf.PI * 2f / segs);
					ring.Add(interceptPt + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rad);
				}
				ring.Add(interceptPt + Vector3.up * (0.85f * scale));
				interceptPointLine.positionCount = ring.Count;
				interceptPointLine.SetPositions(ring.ToArray());
				interceptPointLine.enabled = true;
			}
			else
			{
				interceptPointLine.positionCount = 0;
				interceptPointLine.enabled = false;
			}
		}

		// 4. Active chill spot perch beacon & route line
		if (chillSpotPerchLine != null)
		{
			if (!amITagged && activeChillSpotBranch != Vector3.zero)
			{
				List<Vector3> perchPts = new List<Vector3>();
				perchPts.Add(headPos - Vector3.up * (0.22f * scale));
				perchPts.Add(activeChillSpotBranch);
				float rad = (0.36f + Mathf.Cos(Time.time * 4.5f) * 0.04f) * scale;
				int segs = 14;
				for (int s = 0; s <= segs; s++)
				{
					float ang = (float)(s % segs) * (Mathf.PI * 2f / segs);
					perchPts.Add(activeChillSpotBranch + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rad);
				}
				perchPts.Add(activeChillSpotBranch);
				perchPts.Add(activeChillSpotBranch + Vector3.up * (1.35f * scale));
				chillSpotPerchLine.positionCount = perchPts.Count;
				chillSpotPerchLine.SetPositions(perchPts.ToArray());
				chillSpotPerchLine.enabled = true;
			}
			else
			{
				chillSpotPerchLine.positionCount = 0;
				chillSpotPerchLine.enabled = false;
			}
		}
	}

	public static bool FindNextBranchAhead(Vector3 currentBranchPos, Vector3 travelDir, float minGap, float maxGap, out Vector3 nextBranchPos)
	{
		nextBranchPos = Vector3.zero;
		if (TreeBranchOffsets == null || TreeBranchOffsets.Length == 0)
		{
			return false;
		}
		Vector3 vector = travelDir.normalized;
		if (vector == Vector3.zero)
		{
			vector = Vector3.forward;
		}
		float num = float.NegativeInfinity;
		for (int i = 0; i < TreeBranchOffsets.Length; i++)
		{
			Vector3 vector2 = TreeBranchOffsets[i];
			Vector3 vector3 = vector2 - currentBranchPos;
			float magnitude = vector3.magnitude;
			if (magnitude < minGap || magnitude > maxGap)
			{
				continue;
			}
			float num2 = Vector3.Dot(vector3.normalized, vector);
			if (!(num2 < 0.12f))
			{
				float num3 = num2 * 5f;
				float value = Mathf.Abs(vector3.normalized.y - vector.y);
				float num4 = (1f - Mathf.Clamp01(value)) * 2.5f;
				float num5 = Mathf.Abs(magnitude - 4.5f) * 0.25f;
				float num6 = num3 + num4 - num5;
				if (num6 > num)
				{
					num = num6;
					nextBranchPos = vector2;
				}
			}
		}
		return nextBranchPos != Vector3.zero;
	}

	public static bool IsPlayerCollider(Collider col)
	{
		if (col == null) return true;
		if (col.isTrigger) return true;
		if (GTPlayer.Instance != null && col.transform.IsChildOf(GTPlayer.Instance.transform)) return true;
		if (GorillaTagger.Instance != null)
		{
			if (col == GorillaTagger.Instance.bodyCollider || col == GorillaTagger.Instance.headCollider) return true;
			if (col.transform.IsChildOf(GorillaTagger.Instance.transform)) return true;
		}
		if (col.GetComponentInParent<VRRig>() != null || col.GetComponentInParent<GTPlayer>() != null || col.GetComponentInParent<GorillaTagger>() != null) return true;
		int layer = col.gameObject.layer;
		if (layer == 2) return true; // Ignore Raycast
		int bodyLayer = LayerMask.NameToLayer("Gorilla Body");
		int headLayer = LayerMask.NameToLayer("Gorilla Head");
		if (layer == bodyLayer || layer == headLayer) return true;
		return false;
	}

	public static bool IsBranchOrWood(Collider col)
	{
		if (col == null)
		{
			return false;
		}
		if (IsPlayerCollider(col))
		{
			return false;
		}
		// Check collider name and all parent objects up the hierarchy (up to 5 levels)
		Transform t = col.transform;
		int depth = 0;
		while (t != null && depth < 5)
		{
			string text = t.name.ToLower();
			if (text.Contains("branch") || text.Contains("tree") || text.Contains("wood") || 
			    text.Contains("log") || text.Contains("stump") || text.Contains("canopy") || 
			    text.Contains("bark") || text.Contains("foliage") || text.Contains("leaves") || 
			    text.Contains("platform") || text.Contains("plank") || text.Contains("ladder") || 
			    text.Contains("bridge") || text.Contains("house") || text.Contains("structure") || 
			    text.Contains("support") || text.Contains("pine") || text.Contains("beam") ||
			    text.Contains("ramp") || text.Contains("roof") || text.Contains("gazebo") ||
			    text.Contains("post") || text.Contains("pillar") || text.Contains("board") ||
			    text.Contains("railing") || text.Contains("stairs") || text.Contains("scaffold"))
			{
				return true;
			}
			t = t.parent;
			depth++;
		}
		if (col.sharedMaterial != null)
		{
			string text2 = col.sharedMaterial.name.ToLower();
			if (text2.Contains("wood") || text2.Contains("bark") || text2.Contains("branch") || 
			    text2.Contains("tree") || text2.Contains("foliage") || text2.Contains("leaves"))
			{
				return true;
			}
		}
		return false;
	}

	public static bool IsNearKnownBranch(Vector3 point, float maxDist = 3.8f)
	{
		if (TreeBranchOffsets == null || TreeBranchOffsets.Length == 0)
		{
			return false;
		}
		float num = maxDist * maxDist;
		for (int i = 0; i < TreeBranchOffsets.Length; i++)
		{
			if ((TreeBranchOffsets[i] - point).sqrMagnitude <= num)
			{
				return true;
			}
		}
		return false;
	}

	public static bool IsRedWallSurface(Collider? col, Vector3 contactPoint, RaycastHit hit = default(RaycastHit))
	{
		if (col == null)
		{
			return false;
		}
		if (IsBranchOrWood(col))
		{
			// Branches are valid wood surfaces, never slippery red walls
			return false;
		}
		// No altitude/material-slip guesses: those misclassified the ordinary slippy band.
		if (ContactStroke.IsRedWallName(col.name)) return true;
		for (Transform parent = col.transform.parent; parent != null; parent = parent.parent)
			if (ContactStroke.IsRedWallName(parent.name)) return true;
		if (col.sharedMaterial != null && ContactStroke.IsRedWallName(col.sharedMaterial.name)) return true;
		var renderer = col.GetComponent<Renderer>();
		if (renderer != null)
		{
			foreach (var material in renderer.sharedMaterials)
			{
				if (material == null) continue;
				if (ContactStroke.IsRedWallName(material.name)) return true;
				// Generic collider/material names still identify the Forest red walls by their tint.
				if (material.HasProperty("_Color") && ContactStroke.IsRedWallTint(material.color)) return true;
				if (material.mainTexture != null && ContactStroke.IsRedWallName(material.mainTexture.name)) return true;
			}
		}
		return false;
	}

	public static bool CanUseClosestPoint(Collider col)
	{
		if (col == null)
		{
			return false;
		}
		if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider)
		{
			return true;
		}
		if (col is MeshCollider mc && mc.convex)
		{
			return true;
		}
		return false;
	}

	public static Vector3 SafeClosestPoint(Collider col, Vector3 origin)
	{
		if (col == null)
		{
			return origin;
		}
		if (CanUseClosestPoint(col))
		{
			return col.ClosestPoint(origin);
		}
		Vector3 vector = col.bounds.center - origin;
		float magnitude = vector.magnitude;
		if (magnitude > 0.01f)
		{
			Ray ray = new Ray(origin, vector / magnitude);
			if (col.Raycast(ray, out var hitInfo, magnitude + 1f))
			{
				return hitInfo.point;
			}
		}
		return col.bounds.ClosestPoint(origin);
	}

	/// <summary>
	/// Geometric reach test: is this branch close enough, and at a height the hands can
	/// actually work? There is deliberately no launch-speed or launch-angle equation
	/// here. The mod does not throw the player at a branch along a computed ballistic
	/// arc - the player swings to it with their hands, the way Gorilla Tag works.
	/// </summary>
	public static bool IsBranchInHandRange(Vector3 fromPos, Vector3 targetBranch, float scale)
	{
		Vector3 vector = targetBranch - fromPos;
		float dist = vector.magnitude;
		if (dist < 0.45f * scale)
		{
			return false;
		}
		float maxDist = 9.5f * scale;
		if (dist > maxDist)
		{
			return false;
		}
		if (vector.y > 5.5f * scale || vector.y < -8.5f * scale)
		{
			return false;
		}
		return true;
	}

	public static bool IsPathClear(Vector3 fromPos, Vector3 targetPos, float scale)
	{
		Vector3 vector = targetPos - fromPos;
		float magnitude = vector.magnitude;
		if (magnitude <= 0.4f * scale)
		{
			return true;
		}
		Vector3 vector2 = vector / magnitude;
		int playerLayerMask = LayerMask.GetMask("Player", "GorillaPlayer", "Gorilla Body", "Gorilla Head", "Ignore Raycast");
		int layerMask = (GTPlayer.LocomotionEnabledLayers.value != 0) ? GTPlayer.LocomotionEnabledLayers.value : ~playerLayerMask;

		// Only impassable level barriers (stone walls, boundary cliffs) block jump corridors.
		// Branches, foliage, and leaves in the canopy are traversed through without aborting the jump.
		if (Physics.Linecast(fromPos + vector2 * (0.35f * scale), targetPos - vector2 * (0.35f * scale), out var hitInfo, layerMask, QueryTriggerInteraction.Ignore))
		{
			if (hitInfo.collider != null && !hitInfo.collider.isTrigger && !IsPlayerCollider(hitInfo.collider))
			{
				if (Vector3.Distance(hitInfo.point, fromPos) > 0.45f * scale && Vector3.Distance(hitInfo.point, targetPos) > 0.45f * scale)
				{
					if (!IsBranchOrWood(hitInfo.collider))
					{
						string n = hitInfo.collider.name.ToLower();
						if (n.Contains("wall") || n.Contains("boundary") || n.Contains("rock") || n.Contains("cliff") || n.Contains("border") || n.Contains("cave"))
						{
							return false;
						}
					}
				}
			}
		}
		return true;
	}

	public static Vector3 GetGazeTargetedBranch(Vector3 headPos, Vector3 fwd, float scale, Vector3 excludeBranchPos = default(Vector3))
	{
		EnsureBranchesLoaded();
		// An actual headset-ray bark hit outranks approximate route offsets.
		if (Physics.Raycast(headPos, fwd.normalized, out var gazeHit, 9.5f * scale, ContactMask, QueryTriggerInteraction.Ignore)
			&& IsBranchSurface(gazeHit.collider, gazeHit.point, scale)
			&& ContactStroke.IsBranchTargetCandidate(headPos, gazeHit.point, excludeBranchPos, fwd, scale))
			return gazeHit.point;
		if (allBranches == null || allBranches.Count == 0)
		{
			return Vector3.zero;
		}
		Vector3 vector = Vector3.zero;
		float num = float.MinValue;
		float num4 = 0.45f * 0.45f * scale * scale;
		float num5 = 0.45f * 0.45f * scale * scale;
		float maxSearchDist = 9.5f * scale;
		float maxSearchDistSqr = maxSearchDist * maxSearchDist;
		Vector3 rhs = Vector3.ProjectOnPlane(fwd, Vector3.up).normalized;
		if (rhs.sqrMagnitude < 0.01f)
		{
			rhs = fwd;
		}
		bool canopyTraverse = excludeBranchPos != Vector3.zero && excludeBranchPos.y >= 5f * scale
			&& Mathf.Abs(fwd.y) <= 0.25f;
		for (int i = 0; i < 2; i++)
		{
			float num6 = ((i == 0) ? 0.38f : 0.05f);
			for (int j = 0; j < allBranches.Count; j++)
			{
				// These legacy entries are stump and platform centers, not canopy branches.
				int firstNonBranch = TreeBranchOffsets.Length;
				int afterNonBranches = firstNonBranch + TreeStumpOffsets.Length + PlatformOffsets.Length;
				if (j >= firstNonBranch && j < afterNonBranches) continue;
				Vector3 vector2 = allBranches[j];
				if (excludeBranchPos != Vector3.zero && (vector2 - excludeBranchPos).sqrMagnitude < num4)
				{
					continue;
				}
				Vector3 vector3 = vector2 - headPos;
				float sqrDist = vector3.sqrMagnitude;
				if (sqrDist < num5 || sqrDist > maxSearchDistSqr)
				{
					continue;
				}
				float magnitude = Mathf.Sqrt(sqrDist);
				Vector3 vector4 = vector3 / magnitude;
				float num7 = Vector3.Dot(vector4, fwd);
				bool verticalIntent = Mathf.Abs(fwd.y) > 0.14f;
				bool verticalNearby = verticalIntent && ContactStroke.MatchesBranchIntent(vector3, fwd)
					&& ContactStroke.IsVerticalTargetCandidate(headPos, vector2, excludeBranchPos, scale, fwd.y > 0f);
				if (!ContactStroke.IsBranchTargetCandidate(headPos, vector2, excludeBranchPos, fwd, scale) && !verticalNearby) continue;
				if (num7 < num6 && !verticalNearby)
				{
					continue;
				}
				float num8 = Vector3.Dot(Vector3.ProjectOnPlane(vector4, Vector3.up).normalized, rhs);
				if (i == 0 && num8 < 0.28f && !verticalNearby)
				{
					continue;
				}
				if (!IsBranchInHandRange(headPos, vector2, scale))
				{
					continue;
				}
				if (!IsPathClear(headPos, vector2, scale))
				{
					continue;
				}
				float num9 = Mathf.Pow(Mathf.Max(0f, num7), 2.5f) * 75f;
				float magnitude2 = new Vector2(vector3.x, vector3.z).magnitude;
				float num10 = 5f - Mathf.Abs(magnitude2 - 2.8f) * 0.35f;
				float num12 = 0f;
				if (verticalIntent && vector3.y * Mathf.Sign(fwd.y) > 0.08f * scale)
				{
					num12 = Mathf.Abs(vector3.y) * 16f + Mathf.Abs(fwd.y) * 20f;
				}
				float num13 = num9 + num10 + num12;
				if (verticalNearby)
				{
					// Vertical gaze is intent, not a requirement to stare exactly along one limb.
					// Select a nearby reachable branch in that direction rather than ground/side nodes.
					num13 = Mathf.Max(num13, 24f - ContactStroke.VerticalTargetScore(headPos, vector2, fwd.y > 0f) * 5f);
				}
				if (canopyTraverse)
				{
					// Keep neutral-gaze routes on the same canopy band. A small climb is
					// still allowed, while large rises/drops lose to forward branch flow.
					float heightDelta = Mathf.Abs(vector2.y - excludeBranchPos.y) / scale;
					num13 -= heightDelta * 10f;
					if (vector2.y < excludeBranchPos.y - 0.6f * scale) num13 -= 14f;
				}
				if (num13 > num)
				{
					num = num13;
					vector = vector2;
				}
			}
			if (vector != Vector3.zero)
			{
				break;
			}
		}
		return vector;
	}

	private static void CreatePlatformIfNeeded(bool isRight)
	{
		ref GameObject platObj = ref (isRight ? ref wallPlatformRight : ref wallPlatformLeft);
		ref BoxCollider platCol = ref (isRight ? ref wallPlatformRightCol : ref wallPlatformLeftCol);
		if (platObj == null)
		{
			platObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
			platObj.name = isRight ? "AB_Plat_R" : "AB_Plat_L";
			UnityEngine.Object.DontDestroyOnLoad(platObj);
			var r = platObj.GetComponent<Renderer>();
			if (r != null) r.enabled = false;
			platCol = platObj.GetComponent<BoxCollider>();
			platObj.layer = 0;
		}
	}

	public static void PositionWallPlatform(bool isRight, Vector3 pos, Quaternion rot, bool active)
	{
		try
		{
			// Fabricated support is gone: these invisible cubes used to be parked under
			// your hands so you could push off a wall or trunk you were not actually
			// touching. Nothing real to grab means nothing to push off.
			if (active)
			{
				NaturalMotion.RefuseBodyForce("Fabricated wall platform", pos);
			}
			active = false;
			ref GameObject platObj = ref (isRight ? ref wallPlatformRight : ref wallPlatformLeft);
			if (!active)
			{
				if (platObj != null)
				{
					platObj.SetActive(false);
				}
				return;
			}
			CreatePlatformIfNeeded(isRight);
			if (platObj != null)
			{
				platObj.SetActive(true);
				float scale = ((GTPlayer.Instance != null && GTPlayer.Instance.scale > 0.01f) ? GTPlayer.Instance.scale : 1f);
				platObj.transform.localScale = new Vector3(0.24f * scale, 0.04f * scale, 0.24f * scale);
				platObj.transform.position = pos;
				platObj.transform.rotation = rot;
			}
		}
		catch { }
	}

	public static void DisableWallPlatforms()
	{
		try
		{
			if (wallPlatformLeft != null) { wallPlatformLeft.SetActive(false); UnityEngine.Object.Destroy(wallPlatformLeft); wallPlatformLeft = null!; wallPlatformLeftCol = null!; }
			if (wallPlatformRight != null) { wallPlatformRight.SetActive(false); UnityEngine.Object.Destroy(wallPlatformRight); wallPlatformRight = null!; wallPlatformRightCol = null!; }
		}
		catch { }
	}

	public static bool IsRigInfectedOrTagged(VRRig rig)
	{
		if (rig == null) return false;
		if (rig.setMatIndex != 0) return true;
		if (rig.mainSkin != null && rig.mainSkin.material != null)
		{
			string matName = rig.mainSkin.material.name.ToLowerInvariant();
			if (matName.Contains("infected") || matName.Contains("lava") || matName.Contains("rock") || matName.Contains("it") || !matName.Contains("gorilla_body"))
				return true;
		}
		try
		{
			if (GorillaGameManager.instance is GorillaTagManager tagMgr && rig.Creator != null)
			{
				if (tagMgr.currentInfected != null && tagMgr.currentInfected.Contains(rig.Creator)) return true;
				if (tagMgr.currentIt == rig.Creator) return true;
			}
		}
		catch { }
		return false;
	}

	public static void UpdatePlayerDetectionAndTactics(Vector3 headPos, float scale, Rigidbody rb, Vector3 fwd, Vector3 right, Vector3 up)
	{
		if (jukeCooldown > 0f)
		{
			jukeCooldown -= Time.deltaTime;
		}
		tagFlickActiveThisFrame = false;
		tacticalSteeringGaze = fwd;
		if (!playerDetectionEnabled)
		{
			isBeingChasedNow = false;
			isCutOffPinchDetected = false;
			activeChillSpotBranch = Vector3.zero;
			HideTacticalOverlayVisualizer();
			return;
		}
		VRRig myRig = GorillaTagger.Instance?.offlineVRRig ?? VRRig.LocalRig;
		if (myRig == null)
		{
			return;
		}
		bool amITagged = IsRigInfectedOrTagged(myRig);
		Vector3 myVel = rb != null ? rb.linearVelocity : Vector3.zero;
		float now = Time.time;

		VRRig primaryThreat = null!;
		float primaryThreatDist = float.MaxValue;
		VRRig secondThreat = null!;
		float secondThreatDist = float.MaxValue;
		VRRig bestPrey = null!;
		float bestPreyScore = float.MaxValue;
		float bestPreyDist = float.MaxValue;

		IEnumerable<VRRig>? rigs = null;
		try
		{
			rigs = VRRigCache.ActiveRigs;
		}
		catch { }
		if (rigs == null)
		{
			rigs = UnityEngine.Object.FindObjectsOfType<VRRig>();
		}

		int lobbyCount = 0;
		int infectedCount = 0;
		int survivorCount = 0;
		bool anyChasingMe = false;

		if (rigs != null)
		{
			foreach (VRRig item in rigs)
			{
				if (item == null || item.isOfflineVRRig || item == myRig || item.gameObject == null || !item.gameObject.activeInHierarchy)
				{
					continue;
				}
				lobbyCount++;
				int id = item.GetInstanceID();
				if (!lobbyTracker.TryGetValue(id, out TrackedLobbyPlayer tracked))
				{
					tracked = new TrackedLobbyPlayer
					{
						rig = item,
						position = item.transform.position,
						leftHandPos = item.leftHandTransform != null ? item.leftHandTransform.position : item.transform.position,
						rightHandPos = item.rightHandTransform != null ? item.rightHandTransform.position : item.transform.position,
						lastSampleTime = now
					};
					lobbyTracker[id] = tracked;
				}

				float dt = Mathf.Clamp(now - tracked.lastSampleTime, 0.004f, 0.25f);
				Vector3 curPos = item.transform.position;
				Vector3 rawVel = (curPos - tracked.position) / dt;
				Vector3 newVel = Vector3.Lerp(tracked.moveRate, rawVel, 0.45f);
				tracked.acceleration = Vector3.Lerp(tracked.acceleration, (newVel - tracked.moveRate) / dt, 0.35f);
				tracked.moveRate = newVel;
				tracked.position = curPos;
				tracked.headForward = item.headMesh != null ? item.headMesh.transform.forward : item.transform.forward;

				Vector3 curLPos = item.leftHandTransform != null ? item.leftHandTransform.position
					: (item.leftHand?.rigTarget != null ? item.leftHand.rigTarget.position : curPos);
				Quaternion curLRot = item.leftHandTransform != null ? item.leftHandTransform.rotation
					: (item.leftHand?.rigTarget != null ? item.leftHand.rigTarget.rotation : item.transform.rotation);
				Vector3 curRPos = item.rightHandTransform != null ? item.rightHandTransform.position
					: (item.rightHand?.rigTarget != null ? item.rightHand.rigTarget.position : curPos);
				Quaternion curRRot = item.rightHandTransform != null ? item.rightHandTransform.rotation
					: (item.rightHand?.rigTarget != null ? item.rightHand.rigTarget.rotation : item.transform.rotation);

				tracked.leftHandVel = Vector3.Lerp(tracked.leftHandVel, (curLPos - tracked.leftHandPos) / dt, 0.55f);
				tracked.rightHandVel = Vector3.Lerp(tracked.rightHandVel, (curRPos - tracked.rightHandPos) / dt, 0.55f);
				tracked.leftHandPos = curLPos;
				tracked.leftHandRot = curLRot;
				tracked.rightHandPos = curRPos;
				tracked.rightHandRot = curRRot;
				tracked.lastSampleTime = now;

				bool lHit = ContactStroke.IsPlayerHandHitting(tracked.leftHandVel, tracked.moveRate, scale);
				bool rHit = ContactStroke.IsPlayerHandHitting(tracked.rightHandVel, tracked.moveRate, scale);
				if ((lHit && !tracked.leftHandHitting) || (rHit && !tracked.rightHandHitting))
				{
					if (now - tracked.lastHitTime > 0.08f)
					{
						float interval = Mathf.Clamp(now - tracked.lastHitTime, 0.1f, 2f);
						tracked.hitCadenceHz = Mathf.Lerp(tracked.hitCadenceHz, 1f / interval, 0.35f);
						tracked.lastHitTime = now;
						tracked.hitCount++;
					}
				}
				tracked.leftHandHitting = lHit;
				tracked.rightHandHitting = rHit;

				tracked.predictedPosition = ContactStroke.PredictPlayerFuturePosition(curPos, tracked.moveRate, tracked.acceleration, 0.35f);
				tracked.isTagged = IsRigInfectedOrTagged(item);
				tracked.playerName = item.playerNameVisible ?? item.name;

				if (tracked.isTagged) infectedCount++;
				else survivorCount++;

				float d = Vector3.Distance(headPos, curPos);
				if (!amITagged && tracked.isTagged)
				{
					tracked.isChasingLocal = ContactStroke.IsBeingChased(headPos, myVel, curPos, tracked.moveRate, tracked.headForward, scale);
					if (tracked.isChasingLocal) anyChasingMe = true;
					if (d < primaryThreatDist)
					{
						secondThreat = primaryThreat;
						secondThreatDist = primaryThreatDist;
						primaryThreat = item;
						primaryThreatDist = d;
					}
					else if (d < secondThreatDist)
					{
						secondThreat = item;
						secondThreatDist = d;
					}
				}
				else if (amITagged && !tracked.isTagged)
				{
					tracked.isChasingLocal = false;
					// Score prey by predicted intercept distance and gaze alignment so we lock onto the most catchable survivor
					Vector3 toPred = tracked.predictedPosition - headPos;
					float predDist = toPred.magnitude;
					float alignBonus = toPred.sqrMagnitude > 0.01f ? Vector3.Dot(toPred.normalized, fwd) * 2.5f * scale : 0f;
					float preyScore = predDist - alignBonus;
					if (preyScore < bestPreyScore)
					{
						bestPreyScore = preyScore;
						bestPrey = item;
						bestPreyDist = d;
					}
				}
			}
		}

		trackedLobbyCount = lobbyCount;
		trackedInfectedCount = infectedCount;
		trackedSurvivorCount = survivorCount;
		currentThreatRig = primaryThreat;
		distToThreat = primaryThreatDist;
		secondaryThreatRig = secondThreat;
		distToSecondaryThreat = secondThreatDist;
		currentTargetRig = bestPrey;
		distToTarget = bestPreyDist;
		isBeingChasedNow = !amITagged && anyChasingMe;
		isCutOffPinchDetected = false;

		// ── SURVIVOR MODE: CUT-OFF PREDICTION, CHASE EVASION & CHILL SPOT FINDER ──
		if (!amITagged && autoJukingEnabled)
		{
			if (cutOffPredictionEnabled && primaryThreat != null && secondThreat != null
				&& lobbyTracker.TryGetValue(primaryThreat.GetInstanceID(), out var trA)
				&& lobbyTracker.TryGetValue(secondThreat.GetInstanceID(), out var trB)
				&& ContactStroke.TryDetectCutOffPinch(headPos, myVel, trA.position, trA.moveRate, trB.position, trB.moveRate, scale, out var pinchEscapeDir))
			{
				isCutOffPinchDetected = true;
				isBeingChasedNow = true;
				activeChillSpotBranch = Vector3.zero;
				tacticalSteeringGaze = pinchEscapeDir;
				Vector3 escapeBranch = GetGazeTargetedBranch(headPos, pinchEscapeDir, scale, lastSwungTarget);
				if (escapeBranch != Vector3.zero)
				{
					targetedNextBranch = escapeBranch;
				}
				currentLocomotionState = "CUT-OFF PREDICTION: Evading multi-tagger pinch!";
			}
			else if (isBeingChasedNow && primaryThreat != null && lobbyTracker.TryGetValue(primaryThreat.GetInstanceID(), out var mainThreat))
			{
				activeChillSpotBranch = Vector3.zero;
				Vector3 awayFromPredicted = (headPos - mainThreat.predictedPosition).normalized;
				// Add lateral juke weave when threat is right on our heels (< 4.5m)
				if (primaryThreatDist < 4.5f * scale)
				{
					Vector3 sideWeave = Vector3.Cross(awayFromPredicted, Vector3.up).normalized;
					if (Mathf.Sin(now * 3.5f) < 0f) sideWeave = -sideWeave;
					awayFromPredicted = (awayFromPredicted * 0.65f + sideWeave * 0.45f + Vector3.up * 0.42f).normalized;
					if (jukeCooldown <= 0f)
					{
						Vector3 velocity = (sideWeave * 6.2f + Vector3.up * 5f + awayFromPredicted * 3.5f).normalized * 8.4f;
						NaturalMotion.RefuseBodyForce("Juke lunge", velocity);
						jukeCooldown = 0.75f;
						PlayHandTap(isLeft: true, 0, 0.07f);
						PlayHandTap(isLeft: false, 0, 0.07f);
					}
				}
				else
				{
					awayFromPredicted = (awayFromPredicted * 0.78f + Vector3.up * 0.38f).normalized;
				}
				tacticalSteeringGaze = awayFromPredicted;
				Vector3 escapeBranch = GetGazeTargetedBranch(headPos, awayFromPredicted, scale, lastSwungTarget);
				if (escapeBranch != Vector3.zero)
				{
					targetedNextBranch = escapeBranch;
				}
				currentLocomotionState = $"EVADING CHASER ({primaryThreatDist:F1}m): Routing away & high!";
			}
			else if (autoChillSpotEnabled && !isBeingChasedNow && headPos.y > 3.5f * scale)
			{
				EnsureBranchesLoaded();
				Vector3 threatPos = primaryThreat != null ? primaryThreat.transform.position : Vector3.zero;
				float bestChill = float.NegativeInfinity;
				Vector3 bestSpot = Vector3.zero;
				for (int i = 0; i < TreeBranchOffsets.Length; i++)
				{
					Vector3 candidate = TreeBranchOffsets[i];
					float score = ContactStroke.ChillSpotScore(headPos, candidate, threatPos, scale);
					if (score > bestChill)
					{
						bestChill = score;
						bestSpot = candidate;
					}
				}
				if (bestSpot != Vector3.zero)
				{
					activeChillSpotBranch = bestSpot;
					if (Vector3.Distance(headPos, bestSpot) > 1.35f * scale)
					{
						Vector3 toChill = (bestSpot - headPos).normalized;
						tacticalSteeringGaze = toChill;
						targetedNextBranch = bestSpot;
						currentLocomotionState = "CHILL SPOT: Routing to safe high perch";
					}
					else
					{
						currentLocomotionState = "CHILLING: Safe perch reached (monitoring lobby)";
					}
				}
			}
		}

		// ── TAGGER MODE: PREDICTIVE CHASE & ONE-ARM TAG FLICK ──
		if (amITagged && autoTaggingEnabled && currentTargetRig != null
			&& lobbyTracker.TryGetValue(currentTargetRig.GetInstanceID(), out var targetInfo))
		{
			activeChillSpotBranch = Vector3.zero;
			float lead = Mathf.Clamp(distToTarget / Mathf.Max(4f, branchSpeed * scale) * 0.55f, 0.06f, 0.55f);
			Vector3 interceptPoint = ContactStroke.PredictPlayerFuturePosition(targetInfo.position, targetInfo.moveRate, targetInfo.acceleration, lead);
			Vector3 chaseDir = (interceptPoint - headPos);
			if (chaseDir.sqrMagnitude > 0.01f)
			{
				tacticalSteeringGaze = chaseDir.normalized;
				Vector3 chaseBranch = GetGazeTargetedBranch(headPos, tacticalSteeringGaze, scale, lastSwungTarget);
				if (chaseBranch != Vector3.zero && Vector3.Distance(headPos, targetInfo.position) > GetHandReach(true, scale) * 1.4f)
				{
					targetedNextBranch = chaseBranch;
				}
			}

			if (tagFlickArmEnabled)
			{
				tagFlickCycleTimer += Time.deltaTime * 6.5f;
				float reachR = GetHandReach(true, scale);
				float reachL = GetHandReach(false, scale);
				if (ContactStroke.TryComputeTagFlick(headPos, right, targetInfo.position + Vector3.up * (0.08f * scale),
					targetInfo.moveRate, reachR, reachL, tagFlickCycleTimer, scale,
					out var flickRight, out var flickPos, out var flickAimDir))
				{
					// Only flick with a hand that isn't the sole active branch/wall support hand
					var candidateHand = flickRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
					var otherHand = flickRight ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
					if (candidateHand.isColliding && !otherHand.isColliding)
					{
						flickRight = !flickRight;
						float altReach = flickRight ? reachR : reachL;
						Vector3 dir = (flickPos - headPos).normalized;
						flickPos = headPos + dir * Mathf.Min(Vector3.Distance(headPos, flickPos), altReach * 0.98f);
					}
					tagFlickActiveThisFrame = true;
					tagFlickRightArm = flickRight;
					tagFlickWorldPos = flickPos;
					tagFlickWorldRot = flickAimDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flickAimDir, Vector3.up) : Quaternion.identity;
					NaturalMotion.RefuseBodyForce("Tag lunge", (targetInfo.position - headPos).normalized * 8.4f + Vector3.up * 1.5f);
					PlayHandTap(isLeft: !flickRight, 0, 0.07f);
					currentLocomotionState = $"TAGGING: One-Arm Flick ({(flickRight ? "Right" : "Left")}) @ {distToTarget:F1}m!";
				}
			}
		}
		UpdateTacticalOverlayVisualizer(headPos, myVel, scale, amITagged);
	}

	public static Vector3 GetRealControllerWorldPos(bool isRight)
	{
		if (ControllerInputPoller.instance != null && GTPlayer.Instance != null)
		{
			Transform ctrlT = isRight ? GTPlayer.Instance.RightHand.controllerTransform : GTPlayer.Instance.LeftHand.controllerTransform;
			Vector3 localPos = isRight ? ControllerInputPoller.instance.rightControllerPosition : ControllerInputPoller.instance.leftControllerPosition;
			Quaternion localRot = isRight ? ControllerInputPoller.instance.rightControllerRotation : ControllerInputPoller.instance.leftControllerRotation;
			float scale = (GTPlayer.Instance.scale > 0.01f) ? GTPlayer.Instance.scale : 1f;
			Vector3 handOffset = isRight ? GTPlayer.Instance.RightHand.handOffset : GTPlayer.Instance.LeftHand.handOffset;

			Transform parent = (ctrlT != null && ctrlT.parent != null) ? ctrlT.parent : GTPlayer.Instance.transform;
			if (parent != null)
			{
				Vector3 ctrlWorldPos = parent.TransformPoint(localPos);
				Quaternion ctrlWorldRot = parent.rotation * localRot;
				return ctrlWorldPos + ctrlWorldRot * (handOffset * scale);
			}
		}
		Transform head = GorillaTagger.Instance?.headCollider?.transform;
		if (head != null)
		{
			return head.position + (isRight ? head.right : (-head.right)) * 0.22f - head.up * 0.22f;
		}
		return Vector3.zero;
	}

	private static Vector3 lastPlacementRig;
	private static bool placementRigValid;

	/// <summary>Real walkable ground under a probe origin: not the player, not a trigger, not wood, not a sheer face. A surface closer than the candidate means the player is standing on something else (a branch, ledge or platform), so the floor far below never counts as support.</summary>
	private static bool TryGroundSupport(Vector3 origin, float distance, int mask, float scale, out RaycastHit hit)
	{
		if (!Physics.Raycast(origin, Vector3.down, out hit, distance, mask, QueryTriggerInteraction.Ignore)) return false;
		if (hit.collider == null || hit.collider.isTrigger || IsPlayerCollider(hit.collider)
			|| hit.normal.y < 0.35f || IsBranchSurface(hit.collider, hit.point, scale)) return false;
		float candidateDistance = (hit.point - origin).magnitude;
		float nearerProbe = candidateDistance - 0.15f * scale;
		if (nearerProbe <= 0.02f * scale) return true;
		return !Physics.Raycast(origin, Vector3.down, out var nearer, nearerProbe, mask, QueryTriggerInteraction.Ignore)
			|| nearer.collider == null || IsPlayerCollider(nearer.collider);
	}

	public static Quaternion GetRealControllerWorldRot(bool isRight)
	{
		if (ControllerInputPoller.instance != null && GTPlayer.Instance != null)
		{
			Transform ctrlT = isRight ? GTPlayer.Instance.RightHand.controllerTransform : GTPlayer.Instance.LeftHand.controllerTransform;
			Quaternion localRot = isRight ? ControllerInputPoller.instance.rightControllerRotation : ControllerInputPoller.instance.leftControllerRotation;
			Transform parent = (ctrlT != null && ctrlT.parent != null) ? ctrlT.parent : GTPlayer.Instance.transform;
			if (parent != null)
			{
				return parent.rotation * localRot;
			}
		}
		Transform head = GorillaTagger.Instance?.headCollider?.transform;
		return head != null ? head.rotation : Quaternion.identity;
	}

	private static void SetHandPlacement(bool isRight, Vector3 worldPos, Quaternion worldRot, float maxReach = 0.95f, bool contactStroke = false)
	{
		if (GTPlayer.Instance == null || GorillaTagger.Instance == null)
		{
			return;
		}
		float num = ((GTPlayer.Instance.scale > 0.01f) ? GTPlayer.Instance.scale : 1f);
		Transform transform = GorillaTagger.Instance.headCollider.transform;
		// Free limbs ride the player. Without this the stored world pose lags behind a fall and
		// the controller looks parked in space while the body drops away.
		Vector3 rigNow = GTPlayer.Instance.transform.position;
		Vector3 rigDelta = placementRigValid ? rigNow - lastPlacementRig : Vector3.zero;
		if (rigDelta.sqrMagnitude > 4f * num * num) rigDelta = Vector3.zero;
		lastPlacementRig = rigNow;
		placementRigValid = true;
		// GT clamps from the HEAD, using HandState.maxArmLength * scale, not the shoulder.
		// Match that envelope so a reachable contact isn't pulled off the surface a second time.
		Vector3 diagnosticRequested = worldPos;
		bool diagnosticBlocked = false;
		float armLimit = GetHandReach(isRight, num);
		float num2 = Mathf.Min(maxReach * num, armLimit);
		Vector3 placementIntent = contactTravelIntent;
		bool trackingSupport = false;
		var holdHand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (contactStroke && holdHand.isColliding && holdHand.lastHitInfo.collider != null
			&& (worldPos - holdHand.GetLastPosition()).sqrMagnitude < 0.00000001f)
		{
			placementIntent = Vector3.zero;
			trackingSupport = true;
			worldPos = ContactStroke.HoldContactTarget(holdHand.GetLastPosition(), holdHand.lastHitInfo.normal, PalmRadius(num), num);
		}
		if (contactStroke && holdHand.isColliding && holdHand.lastHitInfo.collider != null
			&& placementIntent.sqrMagnitude < 0.0001f
			&& ContactStroke.IsSafeContactTarget(holdHand.GetLastPosition(), worldPos, holdHand.lastHitInfo.normal,
				Vector3.zero, false, ContactStroke.ContactCompression(PalmRadius(num), num)))
			trackingSupport = true;
		if (!contactStroke)
		{
			// Idle free-hand life: breathing, postural sway and physiological tremor even when no
			// branch stroke owns the hand. Applied before the reach clamp so it stays inside the arm envelope.
			bool contactArmed = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton;
			worldPos += HumanBranchMotion.HumanIdleHandOffset(Time.time, isRight, contactArmed ? 1f : 0.6f, num);
		}
		Vector3 fromHead = worldPos - transform.position;
		var reachHand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (fromHead.magnitude > num2)
		{
			worldPos = contactStroke && (reachHand.isColliding || reachHand.wasColliding)
				&& !ContactStroke.IsWithdrawal(reachHand.GetLastPosition(), worldPos, reachHand.lastHitInfo.normal, num)
				? ContactStroke.ReachLimitedStroke(reachHand.GetLastPosition(), worldPos, transform.position, num2)
				: ContactStroke.ClampReach(worldPos, transform.position, num2);
		}
		Vector3 vector6 = transform.position - transform.up * (0.28f * num);
		Vector3 vector7 = worldPos - vector6;
		if (!contactStroke && vector7.magnitude < 0.14f * num)
		{
			worldPos = vector6 + vector7.normalized * (0.14f * num);
		}
		if (!handSmoothingInitialized)
		{
			smoothedRightHandPos = GetRealControllerWorldPos(true);
			smoothedLeftHandPos = GetRealControllerWorldPos(false);
			smoothedRightHandRot = GetRealControllerWorldRot(true);
			smoothedLeftHandRot = GetRealControllerWorldRot(false);
			if (smoothedRightHandPos == Vector3.zero) smoothedRightHandPos = worldPos;
			if (smoothedLeftHandPos == Vector3.zero) smoothedLeftHandPos = worldPos;
			handSmoothingInitialized = true;
		}

		// A planted hand must counter-move from the native resolved palm. Reusing the old
		// world animation pose cancels the stroke after GT moves the body.
		Vector3 currentPos = contactStroke
			? (isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand).GetLastPosition()
			: (isRight ? smoothedRightHandPos : smoothedLeftHandPos) + rigDelta;
		Quaternion currentRot = isRight ? smoothedRightHandRot : smoothedLeftHandRot;

		// Contact counter-motion has a physical per-frame step already. Cosmetic smoothing
		// must not shorten that step or prevent a reachable palm from planting this frame.
		// Allow full-power human branch whips (up to 16.5 m/s) so pure-arm branching launches hard without assist.
		float maxHandSpeed = Mathf.Clamp(15.6f * armSpeed * num, 6.5f, 16.5f);
		var nativeHand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		bool unplanted = !nativeHand.isColliding && !nativeHand.wasColliding;
		// Even on a contact stroke, never allow an invisible one-frame snap/teleport across a huge
		// distance: cap single-frame displacement to strong human hand speed.
		float maxContactStep = Mathf.Max(0.28f * num, maxHandSpeed * Mathf.Clamp(Time.deltaTime, 0.005f, 0.04f));
		// Damp only tiny geometry noise out of idle holds; active propulsion strokes pass straight through!
		if (contactStroke && placementIntent.sqrMagnitude < 0.0001f)
			worldPos = ContactStroke.DampTarget(currentPos, worldPos, 30f, Time.deltaTime, 0.05f * num);
		bool teleporting = contactStroke && ((unplanted && (worldPos - currentPos).magnitude > 0.28f * num)
			|| (worldPos - currentPos).magnitude > maxContactStep);
		bool branchHand = contactStroke && (directBranchHit || isBranchSwinging || branchReleasing
			|| (nativeHand.isColliding && nativeHand.lastHitInfo.collider != null
				&& IsBranchSurface(nativeHand.lastHitInfo.collider, nativeHand.lastHitInfo.point, num)));
		if (isRight) branchPlacementRight = branchHand; else branchPlacementLeft = branchHand;
		Vector3 finalPos = contactStroke && !teleporting
			? worldPos : Vector3.MoveTowards(currentPos, worldPos, maxHandSpeed * Time.deltaTime);
		Vector3 finalDelta = finalPos - transform.position;
		if (finalDelta.magnitude > num2) finalPos = transform.position + finalDelta.normalized * num2;
		// Enforce safety AFTER all reach/comfort/smoothing adjustments, immediately before
		// writing the controller. This covers catching, resets and mode handoffs too.
		if (ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton
			&& (nativeHand.isColliding || nativeHand.wasColliding) && nativeHand.lastHitInfo.collider != null)
		{
			Vector3 resolved = nativeHand.GetLastPosition();
			Vector3 normal = nativeHand.lastHitInfo.normal.normalized;
			bool wallContact = !contactTransferPush && (Mathf.Abs(normal.y) < 0.35f
				|| wallStrokeCollider != null && Mathf.Abs(normal.y) < 0.7f
				|| doubleWallLeft != null || doubleWallRight != null);
			bool withdrawing = ContactStroke.IsWithdrawal(resolved, finalPos, normal, num);
			float tolerance = ContactStroke.ContactCompression(PalmRadius(num), num);
			if (!withdrawing && !ContactStroke.IsSafeContactTarget(resolved, finalPos, normal, placementIntent, wallContact, tolerance))
			{
				diagnosticBlocked = true;
				// Always replace an unsafe command. Returning here left the previous
				// controller/XR pose active, which could itself be a reversed planted reset.
				Vector3 hold = ContactStroke.HoldContactTarget(resolved, normal, PalmRadius(num), num);
				bool retainBranch = contactStroke && Vector3.Dot(finalPos - resolved, normal) <= 0.01f * num
					&& nativeHand.isColliding && IsBranchSurface(nativeHand.lastHitInfo.collider, nativeHand.lastHitInfo.point, num)
					&& Vector3.Distance(transform.position, hold) <= num2;
				finalPos = retainBranch ? hold : ContactStroke.SafeRelease(resolved, normal, transform.position, num2, RecoveryClearance(num));
				if (retainBranch) { placementIntent = Vector3.zero; trackingSupport = true; }
				contactMotionNotice = retainBranch ? "Unsafe branch command refused: retaining support" : "Unsafe reverse/outward contact stroke refused";
			}
		}
		// Also cover passive XR returns (contactStroke=false), not just named reach
		// helpers: the report's large zero-intent corrections used that fallback.
		if (ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton
			&& placementIntent.sqrMagnitude < 0.0001f && !nativeHand.isColliding && !nativeHand.wasColliding)
			finalPos = LimitPassiveAcquisition(nativeHand.GetLastPosition(), finalPos, num);
		NoteDiagnosticPlacement(isRight, diagnosticRequested, finalPos, diagnosticBlocked);
		Quaternion finalRot = Quaternion.Slerp(currentRot, worldRot, Mathf.Clamp01(Time.deltaTime * 20f));
		var command = new SolverHandCommand { valid = true, palm = finalPos, rotation = finalRot,
			intent = placementIntent, transfer = contactTransferPush, trackingSupport = trackingSupport };
		if (isRight) rightSolverCommand = command;
		else leftSolverCommand = command;

		if (isRight)
		{
			smoothedRightHandPos = finalPos;
			smoothedRightHandRot = finalRot;
		}
		else
		{
			smoothedLeftHandPos = finalPos;
			smoothedLeftHandRot = finalRot;
		}

		if (isRight)
		{
			if (GTPlayer.Instance.RightHand.controllerTransform != null)
			{
				Vector3 handOffset = GTPlayer.Instance.RightHand.handOffset;
				Vector3 position = finalPos - finalRot * (handOffset * num);
				GTPlayer.Instance.RightHand.controllerTransform.position = position;
				GTPlayer.Instance.RightHand.controllerTransform.rotation = finalRot;
			}
			// GTPlayer updates the visible follower from the collision-resolved pose.
		}
		else
		{
			if (GTPlayer.Instance.LeftHand.controllerTransform != null)
			{
				Vector3 handOffset2 = GTPlayer.Instance.LeftHand.handOffset;
				Vector3 position2 = finalPos - finalRot * (handOffset2 * num);
				GTPlayer.Instance.LeftHand.controllerTransform.position = position2;
				GTPlayer.Instance.LeftHand.controllerTransform.rotation = finalRot;
			}
			// Don't draw a hand on wood that the game's contact solver never reached.
		}
	}

	/// <summary>True only when the current flight actually passes through a catch window on that branch.</summary>
	private static bool IsAirborneReachableBranch(Vector3 branch, Vector3 headPos, Rigidbody? body, float scale)
	{
		if (branch == Vector3.zero) return false;
		Vector3 velocity = body != null ? body.linearVelocity : Vector3.zero;
		float reach = Mathf.Max(GetHandReach(true, scale), GetHandReach(false, scale));
		return ContactStroke.TryPlanAirborneBranchReach(headPos, velocity, Physics.gravity, branch, reach, PalmRadius(scale), scale);
	}

	public static void AutoBranch()
	{
		if (ControllerInputPoller.instance == null || GorillaTagger.Instance == null || GTPlayer.Instance == null)
		{
			return;
		}
		if (ControllerInputPoller.instance.rightControllerSecondaryButton)
		{
			Transform transform = GorillaTagger.Instance.headCollider.transform;
			Vector3 position = transform.position;
			Vector3 forward = transform.forward;
			Vector3 right = transform.right;
			Vector3 up = transform.up;
			int num = GTPlayer.LocomotionEnabledLayers.value != 0 ? GTPlayer.LocomotionEnabledLayers.value
				: ~LayerMask.GetMask("Player", "GorillaPlayer", "Gorilla Body", "Gorilla Head", "Ignore Raycast");
			Rigidbody component = GTPlayer.Instance.GetComponent<Rigidbody>();
			if (component == null)
			{
				return;
			}
			float scale = GTPlayer.Instance.scale > 0.01f ? GTPlayer.Instance.scale : 1f;

			// ── PLAYER DETECTION, AUTO-JUKING & AUTO-TAGGING ENGINE ──
			// Reset safety intent before any helper can place a hand this frame.
			contactTravelIntent = forward;
			contactTransferPush = false;
			UpdatePlayerDetectionAndTactics(position, scale, component, forward, right, up);
			stuckCheckTimer += Time.deltaTime;
			if (stuckCheckTimer >= 0.5f)
			{
				stuckCheckTimer = 0f;
				if (antiStuckEnabled && Vector3.Distance(lastPlayerPos, position) < 0.025f * scale)
					ClearGTPlayerStuckState();
				lastPlayerPos = position;
			}
			EnsureBranchesLoaded();
			// Real wood contact owns this transition. Use a verified receiving branch
			// when one is reachable; otherwise continue with the direct gaze hit-off.
			if (enableBranches && directBranchHit)
			{
				ExecuteBranchStroke(scale);
				return;
			}
			if (enableBranches && !isBranchSwinging
				&& CheckPhysicalBranchContact(transform, out var directPoint, out var directNormal, out var directRight, out var directOverhead)
				&& TryStartDirectBranchHit(directPoint, directNormal, directRight, forward, scale))
			{
				DisableWallPlatforms();
				isGroundRunning = false;
				ExecuteBranchStroke(scale);
				return;
			}
			if (enableBranches && ContinueBranchIdleRecovery(forward, scale)) return;
			if (ContinueWallManeuver(forward, scale)) return;
			RefreshBranchIntent(position, forward, scale);
			if (!enableBranches) ClearBranchCommitment();
			if (enableBranches && ContinueBranchWrap(transform, forward, scale)) return;
			Vector3 branchContact = Vector3.zero;
			Vector3 branchNormal = Vector3.up;
			bool useRightHand = true;
			bool isOverhead = false;
			bool flag2 = enableBranches && !isBranchSwinging && CheckPhysicalBranchContact(transform, out branchContact, out branchNormal, out useRightHand, out isOverhead);
			bool standingOnGroundNow = enableGround && forward.y <= 0.38f
				&& TryGroundSupport(position, (ContactStroke.StandingGroundHigh + 0.10f) * scale, num, scale, out var earlyGroundHit)
				&& (position.y - earlyGroundHit.point.y) <= ContactStroke.StandingGroundHigh * scale;
			if (enableBranches && !flag2 && !standingOnGroundNow && !isBranchSwinging && plannedBranchCatch.collider == null
				&& !GTPlayer.Instance.RightHand.isColliding && !GTPlayer.Instance.RightHand.wasColliding
				&& !GTPlayer.Instance.LeftHand.isColliding && !GTPlayer.Instance.LeftHand.wasColliding
				&& !IsGroundTransitionActive && !IsWallTransitionActive && wallStrokeCollider == null && doubleWallLeft == null)
			{
				if (TryAcquireStandingBranch(transform, forward, scale)) return;
				if (TryAutomaticWoodContact(transform, forward, scale)) return;
			}
			if (flag2)
			{
				targetedNextBranch = GetGazeTargetedBranch(position, forward, scale, branchContact);
			}
			Vector3 startPos = ((flag2 && branchContact != Vector3.zero) ? branchContact : (position - up * (0.28f * scale)));
			Vector3 currentBranch = ((flag2 && branchContact != Vector3.zero) ? branchContact : lastSwungTarget);
			UpdateBranchPathVisualizer(startPos, forward, scale, currentBranch);
			if (activePathNodes.Count > 1 && !flag2 && !isBranchSwinging && !HarmonyPatches.IsGroundTransitionActive)
			{
				targetedNextBranch = GetCommittedBranchTarget(activePathNodes[1]);
			}
			if (enableBranches && (flag2 || isBranchSwinging || HarmonyPatches.IsGroundTransitionActive))
			{
				DisableWallPlatforms();
				isGroundRunning = false;
				// A real branch palm wins over an old wall/ground reach. Running the
				// transition first repeatedly stole the report's newly acquired log.
				if (flag2)
				{
					ClearGroundTransition();
					wallStrokeCollider = null;
					doubleWallLeft = doubleWallRight = null;
				}
				if (HarmonyPatches.IsGroundTransitionActive)
				{
					if (HarmonyPatches.ContinueGroundTransition(transform, forward, scale)) return;
					HarmonyPatches.ClearGroundTransition();
				}
				if (flag2)
				{
					Vector3 excludeBranchPos = branchContact != Vector3.zero ? branchContact : lastSwungTarget;
					targetedNextBranch = GetGazeTargetedBranch(position, forward, scale, excludeBranchPos);
					if (!isBranchSwinging)
						BeginBranchStroke(branchContact, branchNormal, useRightHand, forward, scale);
				}
				if (isBranchSwinging)
				{
					ExecuteBranchStroke(scale);
					return;
				}
				if (flag2)
				{
					currentLocomotionState = contactMotionNotice;
					return;
				}
			}

			// An actual released transfer owns flight until catch/expiry. A release that
			// could not solve a plan still owns flight through the rescue window so the
			// airborne controller's rescue scan and air brace always run before ground/wall
			// fallback. Touching ground ends the rescue window instead of holding a pose.
			if (standingOnGroundNow) airborneRescueUntil = 0f;
			bool airborneRecoveryOwnsFlight = HasReleasedBranchCatch
				|| (Time.time < airborneRescueUntil && !isBranchSwinging && !directBranchHit && !standingOnGroundNow);
			if (enableBranches && airborneRecoveryOwnsFlight)
			{
				UpdateCommittedCatch(scale);
				return;
			}

			Vector3 groundPt = Vector3.zero;
			Vector3 groundNorm = Vector3.up;
			Collider groundCol = null;
			// Measure the floor from real standing height. The old 0.78 m probe could only reach the
			// ground through a planted palm, so ground running depended on touching it with an arm.
			// Air time is rejected by CanRunOnGround's settled-speed gate, not by shortening this.
			float groundProbe = (ContactStroke.StandingGroundHigh + 0.10f) * scale;
			if (enableGround
				&& (TryGroundSupport(position, groundProbe, num, scale, out var transitionSupport)
					|| TryGroundSupport(GTPlayer.Instance.transform.position + Vector3.up * (0.15f * scale),
						0.62f * scale, num, scale, out transitionSupport)))
			{
				groundCol = transitionSupport.collider;
				groundPt = transitionSupport.point;
				groundNorm = transitionSupport.normal;
			}
			bool handCollidingGround = (GTPlayer.Instance.RightHand.isColliding
					&& GTPlayer.Instance.RightHand.lastHitInfo.collider != null
					&& GTPlayer.Instance.RightHand.lastHitInfo.normal.y >= 0.35f
					&& !IsBranchSurface(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, scale))
				|| (GTPlayer.Instance.LeftHand.isColliding
					&& GTPlayer.Instance.LeftHand.lastHitInfo.collider != null
					&& GTPlayer.Instance.LeftHand.lastHitInfo.normal.y >= 0.35f
					&& !IsBranchSurface(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, scale));
			float headGroundDist = groundCol != null ? (position.y - groundPt.y) : 99f;
			// Do NOT include targetedNextBranch (set by the path visualizer/chill-spot finder) in hasAirBranchIntent,
			// otherwise ground running is permanently disabled whenever any branch exists within 9.5m!
			bool hasAirBranchIntent = enableBranches && (isBranchSwinging || HasReleasedBranchCatch
				|| (lockedBranchTarget != Vector3.zero && Time.time - lastSwungTimestamp < 0.45f && !handCollidingGround));
			// Running down a Forest slope gives negative Y velocity even while firmly on the ground.
			float groundVerticalSpeed = (groundCol != null && headGroundDist <= 1.25f * scale && component.linearVelocity.y <= 0.65f * scale)
				? 0f : component.linearVelocity.y;
			bool canRunGroundNow = ContactStroke.CanRunOnGround(groundCol != null, headGroundDist,
				groundVerticalSpeed, handCollidingGround, enableBranches, hasAirBranchIntent, scale);
			// Real ground directly below plus no steep upward intent means the player wants to run, not
			// to reach. Allow up to 0.40f pitch so normal forward look runs reliably on the ground.
			bool groundAuthoritative = enableGround && canRunGroundNow && forward.y <= 0.40f;

			// Two opposing reachable walls take priority over a single/slippery wall reach.
			Vector3 wallRight = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
			// Once inside a corridor, use its contact plane instead of rotating the
			// side probes with gaze. Looking along/down the corridor must not lose both walls.
			if (doubleWallLeft != null && doubleWallRight != null && doubleWallAxis.sqrMagnitude > 0.5f)
				wallRight = doubleWallAxis;
			else if (doubleWallLeft != null && GTPlayer.Instance.LeftHand.isColliding
				&& GTPlayer.Instance.LeftHand.lastHitInfo.collider == doubleWallLeft)
				wallRight = Vector3.ProjectOnPlane(GTPlayer.Instance.LeftHand.lastHitInfo.normal, Vector3.up).normalized;
			else if (doubleWallRight != null && GTPlayer.Instance.RightHand.isColliding
				&& GTPlayer.Instance.RightHand.lastHitInfo.collider == doubleWallRight)
				wallRight = -Vector3.ProjectOnPlane(GTPlayer.Instance.RightHand.lastHitInfo.normal, Vector3.up).normalized;
			RaycastHit lWallHit = default(RaycastHit);
			RaycastHit rWallHit = default(RaycastHit);
			Vector3 wallProbeOrigin = position - Vector3.up * (0.12f * scale);
			Vector3 wallFwd = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
			if (wallFwd.sqrMagnitude < 0.01f) wallFwd = Vector3.forward;
			bool hasLeftWall = false;
			bool hasRightWall = false;
			bool matchedDoubleWallOffset = false;
			if (enableDoubleWalls)
			{
				// 1. Immediate recognition via dedicated Double Wall Offsets
				if (useDoubleWallOffsets && ContactStroke.TryMatchDoubleWallOffsets(
					position, DoubleWallOffsets, DoubleWallOffsetNormals, doubleWallDetectionRadius, scale,
					out var dwIdxA, out var dwIdxB, out var dwPtA, out var dwNormA, out var dwPtB, out var dwNormB))
				{
					Vector3 axisA = (dwPtA - position);
					axisA.y = 0f;
					Vector3 dirA = axisA.sqrMagnitude > 0.001f ? axisA.normalized : -dwNormA;
					Vector3 dirB = -dirA;
					bool rayA = Physics.Raycast(position, dirA, out var hitA, 6.0f * scale, num, QueryTriggerInteraction.Ignore)
						&& hitA.collider != null && !IsPlayerCollider(hitA.collider) && Mathf.Abs(hitA.normal.y) < 0.55f;
					bool rayB = Physics.Raycast(position, dirB, out var hitB, 6.0f * scale, num, QueryTriggerInteraction.Ignore)
						&& hitB.collider != null && !IsPlayerCollider(hitB.collider) && Mathf.Abs(hitB.normal.y) < 0.55f;
					if (!rayA && Physics.Raycast(position, -dwNormA, out hitA, 6.0f * scale, num, QueryTriggerInteraction.Ignore)
						&& hitA.collider != null && !IsPlayerCollider(hitA.collider) && Mathf.Abs(hitA.normal.y) < 0.55f)
						rayA = true;
					if (!rayB && Physics.Raycast(position, -dwNormB, out hitB, 6.0f * scale, num, QueryTriggerInteraction.Ignore)
						&& hitB.collider != null && !IsPlayerCollider(hitB.collider) && Mathf.Abs(hitB.normal.y) < 0.55f)
						rayB = true;
					if (!rayA && Physics.Raycast(position + wallFwd * (0.65f * scale), -dwNormA, out hitA, 6.0f * scale, num, QueryTriggerInteraction.Ignore)
						&& hitA.collider != null && !IsPlayerCollider(hitA.collider) && Mathf.Abs(hitA.normal.y) < 0.55f)
						rayA = true;
					if (!rayB && Physics.Raycast(position + wallFwd * (0.65f * scale), -dwNormB, out hitB, 6.0f * scale, num, QueryTriggerInteraction.Ignore)
						&& hitB.collider != null && !IsPlayerCollider(hitB.collider) && Mathf.Abs(hitB.normal.y) < 0.55f)
						rayB = true;
					if (!rayA && !rayB)
					{
						Vector3 midCorridor = (dwPtA + dwPtB) * 0.5f - position;
						midCorridor.y = 0f;
						if (midCorridor.sqrMagnitude > 0.01f && Physics.Raycast(position, midCorridor.normalized, out var hitEntry, 4.5f * scale, num, QueryTriggerInteraction.Ignore)
							&& hitEntry.collider != null && !IsPlayerCollider(hitEntry.collider) && Mathf.Abs(hitEntry.normal.y) < 0.55f)
						{
							if (Vector3.Dot(hitEntry.normal, dwNormA) >= Vector3.Dot(hitEntry.normal, dwNormB))
							{
								hitA = hitEntry;
								rayA = true;
							}
							else
							{
								hitB = hitEntry;
								rayB = true;
							}
						}
					}
					// Even if only one wall of the Double Wall Offset pair is within direct raycast reach
					// (e.g. when entering or hugging one side for Spider/Elevator climb), synthesize the
					// opposing corridor side from the Double Wall Offsets so it is immediately recognized
					// as Double Walls instead of single-wall scaling!
					if (rayA && rayB)
					{
						bool aIsRight = Vector3.Dot(hitA.point - position, right) >= 0f;
						rWallHit = aIsRight ? hitA : hitB;
						lWallHit = aIsRight ? hitB : hitA;
						hasLeftWall = hasRightWall = matchedDoubleWallOffset = true;
						wallRight = (rWallHit.point - lWallHit.point).normalized;
					}
					else if (rayA || rayB)
					{
						RaycastHit activeHit = rayA ? hitA : hitB;
						Vector3 otherPt = rayA ? dwPtB : dwPtA;
						Vector3 otherNorm = rayA ? dwNormB : dwNormA;
						RaycastHit synthOther = activeHit;
						synthOther.point = otherPt + otherNorm * (doubleWallReachOffset * scale);
						synthOther.normal = otherNorm;
						bool activeIsRight = Vector3.Dot(activeHit.point - position, right) >= 0f;
						rWallHit = activeIsRight ? activeHit : synthOther;
						lWallHit = activeIsRight ? synthOther : activeHit;
						hasLeftWall = hasRightWall = matchedDoubleWallOffset = true;
						wallRight = Vector3.ProjectOnPlane(lWallHit.normal, Vector3.up).normalized;
					}
				}

				if (!matchedDoubleWallOffset)
				{
					if (GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider != null
						&& !IsPlayerCollider(GTPlayer.Instance.LeftHand.lastHitInfo.collider)
						&& !IsBranchSurface(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, scale)
						&& !IsStructuralCanopySurface(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, scale)
						&& Mathf.Abs(GTPlayer.Instance.LeftHand.lastHitInfo.normal.y) < 0.35f)
					{
						lWallHit = GTPlayer.Instance.LeftHand.lastHitInfo;
						hasLeftWall = true;
						wallRight = Vector3.ProjectOnPlane(lWallHit.normal, Vector3.up).normalized;
					}
					if (GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider != null
						&& !IsPlayerCollider(GTPlayer.Instance.RightHand.lastHitInfo.collider)
						&& !IsBranchSurface(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, scale)
						&& !IsStructuralCanopySurface(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, scale)
						&& Mathf.Abs(GTPlayer.Instance.RightHand.lastHitInfo.normal.y) < 0.35f)
					{
						rWallHit = GTPlayer.Instance.RightHand.lastHitInfo;
						hasRightWall = true;
						if (!hasLeftWall) wallRight = -Vector3.ProjectOnPlane(rWallHit.normal, Vector3.up).normalized;
					}
					// Two hand contacts only describe a corridor when the palms actually face each other.
					// Two hands on the SAME wall (Spider style) used to satisfy "hasLeftWall &&
					// hasRightWall" and then fail the corridor test, so a real double wall fell through to
					// single-wall scaling. A non-corridor pair is discarded and re-probed as geometry.
					if (hasLeftWall && hasRightWall
						&& !ContactStroke.IsDoubleWallCorridor(lWallHit.normal, rWallHit.normal,
							Vector3.Distance(lWallHit.point, rWallHit.point), scale))
						hasLeftWall = hasRightWall = false;
					// A corridor is geometry, not a hand contact. Sweep twelve yaws at three heights and
					// look for two surfaces facing each other, so a double wall between two ordinary
					// walls is identified before it is ever mistaken for trunk scaling.
					if (!hasLeftWall || !hasRightWall)
					{
						for (int h = 0; h < 3 && (!hasLeftWall || !hasRightWall); h++)
						{
							Vector3 probeOrigin = position + Vector3.up * ((h - 1) * 0.25f * scale);
							for (int w = 0; w < 12 && (!hasLeftWall || !hasRightWall); w++)
							{
								Vector3 dir = Quaternion.AngleAxis(w * 30f, Vector3.up) * wallFwd;
								if (dir.sqrMagnitude < 0.01f) continue;
								if (!Physics.Raycast(probeOrigin, dir, out var sideA, 5.5f * scale, num, QueryTriggerInteraction.Ignore)) continue;
								if (sideA.collider == null || IsPlayerCollider(sideA.collider)
									|| IsBranchSurface(sideA.collider, sideA.point, scale)
									|| IsStructuralCanopySurface(sideA.collider, sideA.point, scale)
									|| Mathf.Abs(sideA.normal.y) >= 0.60f) continue;
								if (!Physics.Raycast(probeOrigin, -dir, out var sideB, 5.5f * scale, num, QueryTriggerInteraction.Ignore)) continue;
								if (sideB.collider == null || IsPlayerCollider(sideB.collider)
									|| IsBranchSurface(sideB.collider, sideB.point, scale)
									|| IsStructuralCanopySurface(sideB.collider, sideB.point, scale)
									|| Mathf.Abs(sideB.normal.y) >= 0.60f) continue;
								float corridorWidth = sideA.distance + sideB.distance;
								// One box or mesh can own both faces; that is only a climbable corridor when
								// there is real room to be inside it, not a thin slab.
								if (sideA.collider == sideB.collider && corridorWidth < 0.55f * scale) continue;
								if (!ContactStroke.IsDoubleWallCorridor(sideB.normal, sideA.normal, corridorWidth, scale)) continue;
								lWallHit = sideB;
								rWallHit = sideA;
								hasLeftWall = hasRightWall = true;
								wallRight = dir.normalized;
								break;
							}
						}
					}
				}
			}
			// If neither wall of a detected Double Wall corridor is within arm reach yet (and we are on the ground):
			// when close enough to the corridor mouth (<= 3.8m) and looking toward/up at it, trigger a crisp
			// ground jump straight onto the NEARER double-wall face (like videoplayback (3).mp4 0:32) so a hand
			// immediately catches the plank instead of jumping into empty mid-corridor air!
			float dwMaxReach = Mathf.Max(GetHandReach(true, scale), GetHandReach(false, scale)) * 1.02f;
			bool leftTouchingDw = GTPlayer.Instance.LeftHand.isColliding
				&& (GTPlayer.Instance.LeftHand.lastHitInfo.collider == lWallHit.collider
					|| GTPlayer.Instance.LeftHand.lastHitInfo.collider == rWallHit.collider);
			bool rightTouchingDw = GTPlayer.Instance.RightHand.isColliding
				&& (GTPlayer.Instance.RightHand.lastHitInfo.collider == lWallHit.collider
					|| GTPlayer.Instance.RightHand.lastHitInfo.collider == rWallHit.collider);
			bool dwInReach = (Vector3.Distance(position, lWallHit.point) <= dwMaxReach
				|| Vector3.Distance(position, rWallHit.point) <= dwMaxReach
				|| leftTouchingDw || rightTouchingDw);
			bool dwCorridorValid = hasLeftWall && hasRightWall
				&& (matchedDoubleWallOffset || ContactStroke.IsDoubleWallCorridor(lWallHit.normal, rWallHit.normal,
					Vector3.Distance(lWallHit.point, rWallHit.point), scale));
			if (dwCorridorValid && !dwInReach && groundCol != null && enableGround)
			{
				Vector3 corridorMid = (lWallHit.point + rWallHit.point) * 0.5f;
				bool leftNearer = Vector3.Distance(position, lWallHit.point) <= Vector3.Distance(position, rWallHit.point);
				Vector3 nearWallPt = leftNearer ? lWallHit.point : rWallHit.point;
				Vector3 nearWallNorm = (leftNearer ? lWallHit.normal : rWallHit.normal).normalized;
				// Target just off the nearer plank wall face + 1.9m up so the jump slam catches the wall immediately!
				Vector3 entryPoint = new Vector3(nearWallPt.x, position.y + 1.90f * scale, nearWallPt.z)
					+ nearWallNorm * (0.35f * scale);
				float distToMouth = Vector3.Distance(position, corridorMid);
				if (distToMouth <= 4.2f * scale && Vector3.Dot((corridorMid - position).normalized, forward) > 0.20f)
				{
					if (HarmonyPatches.BeginContactTransition(true, transform, (entryPoint - position).normalized, scale,
						entryPoint, groundCol, groundPt, groundNorm,
						GetRealControllerWorldPos(true), GetRealControllerWorldRot(true),
						GetRealControllerWorldPos(false), GetRealControllerWorldRot(false)))
					{
						currentLocomotionState = "Double Walls: Ground-Slam Jump Onto Plank";
						return;
					}
				}
			}
			bool isDoubleWalls = dwCorridorValid && (dwInReach || !groundAuthoritative);
			if (isDoubleWalls)
			{
				HarmonyPatches.ClearGroundTransition();
				ExecuteDoubleWallStroke(lWallHit, rWallHit, forward, scale);
				return;
			}

			// A reach owns this frame until native contact confirms it. Later modes cannot overwrite it.
			if (enableWalls && HarmonyPatches.IsWallTransitionActive
				&& HarmonyPatches.ContinueGroundTransition(transform, forward, scale)) return;
			// Only transition from ground to branch if the player is deliberately looking up (forward.y > 0.25f)
			// or not currently on authoritative ground, so ground running never conflicts with nearby branches!
			if (enableBranches && !groundAuthoritative && (groundCol == null || forward.y > 0.25f)
				&& wallStrokeCollider == null && doubleWallLeft == null && lockedBranchTarget == Vector3.zero
				&& HarmonyPatches.TryFindReachableBranchSurface(transform, forward, scale,
					out var reachCol, out var reachPt, out var reachNorm, out var reachHandRight)
				&& HarmonyPatches.BeginContactTransition(true, transform, forward, scale, reachPt,
					groundCol, groundPt, groundNorm, GetRealControllerWorldPos(true), GetRealControllerWorldRot(true),
					GetRealControllerWorldPos(false), GetRealControllerWorldRot(false)))
			{
				isGroundRunning = false;
				return;
			}

			// ── TREE SCALING ENGINE (Bypassing stone walls & ground for pure branch & tree focus) ──
			// ── RED WALL SLIP-SLAP ENGINE (VR VIEW GAZE & SLIPPERY DETECTION) ──
			bool isRedWall = false;
			Vector3 redWallContact = Vector3.zero;
			Vector3 redWallNormal = -forward;
			Collider redWallCollider = null;

			if (enableWalls)
			{
				if (GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider != null &&
				    Mathf.Abs(GTPlayer.Instance.RightHand.lastHitInfo.normal.y) < 0.58f &&
				    IsRedWallSurface(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, GTPlayer.Instance.RightHand.lastHitInfo))
				{
					isRedWall = true;
					redWallContact = GTPlayer.Instance.RightHand.lastHitInfo.point;
					redWallNormal = GTPlayer.Instance.RightHand.lastHitInfo.normal;
					redWallCollider = GTPlayer.Instance.RightHand.lastHitInfo.collider;
				}
				else if (GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider != null &&
				         Mathf.Abs(GTPlayer.Instance.LeftHand.lastHitInfo.normal.y) < 0.58f &&
				         IsRedWallSurface(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, GTPlayer.Instance.LeftHand.lastHitInfo))
				{
					isRedWall = true;
					redWallContact = GTPlayer.Instance.LeftHand.lastHitInfo.point;
					redWallNormal = GTPlayer.Instance.LeftHand.lastHitInfo.normal;
					redWallCollider = GTPlayer.Instance.LeftHand.lastHitInfo.collider;
				}
				else
				{
					// A red wall is often ahead-left/ahead-right of the gaze or just under the head height.
					// Probe a small fan instead of one narrow forward ray so the slap still fires when you
					// drive into it at an angle.
					Vector3 redFlat = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
					if (redFlat.sqrMagnitude < 0.01f) redFlat = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
					Vector3[] redDirs =
					{
						forward, redFlat,
						Quaternion.AngleAxis(-28f, Vector3.up) * redFlat,
						Quaternion.AngleAxis(28f, Vector3.up) * redFlat,
						(redFlat + Vector3.up * 0.30f).normalized,
						(redFlat - Vector3.up * 0.30f).normalized
					};
					for (int ri = 0; ri < redDirs.Length; ri++)
					{
						Vector3 rd = redDirs[ri];
						if (rd.sqrMagnitude < 0.01f) continue;
						if (!Physics.Raycast(position, rd.normalized, out var rHit, 1.6f * scale, num, QueryTriggerInteraction.Ignore)) continue;
						if (rHit.collider == null || IsPlayerCollider(rHit.collider) || Mathf.Abs(rHit.normal.y) >= 0.58f) continue;
						if (!IsRedWallSurface(rHit.collider, rHit.point, rHit)) continue;
						isRedWall = true;
						redWallContact = rHit.point;
						redWallNormal = rHit.normal;
						redWallCollider = rHit.collider;
						break;
					}
				}
			}

			if (isRedWall && !groundAuthoritative)
			{
				bool confirmedRedWall = (GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider == redWallCollider)
					|| (GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider == redWallCollider);
				if (!confirmedRedWall && HarmonyPatches.BeginContactTransition(false, transform, forward, scale,
					Vector3.zero, groundCol, groundPt, groundNorm, GetRealControllerWorldPos(true), GetRealControllerWorldRot(true),
					GetRealControllerWorldPos(false), GetRealControllerWorldRot(false))) return;
				ExecuteWallStroke(redWallCollider, redWallContact, redWallNormal, forward, scale);
				currentLocomotionState = "Red Wall: " + contactMotionNotice;
				return;
			}

			// ── WALL / TRUNK REAL CONTACT SCALING ──
			bool flag7 = false;
			Vector3 vector18 = Vector3.zero;
			Vector3 vector19 = Vector3.up;
			Collider collider3 = null;
			RaycastHit hit = default(RaycastHit);
			if (enableWalls && GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider != null &&
				((Mathf.Abs(GTPlayer.Instance.RightHand.lastHitInfo.normal.y) < 0.35f && !IsBranchSurface(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, scale))
					|| (!IsNearKnownBranch(GTPlayer.Instance.RightHand.lastHitInfo.point, 1.85f * scale)
						&& !IsStructuralCanopySurface(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, scale)
						&& ContactStroke.WantsTreeScaling(forward)
						&& IsBranchSurface(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, scale)
						&& Mathf.Abs(GTPlayer.Instance.RightHand.lastHitInfo.normal.y) < 0.7f)))
			{
				flag7 = true;
				vector18 = GTPlayer.Instance.RightHand.lastHitInfo.point;
				vector19 = GTPlayer.Instance.RightHand.lastHitInfo.normal;
				collider3 = GTPlayer.Instance.RightHand.lastHitInfo.collider;
				hit = GTPlayer.Instance.RightHand.lastHitInfo;
			}
			else if (enableWalls && GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider != null &&
				((Mathf.Abs(GTPlayer.Instance.LeftHand.lastHitInfo.normal.y) < 0.35f && !IsBranchSurface(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, scale))
					|| (!IsNearKnownBranch(GTPlayer.Instance.LeftHand.lastHitInfo.point, 1.85f * scale)
						&& !IsStructuralCanopySurface(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, scale)
						&& ContactStroke.WantsTreeScaling(forward)
						&& IsBranchSurface(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, scale)
						&& Mathf.Abs(GTPlayer.Instance.LeftHand.lastHitInfo.normal.y) < 0.7f)))
			{
				flag7 = true;
				vector18 = GTPlayer.Instance.LeftHand.lastHitInfo.point;
				vector19 = GTPlayer.Instance.LeftHand.lastHitInfo.normal;
				collider3 = GTPlayer.Instance.LeftHand.lastHitInfo.collider;
				hit = GTPlayer.Instance.LeftHand.lastHitInfo;
			}
			if (flag7)
			{
				Vector3 rhs = position - vector18;
				if (Vector3.Dot(vector19, rhs) < 0f)
				{
					vector19 = -vector19;
				}
			}
			if (!flag7 && enableWalls)
			{
				Vector3 origin = position - up * (0.15f * scale);
				Vector3 vector20 = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
				if (vector20.sqrMagnitude < 0.01f)
				{
					vector20 = forward;
				}
				Vector3[] array2 = new Vector3[6]
				{
					vector20,
					forward,
					-right,
					right,
					(vector20 - right * 0.5f).normalized,
					(vector20 + right * 0.5f).normalized
				};
				// Acquire walls/trunks only when the palm can actually plant. A longer probe made the arm
				// reach at full stretch for a wall that was still metres away, which shoved the player back
				// instead of starting the climb.
				float maxDistance = 0.74f * scale;
				for (int j = 0; j < array2.Length; j++)
				{
					if (Physics.Raycast(origin, array2[j], out var hitInfo5, maxDistance, num, QueryTriggerInteraction.Ignore) 
						&& hitInfo5.collider != null && !hitInfo5.collider.isTrigger 
						&& Mathf.Abs(hitInfo5.normal.y) < 0.35f 
						&& !hitInfo5.collider.transform.IsChildOf(GTPlayer.Instance.transform)
						&& !IsStructuralCanopySurface(hitInfo5.collider, hitInfo5.point, scale)
						&& (!IsBranchSurface(hitInfo5.collider, hitInfo5.point, scale) || ContactStroke.WantsTreeScaling(forward) || ContactStroke.WantsTreeTrunkScaling(forward, hitInfo5.normal))
						&& hitInfo5.point.y > position.y - 0.72f * scale)
					{
						flag7 = true;
						vector18 = hitInfo5.point;
						vector19 = hitInfo5.normal;
						if (Vector3.Dot(vector19, position - vector18) < 0f)
						{
							vector19 = -vector19;
						}
						collider3 = hitInfo5.collider;
						hit = hitInfo5;
						break;
					}
				}
			}

			// A palm that is actually on the surface always wins. Now that the floor below is
			// detected reliably, "grounded" must not swallow a deliberate wall or tree contact.
			bool confirmedWallHit = flag7 && ((GTPlayer.Instance.RightHand.isColliding
					&& GTPlayer.Instance.RightHand.lastHitInfo.collider == collider3)
				|| (GTPlayer.Instance.LeftHand.isColliding
					&& GTPlayer.Instance.LeftHand.lastHitInfo.collider == collider3));
			if (flag7 && (!groundAuthoritative || confirmedWallHit))
			{
				isGroundRunning = false;
				// If this wall is a Double Wall (by collider name "verticalwall"/"wallclimb" or by
				// matching Double Wall Offsets), immediately route it into ExecuteDoubleWallStroke
				// instead of letting single-wall scaling hijack it!
				if (enableDoubleWalls && collider3 != null)
				{
					string wName = collider3.name.ToLowerInvariant();
					bool isNamedDoubleWall = wName.Contains("verticalwall") || wName.Contains("wallclimb")
						|| (collider3.transform.parent != null && (collider3.transform.parent.name.ToLowerInvariant().Contains("wallclimb")
							|| collider3.transform.parent.name.ToLowerInvariant().Contains("verticalwall")));
					bool isOffsetDoubleWall = useDoubleWallOffsets && ContactStroke.TryMatchDoubleWallOffsets(
						vector18, DoubleWallOffsets, DoubleWallOffsetNormals, doubleWallDetectionRadius, scale,
						out _, out _, out _, out _, out _, out _);
					if (isNamedDoubleWall || isOffsetDoubleWall)
					{
						RaycastHit primaryHit = hit.collider != null ? hit : new RaycastHit { point = vector18, normal = vector19 };
						RaycastHit oppositeHit = primaryHit;
						if (Physics.Raycast(vector18 + vector19 * (0.15f * scale), vector19, out var oppRay, 5.5f * scale, num, QueryTriggerInteraction.Ignore)
							&& oppRay.collider != null && !IsPlayerCollider(oppRay.collider))
						{
							oppositeHit = oppRay;
						}
						else
						{
							oppositeHit.point = vector18 + vector19 * (1.8f * scale);
							oppositeHit.normal = -vector19;
						}
						bool hitIsRight = Vector3.Dot(vector18 - position, right) >= 0f;
						HarmonyPatches.ClearGroundTransition();
						ExecuteDoubleWallStroke(hitIsRight ? oppositeHit : primaryHit, hitIsRight ? primaryHit : oppositeHit, forward, scale);
						return;
					}
				}
				if (!confirmedWallHit && HarmonyPatches.BeginContactTransition(false, transform, forward, scale,
					Vector3.zero, groundCol, groundPt, groundNorm, GetRealControllerWorldPos(true), GetRealControllerWorldRot(true),
					GetRealControllerWorldPos(false), GetRealControllerWorldRot(false))) return;

				// Trunks use the same confirmed-contact controller as walls, not an unbound vault.
				ExecuteWallStroke(collider3, vector18, vector19, forward, scale);
				return;
			}
			else if (!groundAuthoritative)
			{
				wallStrokeCollider = null;
				doubleWallLeft = doubleWallRight = null;
				DisableWallPlatforms();
			}

			// ── TERRAIN-MATCHING GROUND RUNNING ENGINE (VR VIEW TERRAIN LOOK-AHEAD) ──
			Vector3 gazeHoriz = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
			if (gazeHoriz.sqrMagnitude < 0.01f) gazeHoriz = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

			bool isGrounded = false;

			if (enableGround)
			{
				// Ground already probed directly below the player: use it without requiring the
				// player to aim their head at the floor first, but ONLY when actually on the ground (never in mid-air while branching).
				if (groundCol != null && canRunGroundNow)
				{
					isGrounded = true;
				}
				// Direct physical hand collision with ground
				else if (GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider != null && GTPlayer.Instance.RightHand.lastHitInfo.normal.y >= 0.35f && !IsBranchSurface(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, scale) && !IsRedWallSurface(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, GTPlayer.Instance.RightHand.lastHitInfo))
				{
					isGrounded = true;
					groundPt = GTPlayer.Instance.RightHand.lastHitInfo.point;
					groundNorm = GTPlayer.Instance.RightHand.lastHitInfo.normal;
					groundCol = GTPlayer.Instance.RightHand.lastHitInfo.collider;
				}
				else if (GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider != null && GTPlayer.Instance.LeftHand.lastHitInfo.normal.y >= 0.35f && !IsBranchSurface(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, scale) && !IsRedWallSurface(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, GTPlayer.Instance.LeftHand.lastHitInfo))
				{
					isGrounded = true;
					groundPt = GTPlayer.Instance.LeftHand.lastHitInfo.point;
					groundNorm = GTPlayer.Instance.LeftHand.lastHitInfo.normal;
					groundCol = GTPlayer.Instance.LeftHand.lastHitInfo.collider;
				}
				// Probe ground beneath and ahead based on VR view gaze (only when within true standing ground height and not mid-air branching)
				else if (!hasAirBranchIntent && Physics.Raycast(position + gazeHoriz * (0.25f * scale), Vector3.down, out var gHitAhead, groundProbe, num, QueryTriggerInteraction.Ignore) &&
				         gHitAhead.collider != null && !IsPlayerCollider(gHitAhead.collider) && gHitAhead.normal.y >= 0.35f && !IsBranchSurface(gHitAhead.collider, gHitAhead.point, scale) && !IsRedWallSurface(gHitAhead.collider, gHitAhead.point, gHitAhead) &&
				         ContactStroke.CanRunOnGround(true, position.y - gHitAhead.point.y, component.linearVelocity.y, false, enableBranches, hasAirBranchIntent, scale))
				{
					isGrounded = true;
					groundPt = gHitAhead.point;
					groundNorm = gHitAhead.normal;
					groundCol = gHitAhead.collider;
				}
				else if (!hasAirBranchIntent && Physics.Raycast(position, Vector3.down, out var gHitDown, groundProbe, num, QueryTriggerInteraction.Ignore) &&
				         gHitDown.collider != null && !IsPlayerCollider(gHitDown.collider) && gHitDown.normal.y >= 0.35f && !IsBranchSurface(gHitDown.collider, gHitDown.point, scale) && !IsRedWallSurface(gHitDown.collider, gHitDown.point, gHitDown) &&
				         ContactStroke.CanRunOnGround(true, position.y - gHitDown.point.y, component.linearVelocity.y, false, enableBranches, hasAirBranchIntent, scale))
				{
					isGrounded = true;
					groundPt = gHitDown.point;
					groundNorm = gHitDown.normal;
					groundCol = gHitDown.collider;
				}
			}

			if (isGrounded)
			{
				Vector3 terrainForward = Vector3.ProjectOnPlane(gazeHoriz, groundNorm).normalized;
				contactTravelIntent = terrainForward;
				float gCycle = groundStrokeTimer % 1f;
				BuildGroundStrokePose(true, gCycle, transform, position, terrainForward, scale, 1f, num, groundPt, groundNorm, out var rPos, out var rRot);
				BuildGroundStrokePose(false, (gCycle + 0.5f) % 1f, transform, position, terrainForward, scale, 1f, num, groundPt, groundNorm, out var lPos, out var lRot);
				bool confirmedBranchContact = enableBranches &&
					((GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider != null && IsBranchSurface(
						GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, scale))
					|| (GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider != null && IsBranchSurface(
						GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, scale)));
				bool confirmedWallContact = enableWalls && (GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider != null && Mathf.Abs(GTPlayer.Instance.RightHand.lastHitInfo.normal.y) < 0.35f
					|| GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider != null && Mathf.Abs(GTPlayer.Instance.LeftHand.lastHitInfo.normal.y) < 0.35f);
				if (enableBranches && !confirmedBranchContact && forward.y > 0.15f)
				{
					Vector3 upwardTarget = GetGazeTargetedBranch(position, forward, scale, lastSwungTarget);
					if (upwardTarget == Vector3.zero)
						upwardTarget = FindLocalBranchCatch(position, forward, lastSwungTarget, scale);
					if (upwardTarget != Vector3.zero && upwardTarget.y > position.y + 0.15f * scale && Vector3.Distance(position, upwardTarget) <= 5.0f * scale)
					{
						targetedNextBranch = upwardTarget;
						if (HarmonyPatches.BeginContactTransition(true, transform, forward, scale,
							targetedNextBranch, groundCol, groundPt, groundNorm,
							GetRealControllerWorldPos(true), GetRealControllerWorldRot(true),
							GetRealControllerWorldPos(false), GetRealControllerWorldRot(false))) return;
					}
					else
					{
						targetedNextBranch = Vector3.zero;
					}
				}
				if (!confirmedBranchContact && !confirmedWallContact && enableWalls && forward.y > 0.20f &&
					HarmonyPatches.BeginContactTransition(false, transform, forward, scale, Vector3.zero, groundCol, groundPt, groundNorm,
						GetRealControllerWorldPos(true), GetRealControllerWorldRot(true),
						GetRealControllerWorldPos(false), GetRealControllerWorldRot(false))) return;
				if (HarmonyPatches.IsGroundTransitionActive && HarmonyPatches.ContinueGroundTransition(transform, forward, scale)) return;
				isGroundRunning = ContactStroke.ShouldUseGroundStroke(isGrounded, confirmedBranchContact, confirmedWallContact);
				DisableWallPlatforms();
				// Human stride cadence breathes a few percent instead of firing on a crystal oscillator.
				groundStrokeTimer += Time.deltaTime * ContactStroke.HumanCadenceModulation(
					ContactStroke.GroundCadence(groundSpeed), Time.time + 0.7f, 1f) * Mathf.Clamp(armSpeed, 0.4f, 1.5f);
				gCycle = groundStrokeTimer % 1f;
				if (isGroundRunning)
				{
					ClearBranchCommitment();
					SetHandPlacement(true, rPos, rRot, GetHandReach(true, scale) / scale, true);
					SetHandPlacement(false, lPos, lRot, GetHandReach(false, scale) / scale, true);
					currentLocomotionState = "Slope Contact Ground Sprint";
				}
				else
				{
					ClearBranchCommitment();
					SetHandPlacement(true, GetRealControllerWorldPos(true), GetRealControllerWorldRot(true), GetHandReach(true, scale) / scale);
					SetHandPlacement(false, GetRealControllerWorldPos(false), GetRealControllerWorldRot(false), GetHandReach(false, scale) / scale);
					currentLocomotionState = confirmedBranchContact ? "Branch contact: ground stroke suppressed" : "Wall contact: ground stroke suppressed";
				}
				return;
			}

			// ── AIRBORNE STRAIGHT TRAJECTORY & NATURAL ARM KINEMATICS ──
			bool keepingImminentCatch = enableBranches && plannedBranchCatch.collider != null
				&& lockedBranchTarget != Vector3.zero
				&& Vector3.Distance(position, plannedBranchCatch.palm) <= Mathf.Max(GetHandReach(true, scale), GetHandReach(false, scale)) * 1.45f;
			if (!enableBranches)
			{
				targetedNextBranch = Vector3.zero;
			}
			else if (keepingImminentCatch)
			{
				// Never overwrite a real branch right next to our hand with a distant gaze node!
				targetedNextBranch = lockedBranchTarget;
			}
			else if (activePathNodes.Count > 1)
			{
				targetedNextBranch = GetCommittedBranchTarget(activePathNodes[1]);
			}
			else
			{
				Vector3 gazeTargetedBranch2 = GetGazeTargetedBranch(position, forward, scale, lastSwungTarget);
				// Do not lock a limb the current flight can never arrive at; that produced the
				// long reach toward a high far branch that was then abandoned mid-air.
				targetedNextBranch = IsAirborneReachableBranch(gazeTargetedBranch2, position, component, scale)
					? GetCommittedBranchTarget(gazeTargetedBranch2) : Vector3.zero;
			}
			if (enableBranches && targetedNextBranch == Vector3.zero)
			{
				EnsureBranchesLoaded();
				float bestDot = 0.12f;
				Vector3 bestAirBranch = Vector3.zero;
				float bestAirDist = float.MaxValue;
				for (int b = 0; b < allBranches.Count; b++)
				{
					Vector3 bp = allBranches[b];
					int firstNonBranch = TreeBranchOffsets.Length;
					int afterNonBranches = firstNonBranch + TreeStumpOffsets.Length + PlatformOffsets.Length;
					if (b >= firstNonBranch && b < afterNonBranches) continue;
					if (lastSwungTarget != Vector3.zero && Vector3.Distance(bp, lastSwungTarget) < 0.45f * scale) continue;
					Vector3 toBp = bp - position;
					float d = toBp.magnitude;
					if (d < 1.0f * scale || d > 10.0f * scale) continue;
						bool verticalIntent = Mathf.Abs(forward.y) > 0.25f;
					if (!ContactStroke.IsBranchTargetCandidate(position, bp, lastSwungTarget, forward, scale)) continue;
					bool verticalCandidate = verticalIntent && ContactStroke.IsVerticalTargetCandidate(
						position, bp, lastSwungTarget, scale, forward.y > 0f);
					float dot = Vector3.Dot(toBp / d, forward);
					if (!ContactStroke.IsBranchTargetCandidate(position, bp, lastSwungTarget, forward, scale) && !verticalCandidate) continue;
					if ((dot > bestDot || verticalCandidate) && d < bestAirDist &&
						(!verticalIntent || verticalCandidate || dot > 0.45f))
					{
						bestAirDist = d;
						bestAirBranch = bp;
					}
				}
				if (bestAirBranch != Vector3.zero && IsAirborneReachableBranch(bestAirBranch, position, component, scale))
					targetedNextBranch = bestAirBranch;
				else if (Mathf.Abs(forward.y) > 0.25f) targetedNextBranch = Vector3.zero;
			}
			currentLocomotionState = ((targetedNextBranch != Vector3.zero) ? "Branch Gaze Catching" : "Airborne (Human Motion)");
			DisableWallPlatforms();
			Vector3 realR = GetRealControllerWorldPos(true);
			Vector3 realL = GetRealControllerWorldPos(false);
			Quaternion realRotR = GetRealControllerWorldRot(true);
			Quaternion realRotL = GetRealControllerWorldRot(false);

			if (enableBranches && targetedNextBranch != Vector3.zero)
			{
				isGroundRunning = false;
				UpdateCommittedCatch(scale);
				return;
			}
			// Even if no pre-indexed branch node matched gaze, still reach for any real nearby branch/wood
			// within arm reach (e.g. directly overhead or beside the player) so we never ignore reachable branches!
			if (enableBranches && TryAutomaticWoodContact(transform, forward, scale))
			{
				isGroundRunning = false;
				return;
			}
			isGroundRunning = false;
			currentLocomotionState = "Airborne (Athletic Branch Flow)";
			Vector3 airPoseR = ContactStroke.HumanAirborneCounterBalancePose(position, forward, right, up,
				component.linearVelocity, true, Time.time, GetHandReach(true, scale), scale);
			Vector3 airPoseL = ContactStroke.HumanAirborneCounterBalancePose(position, forward, right, up,
				component.linearVelocity, false, Time.time, GetHandReach(false, scale), scale);
			// In Desktop/Bot mode, use 100% active athletic mid-air flow (no dead torso-glued idle controllers!).
			float airBlend = DesktopControl.Enabled ? 1.0f : 0.78f;
			Vector3 blendedR = Vector3.Lerp(realR, airPoseR, airBlend);
			Vector3 blendedL = Vector3.Lerp(realL, airPoseL, airBlend);
			SetHandPlacement(isRight: true, ContactStroke.QuickRearHandReturnTarget(blendedR, blendedR, position, forward, right, true, GetHandReach(true, scale), scale), realRotR, 0.95f);
			SetHandPlacement(isRight: false, ContactStroke.QuickRearHandReturnTarget(blendedL, blendedL, position, forward, right, false, GetHandReach(false, scale), scale), realRotL, 0.95f);
			return;
		}
		else
		{
			currentLocomotionState = "Idle";
			ResetContactStrokes();
			DisableWallPlatforms();
			isBranchSwinging = false;
			targetedNextBranch = Vector3.zero;
			lastWallStrokeIndex = -1;
			wallStrokeAnchor = Vector3.zero;
			aimbotSwingTimer = 0f;
			wallStrokeTimer = 0f;
			groundStrokeTimer = 0f;
			stuckCheckTimer = 0f;
			HideBranchPathVisualizer();

			if (handSmoothingInitialized)
			{
				Vector3 realR = GetRealControllerWorldPos(true);
				Vector3 realL = GetRealControllerWorldPos(false);
				Quaternion realRotR = GetRealControllerWorldRot(true);
				Quaternion realRotL = GetRealControllerWorldRot(false);

				float distR = Vector3.Distance(smoothedRightHandPos, realR);
				float distL = Vector3.Distance(smoothedLeftHandPos, realL);
				if (distR > 0.02f || distL > 0.02f)
				{
					// Smoothly glide back to controller positions without teleporting
					SetHandPlacement(true, realR, realRotR, 0.95f);
					SetHandPlacement(false, realL, realRotL, 0.95f);
				}
				else
				{
					handSmoothingInitialized = false;
				}
			}
		}
	}
}
