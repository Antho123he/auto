using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GorillaBranchMod.Classes;

/// <summary>
/// Captures VR tracking data from SteamVR + GT mod simultaneously.
/// Streams unified frame data to the MotionBuffer for analysis.
/// </summary>
public class MotionCaptureService : MonoBehaviour
{
    private static MotionCaptureService? _instance;
    public static MotionCaptureService? Instance => _instance;

    [Header("Capture Settings")]
    public float captureInterval = 0.033f; // ~30fps capture
    public bool isRecording;
    public bool autoRecordOnSpawn = true;

    [Header("SteamVR Tracking")]
    public bool useSteamVR = true;
    private bool _steamVRAvailable;

    [Header("GT State")]
    public bool useGTState = true;
    private GTPlayer? _gtPlayer;
    private BranchHandler? _branchHandler;

    [Header("Output")]
    public string recordingPath = "GorillaBranchMod_Recordings";

    private MotionBuffer _motionBuffer = null!;
    private float _nextCaptureTime;
    private List<MotionFrame>? _currentRecording;
    private string _currentSessionId = string.Empty;

    // Cached XR input devices
    private InputDevice _hmdDevice;
    private InputDevice _leftCtrl;
    private InputDevice _rightCtrl;
    private bool _devicesInitialized;

    // Previous frame data for velocity calculations
    private Vector3 _prevHeadPos;
    private Vector3 _prevLeftHandPos;
    private Vector3 _prevRightHandPos;
    private bool _hasPrevFrame;

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
    }

    private void Start()
    {
        _motionBuffer = gameObject.AddComponent<MotionBuffer>();
        _motionBuffer.bufferDuration = 5f; // 5 second rolling buffer

        _gtPlayer = Utilities.GTPlayerHelper.GetInstance();
        _branchHandler = BranchHandler.Instance;

        // Check SteamVR availability
        _steamVRAvailable = CheckSteamVRAvailable();

        // Create recording directory
        string fullPath = Path.Combine(Application.persistentDataPath, recordingPath);
        Directory.CreateDirectory(fullPath);

        _currentSessionId = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");

        if (autoRecordOnSpawn)
            StartRecording();
    }

    private void Update()
    {
        if (!isRecording) return;
        if (Time.time < _nextCaptureTime) return;

        _nextCaptureTime = Time.time + captureInterval;

        var frame = CaptureFrame();
        _motionBuffer.AddFrame(frame);

        if (_currentRecording != null)
            _currentRecording.Add(frame);

        _hasPrevFrame = true;
        _prevHeadPos = frame.headPosition;
        _prevLeftHandPos = frame.leftHandPosition;
        _prevRightHandPos = frame.rightHandPosition;
    }

    /// <summary>
    /// Capture a single frame of tracking data.
    /// </summary>
    private MotionFrame CaptureFrame()
    {
        var frame = new MotionFrame
        {
            timestamp = Time.time,
            deltaTime = Time.deltaTime,
            frameIndex = _motionBuffer.TotalFramesCaptured
        };

        // --- SteamVR Tracking ---
        if (useSteamVR && _steamVRAvailable)
        {
            CaptureSteamVRData(frame);
        }

        // --- GT State Data ---
        if (useGTState && _gtPlayer != null)
        {
            CaptureGTData(frame);
        }

        // --- Fallback: use whatever transforms are available ---
        if (!frame.hasHeadData)
        {
            CaptureFallbackData(frame);
        }

        // --- Calculate velocities ---
        if (_hasPrevFrame)
        {
            frame.headVelocity = (frame.headPosition - _prevHeadPos) / Mathf.Max(frame.deltaTime, 0.001f);
            frame.leftHandVelocity = (frame.leftHandPosition - _prevLeftHandPos) / Mathf.Max(frame.deltaTime, 0.001f);
            frame.rightHandVelocity = (frame.rightHandPosition - _prevRightHandPos) / Mathf.Max(frame.deltaTime, 0.001f);
        }

        // --- Branch state ---
        if (_branchHandler != null)
        {
            frame.isOnBranch = _branchHandler.isGrabbingBranch;
            frame.branchGrabPoint = _branchHandler.grabPoint;
            frame.leftHandGrabbing = _branchHandler.leftHandGrabbing;
            frame.rightHandGrabbing = _branchHandler.rightHandGrabbing;
        }

        return frame;
    }

    /// <summary>
    /// Ensure XR input devices are resolved (runs once, re-checks when invalid).
    /// </summary>
    private void EnsureDevices()
    {
        if (_devicesInitialized && _hmdDevice.isValid && _leftCtrl.isValid && _rightCtrl.isValid)
            return;

        var hmdList = new List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.HeadMounted, hmdList);
        if (hmdList.Count > 0) _hmdDevice = hmdList[0];

        var leftList = new List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(
            InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller, leftList);
        if (leftList.Count > 0) _leftCtrl = leftList[0];

        var rightList = new List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(
            InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller, rightList);
        if (rightList.Count > 0) _rightCtrl = rightList[0];

        _devicesInitialized = _hmdDevice.isValid || _leftCtrl.isValid || _rightCtrl.isValid;
    }

    /// <summary>
    /// Capture tracking data from XR Input (SteamVR/OpenXR-backed).
    /// Uses InputDevice.TryGetFeatureValue — non-deprecated since Unity 2019.
    /// </summary>
    private void CaptureSteamVRData(MotionFrame frame)
    {
        EnsureDevices();

        // HMD
        if (_hmdDevice.isValid)
        {
            if (_hmdDevice.TryGetFeatureValue(CommonUsages.devicePosition, out var headPos) && headPos != Vector3.zero)
            {
                frame.headPosition = headPos;
                _hmdDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out var headRot);
                frame.headRotation = headRot;
                frame.hasHeadData = true;
            }
        }

        // Left controller
        if (_leftCtrl.isValid)
        {
            if (_leftCtrl.TryGetFeatureValue(CommonUsages.devicePosition, out var leftPos) && leftPos != Vector3.zero)
            {
                frame.leftHandPosition = leftPos;
                _leftCtrl.TryGetFeatureValue(CommonUsages.deviceRotation, out var leftRot);
                frame.leftHandRotation = leftRot;
                frame.hasLeftHandData = true;
            }
            _leftCtrl.TryGetFeatureValue(CommonUsages.grip, out var leftGrip);
            frame.leftGripStrength = leftGrip;
        }

        // Right controller
        if (_rightCtrl.isValid)
        {
            if (_rightCtrl.TryGetFeatureValue(CommonUsages.devicePosition, out var rightPos) && rightPos != Vector3.zero)
            {
                frame.rightHandPosition = rightPos;
                _rightCtrl.TryGetFeatureValue(CommonUsages.deviceRotation, out var rightRot);
                frame.rightHandRotation = rightRot;
                frame.hasRightHandData = true;
            }
            _rightCtrl.TryGetFeatureValue(CommonUsages.grip, out var rightGrip);
            frame.rightGripStrength = rightGrip;
        }
    }

    /// <summary>
    /// Capture GT-specific state (branch grabbing, hand touching, etc).
    /// </summary>
    private void CaptureGTData(MotionFrame frame)
    {
        var headTransform = Utilities.GTPlayerHelper.GetHeadCollider(_gtPlayer)?.transform;
        var leftHand = Utilities.GTPlayerHelper.GetLeftHandFollower(_gtPlayer);
        var rightHand = Utilities.GTPlayerHelper.GetRightHandFollower(_gtPlayer);

        if (headTransform != null)
        {
            if (!frame.hasHeadData)
            {
                frame.headPosition = headTransform.position;
                frame.headRotation = headTransform.rotation;
                frame.hasHeadData = true;
            }
            frame.headPositionLocal = headTransform.localPosition;
            frame.headForward = headTransform.forward;
        }

        if (leftHand != null)
        {
            if (!frame.hasLeftHandData)
            {
                frame.leftHandPosition = leftHand.position;
                frame.leftHandRotation = leftHand.rotation;
                frame.hasLeftHandData = true;
            }
            frame.leftHandPositionLocal = leftHand.localPosition;
        }

        if (rightHand != null)
        {
            if (!frame.hasRightHandData)
            {
                frame.rightHandPosition = rightHand.position;
                frame.rightHandRotation = rightHand.rotation;
                frame.hasRightHandData = true;
            }
            frame.rightHandPositionLocal = rightHand.localPosition;
        }

        // GT-specific: velocity from Rigidbody
        var rb = _gtPlayer.GetComponent<Rigidbody>();
        if (rb != null)
            frame.playerVelocity = rb.linearVelocity;
    }

    /// <summary>
    /// Fallback capture when no VR tracking is available.
    /// </summary>
    private void CaptureFallbackData(MotionFrame frame)
    {
        var headTransform = Utilities.GTPlayerHelper.GetHeadCollider(_gtPlayer)?.transform;
        if (headTransform != null)
        {
            frame.headPosition = headTransform.position;
            frame.headRotation = headTransform.rotation;
            frame.hasHeadData = true;
        }

        var leftHand = Utilities.GTPlayerHelper.GetLeftHandFollower(_gtPlayer);
        if (leftHand != null)
        {
            frame.leftHandPosition = leftHand.position;
            frame.leftHandRotation = leftHand.rotation;
            frame.hasLeftHandData = true;
        }

        var rightHand = Utilities.GTPlayerHelper.GetRightHandFollower(_gtPlayer);
        if (rightHand != null)
        {
            frame.rightHandPosition = rightHand.position;
            frame.rightHandRotation = rightHand.rotation;
            frame.hasRightHandData = true;
        }
    }

    /// <summary>
    /// Start recording motion data.
    /// </summary>
    public void StartRecording()
    {
        isRecording = true;
        _currentRecording = new List<MotionFrame>();
        _currentSessionId = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        Plugin.LogStatic($"Motion capture started: {_currentSessionId}");
    }

    /// <summary>
    /// Stop recording and save to disk.
    /// </summary>
    public MotionClip StopRecording()
    {
        isRecording = false;

        if (_currentRecording == null || _currentRecording.Count == 0)
        {
            Plugin.LogStatic("No motion data to save.");
            return null;
        }

        var clip = MotionClip.FromFrames(_currentRecording, _currentSessionId);
        SaveClipToDisk(clip, _currentSessionId);

        Plugin.LogStatic($"Motion capture saved: {_currentSessionId} ({_currentRecording.Count} frames)");
        _currentRecording = null;
        return clip;
    }

    /// <summary>
    /// Save a motion clip to disk as JSON.
    /// </summary>
    private void SaveClipToDisk(MotionClip clip, string sessionId)
    {
        string fullPath = Path.Combine(Application.persistentDataPath, recordingPath);
        string fileName = $"motion_{sessionId}.json";
        string filePath = Path.Combine(fullPath, fileName);

        string json = JsonUtility.ToJson(clip, true);
        File.WriteAllText(filePath, json);
    }

    /// <summary>
    /// Get the last N frames from the buffer for analysis.
    /// </summary>
    public List<MotionFrame> GetRecentFrames(int count)
    {
        return _motionBuffer.GetRecentFrames(count);
    }

    /// <summary>
    /// Get all frames in the current recording.
    /// </summary>
    public List<MotionFrame> GetCurrentRecording()
    {
        return _currentRecording;
    }

    public MotionBuffer GetBuffer()
    {
        return _motionBuffer;
    }

    private bool CheckSteamVRAvailable()
    {
        try
        {
            // Check via InputDevices — no deprecated API.
            var hmdList = new List<InputDevice>();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.HeadMounted, hmdList);
            if (hmdList.Count > 0 && hmdList[0].isValid) return true;
            return XRSettings.isDeviceActive;
        }
        catch { return false; }
    }

    private void OnDestroy()
    {
        if (isRecording)
            StopRecording();
    }
}

