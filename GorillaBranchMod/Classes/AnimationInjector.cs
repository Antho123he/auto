using UnityEngine;
using System.Collections.Generic;

namespace GorillaBranchMod.Classes;

/// <summary>
/// Applies generated animation clips to a bot avatar that mirrors the player's movement style.
/// The bot avatar is a simple representation (spheres for head, cylinders for arms)
/// that plays back generated animations in real-time or on-demand.
/// </summary>
public class AnimationInjector : MonoBehaviour
{
    private static AnimationInjector _instance;
    public static AnimationInjector Instance => _instance;

    [Header("Bot Avatar")]
    public bool botActive;
    public GameObject botAvatar;
    public Transform botHead;
    public Transform botLeftArm;
    public Transform botRightArm;
    public Transform botLeftHand;
    public Transform botRightHand;

    [Header("Playback")]
    public GeneratedAnimationClip currentClip;
    public bool isPlaying;
    public float playbackSpeed = 1f;
    public float playbackTime;
    public bool loop;

    [Header("Bot Visual Settings")]
    public Color botColor = new(0.8f, 0.4f, 0.1f, 1f);
    public float botScale = 0.3f;
    public float armLength = 0.6f;

    private AnimationGenerator _generator;
    private Queue<GeneratedAnimationClip> _playbackQueue = new();

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
    }

    private void Start()
    {
        _generator = AnimationGenerator.Instance;
    }

    /// <summary>
    /// Create the bot avatar GameObject with visual representation.
    /// </summary>
    public void CreateBotAvatar()
    {
        if (botAvatar != null) Destroy(botAvatar);

        botAvatar = new GameObject("BranchBot");
        botAvatar.transform.SetParent(transform);
        botAvatar.transform.localPosition = Vector3.zero;

        // Head (sphere)
        botHead = CreateLimb("BotHead", botAvatar.transform, Vector3.up * 1.5f, botScale * 2f, botColor);

        // Left arm
        var leftShoulder = CreateLimb("LeftShoulder", botAvatar.transform, Vector3.up * 1.2f + Vector3.left * 0.3f, botScale * 0.5f, botColor);
        botLeftArm = CreateBoneBetween("BotLeftArm", leftShoulder, botHead, armLength, botColor * 0.8f);
        botLeftHand = CreateLimb("BotLeftHand", botLeftArm, Vector3.zero, botScale, botColor * 1.2f);

        // Right arm
        var rightShoulder = CreateLimb("RightShoulder", botAvatar.transform, Vector3.up * 1.2f + Vector3.right * 0.3f, botScale * 0.5f, botColor);
        botRightArm = CreateBoneBetween("BotRightArm", rightShoulder, botHead, armLength, botColor * 0.8f);
        botRightHand = CreateLimb("BotRightHand", botRightArm, Vector3.zero, botScale, botColor * 1.2f);

        botActive = true;
        Plugin.LogStatic("Bot avatar created.");
    }

    private Transform CreateLimb(string name, Transform parent, Vector3 localPos, float size, Color color)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        obj.name = name;
        obj.transform.SetParent(parent);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = Vector3.one * size;

        var renderer = obj.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material = new Material(Shader.Find("GorillaTag/Unlit"));
            renderer.material.color = color;
        }

        // Remove collider to avoid physics interaction
        var collider = obj.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        return obj.transform;
    }

    private Transform CreateBoneBetween(string name, Transform a, Transform b, float length, Color color)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.name = name;
        obj.transform.SetParent(a);
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localScale = new Vector3(0.05f, length * 0.5f, 0.05f);

        var renderer = obj.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material = new Material(Shader.Find("GorillaTag/Unlit"));
            renderer.material.color = color;
        }

        var collider = obj.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        return obj.transform;
    }

    /// <summary>
    /// Play a specific generated animation clip on the bot.
    /// </summary>
    public void PlayClip(GeneratedAnimationClip clip)
    {
        if (clip == null || clip.keyframes == null || clip.keyframes.Length == 0) return;

        if (botAvatar == null) CreateBotAvatar();

        currentClip = clip;
        playbackTime = 0f;
        isPlaying = true;

        Plugin.LogStatic($"Bot playing: {clip.name} ({clip.motionType}, {clip.duration:F2}s)");
    }

    /// <summary>
    /// Queue a clip for playback after the current one finishes.
    /// </summary>
    public void QueueClip(GeneratedAnimationClip clip)
    {
        if (clip != null)
            _playbackQueue.Enqueue(clip);
    }

    /// <summary>
    /// Stop current playback.
    /// </summary>
    public void StopPlayback()
    {
        isPlaying = false;
        currentClip = null;
        playbackTime = 0f;
        _playbackQueue.Clear();
    }

    private void Update()
    {
        if (!isPlaying || currentClip == null || botAvatar == null) return;

        playbackTime += Time.deltaTime * playbackSpeed;

        // Find the current keyframe pair
        var keyframes = currentClip.keyframes;
        int frameIndex = FindKeyframeIndex(keyframes, playbackTime);

        if (frameIndex >= keyframes.Length - 1)
        {
            if (loop)
            {
                playbackTime = 0f;
                return;
            }
            else
            {
                // Check queue
                if (_playbackQueue.Count > 0)
                {
                    PlayClip(_playbackQueue.Dequeue());
                    return;
                }

                isPlaying = false;
                return;
            }
        }

        // Interpolate between keyframes
        var kfA = keyframes[frameIndex];
        var kfB = keyframes[frameIndex + 1];
        float t = (playbackTime - kfA.time) / Mathf.Max(kfB.time - kfA.time, 0.001f);
        t = Mathf.Clamp01(t);

        ApplyKeyframe(kfA, kfB, t);
    }

    /// <summary>
    /// Apply interpolated keyframe to bot avatar.
    /// </summary>
    private void ApplyKeyframe(GeneratedKeyframe a, GeneratedKeyframe b, float t)
    {
        // Head
        if (botHead != null)
        {
            botHead.localPosition = Vector3.Lerp(a.headPosition, b.headPosition, t);
            botHead.localRotation = Quaternion.Slerp(a.headRotation, b.headRotation, t);
        }

        // Left hand
        if (botLeftHand != null)
        {
            botLeftHand.localPosition = Vector3.Lerp(a.leftHandPosition, b.leftHandPosition, t);
            botLeftHand.localRotation = Quaternion.Slerp(a.leftHandRotation, b.leftHandRotation, t);
        }

        // Right hand
        if (botRightHand != null)
        {
            botRightHand.localPosition = Vector3.Lerp(a.rightHandPosition, b.rightHandPosition, t);
            botRightHand.localRotation = Quaternion.Slerp(a.rightHandRotation, b.rightHandRotation, t);
        }

        // Visual feedback: change color when on branch
        Color targetColor = (a.isOnBranch || b.isOnBranch) ?
            Color.Lerp(botColor, Color.green, t) : botColor;
        UpdateBotColor(targetColor);
    }

    private void UpdateBotColor(Color color)
    {
        if (botAvatar == null) return;
        var renderers = botAvatar.GetComponentsInChildren<Renderer>();
        foreach (var r in renderers)
        {
            if (r.material != null)
                r.material.color = color;
        }
    }

    private int FindKeyframeIndex(GeneratedKeyframe[] keyframes, float time)
    {
        for (int i = 0; i < keyframes.Length - 1; i++)
        {
            if (keyframes[i].time <= time && keyframes[i + 1].time > time)
                return i;
        }
        return keyframes.Length - 2;
    }

    /// <summary>
    /// Immediately snap bot to a specific keyframe position.
    /// </summary>
    public void SnapToKeyframe(GeneratedKeyframe kf)
    {
        if (botAvatar == null) CreateBotAvatar();

        if (botHead != null)
        {
            botHead.localPosition = kf.headPosition;
            botHead.localRotation = kf.headRotation;
        }
        if (botLeftHand != null)
        {
            botLeftHand.localPosition = kf.leftHandPosition;
            botLeftHand.localRotation = kf.leftHandRotation;
        }
        if (botRightHand != null)
        {
            botRightHand.localPosition = kf.rightHandPosition;
            botRightHand.localRotation = kf.rightHandRotation;
        }

        UpdateBotColor(kf.isOnBranch ? Color.green : botColor);
    }

    /// <summary>
    /// Toggle bot visibility.
    /// </summary>
    public void ToggleBot()
    {
        if (botAvatar == null)
        {
            CreateBotAvatar();
        }
        else
        {
            botAvatar.SetActive(!botAvatar.activeSelf);
            botActive = botAvatar.activeSelf;
        }
    }

    public string GetStatus()
    {
        if (!isPlaying) return "Idle";
        return $"Playing: {currentClip?.name} | {playbackTime:F1}s / {currentClip?.duration:F1}s | Speed: {playbackSpeed}x";
    }
}
