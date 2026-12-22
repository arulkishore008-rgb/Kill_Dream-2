using UnityEngine;

public enum KDItemGripType
{
    None = 0,
    Throwable = 1,
    Taser = 2,
    Knife = 3,
    Custom = 4
}

[DisallowMultipleComponent]
public class KDItemGripProfile : MonoBehaviour
{
    [Header("Hand Pose")]
    public KDItemGripType gripType = KDItemGripType.Throwable;
    public int customPoseIndex;
    public string equipTrigger;
    public string throwTrigger = "ThrowItem";

    [Header("Right Hand Item Placement")]
    public Vector3 localPosition;
    public Vector3 localRotation;
    public Vector3 localScale = Vector3.one;

    [Header("Optional Left Hand Support")]
    public bool useLeftHandSupport;
    public string leftGripMarker = "KD_LeftWrist";

    public int ResolvePoseId()
    {
        return gripType == KDItemGripType.Custom ? customPoseIndex : (int)gripType;
    }

    [ContextMenu("Capture Current Transform As Grip")]
    public void CaptureCurrentTransformAsGrip()
    {
        localPosition = transform.localPosition;
        localRotation = transform.localEulerAngles;
        localScale = transform.localScale;
    }
}