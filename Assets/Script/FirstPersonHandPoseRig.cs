using UnityEngine;
using UnityEngine.Animations.Rigging;

[DefaultExecutionOrder(100)]
public class FirstPersonHandPoseRig : MonoBehaviour
{
    [Header("References")]
    public fpsmovement playerMovement;

    [Header("Right Arm Equip IK (Non-Gun Items)")]
    [Tooltip("TwoBoneIKConstraint targeting a child transform under the Main Camera.")]
    public TwoBoneIKConstraint rightEquipIK;
    [Tooltip("If enabled, only raises items that have a KDItemGripProfile component.")]
    public bool onlyUseForGripProfileItems = false;

    [Header("Wrist Orientation Fix (LateUpdate)")]
    [Tooltip("Runs after Animator & Animation Rigging so the wrist stops pointing down when lifted.")]
    public bool fixWristInLateUpdate = true;
    [Tooltip("Optional. Leave empty to auto-use ItemEquipIK_Right's Tip bone (RightHand).")]
    public Transform rightHandBone;
    [Tooltip("On: resets wrist to its straight T-pose angle relative to the forearm. Off: offsets the animated wrist.")]
    public bool lockWristToRestAngle = true;
    [Tooltip("Live tweak in Play Mode to align the held item upright in the camera view.")]
    public Vector3 wristLocalEulerOffset = Vector3.zero;
    [Range(0f, 1f)] public float wristFixWeight = 1f;

    [Header("Idle-Only Takeover")]
    [Tooltip("When enabled, rightEquipIK only takes over while the player is idle (weight fades to 0 when moving or acting).")]
    public bool onlyInIdle = true;
    [Tooltip("Maximum horizontal speed still treated as idle.")]
    [Min(0.01f)] public float idleSpeedThreshold = 0.15f;
    [Tooltip("Seconds the player must remain stationary before the IK blends back in.")]
    [Min(0f)] public float idleResumeDelay = 0.15f;
    public bool requireGrounded = true;
    public bool allowWhileCrouching = false;

    [Header("Camera-Space Right Hand Poses (Local to Camera)")]
    [Tooltip("Check this in Play Mode to hold the hand in Ready Pose while tuning numbers.")]
    public bool previewReadyPose = false;

    public Vector3 drawLocalPos = new Vector3(0.24f, -0.45f, 0.25f);
    public Vector3 drawLocalEuler = new Vector3(25f, -10f, 0f);

    public Vector3 readyLocalPos = new Vector3(0.24f, -0.20f, 0.42f);
    public Vector3 readyLocalEuler = new Vector3(0f, -10f, 0f);

    public Vector3 loweredLocalPos = new Vector3(0.26f, -0.34f, 0.36f);
    public Vector3 loweredLocalEuler = new Vector3(18f, -15f, -6f);

    [Header("Equip & Idle Timing")]
    [Min(0.05f)] public float equipRaiseDuration = 0.26f;
    [Min(0.01f)] public float ikBlendInDuration = 0.18f;
    [Min(0.01f)] public float ikBlendOutDuration = 0.14f;
    public bool enableIdleLower = true;
    [Min(0.5f)] public float idleDelay = 5.0f;
    [Min(0.1f)] public float idleLowerDuration = 0.65f;
    [Min(0.05f)] public float raiseFromIdleDuration = 0.16f;
    [Min(0.01f)] public float mouseLookActivityThreshold = 0.08f;

    [Header("Optional Gun Pivot Raise")]
    [Tooltip("Leave empty unless you want guns to dip and raise on equip too.")]
    public Transform gunHandPivot;
    public Vector3 gunReadyLocalPos = Vector3.zero;
    public Vector3 gunReadyLocalEuler = Vector3.zero;
    public Vector3 gunDrawLocalPos = new Vector3(0f, -0.18f, -0.05f);
    public Vector3 gunDrawLocalEuler = new Vector3(22f, -6f, 0f);

