using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace GorillaBranchMod.Classes;

/// <summary>
/// Detects when the player is performing a motion that has no matching animation.
/// Compares live motion buffer against the animation library in real-time.
/// When a gap is found, triggers AnimationGenerator to create a new clip.
/// </summary>
public class GapDetector : MonoBehaviour
{
    private static GapDetector _instance;
    public static GapDetector Instance => _instance;

    [Header("Detection Settings")]
    public float similarityThreshold = 0.6f;
    public float gapConfirmTime = 1.0f;
    public int analysisWindowSize = 30;
    public float analysisInterval = 0.5f;

    [Header("State")]
    public bool gapDetected;
    public float gapDuration;
    public string bestMatchingClip;
    public float bestSimilarity;
    public MotionType currentMotionType;

    private MotionBuffer _buffer;
    private AnimationGenerator _generator;
    private float _nextAnalysisTime;
    private float _gapStartTime;
    private bool _wasGap;

    // Cached clip features for fast comparison
    private List<ClipFeatures> _clipFeatures = new();

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
    }

    private void Start()
    {
        _buffer = MotionBuffer.Instance;
        _generator = AnimationGenerator.Instance;

        if (_generator != null)
            RebuildClipFeatures();
    }

    private void Update()
    {
        if (Time.time < _nextAnalysisTime) return;
        _nextAnalysisTime = Time.time + analysisInterval;

        if (_buffer == null || _buffer.TotalFramesCaptured < analysisWindowSize)
            return;

        AnalyzeCurrentMotion();
    }

    /// <summary>
    /// Analyze current motion against all known clips.
    /// </summary>
    private void AnalyzeCurrentMotion()
    {
        // Get the current motion window from the buffer
        var window = _buffer.GetRecentFrames(analysisWindowSize);
        if (window.Count < 10) return;

        // Extract features from current motion
        var currentFeatures = ExtractWindowFeatures(window);

        // Get the motion pattern
        var pattern = _buffer.AnalyzePattern();
        currentMotionType = pattern.type;

        // Compare against all known clips
        float bestScore = 0f;
        string bestName = "none";

        foreach (var clipFeature in _clipFeatures)
        {
            float score = CompareFeatures(currentFeatures, clipFeature);
            if (score > bestScore)
            {
                bestScore = score;
                bestName = clipFeature.clipName;
            }
        }

        bestSimilarity = bestScore;
        bestMatchingClip = bestName;

        // Determine if we have a gap
        bool currentGap = bestScore < similarityThreshold;

        if (currentGap)
        {
            if (!_wasGap)
            {
                _gapStartTime = Time.time;
                gapDetected = false;
            }

            gapDuration = Time.time - _gapStartTime;

            if (gapDuration >= gapConfirmTime)
            {
                gapDetected = true;
                OnGapConfirmed(currentFeatures, pattern);
            }
        }
        else
        {
            gapDetected = false;
            gapDuration = 0f;
        }

        _wasGap = currentGap;
    }

    /// <summary>
    /// Called when a gap is confirmed (no matching animation found for enough time).
    /// Triggers animation generation.
    /// </summary>
    private void OnGapConfirmed(WindowFeatures currentFeatures, MotionPattern pattern)
    {
        Plugin.LogStatic($"GAP DETECTED! Type: {pattern.type} | Best match: {bestMatchingClip} ({bestSimilarity:F2})");

        // Stop current recording in capture service
        var capture = MotionCaptureService.Instance;
        if (capture != null && capture.isRecording)
        {
            var clip = capture.StopRecording();
            if (clip != null && _generator != null)
            {
                // Generate animation from the gap motion
                string clipName = $"gap_{pattern.type}_{System.DateTime.Now:HHmmss}";
                var generated = _generator.GenerateFromFrames(
                    new List<MotionFrame>(clip.frames), clipName);

                if (generated != null)
                {
                    Plugin.LogStatic($"New animation generated: {generated.name} ({generated.motionType})");
                    RebuildClipFeatures();

                    // Restart recording for the next gap
                    capture.StartRecording();
                }
            }
        }
    }

    /// <summary>
    /// Extract comparable features from a window of frames.
    /// </summary>
    private WindowFeatures ExtractWindowFeatures(List<MotionFrame> window)
    {
        var features = new WindowFeatures();

        if (window.Count == 0) return features;

        Vector3 totalHeadDisp = Vector3.zero;
        Vector3 totalLeftHandDisp = Vector3.zero;
        Vector3 totalRightHandDisp = Vector3.zero;
        float totalSpeed = 0f;
        float maxSpeed = 0f;
        int branchFrames = 0;
        int grabFrames = 0;

        Vector3 prevHeadPos = window[0].headPosition;
        Vector3 prevLeftHand = window[0].leftHandPosition;
        Vector3 prevRightHand = window[0].rightHandPosition;

        for (int i = 1; i < window.Count; i++)
        {
            var f = window[i];

            Vector3 headDisp = f.headPosition - prevHeadPos;
            totalHeadDisp += headDisp;

            Vector3 leftDisp = f.leftHandPosition - prevLeftHand;
            totalLeftHandDisp += leftDisp;

            Vector3 rightDisp = f.rightHandPosition - prevRightHand;
            totalRightHandDisp += rightDisp;

            float spd = f.playerVelocity.magnitude;
            totalSpeed += spd;
            if (spd > maxSpeed) maxSpeed = spd;

            if (f.isOnBranch) branchFrames++;
            if (f.leftHandGrabbing || f.rightHandGrabbing) grabFrames++;

            prevHeadPos = f.headPosition;
            prevLeftHand = f.leftHandPosition;
            prevRightHand = f.rightHandPosition;
        }

        float invCount = 1f / window.Count;

        features.headDisplacement = totalHeadDisp;
        features.leftHandDisplacement = totalLeftHandDisp;
        features.rightHandDisplacement = totalRightHandDisp;
        features.avgSpeed = totalSpeed * invCount;
        features.maxSpeed = maxSpeed;
        features.branchRatio = branchFrames * invCount;
        features.grabRatio = grabFrames * invCount;

        // Head direction distribution
        features.headDirection = totalHeadDisp.normalized;
        features.dominantHand = totalLeftHandDisp.magnitude > totalRightHandDisp.magnitude ? "left" : "right";

        return features;
    }

    /// <summary>
    /// Compare two sets of features using weighted cosine similarity + magnitude comparison.
    /// Returns 0-1 similarity score.
    /// </summary>
    private float CompareFeatures(WindowFeatures a, ClipFeatures b)
    {
        float score = 0f;

        // Direction similarity (cosine of head displacement)
        if (a.headDisplacement.sqrMagnitude > 0.01f && b.avgHeadDirection.sqrMagnitude > 0.01f)
        {
            float cosSim = Vector3.Dot(a.headDisplacement.normalized, b.avgHeadDirection.normalized);
            score += cosSim * 0.3f; // 30% weight
        }

        // Speed similarity
        float speedRatio = Mathf.Min(a.avgSpeed, b.avgSpeed) / Mathf.Max(a.avgSpeed, b.avgSpeed, 0.01f);
        score += speedRatio * 0.25f; // 25% weight

        // Branch ratio similarity
        float branchDiff = Mathf.Abs(a.branchRatio - b.branchRatio);
        score += (1f - branchDiff) * 0.25f; // 25% weight

        // Grab ratio similarity
        float grabDiff = Mathf.Abs(a.grabRatio - b.grabRatio);
        score += (1f - grabDiff) * 0.2f; // 20% weight

        return Mathf.Clamp01(score);
    }

    /// <summary>
    /// Rebuild the clip feature cache from the animation generator's library.
    /// </summary>
    public void RebuildClipFeatures()
    {
        _clipFeatures.Clear();

        if (_generator == null) return;

        var clips = _generator.generatedClips;
        if (clips == null) return;

        foreach (var clip in clips)
        {
            var features = new ClipFeatures
            {
                clipName = clip.name,
                avgSpeed = clip.avgSpeed,
                maxSpeed = clip.maxSpeed,
                branchRatio = clip.branchRatio,
                motionType = clip.motionType
            };

            // Calculate average head direction from keyframes
            if (clip.keyframes != null && clip.keyframes.Length > 1)
            {
                Vector3 totalDisp = Vector3.zero;
                for (int i = 1; i < clip.keyframes.Length; i++)
                    totalDisp += clip.keyframes[i].headPosition - clip.keyframes[i - 1].headPosition;
                features.avgHeadDirection = totalDisp.normalized;
            }

            _clipFeatures.Add(features);
        }

        Plugin.LogStatic($"Clip feature cache rebuilt: {_clipFeatures.Count} clips indexed.");
    }

    /// <summary>
    /// Get current detection status for debugging.
    /// </summary>
    public string GetStatus()
    {
        return $"Gap: {gapDetected} | Duration: {gapDuration:F1}s | " +
               $"Best: {bestMatchingClip} ({bestSimilarity:F2}) | " +
               $"Type: {currentMotionType} | Clips indexed: {_clipFeatures.Count}";
    }
}

[System.Serializable]
public class WindowFeatures
{
    public Vector3 headDisplacement;
    public Vector3 leftHandDisplacement;
    public Vector3 rightHandDisplacement;
    public Vector3 headDirection;
    public float avgSpeed;
    public float maxSpeed;
    public float branchRatio;
    public float grabRatio;
    public string dominantHand;
}

[System.Serializable]
public class ClipFeatures
{
    public string clipName;
    public Vector3 avgHeadDirection;
    public float avgSpeed;
    public float maxSpeed;
    public float branchRatio;
    public float grabRatio;
    public string motionType;
}
