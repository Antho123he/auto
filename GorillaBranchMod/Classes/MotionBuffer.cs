using UnityEngine;
using System.Collections.Generic;

namespace GorillaBranchMod.Classes;

/// <summary>
/// Rolling buffer of captured motion frames.
/// Stores the last N seconds of tracking data for real-time analysis.
/// </summary>
public class MotionBuffer : MonoBehaviour
{
    private static MotionBuffer _instance;
    public static MotionBuffer Instance => _instance;

    [Header("Buffer Settings")]
    public float bufferDuration = 5f;
    public int maxFrames => Mathf.CeilToInt(bufferDuration / 0.033f); // ~150 frames at 30fps

    private readonly List<MotionFrame> _frames = new();
    public int TotalFramesCaptured { get; private set; }

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
    }

    /// <summary>
    /// Add a frame to the buffer. Evicts oldest frames beyond bufferDuration.
    /// </summary>
    public void AddFrame(MotionFrame frame)
    {
        _frames.Add(frame);
        TotalFramesCaptured++;

        // Evict old frames
        while (_frames.Count > maxFrames)
            _frames.RemoveAt(0);
    }

    /// <summary>
    /// Get the most recent N frames.
    /// </summary>
    public List<MotionFrame> GetRecentFrames(int count)
    {
        int start = Mathf.Max(0, _frames.Count - count);
        return _frames.GetRange(start, _frames.Count - start);
    }

    /// <summary>
    /// Get all frames currently in the buffer.
    /// </summary>
    public List<MotionFrame> GetAllFrames()
    {
        return new List<MotionFrame>(_frames);
    }

    /// <summary>
    /// Get frames from the last N seconds.
    /// </summary>
    public List<MotionFrame> GetFramesInWindow(float seconds)
    {
        if (_frames.Count == 0) return new List<MotionFrame>();

        float cutoffTime = _frames[_frames.Count - 1].timestamp - seconds;
        var result = new List<MotionFrame>();

        for (int i = _frames.Count - 1; i >= 0; i--)
        {
            if (_frames[i].timestamp >= cutoffTime)
                result.Insert(0, _frames[i]);
            else
                break;
        }

        return result;
    }

    /// <summary>
    /// Calculate the dominant motion pattern in the buffer.
    /// </summary>
    public MotionPattern AnalyzePattern()
    {
        if (_frames.Count < 3)
            return new MotionPattern { type = MotionType.Unknown };

        var recent = GetRecentFrames(Mathf.Min(30, _frames.Count));
        var pattern = new MotionPattern();

        // Calculate movement direction and magnitude
        Vector3 totalMovement = Vector3.zero;
        Vector3 totalHandMovement = Vector3.zero;
        float totalAngularChange = 0f;
        int directionChanges = 0;
        Vector3 prevDir = Vector3.zero;

        for (int i = 1; i < recent.Count; i++)
        {
            var prev = recent[i - 1];
            var curr = recent[i];

            Vector3 headDelta = curr.headPosition - prev.headPosition;
            totalMovement += headDelta;

            Vector3 handDelta = (curr.leftHandPosition + curr.rightHandPosition) -
                               (prev.leftHandPosition + prev.rightHandPosition);
            totalHandMovement += handDelta;

            // Detect direction changes (for loop/circle detection)
            if (i > 1 && prevDir.sqrMagnitude > 0.0001f)
            {
                Vector3 currDir = headDelta.normalized;
                float dot = Vector3.Dot(prevDir, currDir);
                totalAngularChange += Mathf.Acos(Mathf.Clamp(dot, -1f, 1f));

                if (dot < -0.3f)
                    directionChanges++;
            }
            prevDir = headDelta;
        }

        float invCount = 1f / recent.Count;
        pattern.avgMovementDirection = totalMovement.normalized;
        pattern.avgMovementSpeed = totalMovement.magnitude * invCount;
        pattern.avgHandSpeed = totalHandMovement.magnitude * invCount;
        pattern.totalAngularChange = totalAngularChange;
        pattern.directionChangeCount = directionChanges;

        // Detect if on branch
        int branchFrames = 0;
        foreach (var f in recent)
        {
            if (f.isOnBranch) branchFrames++;
        }
        pattern.branchRatio = branchFrames * invCount;

        // Classify pattern
        if (pattern.branchRatio > 0.3f)
        {
            if (pattern.avgMovementSpeed > 2f)
                pattern.type = MotionType.BranchSwing;
            else
                pattern.type = MotionType.BranchGrab;
        }
        else if (pattern.directionChangeCount > 5)
        {
            pattern.type = MotionType.CircleOrLoop;
        }
        else if (pattern.avgMovementSpeed > 5f)
        {
            pattern.type = MotionType.Sprint;
        }
        else if (pattern.avgMovementSpeed > 1.5f)
        {
            pattern.type = MotionType.Walk;
        }
        else if (pattern.avgHandSpeed > 3f && pattern.avgMovementSpeed < 1f)
        {
            pattern.type = MotionType.Flail; // Hands moving fast, body not
        }
        else if (pattern.avgMovementSpeed < 0.2f)
        {
            pattern.type = MotionType.Still;
        }
        else
        {
            pattern.type = MotionType.Misc;
        }

        return pattern;
    }

    /// <summary>
    /// Get the velocity profile as a time series (for animation generation).
    /// </summary>
    public VelocityProfile GetVelocityProfile()
    {
        var profile = new VelocityProfile();
        if (_frames.Count < 2) return profile;

        profile.headSpeeds = new float[_frames.Count];
        profile.leftHandSpeeds = new float[_frames.Count];
        profile.rightHandSpeeds = new float[_frames.Count];
        profile.timestamps = new float[_frames.Count];

        for (int i = 0; i < _frames.Count; i++)
        {
            profile.headSpeeds[i] = _frames[i].headVelocity.magnitude;
            profile.leftHandSpeeds[i] = _frames[i].leftHandVelocity.magnitude;
            profile.rightHandSpeeds[i] = _frames[i].rightHandVelocity.magnitude;
            profile.timestamps[i] = _frames[i].timestamp;
        }

        return profile;
    }

    /// <summary>
    /// Clear the buffer.
    /// </summary>
    public void Clear()
    {
        _frames.Clear();
    }
}

/// <summary>
/// Classification of current motion pattern.
/// </summary>
public class MotionPattern
{
    public MotionType type;
    public Vector3 avgMovementDirection;
    public float avgMovementSpeed;
    public float avgHandSpeed;
    public float totalAngularChange;
    public int directionChangeCount;
    public float branchRatio;
}

public enum MotionType
{
    Unknown,
    Still,
    Walk,
    Sprint,
    BranchGrab,
    BranchSwing,
    CircleOrLoop,
    Flail,
    Jump,
    Fall,
    Misc
}

/// <summary>
/// Time series of velocity data for animation generation.
/// </summary>
[System.Serializable]
public class VelocityProfile
{
    public float[] headSpeeds;
    public float[] leftHandSpeeds;
    public float[] rightHandSpeeds;
    public float[] timestamps;
}