    [Header("Runtime State (Read Only)")]
    [SerializeField] private bool hasItemEquipped;
    [SerializeField] private bool isGunEquipped;
    [SerializeField] private bool useRightEquipIK;
    [SerializeField] private bool hiddenForLadder;
    [SerializeField] private bool isPlayerIdle;
    [SerializeField] private bool isEquipping;
    [SerializeField] private float stationaryTimer;
    [SerializeField] private float idleTimer;
    [SerializeField] private float idleBlend;
    [SerializeField] private float currentIKWeight;

    private float equipTimer;
    private float gunEquipTimer;
    private bool isGunEquipping;
    private Quaternion restHandLocalRot = Quaternion.identity;
    private bool hasRestHandLocalRot;

    private void Awake()
    {
        if (playerMovement == null)
            playerMovement = GetComponent<fpsmovement>();

        if (rightEquipIK != null)
            rightEquipIK.weight = 0f;

        currentIKWeight = 0f;
        CacheRestHandRotation();

        if (gunHandPivot != null)
        {
            gunHandPivot.localPosition = gunReadyLocalPos;
            gunHandPivot.localRotation = Quaternion.Euler(gunReadyLocalEuler);
        }
    }

    private void OnDisable()
    {
        if (rightEquipIK != null)
            rightEquipIK.weight = 0f;

        currentIKWeight = 0f;
    }

    private void Update()
    {
        bool blocked = IsExternallyBlocked();

        if (blocked)
        {
            stationaryTimer = 0f;
            isPlayerIdle = false;
            idleTimer = 0f;
        }
        else
        {
            isPlayerIdle = EvaluateIdleState();
            if (!isPlayerIdle || HasMouseLookInput())
                idleTimer = 0f;
        }

        UpdateRightEquipArm(blocked);
        UpdateGunPivot(blocked);
    }

    private void LateUpdate()
    {
        if (!fixWristInLateUpdate || rightEquipIK == null || currentIKWeight <= 0.001f)
            return;

        if (!hasRestHandLocalRot)
            CacheRestHandRotation();

        if (rightHandBone == null)
            return;

        float blend = Mathf.Clamp01(currentIKWeight * wristFixWeight);
        Quaternion baseRot = lockWristToRestAngle ? restHandLocalRot : rightHandBone.localRotation;
        Quaternion targetRot = baseRot * Quaternion.Euler(wristLocalEulerOffset);

        rightHandBone.localRotation = Quaternion.Slerp(rightHandBone.localRotation, targetRot, blend);
    }

    public void NotifyEquipped(GameObject handItem, bool isGun)
    {
        hasItemEquipped = handItem != null;
        isGunEquipped = isGun;
        idleTimer = 0f;
        idleBlend = 0f;

        if (isGun)
        {
            useRightEquipIK = false;
            isEquipping = false;
            gunEquipTimer = 0f;
            isGunEquipping = gunHandPivot != null;

            if (gunHandPivot != null)
            {
                gunHandPivot.localPosition = gunDrawLocalPos;
                gunHandPivot.localRotation = Quaternion.Euler(gunDrawLocalEuler);
            }
            return;
        }

        isGunEquipping = false;
        bool hasGripProfile = handItem != null &&
                              handItem.GetComponentInChildren<KDItemGripProfile>(true) != null;

        useRightEquipIK = hasItemEquipped && (!onlyUseForGripProfileItems || hasGripProfile);

        if (useRightEquipIK && !hiddenForLadder && !IsExternallyBlocked())
        {
            if (!onlyInIdle || IsStationaryNow())
            {
                stationaryTimer = idleResumeDelay;
                isPlayerIdle = true;
                StartEquipRaise();
            }
            else
            {
                isEquipping = false;
            }
        }
    }

