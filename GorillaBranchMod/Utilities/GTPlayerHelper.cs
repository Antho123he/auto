using GorillaLocomotion;
using HarmonyLib;
using UnityEngine;
using System.Reflection;

namespace GorillaBranchMod.Utilities;

/// <summary>
/// Reflection-based helper to access GTPlayer fields that may not be publicized.
/// </summary>
public static class GTPlayerHelper
{
    private static System.Type _playerType;
    private static FieldInfo _headColliderField;
    private static FieldInfo _leftHandFollowerField;
    private static FieldInfo _rightHandFollowerField;
    private static FieldInfo _leftHandTransformField;
    private static FieldInfo _rightHandTransformField;
    private static PropertyInfo _instanceProp;

    public static void Init()
    {
        _playerType = typeof(GTPlayer);
        _instanceProp = _playerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        _headColliderField = _playerType.GetField("headCollider", BindingFlags.Public | BindingFlags.Instance);
        _leftHandFollowerField = _playerType.GetField("leftHandFollower", BindingFlags.Public | BindingFlags.Instance);
        _rightHandFollowerField = _playerType.GetField("rightHandFollower", BindingFlags.Public | BindingFlags.Instance);
        _leftHandTransformField = _playerType.GetField("leftHandTransform", BindingFlags.Public | BindingFlags.Instance);
        _rightHandTransformField = _playerType.GetField("rightHandTransform", BindingFlags.Public | BindingFlags.Instance);
    }

    public static GTPlayer GetInstance()
    {
        if (_instanceProp == null) Init();
        return _instanceProp?.GetValue(null) as GTPlayer;
    }

    public static SphereCollider GetHeadCollider(GTPlayer player)
    {
        if (_headColliderField == null) Init();
        return _headColliderField?.GetValue(player) as SphereCollider;
    }

    public static Transform GetLeftHandFollower(GTPlayer player)
    {
        if (_leftHandFollowerField == null) Init();
        return _leftHandFollowerField?.GetValue(player) as Transform;
    }

    public static Transform GetRightHandFollower(GTPlayer player)
    {
        if (_rightHandFollowerField == null) Init();
        return _rightHandFollowerField?.GetValue(player) as Transform;
    }

    public static Transform GetLeftHandTransform(GTPlayer player)
    {
        if (_leftHandTransformField == null) Init();
        return _leftHandTransformField?.GetValue(player) as Transform;
    }

    public static Transform GetRightHandTransform(GTPlayer player)
    {
        if (_rightHandTransformField == null) Init();
        return _rightHandTransformField?.GetValue(player) as Transform;
    }
}
