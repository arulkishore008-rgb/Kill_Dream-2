using UnityEngine;

public enum KDHandMode
{
    Holding = 0,
    Interacting = 1,
    Throwing = 2
}

[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public class KDItemGripController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Inventorynew inventory;
    [SerializeField] private WeaponHandIK handIK;
    [SerializeField] private Animator anim;

    [Header("Animator Parameters")]
    [SerializeField] private string gripPoseParameter = "GripPose";
    [SerializeField] private string handModeParameter = "HandMode";

    [Header("Current State")]
    [SerializeField] private KDHandMode currentMode = KDHandMode.Holding;

    private GameObject observedItem;
    private KDItemGripProfile activeProfile;
    private Transform leftGrip;

    private Vector3 originalPosition;
    private Quaternion originalRotation;
    private Vector3 originalScale;

    private int gripPoseHash;
    private int handModeHash;
    private bool hasGripPoseParam;
    private bool hasHandModeParam;

    public KDHandMode CurrentMode => currentMode;

    private void Awake()
    {
        if (inventory == null)
            inventory = GetComponent<Inventorynew>();

        if (handIK == null)
            handIK = GetComponent<WeaponHandIK>();

        if (anim == null)
            anim = GetComponentInChildren<Animator>();

        CacheAnimatorParameters();
    }

    private void CacheAnimatorParameters()
    {
        hasGripPoseParam = false;
        hasHandModeParam = false;

        if (anim == null)
            return;

        gripPoseHash = Animator.StringToHash(gripPoseParameter);
        handModeHash = Animator.StringToHash(handModeParameter);

        foreach (AnimatorControllerParameter param in anim.parameters)
        {
            if (param.nameHash == gripPoseHash && param.type == AnimatorControllerParameterType.Int)
                hasGripPoseParam = true;
            else if (param.nameHash == handModeHash && param.type == AnimatorControllerParameterType.Int)
                hasHandModeParam = true;
        }
    }

    private void LateUpdate()
    {
        UpdateEquippedItem();
    }

    private void UpdateEquippedItem()
    {
        GameObject item = inventory != null
            ? inventory.CurrentHeldObject
            : null;

        if (item != observedItem)
        {
            observedItem = item;
            activeProfile = null;
            leftGrip = null;
            currentMode = KDHandMode.Holding;

            if (handIK != null)
                handIK.SetExternalLeftGrip(null);

            if (item == null)
            {
                ApplyAnimatorPose(0, KDHandMode.Holding);
                return;
            }

            if (item.GetComponentInChildren<EquippableGun>(true) != null ||
                item.GetComponentInChildren<KnifeEquippedMarker>(true) != null)
            {
                ApplyAnimatorPose(0, KDHandMode.Holding);
                return;
            }

            activeProfile = item.GetComponent<KDItemGripProfile>();

            if (activeProfile == null)
                activeProfile = item.GetComponentInChildren<KDItemGripProfile>(true);

            originalPosition = item.transform.localPosition;
            originalRotation = item.transform.localRotation;
            originalScale = item.transform.localScale;

            if (activeProfile != null)
            {
                if (activeProfile.useLeftHandSupport)
                    leftGrip = FindGrip(item.transform, activeProfile.leftGripMarker);

                ApplyAnimatorPose(activeProfile.ResolvePoseId(), currentMode);

                if (anim != null && !string.IsNullOrEmpty(activeProfile.equipTrigger))
                    anim.SetTrigger(activeProfile.equipTrigger);
            }
            else
            {
                ApplyAnimatorPose(0, KDHandMode.Holding);
            }
        }

        if (activeProfile == null || observedItem == null)
            return;

        ApplyAnimatorPose(activeProfile.ResolvePoseId(), currentMode);

        if (currentMode == KDHandMode.Interacting)
        {
            if (handIK != null)
                handIK.SetExternalLeftGrip(null);

            return;
        }

        Transform itemTransform = observedItem.transform;

        itemTransform.localPosition =
            originalPosition + activeProfile.localPosition;

        itemTransform.localRotation =
            originalRotation * Quaternion.Euler(activeProfile.localRotation);

        itemTransform.localScale =
            Vector3.Scale(originalScale, activeProfile.localScale);

        if (handIK != null)
        {
            Transform supportGrip = currentMode == KDHandMode.Holding ? leftGrip : null;
            handIK.SetExternalLeftGrip(supportGrip);
        }
    }

    private void ApplyAnimatorPose(int poseId, KDHandMode mode)
    {
        if (anim == null || !anim.isActiveAndEnabled)
            return;

        if (hasGripPoseParam)
            anim.SetInteger(gripPoseHash, poseId);

        if (hasHandModeParam)
            anim.SetInteger(handModeHash, (int)mode);
    }

    private Transform FindGrip(Transform root, string markerName)
    {
        if (root == null || string.IsNullOrEmpty(markerName))
            return null;

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == markerName)
                return child;
        }

        return null;
    }

    [ContextMenu("Capture Live Grip Placement")]
    public void CaptureLiveGripPlacement()
    {
        if (observedItem == null || activeProfile == null)
            return;

        Transform itemTransform = observedItem.transform;
        activeProfile.localPosition = itemTransform.localPosition - originalPosition;
        activeProfile.localRotation = (Quaternion.Inverse(originalRotation) * itemTransform.localRotation).eulerAngles;
        activeProfile.localScale = new Vector3(
            originalScale.x != 0f ? itemTransform.localScale.x / originalScale.x : 1f,
            originalScale.y != 0f ? itemTransform.localScale.y / originalScale.y : 1f,
            originalScale.z != 0f ? itemTransform.localScale.z / originalScale.z : 1f
        );
    }

    public void SetMode(KDHandMode mode)
    {
        currentMode = mode;
        ApplyAnimatorPose(activeProfile != null ? activeProfile.ResolvePoseId() : 0, mode);

        if (mode == KDHandMode.Throwing && anim != null && activeProfile != null &&
            !string.IsNullOrEmpty(activeProfile.throwTrigger))
        {
            anim.SetTrigger(activeProfile.throwTrigger);
        }

        if (mode != KDHandMode.Holding && handIK != null)
            handIK.SetExternalLeftGrip(null);
    }

    public void BeginInteraction() => SetMode(KDHandMode.Interacting);
    public void BeginThrow() => SetMode(KDHandMode.Throwing);
    public void EndInteraction() => SetMode(KDHandMode.Holding);

    private void OnDisable()
    {
        if (handIK != null)
            handIK.SetExternalLeftGrip(null);

        ApplyAnimatorPose(0, KDHandMode.Holding);
        currentMode = KDHandMode.Holding;
    }
}