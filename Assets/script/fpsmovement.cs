using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(Rigidbody))]
public class fpsmovement : MonoBehaviour
{
    [Header("References")]
    public Camera Camera;
    public Transform camHolder;
    public Transform Jumpchecktransform;
    public Transform EnemyInteractPoint;
    public GameObject Interactive_img;
    public Animator anim;
    public Inventorynew inventory;
    public Volume globalvolume;
    public LayerMask Ground;
    public LayerMask Enemy_Layer;
    public GameObject PlayerDied;

    [Header("Look")]
    public float mousesensitivity = 1.5f;
    public float maxLookUp = 80f;
    public float maxLookDown = 80f;

    [Header("Movement")]
    public float Currentspeed;
    public float walkspeed = 4f;
    public float Sprintspeed = 7f;
    public float Targetspeed;
    public float acceleration = 22f;
    public float deceleration = 28f;
    [Range(0f, 1f)] public float airControl = 0.35f;
    public float aimMoveMultiplier = 0.75f;
    public bool IsSprinting;
    public static bool Canjump;
    public float jumpforce = 5f;
    public float Jumpchecklength = 0.2f;
    public float groundCheckRadius = 0.18f;

    [Header("Ladder")]
    [Tooltip("Assign your Ladder layer here.")]

    public TMP_Text ladderPromptText;
    [Tooltip("Use {0} to automatically show Ladder Interact Key (e.g., \"Press {0} to climb\").")]
    public string ladderPromptMessage = "Press {0} to climb";


    public LayerMask ladderLayer;
    [Tooltip("If true, walking forward into a ladder grabs it automatically. If false, press Ladder Interact Key.")]
    public bool autoGrabLadder = false;
    public KeyCode ladderInteractKey = KeyCode.E;
    [Tooltip("If false, casts horizontally from capsule center. If true, casts along camera forward.")]
    public bool useCameraForLadderRaycast = false;
    [Min(0.1f)] public float ladderCheckDistance = 1.15f;
    [Tooltip("Vertical offset added to capsule center when Use Camera For Ladder Raycast is false.")]
    public float ladderRayHeight = 0f;
    [Min(0.1f)] public float climbSpeed = 3.5f;
    [Tooltip("Horizontal offset from the ladder face while climbing. Leave at 0 to auto-use capsule radius + padding.")]
    [Min(0f)] public float ladderStandOffDistance = 0f;
    [Min(0.1f)] public float ladderSnapSpeed = 14f;
    [Tooltip("How close the player's feet get to the top of the ladder collider before stepping onto the ledge.")]
    [Min(0f)] public float ladderTopExitOffset = 0.35f;
    [Min(0f)] public float ladderTopUpClearance = 0.08f;
    [Min(0.1f)] public float ladderTopForwardDistance = 0.85f;
    [Min(0.05f)] public float ladderTopExitDuration = 0.32f;
    [Min(0.1f)] public float ladderRegrabCooldown = 0.45f;
    [Tooltip("Use Collide so both solid and trigger ladder colliders are detected.")]
    public QueryTriggerInteraction ladderTriggerInteraction = QueryTriggerInteraction.Collide;
    public bool debugLadderRaycast = true;
    public bool IsClimbing => isClimbingLadder || isExitingLadderTop;

    [Header("Sprint Stamina")]
    [Min(0.01f)] public float maxStamina = 100f;
    [Min(0.01f)] public float staminaDrainRate = 20f;
    [Min(0f)] public float staminaRechargeRate = 15f;
    [Min(0f)] public float staminaRechargeDelay = 1.5f;
    [Range(0.01f, 1f)] public float staminaRecoveryFraction = 0.25f;
    [SerializeField] private float currentStamina;
    private float staminaRechargeTimer;
    private bool staminaExhausted;
    public float CurrentStamina => currentStamina;
    public bool IsStaminaExhausted => staminaExhausted;

    [Header("Stamina UI")]
    [SerializeField] private Slider staminaBar;
    [SerializeField] private Image staminaBarFill;
    [Min(0.1f)] public float staminaBarLerpSpeed = 10f;
    public Color staminaReadyColor = new Color(0.35f, 0.8f, 0.42f);
    public Color staminaLowColor = new Color(0.91f, 0.69f, 0.31f);
    public Color staminaEmptyColor = new Color(0.89f, 0.26f, 0.25f);

    [Header("Crouch")]
    public KeyCode crouchKey = KeyCode.C;
    public bool toggleCrouch = true;
    [Min(0.6f)] public float crouchHeight = 1.15f;
    [Min(0.1f)] public float crouchSpeed = 2f;
    [Min(0.1f)] public float crouchHeightChangeSpeed = 4f;
    [Range(0f, 1.2f)] public float crouchCameraMultiplier = 0.9f;
    public LayerMask crouchOverheadMask = ~0;
    public bool IsCrouching { get; private set; }

    [Header("Crouch / Stand Transitions")]
    [Min(0.1f)] public float standUpColliderSpeed = 8f;
    [Min(0.1f)] public float standUpCameraSmooth = 18f;
    [Min(0.001f)] public float postureHeightTolerance = 0.015f;
    [Min(0.001f)] public float postureCameraTolerance = 0.075f;
    [Min(0f)] public float standActionSettleTime = 0.12f;
    [Min(0f)] public float takedownIdleSpeedThreshold = 0.12f;

    public bool IsPostureFullyStanding => bodyCapsule != null && !IsCrouching &&
        bodyCapsule.height >= standingCapsuleHeight - Mathf.Max(0.001f, postureHeightTolerance) &&
        Mathf.Abs(cameraBasePosition.y - cameraRestPosition.y) <= Mathf.Max(0.001f, postureCameraTolerance);

    public bool IsReadyForTakedownAfterStand => IsPostureFullyStanding && standingReadySince >= 0f &&
        Time.time - standingReadySince >= Mathf.Max(0f, standActionSettleTime) &&
        Currentspeed <= Mathf.Max(0f, takedownIdleSpeedThreshold) && Canjump && takedownCameraWeight <= 0.01f;

    [Header("Camera / Wallrun Tilt")]
    public float Maxtilt = 12f;
    public float Tiltspeed = 8f;

    [Header("Camera Bob")]
    public float bobSpeed = 10f;
    public float bobAmount = 0.035f;
    public float xbobAmount = 0.018f;
    public float Timer;
    public float cameraPositionSmooth = 12f;

    [Header("Camera FOV")]
    public float CurrentFOV = 65f;
    public float SprintFOV = 76f;
    public float AimFOV = 48f;
    public float SprintFOV_Timer = 9f;

    [Header("Vignette")]
    public float SprintVignette = 0.22f;
    public float VignetteSpeed = 7f;

    public enum TakedownPhase
    {
        None,
        Aligning,
        Stabbing,
        Impact,
        Holding,
        Withdrawal,
        Recovery
    }

    [Header("Takedown Camera Effects")]
    public bool enableTakedownEffects = true;
    public Vector3 takedownCameraOffset = new Vector3(0.08f, 0.33f, -0.24f);
    [Range(-30f, 45f)] public float takedownDownwardPitch = 8f;
    [Min(0.1f)] public float takedownCameraTransitionSpeed = 8f;
    [Min(0.1f)] public float takedownRecoverySpeed = 5f;
    public bool checkTakedownCameraClearance = true;
    public LayerMask takedownCameraObstacleMask = ~0;
    [Min(0.01f)] public float takedownCameraClearanceRadius = 0.08f;

    [Header("Takedown FOV")]
    [Range(1f, 179f)] public float takedownFOV = 75f;
    [Range(1f, 179f)] public float takedownImpactFOV = 70f;
    [Range(1f, 179f)] public float takedownHoldFOV = 72f;
    [Range(1f, 179f)] public float takedownWithdrawalFOV = 76f;
    [Min(0.1f)] public float takedownFOVSpeed = 14f;
    [Min(0f)] public float takedownWithdrawalVisualHold = 0.12f;

    [Header("Takedown Vignette")]
    public Volume takedownVolume;
    public Color takedownVignetteColor = new Color(0.5f, 0f, 0f, 1f);
    [Range(0f, 1f)] public float takedownVignetteIntensity = 0.35f;
    [Range(0.01f, 1f)] public float takedownVignetteSmoothness = 0.65f;
    [Min(0.1f)] public float takedownVignetteInSpeed = 10f;
    [Min(0.1f)] public float takedownVignetteOutSpeed = 7f;

    [Header("Takedown Camera Shake")]
    [Min(0f)] public float alignmentShakeAmount = 0.008f;
    [Min(0f)] public float alignmentShakeDuration = 0.10f;
    [Min(0f)] public float alignmentShakeRotation = 0.3f;
    [Min(0f)] public float impactShakeAmount = 0.025f;
    [Min(0f)] public float impactShakeDuration = 0.18f;
    [Min(0f)] public float impactShakeRotation = 1.2f;
    [Min(0f)] public float withdrawalShakeAmount = 0.015f;
    [Min(0f)] public float withdrawalShakeDuration = 0.15f;
    [Min(0f)] public float withdrawalShakeRotation = 0.7f;
    [Min(0.1f)] public float takedownShakeFrequency = 25f;