    public void NotifyUnequipped()
    {
        hasItemEquipped = false;
        isGunEquipped = false;
        useRightEquipIK = false;
        isEquipping = false;
        isGunEquipping = false;
        idleTimer = 0f;
        idleBlend = 0f;
    }

    public void SetHiddenForLadder(bool hidden)
    {
        if (hiddenForLadder == hidden) return;
        hiddenForLadder = hidden;

        if (hidden)
        {
            isEquipping = false;
            isGunEquipping = false;
            stationaryTimer = 0f;
            isPlayerIdle = false;
            idleTimer = 0f;
            idleBlend = 0f;
            if (rightEquipIK != null)
                rightEquipIK.weight = 0f;
            currentIKWeight = 0f;
        }
        else if (hasItemEquipped)
        {
            if (isGunEquipped && gunHandPivot != null)
            {
                gunEquipTimer = 0f;
                isGunEquipping = true;
            }
            else if (useRightEquipIK)
            {
                if (!onlyInIdle || IsStationaryNow())
                {
                    stationaryTimer = idleResumeDelay;
                    isPlayerIdle = true;
                    StartEquipRaise();
                }
                else
                {
                    isEquipping = false;
                }
            }
        }
    }

    public void NotifyActivity()
    {
        idleTimer = 0f;
        stationaryTimer = 0f;
    }

    private void CacheRestHandRotation()
    {
        if (rightHandBone == null && rightEquipIK != null)
            rightHandBone = rightEquipIK.data.tip;

        if (rightHandBone != null)
        {
            restHandLocalRot = rightHandBone.localRotation;
            hasRestHandLocalRot = true;
        }
    }

    private void StartEquipRaise()
    {
        equipTimer = 0f;
        isEquipping = true;
        idleTimer = 0f;
        idleBlend = 0f;

        if (rightEquipIK != null && rightEquipIK.data.target != null)
        {
            rightEquipIK.data.target.localPosition = drawLocalPos;
            rightEquipIK.data.target.localRotation = Quaternion.Euler(drawLocalEuler);
        }
    }

    private bool EvaluateIdleState()
    {
        if (!onlyInIdle)
        {
            stationaryTimer = idleResumeDelay;
            return true;
        }

        if (IsStationaryNow())
        {
            stationaryTimer += Time.deltaTime;
            return stationaryTimer >= idleResumeDelay;
        }

        stationaryTimer = 0f;
        return false;
    }

    private bool IsStationaryNow()
    {
        if (Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f ||
            Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f ||
            Input.GetMouseButton(0) ||
            Input.GetMouseButton(1) ||
            Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.R))
            return false;

        if (playerMovement != null)
        {
            if (playerMovement.Currentspeed > idleSpeedThreshold) return false;
            if (playerMovement.IsSprinting || playerMovement.IsAiming) return false;
            if (requireGrounded && !fpsmovement.Canjump) return false;
            if (!allowWhileCrouching && playerMovement.IsCrouching) return false;
        }