/// <summary>
/// Single frame of captured motion data.
/// </summary>
[System.Serializable]
public class MotionFrame
{
    public float timestamp;
    public float deltaTime;
    public int frameIndex;

    // Head
    public Vector3 headPosition;
    public Vector3 headPositionLocal;
    public Quaternion headRotation;
    public Vector3 headForward;
    public Vector3 headVelocity;
    public bool hasHeadData;

    // Left hand
    public Vector3 leftHandPosition;
    public Vector3 leftHandPositionLocal;
    public Quaternion leftHandRotation;
    public Vector3 leftHandVelocity;
    public bool hasLeftHandData;

    // Right hand
    public Vector3 rightHandPosition;
    public Vector3 rightHandPositionLocal;
    public Quaternion rightHandRotation;
    public Vector3 rightHandVelocity;
    public bool hasRightHandData;

    // Controller state
    public float leftGripStrength;
    public float rightGripStrength;

    // Player
    public Vector3 playerVelocity;

    // Branch state
    public bool isOnBranch;
    public bool leftHandGrabbing;
    public bool rightHandGrabbing;
    public Vector3 branchGrabPoint;
}

/// <summary>
/// A complete motion clip (sequence of frames).
/// </summary>
[System.Serializable]
public class MotionClip
{
    public string clipId;
    public string sessionId;
    public float duration;
    public int frameCount;
    public float fps;
    public MotionFrame[] frames;

