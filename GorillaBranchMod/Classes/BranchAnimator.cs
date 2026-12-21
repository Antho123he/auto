using GorillaLocomotion;
using UnityEngine;

namespace GorillaBranchMod.Classes;

public class BranchAnimator : MonoBehaviour
{
    private static BranchAnimator _instance;
    public static BranchAnimator Instance => _instance;

    public float armStretchSpeed = 8f;
    public float armRetractSpeed = 6f;
    public float handClampDistance = 0.1f;
    public AnimationCurve grabEaseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    public bool enableArmStretch = true;
    public float maxArmStretch = 1.8f;
    public float stretchRecoverySpeed = 4f;

    private BranchHandler _branchHandler;
    private GTPlayer _gtPlayer;
    private Transform _headTransform;
    private Transform _leftHandTransform;
    private Transform _rightHandTransform;

    private Vector3 _leftHandRestPos;
    private Vector3 _rightHandRestPos;
    private float _leftGrabProgress;
    private float _rightGrabProgress;
    private bool _leftWasGrabbing;
    private bool _rightWasGrabbing;

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
    }

    private void Start()
    {
        _branchHandler = BranchHandler.Instance;
        _gtPlayer = Utilities.GTPlayerHelper.GetInstance();
        if (_gtPlayer != null)
        {
            _headTransform = Utilities.GTPlayerHelper.GetHeadCollider(_gtPlayer)?.transform;
            _leftHandTransform = Utilities.GTPlayerHelper.GetLeftHandFollower(_gtPlayer);
            _rightHandTransform = Utilities.GTPlayerHelper.GetRightHandFollower(_gtPlayer);

            _leftHandRestPos = _leftHandTransform != null ? _leftHandTransform.localPosition : Vector3.zero;
            _rightHandRestPos = _rightHandTransform != null ? _rightHandTransform.localPosition : Vector3.zero;
        }
    }

    private void LateUpdate()
    {
        if (_gtPlayer == null || _branchHandler == null || _headTransform == null) return;

        var grabState = _branchHandler.GetGrabState();
        UpdateGrabProgress(ref _leftGrabProgress, grabState.LeftHandGrabbing, ref _leftWasGrabbing);
        UpdateGrabProgress(ref _rightGrabProgress, grabState.RightHandGrabbing, ref _rightWasGrabbing);

        if (grabState.IsGrabbing)
            ApplyBranchIK(grabState);
        else
            ResetArmIK();
    }

    private void UpdateGrabProgress(ref float progress, bool isGrabbing, ref bool wasGrabbing)
    {
        if (isGrabbing && !wasGrabbing)
            progress = Mathf.MoveTowards(progress, 1f, Time.deltaTime * armStretchSpeed);
        else if (!isGrabbing && wasGrabbing)
            progress = Mathf.MoveTowards(progress, 0f, Time.deltaTime * armRetractSpeed);
        else if (isGrabbing)
            progress = 1f;
        else
            progress = 0f;
        wasGrabbing = isGrabbing;
    }

    private void ApplyBranchIK(BranchGrabState state)
    {
        if (state.LeftHandGrabbing && _leftHandTransform != null)
            ApplyHandIK(_leftHandTransform, state.LeftHandTarget, _leftGrabProgress);

        if (state.RightHandGrabbing && _rightHandTransform != null)
            ApplyHandIK(_rightHandTransform, state.RightHandTarget, _rightGrabProgress);

        if (enableArmStretch)
            ApplyArmStretch(state);
    }

    private void ApplyHandIK(Transform handTransform, Vector3 target, float progress)
    {
        var handPos = handTransform.position;
        float distance = Vector3.Distance(handPos, target);
        float easedProgress = grabEaseCurve.Evaluate(progress);

        if (distance > handClampDistance)
            handTransform.position = Vector3.Lerp(handPos, target, easedProgress * 0.3f);

        if (progress > 0.1f && _headTransform != null)
        {
            var direction = (target - handPos).normalized;
            var targetRotation = Quaternion.LookRotation(direction, _headTransform.up);
            handTransform.rotation = Quaternion.Slerp(handTransform.rotation, targetRotation, easedProgress * 0.5f);
        }
    }

    private void ApplyArmStretch(BranchGrabState state)
    {
        if (_headTransform == null) return;

        var headPos = _headTransform.position;
        float stretchAmount = 0f;
        if (state.LeftHandGrabbing || state.RightHandGrabbing)
        {
            float distToGrab = Vector3.Distance(headPos, state.GrabPoint);
            stretchAmount = Mathf.Clamp01((distToGrab - _branchHandler.armLength) / (maxArmStretch - _branchHandler.armLength));
        }

        if (stretchAmount > 0.01f)
        {
            StretchArm(_leftHandTransform, stretchAmount);
            StretchArm(_rightHandTransform, stretchAmount);
        }
        else
        {
            RecoverArmStretch(_leftHandTransform);
            RecoverArmStretch(_rightHandTransform);
        }
    }

    private void StretchArm(Transform handTransform, float amount)
    {
        if (handTransform == null) return;
        var s = handTransform.localScale;
        s.z = Mathf.Lerp(s.z, 1f + amount * 0.3f, Time.deltaTime * stretchRecoverySpeed);
        handTransform.localScale = s;
    }

    private void RecoverArmStretch(Transform handTransform)
    {
        if (handTransform == null) return;
        var s = handTransform.localScale;
        s.z = Mathf.Lerp(s.z, 1f, Time.deltaTime * stretchRecoverySpeed);
        handTransform.localScale = s;
    }

    private void ResetArmIK()
    {
        if (_leftHandTransform != null)
            _leftHandTransform.localPosition = Vector3.Lerp(_leftHandTransform.localPosition, _leftHandRestPos, Time.deltaTime * armRetractSpeed);
        if (_rightHandTransform != null)
            _rightHandTransform.localPosition = Vector3.Lerp(_rightHandTransform.localPosition, _rightHandRestPos, Time.deltaTime * armRetractSpeed);
    }

    public string GetDebugInfo()
    {
        return $"Left: {_leftGrabProgress:F2} | Right: {_rightGrabProgress:F2} | Stretch: {(enableArmStretch ? "ON" : "OFF")}";
    }
}
