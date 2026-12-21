using UnityEngine;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GorillaBranchMod.Classes;

/// <summary>
/// Generates animation clips from captured motion data.
/// Takes raw VR tracking frames, cleans them, and produces usable keyframe animations.
/// Supports both passive generation (save to disk) and active injection (apply to bot avatar).
/// </summary>
public class AnimationGenerator : MonoBehaviour
{
    private static AnimationGenerator _instance;
    public static AnimationGenerator Instance => _instance;

    [Header("Generation Settings")]
    public int targetFps = 30;
    public float smoothingRadius = 0.05f;
    public float keyframeThreshold = 0.01f;
    public int minFramesForClip = 10;

    [Header("Output")]
    public string outputDirectory = "GorillaBranchMod_Animations";
    public GeneratedAnimationClip[] generatedClips;

    private MotionCaptureService _captureService;
    private MotionBuffer _buffer;
    private List<GeneratedAnimationClip> _clipHistory = new();

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
    }

    private void Start()
    {
        _captureService = MotionCaptureService.Instance;
        _buffer = MotionBuffer.Instance;

        string fullPath = Path.Combine(Application.persistentDataPath, outputDirectory);
        Directory.CreateDirectory(fullPath);

        LoadExistingClips();
    }

    /// <summary>
    /// Generate an animation clip from recent motion data in the buffer.
    /// Called by GapDetector when a motion gap is detected.
    /// </summary>
    public GeneratedAnimationClip GenerateFromBuffer(string clipName = null)
    {
        if (_buffer == null || _buffer.TotalFramesCaptured < minFramesForClip)
        {
            Plugin.LogStatic("Not enough frames to generate animation.");
            return null;
        }

        var frames = _buffer.GetAllFrames();
        return GenerateFromFrames(frames, clipName);
    }

    /// <summary>
    /// Generate an animation clip from a specific list of frames.
    /// </summary>
    public GeneratedAnimationClip GenerateFromFrames(List<MotionFrame> frames, string clipName = null)
    {
        if (frames.Count < minFramesForClip)
        {
            Plugin.LogStatic($"Need at least {minFramesForClip} frames, got {frames.Count}.");
            return null;
        }

        Plugin.LogStatic($"Generating animation from {frames.Count} frames...");

        // Step 1: Clean and smooth the raw data
        var cleaned = CleanFrames(frames);

        // Step 2: Resample to target FPS
        var resampled = ResampleToTargetFps(cleaned, targetFps);

        // Step 3: Extract keyframes (remove redundant frames where motion is minimal)
        var keyframes = ExtractKeyframes(resampled, keyframeThreshold);

        // Step 4: Generate the clip
        var clip = new GeneratedAnimationClip
        {
            name = clipName ?? $"auto_gen_{System.DateTime.Now:yyyyMMdd_HHmmss_fff}",
            generatedAt = System.DateTime.Now.ToString("o"),
            frameCount = keyframes.Count,
            fps = targetFps,
            duration = keyframes.Count / (float)targetFps,
            keyframes = keyframes.ToArray()
        };

        // Step 5: Calculate clip features
        CalculateClipFeatures(clip);

        // Step 6: Classify the clip
        clip.motionType = ClassifyClip(clip);

        // Step 7: Save to disk
        SaveClipToDisk(clip);

        _clipHistory.Add(clip);
        generatedClips = _clipHistory.ToArray();

        Plugin.LogStatic($"Generated: {clip.name} | Type: {clip.motionType} | {clip.frameCount} frames | {clip.duration:F2}s");
        return clip;
    }

    /// <summary>
    /// Clean raw frames: remove jitter, fill gaps, normalize.
    /// </summary>
    private List<MotionFrame> CleanFrames(List<MotionFrame> raw)
    {
        var cleaned = new List<MotionFrame>(raw.Count);

        foreach (var frame in raw)
        {
            var clean = new MotionFrame
            {
                timestamp = frame.timestamp,
                deltaTime = frame.deltaTime,
                frameIndex = frame.frameIndex,
                hasHeadData = frame.hasHeadData,
                hasLeftHandData = frame.hasLeftHandData,
                hasRightHandData = frame.hasRightHandData,
                isOnBranch = frame.isOnBranch,
                leftHandGrabbing = frame.leftHandGrabbing,
                rightHandGrabbing = frame.rightHandGrabbing,
                branchGrabPoint = frame.branchGrabPoint
            };

            // Simple position smoothing: if position delta is tiny, treat as noise
            if (cleaned.Count > 0)
            {
                var prev = cleaned[cleaned.Count - 1];

                clean.headPosition = SmoothPosition(prev.headPosition, frame.headPosition, smoothingRadius);
                clean.leftHandPosition = SmoothPosition(prev.leftHandPosition, frame.leftHandPosition, smoothingRadius);
                clean.rightHandPosition = SmoothPosition(prev.rightHandPosition, frame.rightHandPosition, smoothingRadius);

                clean.headRotation = Quaternion.Slerp(prev.headRotation, frame.headRotation, 0.5f);
                clean.leftHandRotation = Quaternion.Slerp(prev.leftHandRotation, frame.leftHandRotation, 0.5f);
                clean.rightHandRotation = Quaternion.Slerp(prev.rightHandRotation, frame.rightHandRotation, 0.5f);
            }
            else
            {
                clean.headPosition = frame.headPosition;
                clean.leftHandPosition = frame.leftHandPosition;
                clean.rightHandPosition = frame.rightHandPosition;
                clean.headRotation = frame.headRotation;
                clean.leftHandRotation = frame.leftHandRotation;
                clean.rightHandRotation = frame.rightHandRotation;
            }

            clean.headVelocity = frame.headVelocity;
            clean.leftHandVelocity = frame.leftHandVelocity;
            clean.rightHandVelocity = frame.rightHandVelocity;
            clean.playerVelocity = frame.playerVelocity;
            clean.leftGripStrength = frame.leftGripStrength;
            clean.rightGripStrength = frame.rightGripStrength;

            cleaned.Add(clean);
        }

        return cleaned;
    }

    private Vector3 SmoothPosition(Vector3 prev, Vector3 current, float radius)
    {
        if (Vector3.Distance(prev, current) < radius)
            return prev;
        return Vector3.Lerp(prev, current, 0.7f);
    }

    /// <summary>
    /// Resample frames to a fixed target FPS.
    /// </summary>
    private List<MotionFrame> ResampleToTargetFps(List<MotionFrame> frames, int targetFps)
    {
        if (frames.Count < 2) return frames;

        float targetInterval = 1f / targetFps;
        var resampled = new List<MotionFrame>();
        float nextTime = frames[0].timestamp;

        for (int i = 0; i < frames.Count; i++)
        {
            if (frames[i].timestamp >= nextTime)
            {
                resampled.Add(frames[i]);
                nextTime += targetInterval;
            }
        }

        return resampled;
    }

    /// <summary>
    /// Extract keyframes by removing frames where motion is below threshold.
    /// Keeps frames where significant motion occurs (direction changes, speed peaks, grab events).
    /// </summary>
    private List<GeneratedKeyframe> ExtractKeyframes(List<MotionFrame> frames, float threshold)
    {
        var keyframes = new List<GeneratedKeyframe>();

        for (int i = 0; i < frames.Count; i++)
        {
            bool isKeyframe = false;

            // Always include first and last frames
            if (i == 0 || i == frames.Count - 1)
            {
                isKeyframe = true;
            }
            // Include if hand grab state changed
            else if (i > 0 && (
                frames[i].leftHandGrabbing != frames[i - 1].leftHandGrabbing ||
                frames[i].rightHandGrabbing != frames[i - 1].rightHandGrabbing ||
                frames[i].isOnBranch != frames[i - 1].isOnBranch))
            {
                isKeyframe = true;
            }
            // Include if movement speed changed significantly
            else if (i > 0 && i < frames.Count - 1)
            {
                float prevSpeed = frames[i - 1].playerVelocity.magnitude;
                float currSpeed = frames[i].playerVelocity.magnitude;
                float nextSpeed = frames[i + 1].playerVelocity.magnitude;

                if (Mathf.Abs(currSpeed - prevSpeed) > threshold * 10f ||
                    Mathf.Abs(currSpeed - nextSpeed) > threshold * 10f)
                {
                    isKeyframe = true;
                }
            }
            // Include if head direction changed significantly
            else if (i > 1)
            {
                Vector3 prevDir = (frames[i].headPosition - frames[i - 1].headPosition).normalized;
                Vector3 currDir = (frames[i + 1 < frames.Count ? i + 1 : i].headPosition - frames[i].headPosition).normalized;

                if (prevDir.sqrMagnitude > 0.001f && currDir.sqrMagnitude > 0.001f)
                {
                    float dot = Vector3.Dot(prevDir, currDir);
                    if (dot < 0.8f) // > ~36 degree change
                        isKeyframe = true;
                }
            }

            if (isKeyframe)
            {
                keyframes.Add(new GeneratedKeyframe
                {
                    time = frames[i].timestamp,
                    headPosition = frames[i].headPosition,
                    headRotation = frames[i].headRotation,
                    leftHandPosition = frames[i].leftHandPosition,
                    leftHandRotation = frames[i].leftHandRotation,
                    rightHandPosition = frames[i].rightHandPosition,
                    rightHandRotation = frames[i].rightHandRotation,
                    isOnBranch = frames[i].isOnBranch,
                    leftHandGrabbing = frames[i].leftHandGrabbing,
                    rightHandGrabbing = frames[i].rightHandGrabbing,
                    branchGrabPoint = frames[i].branchGrabPoint,
                    speed = frames[i].playerVelocity.magnitude
                });
            }
        }

        return keyframes;
    }

    /// <summary>
    /// Calculate derived features for the generated clip.
    /// </summary>
    private void CalculateClipFeatures(GeneratedAnimationClip clip)
    {
        if (clip.keyframes.Length == 0) return;

        float totalSpeed = 0f;
        float maxSpd = 0f;
        Vector3 totalHeadDisp = Vector3.zero;
        int grabFrames = 0;

        for (int i = 0; i < clip.keyframes.Length; i++)
        {
            totalSpeed += clip.keyframes[i].speed;
            if (clip.keyframes[i].speed > maxSpd) maxSpd = clip.keyframes[i].speed;
            if (clip.keyframes[i].isOnBranch) grabFrames++;

            if (i > 0)
                totalHeadDisp += clip.keyframes[i].headPosition - clip.keyframes[i - 1].headPosition;
        }

        clip.avgSpeed = totalSpeed / clip.keyframes.Length;
        clip.maxSpeed = maxSpd;
        clip.totalHeadDisplacement = totalHeadDisp;
        clip.branchRatio = grabFrames / (float)clip.keyframes.Length;
    }

    /// <summary>
    /// Classify what type of motion this clip represents.
    /// </summary>
    private string ClassifyClip(GeneratedAnimationClip clip)
    {
        if (clip.branchRatio > 0.5f)
        {
            if (clip.avgSpeed > 3f) return "BranchSwing";
            return "BranchGrab";
        }
        if (clip.maxSpeed > 8f) return "Sprint";
        if (clip.avgSpeed > 2f) return "Run";
        if (clip.avgSpeed > 0.5f) return "Walk";
        if (clip.avgSpeed < 0.1f) return "Idle";
        return "Misc";
    }

    /// <summary>
    /// Save a generated clip to disk.
    /// </summary>
    private void SaveClipToDisk(GeneratedAnimationClip clip)
    {
        string fullPath = Path.Combine(Application.persistentDataPath, outputDirectory);
        string fileName = $"{clip.name}.json";
        string filePath = Path.Combine(fullPath, fileName);

        string json = JsonUtility.ToJson(clip, true);
        File.WriteAllText(filePath, json);
    }

    /// <summary>
    /// Load all existing generated clips from disk.
    /// </summary>
    private void LoadExistingClips()
    {
        string fullPath = Path.Combine(Application.persistentDataPath, outputDirectory);
        if (!Directory.Exists(fullPath)) return;

        var files = Directory.GetFiles(fullPath, "*.json");
        _clipHistory.Clear();

        foreach (var file in files)
        {
            try
            {
                string json = File.ReadAllText(file);
                var clip = JsonUtility.FromJson<GeneratedAnimationClip>(json);
                if (clip != null)
                    _clipHistory.Add(clip);
            }
            catch (System.Exception ex)
            {
                Plugin.LogStatic($"Failed to load clip {file}: {ex.Message}");
            }
        }

        generatedClips = _clipHistory.ToArray();
        Plugin.LogStatic($"Loaded {_clipHistory.Count} existing animation clips.");
    }

    /// <summary>
    /// Get a clip by name from the library.
    /// </summary>
    public GeneratedAnimationClip GetClip(string name)
    {
        return _clipHistory.FirstOrDefault(c => c.name == name);
    }

    /// <summary>
    /// Get all clips of a specific motion type.
    /// </summary>
    public GeneratedAnimationClip[] GetClipsByType(string motionType)
    {
        return _clipHistory.Where(c => c.motionType == motionType).ToArray();
    }
}

/// <summary>
/// A generated animation clip with keyframe data.
/// </summary>
[System.Serializable]
public class GeneratedAnimationClip
{
    public string name;
    public string generatedAt;
    public string motionType;
    public int frameCount;
    public int fps;
    public float duration;
    public float avgSpeed;
    public float maxSpeed;
    public float branchRatio;
    public Vector3 totalHeadDisplacement;
    public GeneratedKeyframe[] keyframes;
}

/// <summary>
/// Single keyframe in a generated animation.
/// </summary>
[System.Serializable]
public class GeneratedKeyframe
{
    public float time;
    public Vector3 headPosition;
    public Quaternion headRotation;
    public Vector3 leftHandPosition;
    public Quaternion leftHandRotation;
    public Vector3 rightHandPosition;
    public Quaternion rightHandRotation;
    public bool isOnBranch;
    public bool leftHandGrabbing;
    public bool rightHandGrabbing;
    public Vector3 branchGrabPoint;
    public float speed;
}