        return true;
    }

    private void UpdateRightEquipArm(bool blocked)
    {
        if (rightEquipIK == null || rightEquipIK.data.target == null)
            return;

        if (blocked)
        {
            isEquipping = false;
            idleTimer = 0f;
            idleBlend = 0f;
            rightEquipIK.weight = 0f;
            currentIKWeight = 0f;
            return;
        }

        Transform target = rightEquipIK.data.target;

        if (useRightEquipIK && previewReadyPose)
        {
            isEquipping = false;
            idleTimer = 0f;
            idleBlend = 0f;
            float previewRate = 1f / Mathf.Max(0.01f, ikBlendInDuration);
            rightEquipIK.weight = Mathf.MoveTowards(rightEquipIK.weight, 1f, Time.deltaTime * previewRate);
            currentIKWeight = rightEquipIK.weight;
            target.localPosition = readyLocalPos;
            target.localRotation = Quaternion.Euler(readyLocalEuler);
            return;
        }

        if (!useRightEquipIK || (onlyInIdle && !isPlayerIdle))
        {
            isEquipping = false;
            idleTimer = 0f;
            idleBlend = 0f;
            float fadeRate = 1f / Mathf.Max(0.01f, ikBlendOutDuration);
            rightEquipIK.weight = Mathf.MoveTowards(rightEquipIK.weight, 0f, Time.deltaTime * fadeRate);
            currentIKWeight = rightEquipIK.weight;

            if (rightEquipIK.weight <= 0.001f)
            {
                target.localPosition = readyLocalPos;
                target.localRotation = Quaternion.Euler(readyLocalEuler);
            }
            return;
        }

        float blendInRate = 1f / Mathf.Max(0.01f, ikBlendInDuration);
        rightEquipIK.weight = Mathf.MoveTowards(rightEquipIK.weight, 1f, Time.deltaTime * blendInRate);
        currentIKWeight = rightEquipIK.weight;

        if (isEquipping)
        {
            equipTimer += Time.deltaTime;
            float t = Mathf.Clamp01(equipTimer / equipRaiseDuration);
            float eased = SmoothStep(t);

            target.localPosition = Vector3.Lerp(drawLocalPos, readyLocalPos, eased);
            target.localRotation = Quaternion.Slerp(
                Quaternion.Euler(drawLocalEuler),
                Quaternion.Euler(readyLocalEuler),
                eased);

            if (t >= 1f) isEquipping = false;
            return;
        }

        if (enableIdleLower)
            idleTimer += Time.deltaTime;
        else
            idleTimer = 0f;

        bool shouldLower = enableIdleLower && idleTimer >= idleDelay;
        float speed = shouldLower
            ? (1f / Mathf.Max(0.05f, idleLowerDuration))
            : (1f / Mathf.Max(0.05f, raiseFromIdleDuration));

        idleBlend = Mathf.MoveTowards(idleBlend, shouldLower ? 1f : 0f, Time.deltaTime * speed);
        float blendEased = SmoothStep(idleBlend);

        target.localPosition = Vector3.Lerp(readyLocalPos, loweredLocalPos, blendEased);
        target.localRotation = Quaternion.Slerp(
            Quaternion.Euler(readyLocalEuler),
            Quaternion.Euler(loweredLocalEuler),
            blendEased);
    }

    private void UpdateGunPivot(bool blocked)
    {
        if (gunHandPivot == null) return;

        if (blocked || !isGunEquipped)
        {
            isGunEquipping = false;
            gunHandPivot.localPosition = gunReadyLocalPos;
            gunHandPivot.localRotation = Quaternion.Euler(gunReadyLocalEuler);
            return;
        }

        if (!isGunEquipping) return;

        gunEquipTimer += Time.deltaTime;
        float t = Mathf.Clamp01(gunEquipTimer / equipRaiseDuration);
        float eased = SmoothStep(t);

        gunHandPivot.localPosition = Vector3.Lerp(gunDrawLocalPos, gunReadyLocalPos, eased);
        gunHandPivot.localRotation = Quaternion.Slerp(
            Quaternion.Euler(gunDrawLocalEuler),
            Quaternion.Euler(gunReadyLocalEuler),
            eased);

        if (t >= 1f) isGunEquipping = false;
    }

    private bool IsExternallyBlocked()
    {
        if (hiddenForLadder) return true;
        if (playerMovement == null) return false;

        return playerMovement.IsClimbing ||
               playerMovement.IsTakedownLocked ||
               playerMovement.IsGrappling ||
               playerMovement.IsInventoryOpen ||
               playerMovement.CurrentHealth <= 0f;
    }

    private bool HasMouseLookInput()
    {
        return Mathf.Abs(Input.GetAxisRaw("Mouse X")) > mouseLookActivityThreshold ||
               Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > mouseLookActivityThreshold;
    }

    private static float SmoothStep(float t) => t * t * (3f - 2f * t);
}