    [Header("Weapon System - Controlled by Inventorynew")]
    public LayerMask ShootLayers = ~0;
    public float recoilRecovery = 12f;
    public float aimTransitionSpeed = 11f;
    public KeyCode reloadKey = KeyCode.R;
    [Tooltip("Optional default. Inventorynew assigns its Hand transform during equip.")]
    public Transform weaponRoot;
    [Tooltip("Optional HUD counter that updates automatically when shooting or picking up ammo.")]
    [SerializeField] private AmmoUI ammoUI;
    public bool IsAiming { get; private set; }
    public bool IsGrappling { get; private set; }

    private KnifeTakedownController knifeTakedown;

    public bool IsTakedownLocked { get; private set; }

    [Header("Takedown")]
    [HideInInspector] public float takedownDistance = 2.5f;
    [Min(0.1f)] public float takedownRadius = 2.5f;
    [Range(90f, 180f)] public float takedownBehindAngle = 120f;
    public bool logTakedownChecks = true;
    public float raylength = 5f;

    [Header("Physics Object Interaction")]
    public LayerMask ThrowableLayer;
    public KeyCode propThrowKey = KeyCode.G;
    public KeyCode propDropKey = KeyCode.H;
    [Min(0.1f)] public float propPickupRange = 3f;
    [Min(0.1f)] public float propHoldDistance = 1.8f;
    public float propHoldHeight = -0.25f;
    [Min(0.1f)] public float propFollowSpeed = 12f;
    [Min(0.1f)] public float propMaxFollowVelocity = 10f;
    [Min(0.1f)] public float propFollowAcceleration = 50f;
    [Min(0.1f)] public float propMaxMass = 20f;
    [Min(0.1f)] public float propMaxCarryDistance = 4f;
    [Min(0f)] public float propThrowForce = 12f;
    [Min(0f)] public float propUpwardForce = 2f;
    [Min(0f)] public float propThrowSpin = 2f;
    [Min(0f)] public float propObstructionGrace = 0.2f;
    private Rigidbody heldProp;
    private bool propOriginalGravity;
    private float propBlockedTime;
    public bool IsHoldingProp => heldProp != null;

    [Header("Health")]
    public float MaxHealth = 100f;
    public float CurrentHealth = 100f;
    [Header("Health UI")]
    [SerializeField] private Slider healthBar;

    [Header("Optional Camera Shake")]
    public float JumpshakeDuration = 0.16f;
    public float CameraShakeTimer;
    public float JumpShakeAmount = 0.025f;
    public float JumpShakeSpeed = 26f;

    private EquippableGun equippedGun;
    private PlayerFullBodyAnimator fullBodyAnimation;
    public bool HasEquippedGun => equippedGun != null;
    public bool IsInventoryOpen => inventory != null && inventory.IsOpen;

    private Rigidbody rb;
    private CapsuleCollider bodyCapsule;
    private float standingCapsuleHeight;
    private Vector3 standingCapsuleCenter;
    private readonly Collider[] standClearanceHits = new Collider[32];
    private bool hasAirborneParameter;
    private bool hasCrouchingParameter;
    private bool hasCrouchSpeedParameter;
    private bool hasClimbingParameter;
    private bool hasClimbSpeedParameter;
    private static readonly int IsAirborneHash = Animator.StringToHash("IsAirborne");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int CrouchSpeedHash = Animator.StringToHash("CrouchSpeed");
    private static readonly int IsClimbingHash = Animator.StringToHash("IsClimbing");
    private static readonly int ClimbSpeedHash = Animator.StringToHash("ClimbSpeed");
    private Wallrunning wallrun;
    private Vignette vignette;
    private Vector3 cameraRestPosition;
    private Vector3 cameraBasePosition;
    private TakedownPhase takedownPhase;
    private float takedownCameraWeight;
    private float takedownImpactRemaining;
    private float takedownReleaseRemaining;
    private float takedownShakeElapsed;
    private float takedownShakeLength;
    private float takedownShakePositionAmount;
    private float takedownShakeRotationAmount;
    private Vignette takedownVignette;
    private Volume configuredTakedownVolume;
    private bool cameraInitialized;
    private float standingReadySince = -1f;
    private EnemyAI pendingTakedownTarget;
    private Vector2 moveInput;
    private float yaw;
    private float pitch;
    private float currentTilt;
    private float currentRecoil;
    private float aimWeight;
    private float nextShotTime;
    private float fovKick;
    private float shakeRemaining;
    private bool jumpQueued;
    private bool hadGroundContact;
    private Vector3 weaponHipPosition;
    private Quaternion weaponHipRotation;
    private bool hasSpeedParameter;
    private bool hasIdleParameter;
    private bool hasSprintParameter;
    private bool hasJumpParameter;
    private bool hasGrapplingParameter;
    private static readonly int IsGrapplingHash = Animator.StringToHash("IsGrappling");

    private bool isClimbingLadder;
    private bool isExitingLadderTop;
    private bool savedUseGravity = true;
    private Collider activeLadderCollider;
    private Vector3 activeLadderNormal = Vector3.forward;
    private Vector3 ladderAttachXZ;
    private float ladderEnteredTime;
    private float ladderRegrabTimer;
    private float ladderExitElapsed;
    private Vector3 exitStartPos;
    private Vector3 exitApexPos;
    private Vector3 exitEndPos;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        bodyCapsule = GetComponent<CapsuleCollider>();
        if (bodyCapsule != null && bodyCapsule.direction == 1)
        {
            standingCapsuleHeight = bodyCapsule.height;
            standingCapsuleCenter = bodyCapsule.center;
            crouchHeight = Mathf.Clamp(crouchHeight, bodyCapsule.radius * 2f + 0.02f, standingCapsuleHeight);
        }
        else
        {
            Debug.LogWarning("Crouching requires a Y-axis CapsuleCollider on the player root.", this);
        }
        wallrun = GetComponent<Wallrunning>();
        fullBodyAnimation = GetComponent<PlayerFullBodyAnimator>();
        if (inventory == null) inventory = GetComponent<Inventorynew>();
        if (Camera == null) Camera = GetComponentInChildren<Camera>();
        if (camHolder == null && Camera != null) camHolder = Camera.transform.parent != null ? Camera.transform.parent : Camera.transform;
        if (anim == null) anim = GetComponentInChildren<Animator>();
        if (PlayerDied != null) PlayerDied.SetActive(false);
        knifeTakedown = GetComponent<KnifeTakedownController>();
        if (camHolder == null || Camera == null)
        {
            Debug.LogError("FPS controller needs a Camera and camHolder reference.", this);
            enabled = false;
            return;
        }

