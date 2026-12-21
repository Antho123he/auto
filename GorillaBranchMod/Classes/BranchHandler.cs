using GorillaLocomotion;
using UnityEngine;
using System.Reflection;

namespace GorillaBranchMod.Classes;

public class BranchHandler : MonoBehaviour
{
    private static BranchHandler _instance;
    public static BranchHandler Instance => _instance;

    public float branchGrabRadius = 0.3f;
    public float branchReachDistance = 2.5f;
    public LayerMask branchLayerMask = ~0;

    [Header("Grab Validation")]
    // Minimum grip axis value (0-1) required before a grab attempt is registered
    public float gripThreshold = 0.5f;
    // How many consecutive FixedUpdate frames the hand must stay in contact before locking the grab
    public int grabConfirmFrames = 3;
    // Downward raycast length used to decide if the player is on the ground
    public float groundCheckDistance = 0.35f;

    public bool isGrabbingBranch;
    public bool isOnBranch;
    public Vector3 grabPoint;
    public Vector3 grabNormal;

    public float pendulumLength = 1.5f;
    public float pendulumDamping = 0.98f;
    public float pendulumGravity = 9.8f;
    private Vector2 _pendulumAngle;
    private Vector2 _pendulumVelocity;

    public float armLength = 2.5f;
    public Vector3 leftHandTarget;
    public Vector3 rightHandTarget;
    public bool leftHandGrabbing;
    public bool rightHandGrabbing;

    // Confirmation-frame counters — incremented each frame the candidate contact holds
    private int _leftConfirmCount;
    private int _rightConfirmCount;
    // The contact point recorded during the confirmation window
    private Vector3 _leftCandidatePoint;
    private Vector3 _rightCandidatePoint;

