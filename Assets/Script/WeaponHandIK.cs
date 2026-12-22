using UnityEngine;
using UnityEngine.Animations.Rigging;

[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public class WeaponHandIK : MonoBehaviour
{
    public TwoBoneIKConstraint leftArmIK, rightArmIK;
    public Transform leftHandTarget, rightHandTarget;
    public Transform gunHolder;
    [Min(0.01f)] public float smgScale = 8f;
    [Min(0.1f)] public float blendSpeed = 8f;
    private Transform leftGrip, rightGrip;
    private Transform externalLeftGrip;
    private EquippableGun currentGun;
    [Range(0f, 1f)] public float fingerCurl = 0.9f;

    [Header("Right Hand Adjustment")]
    public Vector3 rightHandPositionOffset;
    public Vector3 rightHandRotationOffset;

    [Header("Left Hand Adjustment")]
    public Vector3 leftHandPositionOffset;
    public Vector3 leftHandRotationOffset;

    [Header("Dynamic Elbow Hints")]
    [Tooltip("Automatically positions left/right TwoBoneIK elbow hints from the live shoulder-to-hand midpoint so elbows bend naturally as the gun moves.")]
    public bool autoPositionElbowHints = true;
    [Tooltip("Offset in character space from left shoulder-to-wrist midpoint (negative X = outward left, negative Y = down, negative Z = back).")]
    public Vector3 leftElbowHintOffset = new Vector3(-0.45f, -0.35f, -0.15f);
    [Tooltip("Offset in character space from right shoulder-to-wrist midpoint (positive X = outward right, negative Y = down, negative Z = back).")]
    public Vector3 rightElbowHintOffset = new Vector3(0.40f, -0.35f, -0.15f);

    private readonly System.Collections.Generic.List<Finger> fingers = new System.Collections.Generic.List<Finger>();

    private sealed class Finger
    {
        public Transform joint;
        public Quaternion closed;
        public Quaternion animated;
        public TwoBoneIKConstraint arm;
        public bool applied;
    }

    private void CacheFingers(TwoBoneIKConstraint arm, bool right)
    {
        if (arm == null || arm.data.tip == null) return;
        foreach (Transform joint in arm.data.tip.GetComponentsInChildren<Transform>(true))
        {
            string name = joint.name.ToLowerInvariant();
            if (name.EndsWith("_end") || !name.Contains("_")) continue;
            bool index = name.StartsWith("index_");
            if (!index && !name.StartsWith("middle_") && !name.StartsWith("ring_") &&
                !name.StartsWith("pinky_") && !name.StartsWith("pinki_")) continue;
            float angle = right && index ? 28f : name.Contains("_1.") ? 56f : 66f;
            fingers.Add(new Finger
            {
                joint = joint,
                arm = arm,
                closed = joint.localRotation * Quaternion.AngleAxis(right ? -angle : angle, Vector3.forward)
            });
        }
    }

    public void SetExternalLeftGrip(Transform grip)
    {
        externalLeftGrip = grip;
    }

    private void RestoreFingerAnimation()
    {
        foreach (Finger finger in fingers)
        {
            if (!finger.applied) continue;
            finger.joint.localRotation = finger.animated;
            finger.applied = false;
        }
    }

    private void LateUpdate()
    {
        if (currentGun == null || fingerCurl <= 0f) return;
        foreach (Finger finger in fingers)
        {
            float weight = finger.arm.weight * fingerCurl;
            if (weight <= 0f) continue;
            finger.animated = finger.joint.localRotation;
            finger.joint.localRotation = Quaternion.Slerp(finger.animated, finger.closed, weight);
            finger.applied = true;
        }
    }

    // Called while instantiating a held item, before fpsmovement caches its hip pose.
    public Transform MountGun(EquippableGun gun, Transform heldItem, Transform originalHolder)
    {
        if (gunHolder == null || gun == null || heldItem == null || !isActiveAndEnabled)
            return originalHolder;
        Transform wrist = FindMarker(gun, "KD_RightWrist");
        if (wrist == null) return originalHolder;

        gunHolder.localPosition = Vector3.zero;
        gunHolder.localRotation = Quaternion.identity;
        heldItem.SetParent(gunHolder, false);
        heldItem.localRotation = Quaternion.identity;
        heldItem.localScale *= smgScale;
        heldItem.localPosition = Vector3.zero;
        heldItem.position += gunHolder.position - wrist.position;
        return gunHolder;
    }

    public void OnGunEquipped(EquippableGun gun)
    {
        currentGun = gun;
        rightGrip = FindMarker(gun, "KD_RightWrist");
        leftGrip = FindMarker(gun, "KD_LeftWrist");
        if (leftGrip == null) leftGrip = FindMarker(gun, "LeftHandGrip");
        if (leftGrip == null) leftGrip = FindMarker(gun, "L_Grip");
        if (gun == null) ResetWeights();
    }

    private static Transform FindMarker(EquippableGun gun, string marker)
    {
        if (gun == null) return null;
        foreach (Transform t in gun.GetComponentsInChildren<Transform>(true))
            if (t.name == marker) return t;
        return null;
    }

    private void Update()
    {
        RestoreFingerAnimation();

        if (currentGun != null && currentGun.isActiveAndEnabled)
        {
            Drive(leftArmIK, leftHandTarget, leftGrip, true);
            Drive(rightArmIK, rightHandTarget, rightGrip, true);
        }
        else
        {
            Drive(leftArmIK, leftHandTarget, externalLeftGrip,
                externalLeftGrip != null);

            Drive(rightArmIK, rightHandTarget, null, false);
        }
    }

    private void Drive(
      TwoBoneIKConstraint arm,
      Transform target,
      Transform grip,
      bool enabled)
    {
        if (arm == null || target == null)
            return;

        if (!enabled || grip == null ||
            (arm.data.tip != null && grip.IsChildOf(arm.data.tip)))
        {
            arm.weight = Mathf.MoveTowards(
                arm.weight, 0f, blendSpeed * Time.deltaTime
            );
            return;
        }

        Vector3 posOffset = arm == rightArmIK ? rightHandPositionOffset : leftHandPositionOffset;
        Vector3 rotOffset = arm == rightArmIK ? rightHandRotationOffset : leftHandRotationOffset;

        target.SetPositionAndRotation(
            grip.position + grip.TransformDirection(posOffset),
            grip.rotation * Quaternion.Euler(rotOffset));

        if (autoPositionElbowHints && arm.data.root != null && arm.data.hint != null)
        {
            Vector3 mid = (arm.data.root.position + target.position) * 0.5f;
            Vector3 hintOffset = arm == leftArmIK ? leftElbowHintOffset : rightElbowHintOffset;
            arm.data.hint.position = mid + transform.TransformDirection(hintOffset);
        }

        arm.weight = Mathf.MoveTowards(
            arm.weight, 1f, blendSpeed * Time.deltaTime
        );
    }

    private void ResetWeights()
    {
        if (leftArmIK != null) leftArmIK.weight = 0f;
        if (rightArmIK != null) rightArmIK.weight = 0f;
    }

    private void Awake()
    {
        ResetWeights();
        CacheFingers(leftArmIK, false);
        CacheFingers(rightArmIK, true);
    }

    private void OnDisable()
    {
        RestoreFingerAnimation();
        ResetWeights();
    }
}