        cameraRestPosition = camHolder.localPosition;
        cameraBasePosition = cameraRestPosition;
        cameraInitialized = true;
        standingReadySince = Time.time;
        InitializeTakedownVolume();
        if (weaponRoot != null)
        {
            weaponHipPosition = weaponRoot.localPosition;
            weaponHipRotation = weaponRoot.localRotation;
        }
        yaw = transform.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0f, camHolder.localEulerAngles.x);
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        savedUseGravity = rb.useGravity;
        if (globalvolume != null && globalvolume.profile != null)
            globalvolume.profile.TryGet(out vignette);

        if (Interactive_img != null &&
            (Interactive_img.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true) != null ||
             Interactive_img.GetComponent<RectTransform>() == null))
        {
            Debug.LogWarning("[Takedown] Interactive_img must be a UI prompt. Leaving the assigned object active state alone.", this);
            Interactive_img = null;
        }
        SetTakedownPrompt(false);
        if (anim != null)
        {
            anim.applyRootMotion = false;
            foreach (AnimatorControllerParameter p in anim.parameters)
            {
                if (p.name == "Speed" && p.type == AnimatorControllerParameterType.Float) hasSpeedParameter = true;
                if (p.name == "isIdle" && p.type == AnimatorControllerParameterType.Bool) hasIdleParameter = true;
                if (p.name == "isSprinting" && p.type == AnimatorControllerParameterType.Bool) hasSprintParameter = true;
                if (p.name == "isJumping" && p.type == AnimatorControllerParameterType.Bool) hasJumpParameter = true;
                if (p.nameHash == IsGrapplingHash && p.type == AnimatorControllerParameterType.Bool) hasGrapplingParameter = true;
                if (p.name == "IsAirborne" && p.type == AnimatorControllerParameterType.Bool) hasAirborneParameter = true;
                if (p.name == "IsCrouching" && p.type == AnimatorControllerParameterType.Bool) hasCrouchingParameter = true;
                if (p.name == "CrouchSpeed" && p.type == AnimatorControllerParameterType.Float) hasCrouchSpeedParameter = true;
                if (p.nameHash == IsClimbingHash && p.type == AnimatorControllerParameterType.Bool) hasClimbingParameter = true;
                if (p.nameHash == ClimbSpeedHash && p.type == AnimatorControllerParameterType.Float) hasClimbSpeedParameter = true;
            }
        }
        CurrentHealth = Mathf.Clamp(CurrentHealth, 0f, Mathf.Max(0f, MaxHealth));
        currentStamina = Mathf.Max(0.01f, maxStamina);
        InitializeStatusBars();
    }

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        UpdateGrounded();
        HandleCrouchInput();
        bool grabbedLadder = TryGrabLadder();
        ReadInput();
        Look();
        ThrowObjects();
        UpdateAiming();
        HandleReload();
        HandleShooting();
        if (IsClimbing)
            SetTakedownPrompt(false);
        else if (!grabbedLadder && !TryInteractElectricalWire() && !HandleTakedown())
            Interactable();
        UpdateAnimation();
        UpdateStatusBars(Time.deltaTime);
    }

    private float blastRecoveryUntil;

    public void ApplyBlastKnockback(Vector3 velocityChange, float recoveryDuration)
    {
        if (rb == null || rb.isKinematic || IsTakedownLocked || IsGrappling ||
            (wallrun != null && wallrun.IsWallrunning)) return;
        if (IsClimbing) ExitLadder(false);
        pendingTakedownTarget = null;
        DropProp();
        blastRecoveryUntil = Mathf.Max(blastRecoveryUntil, Time.time + Mathf.Max(0f, recoveryDuration));
        jumpQueued = false;
        IsSprinting = false;
        rb.AddForce(velocityChange, ForceMode.VelocityChange);
    }

    private void FixedUpdate()
    {
        CarryProp();
        UpdateCrouchCollider();
        if (IsTakedownLocked || Time.time < blastRecoveryUntil) { jumpQueued = false; return; }

        if (isExitingLadderTop)
        {
            UpdateLadderTopExit();
            return;
        }

        if (isClimbingLadder)
        {
            UpdateLadderClimbing();
            return;
        }

        if (IsGrappling) return;
        if (wallrun != null && wallrun.IsWallrunning) return;

        Vector3 wishDirection = (transform.forward * moveInput.y + transform.right * moveInput.x);
        if (wishDirection.sqrMagnitude > 1f) wishDirection.Normalize();
        bool postureReady = IsPostureFullyStanding;
        float speed = !postureReady ? crouchSpeed : IsSprinting ? Sprintspeed : walkspeed;
        if (IsAiming) speed *= aimMoveMultiplier;
        Targetspeed = moveInput.sqrMagnitude > 0.01f ? speed : 0f;

        Vector3 targetHorizontalVelocity = wishDirection * Targetspeed;
        Vector3 currentHorizontalVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        float rate = Targetspeed > 0f ? acceleration : deceleration;
        if (!Canjump) rate *= airControl;

        if (wallrun == null || !wallrun.exitingWall || Canjump)
        {
            Vector3 newHorizontalVelocity = Vector3.MoveTowards(currentHorizontalVelocity, targetHorizontalVelocity, rate * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector3(newHorizontalVelocity.x, rb.linearVelocity.y, newHorizontalVelocity.z);
        }

        if (jumpQueued)
        {
            if (!Canjump || IsTakedownLocked || IsGrappling || IsClimbing || IsInventoryOpen || CurrentHealth <= 0f)
            {
                jumpQueued = false;
            }
            else if (IsPostureFullyStanding)
            {
                jumpQueued = false;
                Vector3 v = rb.linearVelocity;
                rb.linearVelocity = new Vector3(v.x, Mathf.Max(v.y, 0f), v.z);
                rb.AddForce(Vector3.up * jumpforce, ForceMode.Impulse);
                Canjump = false;
            }
        }
    }

    private void LateUpdate()
    {
        if (camHolder == null || Camera == null) return;
        float dt = Time.deltaTime;
        UpdateTakedownEffects(dt);
        Vector3 planarVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        float planarSpeed = planarVelocity.magnitude;
        float movementWeight = Canjump ? Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, walkspeed)) : 0f;

        Vector3 targetOffset = Vector3.zero;
        if (movementWeight > 0.05f && !IsGrappling && !IsClimbing && !IsTakedownLocked)
        {
            Timer += dt * bobSpeed * (IsSprinting ? 1.4f : 1f);
            float bobScale = IsAiming ? 0.3f : 1f;
            targetOffset = new Vector3(Mathf.Cos(Timer * 0.5f) * xbobAmount,
                Mathf.Sin(Timer) * bobAmount, 0f) * movementWeight * bobScale;
        }
        else Timer = 0f;

        if (shakeRemaining > 0f)
        {
            shakeRemaining -= dt;
            CameraShakeTimer += dt;
            if (!IsTakedownLocked)
                targetOffset.y += Mathf.Sin(CameraShakeTimer * JumpShakeSpeed) * JumpShakeAmount * Mathf.Clamp01(shakeRemaining / Mathf.Max(0.01f, JumpshakeDuration));
        }
        float crouchCameraOffset = bodyCapsule != null && standingCapsuleHeight > 0f
            ? (standingCapsuleHeight - bodyCapsule.height) * crouchCameraMultiplier
            : 0f;
        Vector3 desiredCameraPosition = cameraRestPosition + targetOffset + Vector3.down * crouchCameraOffset;
        bool raisingFromCrouch = !IsCrouching && bodyCapsule != null &&
            bodyCapsule.height < standingCapsuleHeight - Mathf.Max(0.001f, postureHeightTolerance);
        float postureCameraSpeed = raisingFromCrouch ? standUpCameraSmooth : cameraPositionSmooth;
        cameraBasePosition = Vector3.Lerp(cameraBasePosition, desiredCameraPosition,
            1f - Mathf.Exp(-Mathf.Max(0.1f, postureCameraSpeed) * dt));
        UpdateStandingReadiness();
        SampleTakedownShake(dt, out Vector3 positionShake, out Vector3 rotationShake);
        Vector3 cinematicOffset = takedownCameraOffset * takedownCameraWeight + positionShake;
        camHolder.localPosition = cameraBasePosition + LimitTakedownCameraOffset(cinematicOffset);

        float wantedTilt = 0f;
        if (wallrun != null && wallrun.IsWallrunning)
            wantedTilt = wallrun.wallleft ? -Maxtilt : wallrun.wallright ? Maxtilt : 0f;
        currentTilt = Mathf.Lerp(currentTilt, wantedTilt, 1f - Mathf.Exp(-Tiltspeed * dt));
        currentRecoil = Mathf.MoveTowards(currentRecoil, 0f, recoilRecovery * dt);
        float cameraPitch = Mathf.Lerp(pitch - currentRecoil, takedownDownwardPitch, takedownCameraWeight);
        float cameraTilt = Mathf.Lerp(currentTilt, 0f, takedownCameraWeight);
        camHolder.localRotation = Quaternion.Euler(new Vector3(cameraPitch, 0f, cameraTilt) + rotationShake);

        float wantedFOV = IsAiming ? AimFOV : IsSprinting ? SprintFOV : CurrentFOV;
        TakedownPhase visualPhase = GetTakedownVisualPhase();
        bool cinematic = IsCinematicPhase(visualPhase);
        float fovTarget = cinematic ? GetTakedownFOV(visualPhase) : wantedFOV + fovKick;
        float fovSpeed = cinematic ? takedownFOVSpeed : takedownPhase == TakedownPhase.Recovery ? takedownRecoverySpeed : SprintFOV_Timer;
        Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, Mathf.Clamp(fovTarget, 1f, 179f), 1f - Mathf.Exp(-Mathf.Max(0.1f, fovSpeed) * dt));
        fovKick = Mathf.MoveTowards(fovKick, 0f, 16f * dt);
        if (vignette != null)
        {
            float target = IsSprinting ? SprintVignette : 0f;
            vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, target, 1f - Mathf.Exp(-VignetteSpeed * dt));
        }
    }

    private Ray GetLadderRay(CapsuleCollider capsuleRef)
    {
        if (useCameraForLadderRaycast && Camera != null)
            return new Ray(Camera.transform.position, Camera.transform.forward);

        Vector3 origin = (capsuleRef != null ? capsuleRef.bounds.center : transform.position) + Vector3.up * ladderRayHeight;
        return new Ray(origin, transform.forward);
    }

    private bool TryGrabLadder()
    {
        if (IsClimbing || ladderLayer.value == 0 || rb == null || rb.isKinematic ||
            Time.time < ladderRegrabTimer || Time.time < blastRecoveryUntil ||
            IsTakedownLocked || IsGrappling || IsInventoryOpen || pendingTakedownTarget != null ||
            CurrentHealth <= 0f || (wallrun != null && wallrun.IsWallrunning))
        {
            SetLadderPrompt(false);
            return false;
        }

        if (!autoGrabLadder && ladderInteractKey == KeyCode.E && inventory != null && inventory.IsLookingAtPickup)
        {
            SetLadderPrompt(false);
            return false;
        }

        Ray ray = GetLadderRay(bodyCapsule);
        bool hitValidLadder = Physics.Raycast(ray, out RaycastHit hit, ladderCheckDistance, ladderLayer, ladderTriggerInteraction) &&
                              hit.collider != null &&
                              Vector3.ProjectOnPlane(hit.normal, Vector3.up).sqrMagnitude >= 0.16f;

        if (!hitValidLadder)
        {
            SetLadderPrompt(false);
            return false;
        }

        SetLadderPrompt(true);

        bool wantsGrab = autoGrabLadder
            ? Input.GetAxisRaw("Vertical") > 0.1f
            : Input.GetKeyDown(ladderInteractKey);

        if (!wantsGrab)
            return false;

        if (EnterLadder(hit))
        {
            SetLadderPrompt(false);
            return true;
        }

        return false;
    }

    private void SetLadderPrompt(bool visible)
    {
        if (ladderPromptText == null)
            return;

        if (visible)
        {
            string message = string.IsNullOrEmpty(ladderPromptMessage)
                ? string.Empty
                : ladderPromptMessage.Replace("{0}", ladderInteractKey.ToString());

            if (ladderPromptText.text != message)
                ladderPromptText.text = message;
        }

        if (ladderPromptText.gameObject.activeSelf != visible)
            ladderPromptText.gameObject.SetActive(visible);
    }

    private bool EnterLadder(RaycastHit hit)
    {
        if (hit.collider == null)
            return false;

        Vector3 flatNormal = Vector3.ProjectOnPlane(hit.normal, Vector3.up);
        if (flatNormal.sqrMagnitude < 0.16f)
            return false;

        if (IsCrouching && !SetCrouching(false))
            return false;

        flatNormal.Normalize();
        activeLadderCollider = hit.collider;
        activeLadderNormal = flatNormal;

        float standOff = ladderStandOffDistance > 0f
            ? ladderStandOffDistance
            : (bodyCapsule != null ? bodyCapsule.radius + 0.08f : 0.45f);
        ladderAttachXZ = hit.point + activeLadderNormal * standOff;

        savedUseGravity = rb.useGravity;
        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        pendingTakedownTarget = null;
        DropProp();

        isClimbingLadder = true;
        isExitingLadderTop = false;
        ladderEnteredTime = Time.time;
        Canjump = false;
        hadGroundContact = false;
        jumpQueued = false;
        IsSprinting = false;
        IsAiming = false;
        aimWeight = 0f;

        if (equippedGun != null)
            equippedGun.CancelReload();

        if (inventory != null)
            inventory.SetHeldItemVisible(false);

        return true;
    }

    private void UpdateLadderClimbing()
    {
        if (activeLadderCollider == null || !activeLadderCollider.enabled || !activeLadderCollider.gameObject.activeInHierarchy)
        {
            ExitLadder(false);
            return;
        }

        float ladderTopY = activeLadderCollider.bounds.max.y;
        float ladderBottomY = activeLadderCollider.bounds.min.y;
        float feetY = GetPlayerFeetY();

        if (moveInput.y > 0.1f && feetY >= ladderTopY - ladderTopExitOffset)
        {
            BeginLadderTopExit(ladderTopY);
            return;
        }

        if (moveInput.y < -0.1f && Time.time >= ladderEnteredTime + 0.15f)
        {
            bool hitGround = Jumpchecktransform != null &&
                Physics.CheckSphere(Jumpchecktransform.position, groundCheckRadius, Ground, QueryTriggerInteraction.Ignore);

            if (hitGround || feetY <= ladderBottomY - 0.05f)
            {
                ExitLadder(false);
                return;
            }
        }

        Vector3 currentPos = rb.position;
        Vector3 toAttachXZ = new Vector3(ladderAttachXZ.x - currentPos.x, 0f, ladderAttachXZ.z - currentPos.z);
        Vector3 horizontalVelocity = Vector3.ClampMagnitude(toAttachXZ * ladderSnapSpeed, 4f);
        float verticalVelocity = moveInput.y * climbSpeed;
        rb.linearVelocity = new Vector3(horizontalVelocity.x, verticalVelocity, horizontalVelocity.z);
    }

    private void BeginLadderTopExit(float ladderTopY)
    {
        isClimbingLadder = false;
        isExitingLadderTop = true;
        ladderExitElapsed = 0f;
        exitStartPos = rb.position;

        float feetOffset = GetFeetOffsetFromRoot();
        float targetRootY = ladderTopY + ladderTopUpClearance - feetOffset;
        exitApexPos = new Vector3(exitStartPos.x, Mathf.Max(exitStartPos.y, targetRootY), exitStartPos.z);
        exitEndPos = exitApexPos - activeLadderNormal * ladderTopForwardDistance;

        Vector3 probeOrigin = new Vector3(exitEndPos.x, ladderTopY + 0.6f, exitEndPos.z);
        if (Physics.Raycast(probeOrigin, Vector3.down, out RaycastHit groundHit, 1.2f, Ground, QueryTriggerInteraction.Ignore) &&
            Mathf.Abs(groundHit.point.y - ladderTopY) <= 0.45f)
        {
            exitEndPos.y = groundHit.point.y + 0.02f - feetOffset;
        }

        if (!rb.isKinematic)
            rb.linearVelocity = Vector3.zero;
    }

    private void UpdateLadderTopExit()
    {
        ladderExitElapsed += Time.fixedDeltaTime;
        float halfDuration = Mathf.Max(0.025f, ladderTopExitDuration * 0.5f);

        if (ladderExitElapsed < halfDuration)
        {
            float t = Mathf.SmoothStep(0f, 1f, ladderExitElapsed / halfDuration);
            rb.MovePosition(Vector3.Lerp(exitStartPos, exitApexPos, t));
            return;
        }

        float forwardT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((ladderExitElapsed - halfDuration) / halfDuration));
        rb.MovePosition(Vector3.Lerp(exitApexPos, exitEndPos, forwardT));

        if (forwardT >= 1f)
            ExitLadder(true);
    }

    private void ExitLadder(bool completedTopExit)
    {
        if (!isClimbingLadder && !isExitingLadderTop)
            return;

        isClimbingLadder = false;
        isExitingLadderTop = false;
        activeLadderCollider = null;
        ladderExitElapsed = 0f;
        ladderRegrabTimer = Time.time + ladderRegrabCooldown;
        moveInput = Vector2.zero;
        jumpQueued = false;

        if (rb != null)
        {
            rb.useGravity = savedUseGravity;
            if (!rb.isKinematic)
                rb.linearVelocity = completedTopExit ? Vector3.zero : new Vector3(0f, Mathf.Min(rb.linearVelocity.y, 0f), 0f);
        }

        if (inventory != null)
            inventory.SetHeldItemVisible(true);
    }

    private float GetFeetOffsetFromRoot()
    {
        if (bodyCapsule == null) return 0f;
        return (bodyCapsule.center.y - bodyCapsule.height * 0.5f) * Mathf.Abs(transform.lossyScale.y);
    }

    private float GetPlayerFeetY()
    {
        return bodyCapsule != null ? bodyCapsule.bounds.min.y : transform.position.y;
    }

    private void InitializeTakedownVolume()
    {
        if (takedownVolume == null || takedownVolume == globalvolume) return;
        configuredTakedownVolume = takedownVolume;
        configuredTakedownVolume.weight = 0f;
        VolumeProfile profile = configuredTakedownVolume.profile;
        if (profile == null) return;
        if (!profile.TryGet(out takedownVignette))
            takedownVignette = profile.Add<Vignette>(false);
        takedownVignette.active = true;
        ApplyTakedownVignetteSettings();
    }

    private void ApplyTakedownVignetteSettings()
    {
        if (takedownVignette == null) return;
        takedownVignette.color.Override(takedownVignetteColor);
        takedownVignette.intensity.Override(Mathf.Clamp01(takedownVignetteIntensity));
        takedownVignette.smoothness.Override(Mathf.Clamp(takedownVignetteSmoothness, 0.01f, 1f));
    }

    public void SetTakedownPhase(TakedownPhase phase)
    {
        if (!enableTakedownEffects || !isActiveAndEnabled || phase == TakedownPhase.None)
        {
            ResetTakedownEffects();
            return;
        }
        if (phase == takedownPhase) return;
        TakedownPhase previous = takedownPhase;
        takedownPhase = phase;
        takedownReleaseRemaining = 0f;
        switch (phase)
        {
            case TakedownPhase.Aligning:
                takedownImpactRemaining = 0f;
                takedownShakeLength = 0f;
                break;
            case TakedownPhase.Stabbing:
                StartTakedownShake(alignmentShakeAmount, alignmentShakeRotation, alignmentShakeDuration);
                break;
            case TakedownPhase.Impact:
                takedownImpactRemaining = Mathf.Max(0.06f, impactShakeDuration);
                StartTakedownShake(impactShakeAmount, impactShakeRotation, impactShakeDuration);
                break;
            case TakedownPhase.Withdrawal:
                StartTakedownShake(withdrawalShakeAmount, withdrawalShakeRotation, withdrawalShakeDuration);
                break;
            case TakedownPhase.Recovery:
                if (previous == TakedownPhase.Withdrawal)
                    takedownReleaseRemaining = Mathf.Max(0f, takedownWithdrawalVisualHold);
                break;
        }
    }

    private TakedownPhase GetTakedownVisualPhase()
    {
        return takedownPhase == TakedownPhase.Recovery && takedownReleaseRemaining > 0f
            ? TakedownPhase.Withdrawal : takedownPhase;
    }

    private static bool IsCinematicPhase(TakedownPhase phase)
    {
        return phase != TakedownPhase.None && phase != TakedownPhase.Recovery;
    }

    private float GetTakedownFOV(TakedownPhase phase)
    {
        switch (phase)
        {
            case TakedownPhase.Impact: return takedownImpactFOV;
            case TakedownPhase.Holding: return takedownHoldFOV;
            case TakedownPhase.Withdrawal: return takedownWithdrawalFOV;
            default: return takedownFOV;
        }
    }

    private void UpdateTakedownEffects(float dt)
    {
        if (!enableTakedownEffects)
        {
            if (takedownPhase != TakedownPhase.None || takedownCameraWeight > 0f) ResetTakedownEffects();
            return;
        }
        if (takedownPhase == TakedownPhase.Impact)
        {
            takedownImpactRemaining -= dt;
            if (takedownImpactRemaining <= 0f) takedownPhase = TakedownPhase.Holding;
        }
        if (takedownPhase == TakedownPhase.Recovery)
            takedownReleaseRemaining = Mathf.Max(0f, takedownReleaseRemaining - dt);
        TakedownPhase visualPhase = GetTakedownVisualPhase();
        bool cinematic = IsCinematicPhase(visualPhase);
        float speed = cinematic ? takedownCameraTransitionSpeed : takedownRecoverySpeed;
        takedownCameraWeight = Mathf.Lerp(takedownCameraWeight, cinematic ? 1f : 0f,
            1f - Mathf.Exp(-Mathf.Max(0.1f, speed) * dt));
        if (!cinematic && takedownCameraWeight < 0.001f) takedownCameraWeight = 0f;

        float vignetteTarget = 0f;
        switch (visualPhase)
        {
            case TakedownPhase.Aligning: vignetteTarget = 0.65f; break;
            case TakedownPhase.Stabbing: vignetteTarget = 0.75f; break;
            case TakedownPhase.Impact: vignetteTarget = 1f; break;
            case TakedownPhase.Holding: vignetteTarget = 0.8f; break;
            case TakedownPhase.Withdrawal: vignetteTarget = 0.9f; break;
        }
        if (configuredTakedownVolume != null)
        {
            ApplyTakedownVignetteSettings();
            float vignetteSpeed = vignetteTarget > configuredTakedownVolume.weight ? takedownVignetteInSpeed : takedownVignetteOutSpeed;
            configuredTakedownVolume.weight = Mathf.Lerp(configuredTakedownVolume.weight, vignetteTarget,
                1f - Mathf.Exp(-Mathf.Max(0.1f, vignetteSpeed) * dt));
            if (vignetteTarget == 0f && configuredTakedownVolume.weight < 0.001f)
                configuredTakedownVolume.weight = 0f;
        }
        if (takedownPhase == TakedownPhase.Recovery && takedownReleaseRemaining <= 0f &&
            takedownCameraWeight == 0f && (configuredTakedownVolume == null || configuredTakedownVolume.weight == 0f) &&
            takedownShakeElapsed >= takedownShakeLength)
            takedownPhase = TakedownPhase.None;
    }

    private void StartTakedownShake(float amount, float rotation, float duration)
    {
        takedownShakeElapsed = 0f;
        takedownShakeLength = Mathf.Max(0f, duration);
        takedownShakePositionAmount = Mathf.Max(0f, amount);
        takedownShakeRotationAmount = Mathf.Max(0f, rotation);
    }

    private void SampleTakedownShake(float dt, out Vector3 position, out Vector3 rotation)
    {
        position = Vector3.zero;
        rotation = Vector3.zero;
        if (takedownShakeLength <= 0f || takedownShakeElapsed >= takedownShakeLength) return;
        takedownShakeElapsed = Mathf.Min(takedownShakeLength, takedownShakeElapsed + dt);
        float t = takedownShakeElapsed / takedownShakeLength;
        float envelope = (1f - t) * (1f - t);
        float sample = takedownShakeElapsed * Mathf.Max(0.1f, takedownShakeFrequency);
        Vector3 noise = new Vector3(
            Mathf.PerlinNoise(11.3f, sample) * 2f - 1f,
            Mathf.PerlinNoise(29.7f, sample) * 2f - 1f,
            Mathf.PerlinNoise(53.1f, sample) * 2f - 1f);
        position = noise * (takedownShakePositionAmount * envelope);
        rotation = new Vector3(noise.y, -noise.x, noise.z) * (takedownShakeRotationAmount * envelope);
    }

    private Vector3 LimitTakedownCameraOffset(Vector3 offset)
    {
        if (!checkTakedownCameraClearance || offset.sqrMagnitude < 0.000001f || Camera == null) return offset;
        Transform parent = camHolder.parent;
        Vector3 localDifference = cameraBasePosition - camHolder.localPosition;
        Vector3 origin = Camera.transform.position + (parent != null ? parent.TransformVector(localDifference) : localDifference);
        Vector3 worldOffset = parent != null ? parent.TransformVector(offset) : offset;
        float distance = worldOffset.magnitude;
        if (distance < 0.0001f) return offset;
        float radius = Mathf.Max(0.01f, takedownCameraClearanceRadius);
        Vector3 direction = worldOffset / distance;
        float allowed = distance;
        foreach (RaycastHit hit in Physics.SphereCastAll(origin, radius, direction, distance, takedownCameraObstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.distance <= 0.0001f) continue;
            allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - 0.01f));
        }
        for (int i = 0; i <= 6; i++)
        {
            float fraction = (allowed / distance) * (1f - i / 6f);
            bool blocked = false;
            foreach (Collider hit in Physics.OverlapSphere(origin + worldOffset * fraction, radius, takedownCameraObstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (hit == null || hit.transform.IsChildOf(transform)) continue;
                blocked = true;
                break;
            }
            if (!blocked) return offset * fraction;
        }
        return Vector3.zero;
    }

    private void ResetTakedownEffects()
    {
        bool hadEffects = takedownPhase != TakedownPhase.None || takedownCameraWeight > 0f;
        takedownPhase = TakedownPhase.None;
        takedownCameraWeight = 0f;
        takedownImpactRemaining = 0f;
        takedownReleaseRemaining = 0f;
        takedownShakeElapsed = 0f;
        takedownShakeLength = 0f;
        if (configuredTakedownVolume != null) configuredTakedownVolume.weight = 0f;
        if (!hadEffects || !cameraInitialized) return;
        if (camHolder != null)
        {
            camHolder.localPosition = cameraBasePosition;
            camHolder.localRotation = Quaternion.Euler(pitch - currentRecoil, 0f, currentTilt);
        }
        if (Camera != null) Camera.fieldOfView = Mathf.Clamp((IsAiming ? AimFOV : IsSprinting ? SprintFOV : CurrentFOV) + fovKick, 1f, 179f);
    }

    private void OnDisable()
    {
        ExitLadder(false);
        IsSprinting = false;
        pendingTakedownTarget = null;
        jumpQueued = false;
        DropProp();
        ResetTakedownEffects();
    }

    private void UpdateGrounded()
    {
        if (IsClimbing)
        {
            hadGroundContact = false;
            Canjump = false;
            return;
        }

        if (Jumpchecktransform == null) { Canjump = false; return; }
        bool nowGrounded = Physics.CheckSphere(Jumpchecktransform.position, groundCheckRadius, Ground, QueryTriggerInteraction.Ignore);
        if (nowGrounded && !hadGroundContact && rb.linearVelocity.y < -3f)
        {
            shakeRemaining = JumpshakeDuration;
            CameraShakeTimer = 0f;
        }
        hadGroundContact = nowGrounded;
        Canjump = nowGrounded;
    }

    private void HandleCrouchInput()
    {
        if (bodyCapsule == null || bodyCapsule.direction != 1 || standingCapsuleHeight <= 0f)
            return;

        if (IsClimbing)
            return;

        if (!IsCrouching && bodyCapsule.height < standingCapsuleHeight - postureHeightTolerance && !CanStand(pendingTakedownTarget))
        {
            IsCrouching = true;
            standingReadySince = -1f;
            jumpQueued = false;
            if (pendingTakedownTarget != null)
            {
                ReportTakedown("Stand-up cancelled: there is no longer enough room to stand.");
                pendingTakedownTarget = null;
            }
        }

        if (IsInventoryOpen || IsGrappling || IsTakedownLocked || pendingTakedownTarget != null || jumpQueued || !Canjump ||
            (wallrun != null && wallrun.IsWallrunning))
            return;

        if (toggleCrouch)
        {
            if (Input.GetKeyDown(crouchKey))
                SetCrouching(!IsCrouching);
        }
        else
        {
            SetCrouching(Input.GetKey(crouchKey));
        }
    }

    private void UpdateCrouchCollider()
    {
        if (bodyCapsule == null || bodyCapsule.direction != 1 || standingCapsuleHeight <= 0f)
            return;

        float desiredHeight = IsCrouching ? crouchHeight : standingCapsuleHeight;
        if (!IsCrouching && !CanStand(pendingTakedownTarget))
        {
            IsCrouching = true;
            standingReadySince = -1f;
            jumpQueued = false;
            if (pendingTakedownTarget != null)
            {
                ReportTakedown("Stand-up cancelled: there is no longer enough room to stand.");
                pendingTakedownTarget = null;
            }
            desiredHeight = crouchHeight;
        }

        bool extending = desiredHeight > bodyCapsule.height;
        float speed = extending ? standUpColliderSpeed : crouchHeightChangeSpeed;
        float height = Mathf.MoveTowards(bodyCapsule.height, desiredHeight, Mathf.Max(0.1f, speed) * Time.fixedDeltaTime);
        bodyCapsule.height = height;
        bodyCapsule.center = standingCapsuleCenter - Vector3.up * (standingCapsuleHeight - height) * 0.5f;
    }

    public bool SetCrouching(bool crouching)
    {
        return SetCrouching(crouching, null);
    }

    public bool SetCrouching(bool crouching, EnemyAI allowedStandOverlap)
    {
        if (bodyCapsule == null || bodyCapsule.direction != 1 || IsTakedownLocked)
            return false;

        if (crouching && IsClimbing)
            return false;

        if (!crouching && !CanStand(allowedStandOverlap))
            return false;

        if (IsCrouching == crouching)
            return true;

        IsCrouching = crouching;
        standingReadySince = -1f;
        if (crouching)
        {
            jumpQueued = false;
            IsSprinting = false;
        }
        return true;
    }

    public bool CanStand()
    {
        return CanStand(null);
    }

    public bool CanStand(EnemyAI allowedOverlap)
    {
        if (bodyCapsule == null || bodyCapsule.direction != 1)
            return false;

        if (standingCapsuleHeight <= 0f || bodyCapsule.height >= standingCapsuleHeight - 0.02f)
            return true;

        float worldRadius = bodyCapsule.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
        float bottomY = standingCapsuleCenter.y - standingCapsuleHeight * 0.5f;
        float currentTopY = bottomY + bodyCapsule.height - bodyCapsule.radius;
        float standingTopY = bottomY + standingCapsuleHeight - bodyCapsule.radius;
        Vector3 currentTop = transform.TransformPoint(new Vector3(standingCapsuleCenter.x, currentTopY, standingCapsuleCenter.z));
        Vector3 standingTop = transform.TransformPoint(new Vector3(standingCapsuleCenter.x, standingTopY, standingCapsuleCenter.z));
        int hitCount = Physics.OverlapCapsuleNonAlloc(currentTop, standingTop, worldRadius * 0.96f,
            standClearanceHits, crouchOverheadMask, QueryTriggerInteraction.Ignore);

        if (hitCount >= standClearanceHits.Length)
            return false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = standClearanceHits[i];
            if (hit == null || hit.transform.IsChildOf(transform) || hit.attachedRigidbody == rb)
                continue;
            if (allowedOverlap != null && hit.GetComponentInParent<EnemyAI>() == allowedOverlap)
                continue;
            return false;
        }

        return true;
    }

    private void UpdateStandingReadiness()
    {
        bool capsuleReady = bodyCapsule != null && !IsCrouching &&
            bodyCapsule.height >= standingCapsuleHeight - Mathf.Max(0.001f, postureHeightTolerance);
        bool cameraReady = Mathf.Abs(cameraBasePosition.y - cameraRestPosition.y) <= Mathf.Max(0.001f, postureCameraTolerance);

        if (capsuleReady && cameraReady)
        {
            if (standingReadySince < 0f)
                standingReadySince = Time.time;
        }
        else
        {
            standingReadySince = -1f;
        }
    }

    private void ReadInput()
    {
        if (IsClimbing)
        {
            moveInput = isClimbingLadder
                ? new Vector2(0f, Mathf.Clamp(Input.GetAxisRaw("Vertical"), -1f, 1f))
                : Vector2.zero;
            IsAiming = false;
            jumpQueued = false;
            UpdateSprintStamina(false, Time.deltaTime);
            Currentspeed = 0f;
            return;
        }

        bool waitingForTakedownStand = pendingTakedownTarget != null;
        moveInput = (IsGrappling || IsInventoryOpen || IsTakedownLocked || waitingForTakedownStand)
            ? Vector2.zero
            : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        moveInput = Vector2.ClampMagnitude(moveInput, 1f);
        IsAiming = equippedGun != null && !equippedGun.IsReloading && Input.GetMouseButton(1) && !IsGrappling && !IsInventoryOpen &&
            !IsTakedownLocked && !waitingForTakedownStand;

        bool sprintInput = !IsAiming && !IsGrappling && !IsInventoryOpen && !IsTakedownLocked &&
            !waitingForTakedownStand && CurrentHealth > 0f && Time.time >= blastRecoveryUntil &&
            (wallrun == null || !wallrun.IsWallrunning) && Canjump && moveInput.y > 0.1f &&
            Input.GetKey(KeyCode.LeftShift);

        if (sprintInput && IsCrouching)
            SetCrouching(false);

        bool sprintRequested = sprintInput && IsPostureFullyStanding;
        UpdateSprintStamina(sprintRequested, Time.deltaTime);

        bool jumpPressed = Input.GetKeyDown(KeyCode.Space) && Canjump && !IsTakedownLocked &&
            !IsGrappling && !IsInventoryOpen && !waitingForTakedownStand && CurrentHealth > 0f &&
            (wallrun == null || !wallrun.IsWallrunning);
        if (jumpPressed)
        {
            if (!IsCrouching || SetCrouching(false))
                jumpQueued = true;
        }

        Currentspeed = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude;
        if (IsSprinting && Currentspeed > 0.3f)
            SoundManager.MakeNoise(transform.position, 5f, gameObject);
    }

    private void UpdateSprintStamina(bool sprintRequested, float dt)
    {
        float capacity = Mathf.Max(0.01f, maxStamina);
        currentStamina = Mathf.Clamp(currentStamina, 0f, capacity);
        if (currentStamina <= 0f) staminaExhausted = true;

        if (staminaExhausted && currentStamina >= capacity * Mathf.Clamp(staminaRecoveryFraction, 0.01f, 1f) &&
            !Input.GetKey(KeyCode.LeftShift))
            staminaExhausted = false;

        IsSprinting = sprintRequested && !staminaExhausted && currentStamina > 0f;
        if (IsSprinting)
        {
            currentStamina = Mathf.Max(0f, currentStamina - Mathf.Max(0.01f, staminaDrainRate) * dt);
            staminaRechargeTimer = Mathf.Max(0f, staminaRechargeDelay);
            if (currentStamina <= 0f)
            {
                staminaExhausted = true;
                IsSprinting = false;
            }
            return;
        }

        float rechargeTime = Mathf.Max(0f, dt - staminaRechargeTimer);
        staminaRechargeTimer = Mathf.Max(0f, staminaRechargeTimer - dt);
        currentStamina = Mathf.Min(capacity, currentStamina + Mathf.Max(0f, staminaRechargeRate) * rechargeTime);
        if (staminaExhausted && currentStamina >= capacity * Mathf.Clamp(staminaRecoveryFraction, 0.01f, 1f) &&
            !Input.GetKey(KeyCode.LeftShift))
            staminaExhausted = false;
    }

    private void InitializeStatusBars()
    {
        if (staminaBar != null)
        {
            staminaBar.minValue = 0f;
            staminaBar.maxValue = Mathf.Max(0.01f, maxStamina);
            staminaBar.wholeNumbers = false;
            staminaBar.interactable = false;
            staminaBar.SetValueWithoutNotify(currentStamina);
        }
        if (staminaBarFill == null && staminaBar != null && staminaBar.fillRect != null)
            staminaBarFill = staminaBar.fillRect.GetComponent<Image>();
        if (healthBar != null)
        {
            healthBar.minValue = 0f;
            healthBar.maxValue = Mathf.Max(0.01f, MaxHealth);
            healthBar.wholeNumbers = false;
            healthBar.interactable = false;
        }
        UpdateHealthBar();
        UpdateStatusBars(0f);
    }

    private void UpdateStatusBars(float dt)
    {
        float capacity = Mathf.Max(0.01f, maxStamina);
        if (staminaBar != null)
        {
            staminaBar.maxValue = capacity;
            float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, staminaBarLerpSpeed) * dt);
            float value = Mathf.Lerp(staminaBar.value, currentStamina, blend);
            if (Mathf.Abs(value - currentStamina) < 0.01f) value = currentStamina;
            staminaBar.SetValueWithoutNotify(value);
        }
        if (staminaBarFill != null)
        {
            float fraction = currentStamina / capacity;
            staminaBarFill.color = staminaExhausted || fraction < 0.2f ? staminaEmptyColor :
                fraction < 0.4f ? staminaLowColor : staminaReadyColor;
        }
        UpdateHealthBar();
    }

    private void UpdateHealthBar()
    {
        if (healthBar == null) return;
        healthBar.maxValue = Mathf.Max(0.01f, MaxHealth);
        healthBar.SetValueWithoutNotify(Mathf.Clamp(CurrentHealth, 0f, Mathf.Max(0f, MaxHealth)));
    }

    private void Look()
    {
        if (IsInventoryOpen || IsTakedownLocked)
            return;

        yaw += Input.GetAxisRaw("Mouse X") * mousesensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * mousesensitivity, -maxLookUp, maxLookDown);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public void SetEquippedGun(EquippableGun gun, Transform handRoot)
    {
        if (weaponRoot != handRoot)
        {
            weaponRoot = handRoot;
            if (weaponRoot != null)
            {
                weaponHipPosition = weaponRoot.localPosition;
                weaponHipRotation = weaponRoot.localRotation;
            }
        }
        equippedGun = gun;

        if (ammoUI != null)
            ammoUI.SetTargetGun(gun);

        WeaponHandIK handIK = GetComponent<WeaponHandIK>();

        if (handIK != null)
            handIK.OnGunEquipped(gun);

        if (gun == null) IsAiming = false;
    }

    private void UpdateAiming()
    {
        if (IsClimbing)
        {
            aimWeight = 0f;
            return;
        }

        aimWeight = Mathf.MoveTowards(aimWeight, IsAiming ? 1f : 0f, aimTransitionSpeed * Time.deltaTime);
        if (weaponRoot == null) return;

        Vector3 targetPosition = equippedGun == null
            ? weaponHipPosition
            : weaponHipPosition + equippedGun.adsLocalPositionOffset;
        Quaternion targetRotation = equippedGun == null
            ? weaponHipRotation
            : weaponHipRotation * Quaternion.Euler(equippedGun.adsLocalEulerOffset);
        weaponRoot.localPosition = Vector3.Lerp(weaponHipPosition, targetPosition, aimWeight);
        weaponRoot.localRotation = Quaternion.Slerp(weaponHipRotation, targetRotation, aimWeight);
    }

    private void HandleReload()
    {
        if (IsClimbing || IsTakedownLocked || IsGrappling || IsInventoryOpen || pendingTakedownTarget != null || equippedGun == null)
            return;

        if (Input.GetKeyDown(reloadKey))
            equippedGun.TryStartReload();
    }

    private void HandleShooting()
    {
        if (IsClimbing || IsTakedownLocked || pendingTakedownTarget != null)
            return;
        EquippableGun gun = equippedGun;
        if (gun == null || gun.IsReloading || IsGrappling || IsInventoryOpen || Camera == null) return;

        bool wantsShot = gun.automaticFire ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
        float shotsPerSecond = Mathf.Max(0.01f, gun.shotsPerSecond);
        if (!wantsShot || Time.time < nextShotTime) return;
        nextShotTime = Time.time + 1f / shotsPerSecond;

        if (!gun.TryConsumeAmmo(1))
            return;

        float spread = Mathf.Lerp(gun.hipSpread, gun.aimSpread, aimWeight);
        Vector2 randomSpread = Random.insideUnitCircle * spread;
        Vector3 direction = Quaternion.Euler(randomSpread.y, randomSpread.x, 0f) * Camera.transform.forward;
        Ray shot = new Ray(Camera.transform.position, direction);

        if (Physics.Raycast(shot, out RaycastHit hit, gun.range, ShootLayers, QueryTriggerInteraction.Ignore))
        {
            EnemyAI enemy = hit.collider.GetComponentInParent<EnemyAI>();
            if (enemy != null && !enemy.IsDead()) enemy.TakeBulletDamage(gun.damage, hit.point, direction);
            if (gun.impactEffect != null)
                Destroy(Instantiate(gun.impactEffect, hit.point, Quaternion.LookRotation(hit.normal)), 2f);
        }
        if (gun.muzzleFlash != null) gun.muzzleFlash.Play();
        if (gun.fireAudio != null && gun.fireAudio.clip != null)
            gun.fireAudio.PlayOneShot(gun.fireAudio.clip);
        currentRecoil = Mathf.Min(currentRecoil + gun.recoilPerShot * (IsAiming ? 0.65f : 1f), 8f);
        if (fullBodyAnimation != null) fullBodyAnimation.NotifyShot();
        SoundManager.MakeNoise(transform.position, 80f, gameObject);
    }

    private bool HandleTakedown()
    {
        if (IsClimbing) { SetTakedownPrompt(false); return false; }

        bool pressed = Input.GetKeyDown(KeyCode.E);
        if (IsTakedownLocked) { SetTakedownPrompt(false); return true; }

        if (pendingTakedownTarget != null)
        {
            SetTakedownPrompt(false);
            moveInput = Vector2.zero;
            IsSprinting = false;
            IsAiming = false;

            if (!pendingTakedownTarget.isActiveAndEnabled || pendingTakedownTarget.IsDead())
            {
                ReportTakedown("Queued takedown cancelled: target became unavailable while standing up.");
                pendingTakedownTarget = null;
                return true;
            }

            if (!Canjump || IsGrappling || IsInventoryOpen || CurrentHealth <= 0f ||
                (wallrun != null && wallrun.IsWallrunning))
            {
                ReportTakedown("Queued takedown cancelled: player state changed during stand-up.");
                pendingTakedownTarget = null;
                return true;
            }

            if (IsReadyForTakedownAfterStand)
            {
                EnemyAI queuedTarget = pendingTakedownTarget;
                pendingTakedownTarget = null;
                string reason = knifeTakedown.CheckStart(queuedTarget, true);
                if (reason != null)
                    ReportTakedown("Queued takedown cancelled: " + reason);
                else
                    knifeTakedown.TryBegin(queuedTarget);
            }
            return true;
        }

        if (!pressed && Interactive_img == null) return false;

        bool needsStand = !IsPostureFullyStanding;
        string targetReason = GetTakedownTarget(out EnemyAI target, needsStand);
        SetTakedownPrompt(!pressed && targetReason == null);
        if (!pressed) return false;
        if (targetReason != null) { ReportTakedown(targetReason); return false; }

        if (needsStand)
        {
            pendingTakedownTarget = target;
            if (!SetCrouching(false, target))
            {
                pendingTakedownTarget = null;
                ReportTakedown("Cannot begin takedown: there is not enough room to stand up first.");
                return true;
            }

            moveInput = Vector2.zero;
            jumpQueued = false;
            IsSprinting = false;
            IsAiming = false;
            ReportTakedown("Standing up before takedown. Waiting for camera, capsule and idle transition.");
            return true;
        }

        return knifeTakedown.TryBegin(target);
    }

    private string GetTakedownTarget(out EnemyAI target, bool allowStandTransition = false)
    {
        target = null;
        if (IsClimbing) return "Cannot takedown while climbing.";
        if (IsTakedownLocked) return "Takedown already active.";
        if (knifeTakedown == null) return "Add KnifeTakedownController to player root.";
        if (IsInventoryOpen) return "Close inventory.";
        if (inventory != null && inventory.IsLookingAtPickup) return "Pickup has interaction priority.";
        if (!knifeTakedown.HasKnifeEquipped) return "Equip knife.";
        if (Enemy_Layer.value == 0) return "Assign Enemy_Layer.";
        Vector3 center = bodyCapsule != null ? bodyCapsule.bounds.center : transform.position;
        Collider[] nearby = Physics.OverlapSphere(center, Mathf.Max(0.1f, takedownRadius), Enemy_Layer, QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity;
        string reason = "No eligible guard within rear takedown radius.";
        foreach (Collider c in nearby)
        {
            EnemyAI candidate = c.GetComponentInParent<EnemyAI>();
            if (candidate == null || candidate.IsDead() || candidate.IsBeingTakenDown) continue;
            Vector3 toPlayer = Vector3.ProjectOnPlane(transform.position - candidate.transform.position, Vector3.up);
            Vector3 forward = Vector3.ProjectOnPlane(candidate.transform.forward, Vector3.up);
            if (toPlayer.sqrMagnitude < 0.001f || Vector3.Angle(forward, toPlayer) < takedownBehindAngle) continue;
            float distance = (c.ClosestPoint(center) - center).sqrMagnitude;
            if (distance >= best) continue;
            string invalid = knifeTakedown.CheckStart(candidate, true, allowStandTransition);
            if (invalid != null) { reason = invalid; continue; }
            best = distance;
            target = candidate;
        }
        return target != null ? null : reason;
    }

    public void ReportTakedown(string message)
    {
        if (logTakedownChecks) Debug.Log("[Takedown] " + message, this);
    }

    private void SetTakedownPrompt(bool visible)
    {
        if (Interactive_img != null && Interactive_img.activeSelf != visible)
            Interactive_img.SetActive(visible);
    }

    private void UpdateAnimation()
    {
        if (anim == null) return;
        bool moving = Currentspeed > 0.12f;
        float speedBlend = 0f;
        if (moving)
        {
            speedBlend = Currentspeed <= walkspeed
                ? Mathf.InverseLerp(0f, Mathf.Max(0.01f, walkspeed), Currentspeed) * 0.5f
                : Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(walkspeed, Mathf.Max(walkspeed + 0.01f, Sprintspeed), Currentspeed));
        }
        if (hasSpeedParameter)
        {
            anim.SetFloat("Speed", speedBlend, 0.09f, Time.deltaTime);
            if (!moving && anim.GetFloat("Speed") < 0.015f) anim.SetFloat("Speed", 0f);
        }
        if (hasIdleParameter) anim.SetBool("isIdle", !moving && Canjump && !IsClimbing);
        if (hasSprintParameter) anim.SetBool("isSprinting", IsSprinting && moving);
        bool airborne = !IsGrappling && !IsClimbing && !IsTakedownLocked && (wallrun == null || !wallrun.IsWallrunning) &&
            (!Canjump || rb.linearVelocity.y > 0.5f);
        if (hasJumpParameter) anim.SetBool("isJumping", airborne);
        if (hasAirborneParameter) anim.SetBool(IsAirborneHash, airborne);
        if (hasCrouchingParameter) anim.SetBool(IsCrouchingHash, IsCrouching);
        if (hasCrouchSpeedParameter)
        {
            float speed = IsCrouching ? Mathf.Clamp01(Currentspeed / Mathf.Max(0.1f, crouchSpeed)) : 0f;
            anim.SetFloat(CrouchSpeedHash, speed, 0.1f, Time.deltaTime);
        }
        if (hasClimbingParameter) anim.SetBool(IsClimbingHash, IsClimbing);
        if (hasClimbSpeedParameter)
            anim.SetFloat(ClimbSpeedHash, isClimbingLadder ? moveInput.y : (isExitingLadderTop ? 1f : 0f));
    }

    public void SetGrappleMovementLocked(bool locked)
    {
        if (locked && IsClimbing) ExitLadder(false);
        IsGrappling = locked;
        if (anim != null && hasGrapplingParameter && anim.isActiveAndEnabled)
            anim.SetBool(IsGrapplingHash, locked);
        if (locked)
        {
            pendingTakedownTarget = null;
            DropProp();
            jumpQueued = false;
            IsSprinting = false;
            if (IsCrouching && CanStand())
            {
                IsCrouching = false;
                standingReadySince = -1f;
            }
        }
    }

    public void AddFovKick(float amount) { fovKick += amount; }

    public void TakeDamage(float amount)
    {
        CurrentHealth = Mathf.Max(0f, CurrentHealth - Mathf.Max(0f, amount));
        UpdateHealthBar();
        if (CurrentHealth <= 0f)
        {
            ExitLadder(false);
            pendingTakedownTarget = null;
            jumpQueued = false;
            if (knifeTakedown != null) knifeTakedown.CancelForPlayerDeath();
            enabled = false; Debug.Log("Player died", this);
            if (PlayerDied != null) PlayerDied.SetActive(true);
        }
    }
    public void TakeDamage() { TakeDamage(10f); }

    private bool TryInteractElectricalWire()
    {
        if (IsClimbing)
            return false;

        if (!Input.GetKeyDown(KeyCode.E))
            return false;

        if (Camera == null || IsInventoryOpen || IsTakedownLocked || IsGrappling || CurrentHealth <= 0f)
            return false;

        if (inventory != null && inventory.IsLookingAtPickup)
            return false;

        if (!Physics.Raycast(Camera.transform.position, Camera.transform.forward,
                out RaycastHit hit, 7f, ~0, QueryTriggerInteraction.Collide))
            return false;

        ElectricalWireTerminal terminal = hit.collider.GetComponentInParent<ElectricalWireTerminal>();
        if (terminal == null)
            return false;

        terminal.TryInteract();
        return true;
    }

    public void Interactable()
    {
        if (IsClimbing || !Input.GetKeyDown(KeyCode.E))
            return;

        if (Physics.Raycast(Camera.transform.position,
            Camera.transform.forward, out RaycastHit hit, 7f))
        {
            Barrel barrel = hit.collider.GetComponentInParent<Barrel>();

            if (barrel != null && Input.GetKeyDown(KeyCode.E))
            {
                barrel.KnockOver(Camera.transform.forward);
            }
        }
    }

    public void SetTakedownLocked(bool locked)
    {
        if (locked && IsClimbing)
            ExitLadder(false);

        if (IsTakedownLocked && !locked)
            yaw = rb.rotation.eulerAngles.y;
        IsTakedownLocked = locked;

        if (locked)
        {
            pendingTakedownTarget = null;
            DropProp();
            moveInput = Vector2.zero;
            jumpQueued = false;
            IsSprinting = false;
            IsAiming = false;

            if (!rb.isKinematic) rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        }
    }

    public void AlignTakedownView(float blend)
    {
        pitch = Mathf.Lerp(pitch, 0f, Mathf.Clamp01(blend));
        currentRecoil = 0f;
    }

    private bool CanCarryProp()
    {
        return Camera != null && CurrentHealth > 0f && Time.timeScale > 0f &&
            !IsTakedownLocked && !IsGrappling && !IsClimbing && !IsInventoryOpen &&
            Time.time >= blastRecoveryUntil && (wallrun == null || !wallrun.IsWallrunning);
    }

    private void ThrowObjects()
    {
        if (!CanCarryProp())
        {
            DropProp();
            return;
        }

        if (Input.GetKeyDown(propDropKey))
        {
            DropProp();
            return;
        }

        if (!Input.GetKeyDown(propThrowKey)) return;
        if (heldProp != null) ThrowProp();
        else PickupProp();
    }

    private bool IsOwnPropHit(Collider hit)
    {
        return hit == null || hit.attachedRigidbody == rb || hit.transform.IsChildOf(transform);
    }

    private void PickupProp()
    {
        Ray ray = new Ray(Camera.transform.position, Camera.transform.forward);
        RaycastHit closest = default;
        float closestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(ray, propPickupRange, ~0, QueryTriggerInteraction.Ignore))
        {
            if (IsOwnPropHit(hit.collider) || hit.distance >= closestDistance) continue;
            closest = hit;
            closestDistance = hit.distance;
        }

        if (closest.collider == null) return;
        Rigidbody target = closest.collider.attachedRigidbody;
        if (target == null || target == rb || target.isKinematic || target.mass > propMaxMass) return;
        if ((ThrowableLayer.value & (1 << target.gameObject.layer)) == 0) return;
        if (target.GetComponentInParent<EnemyAI>() != null) return;

        heldProp = target;
        propOriginalGravity = target.useGravity;
        propBlockedTime = 0f;
        target.useGravity = false;
        target.linearVelocity = Vector3.zero;
        target.angularVelocity = Vector3.zero;
        target.WakeUp();
    }

    private bool IsPropObstructed(Vector3 center)
    {
        Vector3 origin = Camera.transform.position;
        Vector3 direction = center - origin;
        float distance = direction.magnitude;
        if (distance <= 0.01f) return false;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction / distance, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (IsOwnPropHit(hit.collider) || hit.collider.attachedRigidbody == heldProp) continue;
            return true;
        }
        return false;
    }

    private void CarryProp()
    {
        if (heldProp == null) return;
        if (!CanCarryProp() || heldProp.isKinematic || !heldProp.gameObject.activeInHierarchy)
        {
            DropProp();
            return;
        }

        Vector3 holdPosition = Camera.transform.position + Camera.transform.forward * propHoldDistance + Vector3.up * propHoldHeight;
        Vector3 center = heldProp.worldCenterOfMass;
        Vector3 difference = holdPosition - center;
        if (difference.magnitude > propMaxCarryDistance)
        {
            DropProp();
            return;
        }

        if (IsPropObstructed(center))
        {
            propBlockedTime += Time.fixedDeltaTime;
            heldProp.linearVelocity = Vector3.MoveTowards(heldProp.linearVelocity, Vector3.zero, propFollowAcceleration * Time.fixedDeltaTime);
            if (propBlockedTime >= propObstructionGrace) DropProp();
            return;
        }

        propBlockedTime = 0f;
        Vector3 targetVelocity = Vector3.ClampMagnitude(difference * propFollowSpeed, propMaxFollowVelocity);
        heldProp.linearVelocity = Vector3.MoveTowards(heldProp.linearVelocity, targetVelocity, propFollowAcceleration * Time.fixedDeltaTime);
        heldProp.angularVelocity = Vector3.Lerp(heldProp.angularVelocity, Vector3.zero, 1f - Mathf.Exp(-8f * Time.fixedDeltaTime));
    }

    private void ThrowProp()
    {
        if (heldProp == null || Camera == null) return;
        Rigidbody target = heldProp;
        DropProp();
        if (target.isKinematic) return;
        target.linearVelocity = Vector3.zero;
        Vector3 force = Camera.transform.forward * propThrowForce + Vector3.up * propUpwardForce;
        target.AddForce(force, ForceMode.Impulse);
        target.AddTorque(Random.insideUnitSphere * propThrowSpin, ForceMode.Impulse);
    }

    private void DropProp()
    {
        if (heldProp != null) heldProp.useGravity = propOriginalGravity;
        heldProp = null;
        propBlockedTime = 0f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        Gizmos.DrawWireSphere(capsule != null ? capsule.bounds.center : transform.position, takedownRadius);
        if (Camera != null)
            Gizmos.DrawRay(Camera.transform.position, Camera.transform.forward * 7f);

        if (debugLadderRaycast)
        {
            Gizmos.color = Color.green;
            Ray ladderRay = GetLadderRay(capsule);
            Gizmos.DrawRay(ladderRay.origin, ladderRay.direction * ladderCheckDistance);
        }

        if (Jumpchecktransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(Jumpchecktransform.position, groundCheckRadius);
        }
    }
}