    // Derived features for comparison
    public Vector3 avgHeadVelocity;
    public Vector3 avgHandVelocity;
    public float avgSpeed;
    public float maxSpeed;
    public bool involvesBranching;
    public float branchTimeRatio;

    public static MotionClip FromFrames(List<MotionFrame> frameList, string id)
    {
        var clip = new MotionClip
        {
            clipId = id,
            sessionId = id,
            frameCount = frameList.Count,
            frames = frameList.ToArray()
        };

        if (frameList.Count > 0)
        {
            clip.duration = frameList[frameList.Count - 1].timestamp - frameList[0].timestamp;
            clip.fps = clip.frameCount / Mathf.Max(clip.duration, 0.001f);

            // Calculate derived features
            Vector3 totalHeadVel = Vector3.zero;
            Vector3 totalHandVel = Vector3.zero;
            float totalSpeed = 0f;
            float maxSpd = 0f;
            int branchFrames = 0;

            foreach (var f in frameList)
            {
                totalHeadVel += f.headVelocity;
                totalHandVel += (f.leftHandVelocity + f.rightHandVelocity) * 0.5f;
                float spd = f.playerVelocity.magnitude;
                totalSpeed += spd;
                if (spd > maxSpd) maxSpd = spd;
                if (f.isOnBranch) branchFrames++;
            }

            float invCount = 1f / frameList.Count;
            clip.avgHeadVelocity = totalHeadVel * invCount;
            clip.avgHandVelocity = totalHandVel * invCount;
            clip.avgSpeed = totalSpeed * invCount;
            clip.maxSpeed = maxSpd;
            clip.involvesBranching = branchFrames > 0;
            clip.branchTimeRatio = branchFrames * invCount;
        }

        return clip;
    }
}