    private GTPlayer _gtPlayer;
    private Rigidbody _playerRb;
    private Transform _headTransform;
    private Transform _leftHandTransform;
    private Transform _rightHandTransform;
    private Vector3 _lastHeadPos;
    private Vector3 _launchVelocity;

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
    }

    private void Start()
    {
        _gtPlayer = Utilities.GTPlayerHelper.GetInstance();
        if (_gtPlayer != null)
        {
            _playerRb = _gtPlayer.GetComponent<Rigidbody>();
            _headTransform = Utilities.GTPlayerHelper.GetHeadCollider(_gtPlayer)?.transform;
            _leftHandTransform = Utilities.GTPlayerHelper.GetLeftHandFollower(_gtPlayer);
            _rightHandTransform = Utilities.GTPlayerHelper.GetRightHandFollower(_gtPlayer);
        }
    }

    private void FixedUpdate()
    {
        if (_gtPlayer == null || _headTransform == null) return;
        UpdateBranchDetection();
        UpdatePendulumPhysics();
        UpdateArmIK();
    }

    private void UpdateBranchDetection()
    {
        var headPos = _headTransform.position;
        var leftHand  = _leftHandTransform  != null ? _leftHandTransform.position  : headPos;
        var rightHand = _rightHandTransform != null ? _rightHandTransform.position : headPos;

        // ── GROUND GATE ──────────────────────────────────────────────────────
        // If the player is airborne, cancel any pending confirmation and bail.
        // We never start a new branch grab while in the air.
        if (!IsGrounded(headPos))
        {
            _leftConfirmCount  = 0;
            _rightConfirmCount = 0;

            // If we somehow end up here while grabbing (e.g. jumped off a platform
            // at the exact frame a grab was confirmed) release cleanly.
            if (isGrabbingBranch) ReleaseBranch();

            _lastHeadPos = headPos;
            return;
        }

        if (!isGrabbingBranch)
        {
            // Read grip axes for this frame ─ fed from MotionCaptureService
            float leftGrip  = GetControllerGrip(true);
            float rightGrip = GetControllerGrip(false);

            // Left hand confirmation
            if (leftGrip >= gripThreshold && CheckHandGrab(leftHand, out var leftHit))
            {
                _leftCandidatePoint = leftHit;
                _leftConfirmCount++;
                if (_leftConfirmCount >= grabConfirmFrames)
                {
                    _leftConfirmCount  = 0;
                    _rightConfirmCount = 0;
                    StartBranchGrab(_leftCandidatePoint, true);
                }
            }
            else
            {
                _leftConfirmCount = 0;
            }

            // Right hand confirmation (only if left didn't just lock)
            if (!isGrabbingBranch)
            {
                if (rightGrip >= gripThreshold && CheckHandGrab(rightHand, out var rightHit))
                {
                    _rightCandidatePoint = rightHit;
                    _rightConfirmCount++;
                    if (_rightConfirmCount >= grabConfirmFrames)
                    {
                        _leftConfirmCount  = 0;
                        _rightConfirmCount = 0;
                        StartBranchGrab(_rightCandidatePoint, false);
                    }
                }
                else
                {
                    _rightConfirmCount = 0;
                }
            }
        }

        if (isGrabbingBranch)
        {
            float distToGrab = Vector3.Distance(headPos, grabPoint);
            if (distToGrab > branchReachDistance * 1.5f)
                ReleaseBranch();
        }

        _lastHeadPos = headPos;
    }

    /// <summary>
    /// Returns true when the player has solid ground within groundCheckDistance.
    /// Uses a downward sphere-cast from the base of the head collider.
    /// </summary>
    private bool IsGrounded(Vector3 headPos)
    {
        // Cast from slightly below the head centre downward
        var origin = headPos + Vector3.down * 0.1f;
        return Physics.SphereCast(origin, 0.15f, Vector3.down, out _, groundCheckDistance, branchLayerMask);
    }

    /// <summary>
    /// Read the grip axis for the given hand from XR input.
    /// Returns 0 if the device isn't available.
    /// </summary>
    private float GetControllerGrip(bool isLeft)
    {
        var capture = MotionCaptureService.Instance;
        if (capture == null) return 0f;
        var frames = capture.GetRecentFrames(1);
        if (frames == null || frames.Count == 0) return 0f;
        return isLeft ? frames[0].leftGripStrength : frames[0].rightGripStrength;
    }

    /// <summary>
    /// Sphere-cast the hand position to find a branch contact point.
    /// Returns true and fills <paramref name="hitPoint"/> on success.
    /// </summary>
    private bool CheckHandGrab(Vector3 handPos, out Vector3 hitPoint)
    {
        hitPoint = handPos;
        if (Physics.SphereCast(handPos, branchGrabRadius, Vector3.down, out var hit, branchReachDistance, branchLayerMask))
        {
            if (IsBranchObject(hit.collider))
            {
                hitPoint = hit.point;
                return true;
            }
        }
        return false;
    }

    public bool IsBranchObject(Collider col)
    {
        // ── Name-based check on the collider itself ───────────────────────────
        string colName = col.name.ToLower();
        if (colName.Contains("branch") || colName.Contains("log") || colName.Contains("vine"))
            return true;

        // ── Walk up the hierarchy looking for branch-like parents ─────────────
        var t = col.transform.parent; // start at parent, not the collider itself
        while (t != null)
        {
            string tName = t.name.ToLower();
            if (tName.Contains("branch") || tName.Contains("log") || tName.Contains("vine"))
                return true;
            t = t.parent;
        }

        // NOTE: The old catch-all "any static collider" fallback has been removed.
        // That was the root cause of floors, walls, and random geometry being
        // treated as grabbable branches.
        return false;
    }

    private void StartBranchGrab(Vector3 handPos, bool isLeft)
    {
        isGrabbingBranch = true;
        isOnBranch = true;
        grabPoint = handPos;

        if (isLeft) leftHandGrabbing = true;
        else rightHandGrabbing = true;

        var headPos = _headTransform.position;
        var offset = headPos - grabPoint;
        _pendulumAngle = new Vector2(
            Mathf.Atan2(offset.x, offset.z),
            Mathf.Atan2(offset.y, Mathf.Sqrt(offset.x * offset.x + offset.z * offset.z))
        );
        _pendulumVelocity = Vector2.zero;

        if (_playerRb != null)
            _launchVelocity = _playerRb.linearVelocity;
    }

    public void ReleaseBranch()
    {
        if (!isGrabbingBranch) return;
        isGrabbingBranch = false;
        isOnBranch = false;
        leftHandGrabbing = false;
        rightHandGrabbing = false;

        if (_playerRb != null)
        {
            var launchDir = new Vector3(
                Mathf.Sin(_pendulumAngle.x) * Mathf.Cos(_pendulumAngle.y),
                Mathf.Sin(_pendulumAngle.y),
                Mathf.Cos(_pendulumAngle.x) * Mathf.Cos(_pendulumAngle.y)
            );
            _playerRb.linearVelocity = launchDir * _pendulumVelocity.magnitude * 2f;
        }
    }

    private void UpdatePendulumPhysics()
    {
        if (!isGrabbingBranch) return;

        var headPos = _headTransform.position;
        var offset = headPos - grabPoint;

        float currentAngleY = Mathf.Atan2(offset.y, Mathf.Sqrt(offset.x * offset.x + offset.z * offset.z));

        float gravityForce = -pendulumGravity / pendulumLength * Mathf.Sin(currentAngleY);
        _pendulumVelocity.y += gravityForce * Time.fixedDeltaTime;
        _pendulumVelocity.y *= pendulumDamping;

        _pendulumAngle.x = Mathf.Atan2(offset.x, offset.z);
        _pendulumAngle.y += _pendulumVelocity.y * Time.fixedDeltaTime;

        float targetX = grabPoint.x + pendulumLength * Mathf.Sin(_pendulumAngle.x) * Mathf.Cos(_pendulumAngle.y);
        float targetY = grabPoint.y + pendulumLength * Mathf.Sin(_pendulumAngle.y);
        float targetZ = grabPoint.z + pendulumLength * Mathf.Cos(_pendulumAngle.x) * Mathf.Cos(_pendulumAngle.y);

        var targetPos = new Vector3(targetX, targetY, targetZ);

        if (_playerRb != null)
        {
            var moveDir = (targetPos - headPos) * 5f;
            _playerRb.linearVelocity = Vector3.Lerp(_playerRb.linearVelocity, moveDir, Time.fixedDeltaTime * 3f);
        }
    }

    private void UpdateArmIK()
    {
        if (!isGrabbingBranch || _headTransform == null) return;

        var headPos = _headTransform.position;
        var headForward = _headTransform.forward;
        var headRight = _headTransform.right;

        leftHandTarget = leftHandGrabbing ? grabPoint : headPos + headForward * 0.5f - headRight * 0.4f - Vector3.up * 0.3f;
        rightHandTarget = rightHandGrabbing ? grabPoint : headPos + headForward * 0.5f + headRight * 0.4f - Vector3.up * 0.3f;
    }

    public BranchGrabState GetGrabState()
    {
        return new BranchGrabState
        {
            IsGrabbing = isGrabbingBranch,
            IsOnBranch = isOnBranch,
            GrabPoint = grabPoint,
            GrabNormal = grabNormal,
            LeftHandGrabbing = leftHandGrabbing,
            RightHandGrabbing = rightHandGrabbing,
            LeftHandTarget = leftHandTarget,
            RightHandTarget = rightHandTarget,
            PendulumAngle = _pendulumAngle,
            PendulumVelocity = _pendulumVelocity
        };
    }
}

public struct BranchGrabState
{
    public bool IsGrabbing;
    public bool IsOnBranch;
    public Vector3 GrabPoint;
    public Vector3 GrabNormal;
    public bool LeftHandGrabbing;
    public bool RightHandGrabbing;
    public Vector3 LeftHandTarget;
    public Vector3 RightHandTarget;
    public Vector2 PendulumAngle;
    public Vector2 PendulumVelocity;
}
