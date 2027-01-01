using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class Cover_Enemy : EnemyAI
{
    public enum CombatState
    {
        None,
        Alert,
        MoveToCover,
        SettleIn,
        Hidden,
        Telegraph,
        StepOut,
        Fire,
        Recover,
        ReturnToHide,
        OpenCombat
    }

    private enum Exposure { Kneel, Stand, StepOut }

    [Header("Debug")]
    public CombatState combatState = CombatState.None;
    public bool logCombatStates;

    [Header("Cover Selection")]
    [Min(1f)] public float maxCoverSearchRadius = 20f;
    [Min(0.5f)] public float minDistanceFromPlayer = 3.5f;
    [Min(0.05f)] public float coverSurfacePadding = 0.25f;
    [Min(0.1f)] public float coverMoveSpeed = 5.5f;
    [Min(0.1f)] public float coverArrivalTolerance = 0.45f;
    [Min(0.1f)] public float coverReevalInterval = 0.6f;
    [Min(0.1f)] public float coverRetryInterval = 0.75f;
    [Min(0f)] public float flankedCoverCooldown = 4f;
    public bool penalizePathPastPlayer = true;
    [Min(0.5f)] public float pathPlayerClearance = 2.5f;
    [Min(0f)] public float pathPastPlayerPenalty = 15f;
    [Min(0.5f)] public float maxRunToCoverTime = 2.5f;
    [Min(2f)] public float maxCoverPathLength = 12f;
    [Range(0, 99)] public int rangedAvoidancePriority = 60;

    [Header("Close Combat")]
    [Min(1f)] public float closeCombatRange = 6.5f;
    [Min(0.5f)] public float forcedCombatDuration = 3.5f;
    public bool interruptRunOnDamage = true;
    [Min(0.1f)] public float closeBurstCooldown = 0.7f;

    [Header("Cover Combat Cycle")]
    [Min(0f)] public float alertDuration = 0.4f;
    [Min(0f)] public float settleDuration = 0.25f;
    [Min(0.1f)] public float hideDurationMin = 1.0f;
    [Min(0.1f)] public float hideDurationMax = 2.2f;
    [Tooltip("Visible wind-up before the first shot.")]
    [Min(0f)] public float peekAimDelay = 0.35f;
    [Min(0f)] public float postShootPause = 0.3f;
    [Min(60f)] public float coverTurnSpeed = 240f;
    [Range(2f, 25f)] public float aimAngleThreshold = 8f;
    [Min(1f)] public float maxShootRange = 25f;
    [Min(1)] public int emptyPeeksBeforeInvestigate = 2;
    [Min(1)] public int exposuresBeforeRelocate = 3;
    [Min(1)] public int maxSimultaneousShooters = 1;
    [Min(0f)] public float flankGraceTime = 0.25f;
    public bool crouchBehindShortCover = true;
    public bool crouchBehindTallCover = false;
    [Min(0.3f)] public float crouchedEyeHeight = 0.85f;
    [Tooltip("Gun height when firing from a kneel.")]
    [Min(0.3f)] public float kneelFireHeight = 1.05f;
    [Min(0.5f)] public float tallCoverMaxPeekDistance = 3.8f;
    [Min(0.2f)] public float tallCoverPeekStep = 0.6f;
    [Min(0.5f)] public float peekMoveTimeout = 2.0f;
    [Min(0.5f)] public float peekWalkSpeed = 1.7f;

    [Header("Shot Timing (match to the firing clips)")]
    [Min(1)] public int shotsPerBurst = 3;
    [Tooltip("Where in one loop of the kneeling/cover fire clip the shot happens (0-1).")]
    [Range(0f, 0.95f)] public float shotPointInClip = 0.1f;
    [Tooltip("Recoil kicks in one loop of the kneeling/cover fire clip.")]
    [Min(1)] public int shotsPerClipLoop = 1;
    [Tooltip("Exact Animator state name on Base Layer for standing / close-combat shooting.")]
    public string standShootingStateName = "StandShooting";
    [Tooltip("Where in one loop of the standing/close-combat fire clip the shot happens (0-1).")]
    [Range(0f, 0.95f)] public float standShotPointInClip = 0.1f;
    [Tooltip("Recoil kicks in one loop of the standing/close-combat fire clip.")]
    [Min(1)] public int standShotsPerClipLoop = 1;
    [Tooltip("Safety: fire anyway if the clip produces no shot for this long.")]
    [Min(0.2f)] public float shotTimeout = 1.5f;

    [Header("Aim Correction (spine)")]
    public float standAimYawOffset = 0f;
    public float kneelAimYawOffset = 0f;
    [Range(0f, 60f)] public float maxAimPitch = 35f;

    [Header("Turn In Place (hidden only)")]
    public bool backToCoverWhenHidden = false;
    [Range(30f, 90f)] public float turnTriggerAngle = 60f;
    [Min(0.2f)] public float turnClipDuration = 0.7f;

    [Header("Hitscan Shooting & Friendly Fire")]
    public Transform firePoint;
    [Min(0f)] public float shotDamage = 10f;
    [Range(0f, 15f)] public float shotSpreadDegrees = 2f;
    public LayerMask shotHitMask;
    public LayerMask friendlyLayerMask;
    [Min(0.05f)] public float friendlyCheckRadius = 0.32f;
    public bool holdFireWhenAllyInLine = true;
    public bool debugDrawShots = false;

    [Header("Weapon Mount, Drop & Telegraph")]
    public Transform weaponRoot;
    [Tooltip("Optional child transform placed on the weapon's pistol grip/handle to align directly to the palm.")]
    public Transform weaponGripPoint;
    public bool autoMountWeaponToRightHand = true;
    [Tooltip("Applies Weapon Hand Local Position/Euler every frame so you can tune the gun fit live in Play Mode.")]
    public bool liveUpdateWeaponOffset = true;
    public Vector3 weaponHandLocalPosition = new Vector3(0.02f, 0.04f, 0.02f);
    public Vector3 weaponHandLocalEulerAngles = new Vector3(0f, 90f, 0f);
    public Transform leftHandGripTarget;
    public bool dropWeaponOnDeath = true;
    [Min(1f)] public float droppedWeaponLifetime = 20f;
    public GameObject aimTelegraphVisual;

    [Header("Shooting Audio")]
    public AudioSource shootAudioSource;
    public AudioClip[] shootClips;
    [Range(0f, 1f)] public float shootVolume = 0.85f;
    [Range(0.5f, 1.5f)] public float shootPitchMin = 0.94f;
    [Range(0.5f, 1.5f)] public float shootPitchMax = 1.06f;
    public AudioClip returnToCoverClip;
    [Range(0f, 1f)] public float returnClipVolume = 0.6f;
    public AudioClip[] alertClips;
    [Range(0f, 1f)] public float alertClipVolume = 0.75f;

    [Header("Shooting VFX")]
    public GameObject muzzleFlashPrefab;
    public ParticleSystem muzzleFlashParticles;
    public ParticleSystem shellEjectParticles;
    public Light muzzleFlashLight;
    [Min(0.01f)] public float muzzleFlashLifetime = 0.08f;
    [Min(0.01f)] public float muzzleLightDuration = 0.05f;
    public GameObject impactEffectPrefab;
    public GameObject playerHitEffectPrefab;
    [Min(0.1f)] public float impactEffectLifetime = 1.0f;
    public LineRenderer tracerLine;
    [Min(0.01f)] public float tracerDuration = 0.06f;

    [Header("Collider & Death")]
    public bool adjustColliderOnCrouch = true;
    [Range(0.35f, 0.9f)] public float crouchVisualScaleY = 0.6f;
    public bool disableColliderOnDeath = true;

    protected override bool UsesMeleeCoordination => false;

    public override bool CanCoordinateCombat =>
        isActiveAndEnabled && !IsDead() && !IsBeingTakenDown &&
        player != null && AgentReady() && !IsInsideSmoke &&
        (CurrentState == Enemystate.Attack ||
         (CurrentState == Enemystate.Following && (HasVisualContact || combatState == CombatState.OpenCombat)));

    private static readonly int BaseIdleHash = Animator.StringToHash("Isidle");
    private static readonly int BaseWalkHash = Animator.StringToHash("Iswalking");
    private static readonly int BaseChaseHash = Animator.StringToHash("IsChasing");
    private static readonly int BaseProcessingHash = Animator.StringToHash("IsProcessing");
    private static readonly int BaseMoveSpeedHash = Animator.StringToHash("MoveSpeed");
    private static readonly int IsInCoverHash = Animator.StringToHash("IsInCover");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int IsPeekingHash = Animator.StringToHash("IsPeeking");
    private static readonly int PeekMirrorHash = Animator.StringToHash("PeekMirror");
    private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");
    private static readonly int IsShootingHash = Animator.StringToHash("IsShooting");
    private static readonly int IsOpenCombatHash = Animator.StringToHash("IsOpenCombat");
    private static readonly int ShootTriggerHash = Animator.StringToHash("Shoot");
    private static readonly int ShootingStateHash = Animator.StringToHash("Shooting");
    private static readonly int AimStandState = Animator.StringToHash("AimStand");

    private static readonly HashSet<Cover_Enemy> activeShooters = new HashSet<Cover_Enemy>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetShooters() => activeShooters.Clear();

    private CoverPoint currentCover;
    private Exposure exposure;
    private Vector3 hidePosition;
    private Vector3 awayDir = Vector3.forward;
    private Vector3 peekPosition;

    private int standShootingStateHash;
    private float stateTime;
    private float hideDuration;
    private float nextCoverSearchTime;
    private float nextCoverReevalTime;
    private float flankTimer;
    private float lastShotTime;
    private float burstCooldownUntil;
    private float turnEndTime;
    private float lastKnownHealth;
    private int shotsRemaining;
    private int shotsCounted;
    private int emptyPeeks;
    private int exposures;
    private bool engaged;
    private bool isCrouched;
    private bool preferRightPeek = true;
    private bool defaultUpdateRotation = true;
    private float agentRadius = 0.5f;

    private int upperState;
    private float upperWeight;
    private float aimWeight;
    private Transform spine;
    private Transform rightHandBone;

    private float tracerHideTime;
    private float muzzleLightHideTime;
    private bool weaponDropped;

    private CapsuleCollider rootCapsule;
    private float defaultColliderHeight;
    private Vector3 defaultColliderCenter;

    private NavMeshPath tempPath;
    private readonly RaycastHit[] rayBuffer = new RaycastHit[24];
    private readonly Dictionary<CoverPoint, float> flankedCovers = new Dictionary<CoverPoint, float>();

    protected override void Awake()
    {
        base.Awake();
        tempPath = new NavMeshPath();

        standShootingStateHash = string.IsNullOrWhiteSpace(standShootingStateName)
            ? 0
            : Animator.StringToHash(standShootingStateName);

        if (NavMeshAgent != null)
        {
            defaultUpdateRotation = NavMeshAgent.updateRotation;
            agentRadius = Mathf.Max(0.1f, NavMeshAgent.radius);
            NavMeshAgent.avoidancePriority = rangedAvoidancePriority;
        }

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.isHuman)
            {
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                rightHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);

                if (autoMountWeaponToRightHand && weaponRoot != null && rightHandBone != null)
                {
                    if (!weaponRoot.IsChildOf(rightHandBone))
                        weaponRoot.SetParent(rightHandBone, false);
                    ApplyWeaponHandOffset();
                }

                if (leftHandGripTarget != null)
                {
                    WeaponHandRigIK handIK = animator.GetComponent<WeaponHandRigIK>();
                    if (handIK == null) handIK = animator.gameObject.AddComponent<WeaponHandRigIK>();
                    handIK.owner = this;
                    handIK.leftHandGripTarget = leftHandGripTarget;
                }
            }
        }

        if (shootAudioSource == null) shootAudioSource = GetComponent<AudioSource>();

        rootCapsule = GetComponent<CapsuleCollider>();
        if (rootCapsule != null)
        {
            defaultColliderHeight = rootCapsule.height;
            defaultColliderCenter = rootCapsule.center;
        }

        if (tracerLine != null) { tracerLine.useWorldSpace = true; tracerLine.enabled = false; }
        if (muzzleFlashLight != null) muzzleFlashLight.enabled = false;
        if (aimTelegraphVisual != null) aimTelegraphVisual.SetActive(false);
    }

    private void ApplyWeaponHandOffset()
    {
        if (weaponDropped || weaponRoot == null || rightHandBone == null) return;
        if (!weaponRoot.IsChildOf(rightHandBone)) return;

        Quaternion targetHandLocalRot = Quaternion.Euler(weaponHandLocalEulerAngles);

        if (weaponGripPoint != null && weaponGripPoint.IsChildOf(weaponRoot))
        {
            Quaternion gripToRootRot = Quaternion.Inverse(weaponRoot.rotation) * weaponGripPoint.rotation;
            Quaternion rootLocalRot = targetHandLocalRot * Quaternion.Inverse(gripToRootRot);
            weaponRoot.localRotation = rootLocalRot;

            Vector3 gripOffsetInRoot = weaponRoot.InverseTransformPoint(weaponGripPoint.position);
            weaponRoot.localPosition = weaponHandLocalPosition - (rootLocalRot * Vector3.Scale(gripOffsetInRoot, weaponRoot.localScale));
        }
        else
        {
            weaponRoot.localPosition = weaponHandLocalPosition;
            weaponRoot.localRotation = targetHandLocalRot;
        }
    }

    public override void Start()
    {
        if (patrolpoints != null)
            foreach (Transform point in patrolpoints)
                if (point != null && point != transform && point.IsChildOf(transform))
                    point.SetParent(transform.parent, true);

        base.Start();
        lastKnownHealth = health;
    }

    protected override void OnDisable()
    {
        if (IsDead())
        {
            ReleaseCover();
            ReleaseShooterSlot();
            ClearShotVisuals();
            combatState = CombatState.None;
            stateTime = 0f;
            shotsRemaining = 0;
            turnEndTime = 0f;
        }
        else
        {
            ReleaseCombat();
        }

        base.OnDisable();
    }

    public override void Update()
    {
        bool damaged = !IsDead() && !IsBeingTakenDown && !IsSuffocating && health < lastKnownHealth;
        if (damaged) OnDamaged();

        base.Update();
        lastKnownHealth = health;
        UpdateShotEffects();
    }

    private void OnDamaged()
    {
        if (IsSuffocating) return;
        if (combatState == CombatState.Hidden)
            hideDuration += 0.8f;
        else if (combatState == CombatState.MoveToCover && interruptRunOnDamage &&
                 FlatDistanceToPlayer() <= maxShootRange && CanSeeOrSensePlayer())
            EnterOpenCombat();
    }

    private void SetState(CombatState next)
    {
        if (logCombatStates && next != combatState) Debug.Log($"{name}: {combatState} -> {next}", this);
        combatState = next;
        stateTime = 0f;

        if (next != CombatState.Telegraph && next != CombatState.StepOut && next != CombatState.Fire &&
            next != CombatState.OpenCombat)
            ReleaseShooterSlot();

        if (aimTelegraphVisual != null)
            aimTelegraphVisual.SetActive(next == CombatState.Telegraph);

        switch (next)
        {
            case CombatState.Alert:
                StopAndClearPath();
                PlayAlertAudio();
                break;

            case CombatState.MoveToCover:
                SetCrouched(false);
                RestoreAgentRotation();
                break;

            case CombatState.SettleIn:
                StopAndClearPath();
                SetAgentRotation(false);
                SetCrouched(ShouldKneel());
                break;

            case CombatState.Hidden:
                StopAndClearPath();
                SetCrouched(ShouldKneel());
                flankTimer = 0f;
                hideDuration = Random.Range(Mathf.Min(hideDurationMin, hideDurationMax),
                                            Mathf.Max(hideDurationMin, hideDurationMax));
                break;

            case CombatState.Telegraph:
                StopAndClearPath();
                SetAgentRotation(false);
                SetCrouched(exposure == Exposure.Kneel);
                break;

            case CombatState.StepOut:
                SetCrouched(false);
                RestoreAgentRotation();
                MoveTo(peekPosition, peekWalkSpeed, 0.08f);
                break;

            case CombatState.ReturnToHide:
                SetCrouched(false);
                RestoreAgentRotation();
                MoveTo(hidePosition, peekWalkSpeed, 0.08f);
                break;

            case CombatState.OpenCombat:
                exposure = Exposure.Stand;
                SetCrouched(false);
                shotsRemaining = 0;
                burstCooldownUntil = Time.time + peekAimDelay;
                break;
        }
    }

    protected override void OnStateChanged(Enemystate previousState, Enemystate nextState)
    {
        base.OnStateChanged(previousState, nextState);

        switch (nextState)
        {
            case Enemystate.Attack:
                SetState(CombatState.SettleIn);
                break;

            case Enemystate.Following:
                if (!engaged)
                {
                    engaged = true;
                    SetState(CombatState.Alert);
                }
                else SetState(CombatState.MoveToCover);
                break;

            case Enemystate.HitReact:
                SetCrouched(false);
                SetState(CombatState.None);
                ZeroUpperAimLayerImmediate();
                break;

            case Enemystate.Dead:
                ReleaseCover();
                ReleaseShooterSlot();
                ClearCoverAnimatorBools();
                ClearShotVisuals();
                ZeroUpperAimLayerImmediate();
                aimWeight = 0f;
                combatState = CombatState.None;
                stateTime = 0f;
                shotsRemaining = 0;
                turnEndTime = 0f;
                break;

            default:
                ReleaseCombat();
                if (nextState == Enemystate.Patrolling || nextState == Enemystate.Returning)
                {
                    engaged = false;
                    exposures = 0;
                }
                emptyPeeks = 0;
                break;
        }
    }

    protected override bool ShouldEnterAttack() => false;

    protected override void UpdateChase()
    {
        if (IsSuffocating) { StopAndClearPath(); return; }
        if (player == null) { ChangeState(Enemystate.Investigating); return; }
        if (!AgentReady()) return;
        stateTime += Time.deltaTime;

        if (combatState == CombatState.OpenCombat) { TickOpenCombat(); return; }

        if (combatState == CombatState.Alert)
        {
            FaceThreat();
            if (stateTime >= alertDuration) SetState(CombatState.MoveToCover);
            return;
        }

        if (combatState != CombatState.MoveToCover) SetState(CombatState.MoveToCover);

        if (IsRushed()) { EnterOpenCombat(); return; }

        if (!HasValidCover())
        {
            if (Time.time < nextCoverSearchTime || !TryAcquireCover())
            {
                EnterOpenCombat();
                return;
            }
        }

        if (stateTime >= maxRunToCoverTime && CanSeeOrSensePlayer()) { EnterOpenCombat(); return; }

        if (Time.time >= nextCoverReevalTime)
        {
            nextCoverReevalTime = Time.time + coverReevalInterval;
            if (!IsSpotHidden(hidePosition, HideEyeHeight(currentCover))) { AbandonCover(); return; }
        }

        if (HasReachedPoint(hidePosition, coverArrivalTolerance)) { ChangeState(Enemystate.Attack); return; }

        if (!NavMeshAgent.pathPending)
        {
            if (NavMeshAgent.hasPath && NavMeshAgent.pathStatus != NavMeshPathStatus.PathComplete) AbandonCover();
            else if (!NavMeshAgent.hasPath) MoveTo(hidePosition, coverMoveSpeed, 0.08f);
            else { NavMeshAgent.speed = coverMoveSpeed; NavMeshAgent.stoppingDistance = 0.08f; NavMeshAgent.isStopped = false; }
        }
    }

    protected override void UpdateAttack()
    {
        if (IsSuffocating) { StopAndClearPath(); return; }
        if (player == null) { ChangeState(Enemystate.Investigating); return; }
        if (!HasValidCover()) { ReleaseCover(); ChangeState(Enemystate.Following); return; }
        if (IsRushed()) { EnterOpenCombat(); return; }
        stateTime += Time.deltaTime;

        switch (combatState)
        {
            case CombatState.SettleIn:
                FaceHidden();
                if (stateTime >= settleDuration) SetState(CombatState.Hidden);
                break;

            case CombatState.Hidden:
                FaceHidden();
                if (IsFlanked()) { AbandonCover(); ChangeState(Enemystate.Following); return; }
                if (stateTime >= hideDuration && Time.time >= turnEndTime) BeginExposure();
                break;

            case CombatState.StepOut:
                if (HasReachedPoint(peekPosition, 0.25f) || stateTime >= peekMoveTimeout)
                    SetState(CombatState.Telegraph);
                break;

            case CombatState.Telegraph:
                float angle = FaceThreat();
                if (stateTime < peekAimDelay || (angle > aimAngleThreshold && stateTime < 1.5f)) break;
                if (HasShot())
                {
                    emptyPeeks = 0;
                    SetState(CombatState.Fire);
                    StartBurst();
                }
                else if (exposure == Exposure.Kneel && CanFireLine(hidePosition + Vector3.up * eyeHeight, PlayerTarget()))
                {
                    exposure = Exposure.Stand;
                    SetCrouched(false);
                }
                else if (exposure != Exposure.StepOut && TryFindPeekPosition(out peekPosition))
                {
                    exposure = Exposure.StepOut;
                    SetState(CombatState.StepOut);
                }
                else
                {
                    emptyPeeks++;
                    if (emptyPeeks >= emptyPeeksBeforeInvestigate && TimeSinceLastSight >= sightLostGrace)
                        ChangeState(Enemystate.Investigating);
                    else SetState(CombatState.Recover);
                }
                break;

            case CombatState.Fire:
                FaceThreat();
                if (!HasShot() || TickBurst())
                {
                    exposures++;
                    SetState(CombatState.Recover);
                }
                break;

            case CombatState.Recover:
                if (stateTime < postShootPause) break;
                if (exposures >= exposuresBeforeRelocate)
                {
                    exposures = 0;
                    AbandonCover();
                    ChangeState(Enemystate.Following);
                }
                else if (exposure == Exposure.StepOut)
                {
                    preferRightPeek = !preferRightPeek;
                    if (returnToCoverClip != null && shootAudioSource != null)
                        shootAudioSource.PlayOneShot(returnToCoverClip, returnClipVolume);
                    SetState(CombatState.ReturnToHide);
                }
                else SetState(CombatState.Hidden);
                break;

            case CombatState.ReturnToHide:
                if (HasReachedPoint(hidePosition, coverArrivalTolerance) || stateTime >= peekMoveTimeout)
                    SetState(CombatState.SettleIn);
                break;

            default:
                SetState(CombatState.SettleIn);
                break;
        }
    }

    private void BeginExposure()
    {
        Vector3 target = PlayerTarget();
        Exposure chosenExposure;
        Vector3 chosenPeek = hidePosition;

        if (ShouldKneel() && CanFireLine(hidePosition + Vector3.up * kneelFireHeight, target))
            chosenExposure = Exposure.Kneel;
        else if (CanFireLine(hidePosition + Vector3.up * eyeHeight, target))
            chosenExposure = Exposure.Stand;
        else if (TryFindPeekPosition(out chosenPeek))
            chosenExposure = Exposure.StepOut;
        else
            chosenExposure = Exposure.Stand;

        if (!TryTakeShooterSlot())
        {
            hideDuration += 0.4f;
            return;
        }

        exposure = chosenExposure;
        if (chosenExposure == Exposure.StepOut)
        {
            peekPosition = chosenPeek;
            SetState(CombatState.StepOut);
            return;
        }

        SetState(CombatState.Telegraph);
    }

    private void EnterOpenCombat()
    {
        if (currentCover != null) MarkFlanked(currentCover);
        ReleaseCover();
        nextCoverSearchTime = Time.time + forcedCombatDuration;
        if (CurrentState != Enemystate.Following) ChangeState(Enemystate.Following);
        if (CurrentState == Enemystate.Following) SetState(CombatState.OpenCombat);
    }

    private void TickOpenCombat()
    {
        float distance = FlatDistanceToPlayer();
        Vector3 origin = SafeFireOrigin();
        Vector3 target = PlayerTarget();
        bool canShoot = Vector3.Distance(origin, target) <= maxShootRange &&
                        CanFireLine(origin, target) &&
                        !HasFriendlyInLineOfFire(origin, target);

        if (canShoot)
        {
            StopAndClearPath();
            SetAgentRotation(false);
            float angle = FaceThreat();

            if (shotsRemaining > 0)
            {
                if (TickBurst())
                {
                    ReleaseShooterSlot();
                    burstCooldownUntil = Time.time + closeBurstCooldown;
                }
            }
            else if (Time.time >= burstCooldownUntil && angle <= aimAngleThreshold && TryTakeShooterSlot())
            {
                StartBurst();
            }
        }
        else
        {
            if (shotsRemaining > 0)
            {
                shotsRemaining = 0;
                ReleaseShooterSlot();
            }
            if (!HasVisualContact && TimeSinceLastSight >= sightLostGrace)
            {
                ChangeState(Enemystate.Investigating);
                return;
            }
            RestoreAgentRotation();
            if (HasLastKnownPlayerPosition)
                MoveTo(LastKnownPlayerPosition, peekWalkSpeed, Mathf.Max(minDistanceFromPlayer, 1.5f));
        }

        if (distance > closeCombatRange && shotsRemaining <= 0 && Time.time >= nextCoverSearchTime)
        {
            nextCoverSearchTime = Time.time + coverRetryInterval;
            if (TryAcquireCover()) SetState(CombatState.MoveToCover);
        }
    }

    private void StartBurst()
    {
        shotsRemaining = Mathf.Max(1, shotsPerBurst);
        lastShotTime = Time.time;

        float estimatedDuration = Mathf.Max(1f, shotsRemaining * Mathf.Min(shotTimeout, 0.45f) + 0.75f);
        BeginTokenExecution(estimatedDuration);

        bool isOpenCombat = combatState == CombatState.OpenCombat;
        bool isCrouchedShot = !isOpenCombat && exposure == Exposure.Kneel;
        bool wantStandingClip = !isCrouchedShot;

        shotsCounted = TryGetShotClipState(out bool inStandingClip, out float normalizedTime) &&
                       inStandingClip == wantStandingClip
            ? Mathf.FloorToInt((normalizedTime - (inStandingClip ? standShotPointInClip : shotPointInClip)) *
                               (inStandingClip ? standShotsPerClipLoop : shotsPerClipLoop)) + 1
            : 0;

        SetAnimatorBool(IsOpenCombatHash, isOpenCombat);
        SetAnimatorBool(IsCrouchingHash, isCrouchedShot);
        SetAnimatorBool(IsAimingHash, true);
        SetAnimatorBool(IsShootingHash, true);
        SetAnimatorTrigger(ShootTriggerHash);
    }

    private bool TickBurst()
    {
        if (shotsRemaining <= 0) return true;

        bool shoot = Time.time - lastShotTime >= shotTimeout;
        if (TryGetShotClipState(out bool isStandingClip, out float normalizedTime))
        {
            float point = isStandingClip ? standShotPointInClip : shotPointInClip;
            int loops = isStandingClip ? standShotsPerClipLoop : shotsPerClipLoop;
            int due = Mathf.FloorToInt((normalizedTime - point) * loops) + 1;
            if (due > shotsCounted) { shotsCounted = due; shoot = true; }
        }

        if (shoot)
        {
            FireHitscanShot(SafeFireOrigin(), PlayerTarget());
            lastShotTime = Time.time;
            shotsRemaining--;
        }
        return shotsRemaining <= 0;
    }

    private bool TryGetShotClipState(out bool isStandingClip, out float normalizedTime)
    {
        isStandingClip = false;
        normalizedTime = 0f;

        if (animator == null || animator.layerCount <= 0)
            return false;

        AnimatorStateInfo info = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);

        if (info.shortNameHash == ShootingStateHash)
        {
            isStandingClip = false;
            normalizedTime = info.normalizedTime;
            return true;
        }

        if (standShootingStateHash != 0 && info.shortNameHash == standShootingStateHash)
        {
            isStandingClip = true;
            normalizedTime = info.normalizedTime;
            return true;
        }

        return false;
    }

    private bool TryTakeShooterSlot()
    {
        if (CombatCoordinator.Instance != null)
            return RequestAttackToken();

        activeShooters.RemoveWhere(e => e == null || !e.isActiveAndEnabled || e.IsDead());
        if (activeShooters.Contains(this)) return true;
        if (activeShooters.Count >= maxSimultaneousShooters) return false;
        activeShooters.Add(this);
        return true;
    }

    private void ReleaseShooterSlot()
    {
        activeShooters.Remove(this);
        if (CombatCoordinator.Instance != null)
            ReleaseAttackToken();
    }

    private void FireHitscanShot(Vector3 origin, Vector3 target)
    {
        Vector3 dir = ApplySpread((target - origin).normalized, shotSpreadDegrees);
        LayerMask mask = shotHitMask.value != 0 ? shotHitMask : (LayerMask)(Player_Layer | ObstacleMask);

        int count = Physics.RaycastNonAlloc(origin, dir, rayBuffer, maxShootRange, mask, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        RaycastHit hit = default(RaycastHit);

        for (int i = 0; i < count; i++)
        {
            Transform t = rayBuffer[i].transform;
            if (t == null || t == transform || t.IsChildOf(transform)) continue;
            if (rayBuffer[i].distance < closest) { closest = rayBuffer[i].distance; hit = rayBuffer[i]; }
        }

        Vector3 end = origin + dir * maxShootRange;
        if (!float.IsInfinity(closest))
        {
            end = hit.point;
            bool hitPlayer = player != null && (hit.transform == player || hit.transform.IsChildOf(player));
            if (hitPlayer)
            {
                fpsmovement playerHealth = hit.collider.GetComponentInParent<fpsmovement>();
                if (playerHealth != null) playerHealth.TakeDamage(shotDamage);
                else hit.collider.GetComponentInParent<IEnemyMeleeDamageable>()?.ReceiveEnemyMeleeDamage(shotDamage, hit.point);
            }
            SpawnImpact(hitPlayer && playerHitEffectPrefab != null ? playerHitEffectPrefab : impactEffectPrefab, hit.point, hit.normal);
        }

        if (shootAudioSource != null && shootClips != null && shootClips.Length > 0)
        {
            AudioClip clip = shootClips[Random.Range(0, shootClips.Length)];
            if (clip != null)
            {
                shootAudioSource.pitch = Random.Range(shootPitchMin, shootPitchMax);
                shootAudioSource.PlayOneShot(clip, shootVolume);
            }
        }

        PlayMuzzleVfx(origin, end, dir);
        if (debugDrawShots) Debug.DrawLine(origin, end, Color.red, 0.2f);
    }

    private void PlayAlertAudio()
    {
        if (shootAudioSource == null || alertClips == null || alertClips.Length == 0) return;
        AudioClip clip = alertClips[Random.Range(0, alertClips.Length)];
        if (clip != null)
        {
            shootAudioSource.pitch = Random.Range(0.96f, 1.04f);
            shootAudioSource.PlayOneShot(clip, alertClipVolume);
        }
    }

    private void PlayMuzzleVfx(Vector3 origin, Vector3 end, Vector3 dir)
    {
        if (muzzleFlashParticles != null) muzzleFlashParticles.Play(true);
        if (shellEjectParticles != null) shellEjectParticles.Play(true);
        if (muzzleFlashPrefab != null)
        {
            Transform parent = firePoint != null ? firePoint : null;
            GameObject flash = Instantiate(muzzleFlashPrefab, origin, Quaternion.LookRotation(dir), parent);
            Destroy(flash, muzzleFlashLifetime);
        }
        if (muzzleFlashLight != null)
        {
            muzzleFlashLight.enabled = true;
            muzzleLightHideTime = Time.time + muzzleLightDuration;
        }
        if (tracerLine != null)
        {
            tracerLine.positionCount = 2;
            tracerLine.SetPosition(0, origin);
            tracerLine.SetPosition(1, end);
            tracerLine.enabled = true;
            tracerHideTime = Time.time + tracerDuration;
        }
    }

    private void SpawnImpact(GameObject prefab, Vector3 point, Vector3 normal)
    {
        if (prefab == null) return;
        Quaternion rotation = normal.sqrMagnitude > 0.001f ? Quaternion.LookRotation(normal) : Quaternion.identity;
        Destroy(Instantiate(prefab, point, rotation), impactEffectLifetime);
    }

    private void UpdateShotEffects()
    {
        if (tracerLine != null && tracerLine.enabled && Time.time >= tracerHideTime) tracerLine.enabled = false;
        if (muzzleFlashLight != null && muzzleFlashLight.enabled && Time.time >= muzzleLightHideTime)
            muzzleFlashLight.enabled = false;
    }

    protected override void UpdateAnimatorState()
    {
        if (animator == null || !animator.isActiveAndEnabled) return;

        if (IsDead())
        {
            base.UpdateAnimatorState();
            return;
        }

        if (IsBeingTakenDown || IsSuffocating || combatState == CombatState.None)
        {
            ClearCoverAnimatorBools();
            if (IsSuffocating)
            {
                ReleaseShooterSlot();
                if (aimTelegraphVisual != null) aimTelegraphVisual.SetActive(false);
                ZeroUpperAimLayerImmediate();
            }
            else
            {
                UpdateUpperAimLayer(false);
            }
            base.UpdateAnimatorState();
            return;
        }

        float speed = 0f;
        if (AgentReady())
        {
            Vector3 velocity = NavMeshAgent.velocity;
            velocity.y = 0f;
            speed = velocity.magnitude;
        }
        SetAnimatorFloat(BaseMoveSpeedHash, speed, 0.12f);

        bool moving = speed > 0.2f;
        bool isIdle = false;
        bool isWalking = false;
        bool isChasing = false;
        bool isProcessing = false;
        bool isInCover = false;
        bool isCrouching = false;
        bool isPeeking = false;
        bool peekMirror = !preferRightPeek;
        bool isAiming = false;
        bool isShooting = false;
        bool isOpenCombat = false;

        switch (combatState)
        {
            case CombatState.Alert:
                isProcessing = true;
                break;

            case CombatState.MoveToCover:
                isChasing = true;
                break;

            case CombatState.SettleIn:
            case CombatState.Hidden:
                isInCover = true;
                isCrouching = isCrouched;
                break;

            case CombatState.StepOut:
            case CombatState.ReturnToHide:
                isPeeking = true;
                break;

            case CombatState.Telegraph:
            case CombatState.Recover:
                isAiming = true;
                isCrouching = exposure == Exposure.Kneel;
                break;

            case CombatState.Fire:
                isAiming = true;
                isShooting = true;
                isCrouching = exposure == Exposure.Kneel;
                break;

            case CombatState.OpenCombat:
                isOpenCombat = true;
                if (shotsRemaining > 0)
                {
                    isAiming = true;
                    isShooting = true;
                }
                else if (moving)
                {
                    if (speed > patrolSpeed + 0.5f) isChasing = true;
                    else isWalking = true;
                }
                else
                {
                    isAiming = true;
                }
                break;
        }

        SetAnimatorBool(BaseIdleHash, isIdle);
        SetAnimatorBool(BaseWalkHash, isWalking);
        SetAnimatorBool(BaseChaseHash, isChasing);
        SetAnimatorBool(BaseProcessingHash, isProcessing);

        SetAnimatorBool(IsInCoverHash, isInCover);
        SetAnimatorBool(IsCrouchingHash, isCrouching);
        SetAnimatorBool(IsPeekingHash, isPeeking);
        SetAnimatorBool(PeekMirrorHash, peekMirror);
        SetAnimatorBool(IsAimingHash, isAiming);
        SetAnimatorBool(IsShootingHash, isShooting);
        SetAnimatorBool(IsOpenCombatHash, isOpenCombat);

        UpdateUpperAimLayer(combatState == CombatState.OpenCombat && moving);
    }

    private void ClearCoverAnimatorBools()
    {
        SetAnimatorBool(IsInCoverHash, false);
        SetAnimatorBool(IsCrouchingHash, false);
        SetAnimatorBool(IsPeekingHash, false);
        SetAnimatorBool(PeekMirrorHash, false);
        SetAnimatorBool(IsAimingHash, false);
        SetAnimatorBool(IsShootingHash, false);
        SetAnimatorBool(IsOpenCombatHash, false);
    }

    private void UpdateUpperAimLayer(bool walkAiming)
    {
        upperWeight = Mathf.MoveTowards(upperWeight, walkAiming ? 1f : 0f, Time.deltaTime * 5f);
        if (animator != null && animator.layerCount > 1)
        {
            animator.SetLayerWeight(1, upperWeight);
            if (walkAiming && upperState != AimStandState && animator.HasState(1, AimStandState))
            {
                upperState = AimStandState;
                animator.CrossFadeInFixedTime(AimStandState, 0.2f, 1, 0f);
            }
            else if (!walkAiming && upperWeight <= 0.001f)
            {
                upperState = 0;
            }
        }
    }

    private void ZeroUpperAimLayerImmediate()
    {
        upperWeight = 0f;
        upperState = 0;
        if (animator != null && animator.layerCount > 1)
            animator.SetLayerWeight(1, 0f);
    }

    private void LateUpdate()
    {
        if (!weaponDropped && autoMountWeaponToRightHand && liveUpdateWeaponOffset)
            ApplyWeaponHandOffset();

        if (IsDead() || IsBeingTakenDown || IsSuffocating)
        {
            aimWeight = 0f;
            return;
        }

        bool aiming = player != null &&
                      (combatState == CombatState.Telegraph || combatState == CombatState.Fire ||
                       combatState == CombatState.OpenCombat);
        aimWeight = Mathf.MoveTowards(aimWeight, aiming ? 1f : 0f, Time.deltaTime * 5f);

        if (spine == null || animator == null || !animator.isActiveAndEnabled || aimWeight <= 0f || player == null)
            return;

        Vector3 toTarget = PlayerTarget() - spine.position;
        float flat = new Vector2(toTarget.x, toTarget.z).magnitude;
        float pitch = Mathf.Clamp(Mathf.Atan2(toTarget.y, flat) * Mathf.Rad2Deg, -maxAimPitch, maxAimPitch);
        float yaw = isCrouched ? kneelAimYawOffset : standAimYawOffset;

        spine.rotation = Quaternion.AngleAxis(-pitch * aimWeight, transform.right) *
                         Quaternion.AngleAxis(yaw * aimWeight, Vector3.up) * spine.rotation;
    }

    private void FaceHidden()
    {
        Vector3 wanted = backToCoverWhenHidden ? awayDir : ThreatPosition() - transform.position;
        wanted.y = 0f;
        if (wanted.sqrMagnitude < 0.001f) return;

        float signed = Vector3.SignedAngle(transform.forward, wanted, Vector3.up);
        if (Time.time >= turnEndTime && Mathf.Abs(signed) > turnTriggerAngle)
            turnEndTime = Time.time + turnClipDuration;
        if (Time.time < turnEndTime)
            RotateTowards(wanted, 90f / turnClipDuration);
    }

    private bool HasValidCover() =>
        currentCover != null && currentCover.isActiveAndEnabled && currentCover.currentOccupant == transform;

    private bool TryAcquireCover()
    {
        if (player == null || !AgentReady()) return false;

        CoverPoint best = null;
        Vector3 bestSpot = Vector3.zero, bestAway = Vector3.forward;
        float bestScore = float.PositiveInfinity;
        Vector3 playerPos = player.position;

        foreach (CoverPoint cover in CoverPoint.AllCovers)
        {
            if (cover == null || !cover.isActiveAndEnabled || !cover.CanBeUsedBy(transform)) continue;
            if (flankedCovers.TryGetValue(cover, out float blockedUntil) && Time.time < blockedUntil) continue;

            Vector3 toCover = cover.transform.position - transform.position;
            toCover.y = 0f;
            if (toCover.sqrMagnitude > maxCoverSearchRadius * maxCoverSearchRadius) continue;

            if (!cover.TryGetBackCoverPosition(playerPos, agentRadius, coverSurfacePadding, out Vector3 spot, out Vector3 away)) continue;
            if (!NavMesh.SamplePosition(spot, out NavMeshHit navHit, 1.5f, NavMeshAgent.areaMask)) continue;

            Vector3 toPlayer = navHit.position - playerPos;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < minDistanceFromPlayer * minDistanceFromPlayer) continue;
            if (!IsSpotHidden(navHit.position, HideEyeHeight(cover))) continue;
            if (!NavMeshAgent.CalculatePath(navHit.position, tempPath) || tempPath.status != NavMeshPathStatus.PathComplete) continue;

            Vector3[] corners = tempPath.corners;
            float length = 0f;
            bool passesPlayer = false;
            for (int i = 1; i < corners.Length; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
                passesPlayer |= SegmentNear(corners[i - 1], corners[i], playerPos, pathPlayerClearance);
            }
            if (length > maxCoverPathLength) continue;

            float score = length;
            if (penalizePathPastPlayer && passesPlayer && FlatDistanceToPlayer() > pathPlayerClearance)
                score += pathPastPlayerPenalty;

            if (score < bestScore) { bestScore = score; best = cover; bestSpot = navHit.position; bestAway = away; }
        }

        if (best == null) return false;
        ReleaseCover();
        if (!best.TryOccupy(transform)) return false;

        currentCover = best;
        hidePosition = bestSpot;
        awayDir = bestAway;
        emptyPeeks = 0;
        exposures = 0;
        nextCoverReevalTime = Time.time + coverReevalInterval;
        MoveTo(hidePosition, coverMoveSpeed, 0.08f);
        return true;
    }

    private bool TryFindPeekPosition(out Vector3 result)
    {
        result = hidePosition;
        if (!AgentReady()) return false;

        Vector3 right = Vector3.Cross(Vector3.up, awayDir).normalized;
        Vector3 target = PlayerTarget();
        Vector3 hideEye = hidePosition + Vector3.up * eyeHeight;
        float firstSign = preferRightPeek ? 1f : -1f;
        float start = Mathf.Max(0.4f, currentCover.peekSideOffset);
        float end = Mathf.Max(start, tallCoverMaxPeekDistance);

        for (float d = start; d <= end + 0.01f; d += Mathf.Max(0.2f, tallCoverPeekStep))
        {
            for (int side = 0; side < 2; side++)
            {
                Vector3 candidate = hidePosition + right * ((side == 0 ? firstSign : -firstSign) * d);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.85f, NavMeshAgent.areaMask)) continue;

                Vector3 eye = hit.position + Vector3.up * eyeHeight;
                if (!HasClearLine(hideEye, eye) || !HasClearLine(eye, target)) continue;
                if (HasFriendlyInLineOfFire(eye, target)) continue;
                if (!NavMeshAgent.CalculatePath(hit.position, tempPath) || tempPath.status != NavMeshPathStatus.PathComplete) continue;

                result = hit.position;
                return true;
            }
        }
        return false;
    }

    private bool IsFlanked()
    {
        bool exposed = FlatDistanceToPlayer() < minDistanceFromPlayer * 0.65f ||
                       !IsSpotHidden(transform.position, HideEyeHeight(currentCover));
        flankTimer = exposed ? flankTimer + Time.deltaTime : 0f;
        return flankTimer >= flankGraceTime;
    }

    private void AbandonCover()
    {
        MarkFlanked(currentCover);
        ReleaseCover();
        nextCoverSearchTime = 0f;
        stateTime = 0f;
    }

    private void MarkFlanked(CoverPoint cover)
    {
        if (cover != null && flankedCoverCooldown > 0f) flankedCovers[cover] = Time.time + flankedCoverCooldown;
    }

    private void ReleaseCover()
    {
        if (currentCover != null) currentCover.Release(transform);
        currentCover = null;
    }

    private void ReleaseCombat()
    {
        ReleaseCover();
        ReleaseShooterSlot();
        SetCrouched(false);
        ClearCoverAnimatorBools();
        RestoreAgentRotation();
        SetState(CombatState.None);
        shotsRemaining = 0;
        turnEndTime = 0f;
    }

    protected override void OnTakedownLockChanged(bool locked)
    {
        base.OnTakedownLockChanged(locked);
        if (locked)
        {
            ReleaseCombat();
            ClearShotVisuals();
            ZeroUpperAimLayerImmediate();
            aimWeight = 0f;
        }
    }

    protected override void OnDeathStarted()
    {
        ReleaseCover();
        ReleaseShooterSlot();
        ClearCoverAnimatorBools();
        RestoreAgentRotation();
        ClearShotVisuals();
        ZeroUpperAimLayerImmediate();
        aimWeight = 0f;
        combatState = CombatState.None;
        shotsRemaining = 0;
        turnEndTime = 0f;

        if (dropWeaponOnDeath) DropWeaponProp();

        base.OnDeathStarted();

        if (disableColliderOnDeath && rootCapsule != null) rootCapsule.enabled = false;
    }

    private void DropWeaponProp()
    {
        if (weaponDropped || weaponRoot == null) return;
        weaponDropped = true;

        weaponRoot.SetParent(null, true);
        int ragdollLayer = LayerMask.NameToLayer("Ragdoll");
        if (ragdollLayer >= 0) SetLayerRecursive(weaponRoot.gameObject, ragdollLayer);

        if (weaponRoot.GetComponent<Collider>() == null)
        {
            BoxCollider col = weaponRoot.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(0.08f, 0.22f, 0.78f);
        }

        Rigidbody rb = weaponRoot.GetComponent<Rigidbody>();
        if (rb == null) rb = weaponRoot.gameObject.AddComponent<Rigidbody>();
        rb.mass = 2.8f;
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.AddForce((transform.right * Random.Range(-0.4f, 0.4f) + Vector3.up * 0.6f) * 2.2f, ForceMode.Impulse);
        rb.AddTorque(Random.insideUnitSphere * 1.5f, ForceMode.Impulse);

        if (droppedWeaponLifetime > 0f)
            Destroy(weaponRoot.gameObject, droppedWeaponLifetime);
    }

    private static void SetLayerRecursive(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
            SetLayerRecursive(child.gameObject, layer);
    }

    private void ClearShotVisuals()
    {
        if (tracerLine != null) tracerLine.enabled = false;
        if (muzzleFlashLight != null) muzzleFlashLight.enabled = false;
        if (aimTelegraphVisual != null) aimTelegraphVisual.SetActive(false);
        if (muzzleFlashParticles != null) muzzleFlashParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (shellEjectParticles != null) shellEjectParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private bool ShouldKneel() => currentCover != null &&
        (currentCover.coverHeight == CoverPoint.CoverHeight.Short ? crouchBehindShortCover : crouchBehindTallCover);

    private float HideEyeHeight(CoverPoint cover)
    {
        bool kneel = cover.coverHeight == CoverPoint.CoverHeight.Short ? crouchBehindShortCover : crouchBehindTallCover;
        return kneel ? crouchedEyeHeight : eyeHeight;
    }

    private void SetCrouched(bool crouched)
    {
        if (isCrouched == crouched) return;
        isCrouched = crouched;
        if (!adjustColliderOnCrouch || rootCapsule == null) return;

        float height = crouched ? Mathf.Max(rootCapsule.radius * 2f, defaultColliderHeight * crouchVisualScaleY)
                                : defaultColliderHeight;
        rootCapsule.height = height;
        rootCapsule.center = defaultColliderCenter + Vector3.up * ((height - defaultColliderHeight) * 0.5f);
    }

    private Vector3 ThreatPosition() => HasVisualContact && player != null ? player.position : LastKnownPlayerPosition;
    private Vector3 PlayerTarget() => player != null ? player.position + Vector3.up * playerTargetHeight : LastKnownPlayerPosition;

    private Vector3 SafeFireOrigin()
    {
        float height = isCrouched ? kneelFireHeight : eyeHeight;
        Vector3 chest = transform.position + Vector3.up * height;
        if (firePoint == null) return chest + transform.forward * 0.35f;

        Vector3 muzzle = firePoint.position;
        Vector3 toMuzzle = muzzle - chest;
        float dist = toMuzzle.magnitude;
        if (dist > 0.05f && Physics.Raycast(chest, toMuzzle / dist, out RaycastHit clipHit, dist, ObstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (clipHit.transform != transform && !clipHit.transform.IsChildOf(transform))
                return clipHit.point - (toMuzzle / dist) * 0.05f;
        }
        return muzzle;
    }

    private bool HasFriendlyInLineOfFire(Vector3 origin, Vector3 target)
    {
        if (!holdFireWhenAllyInLine) return false;
        LayerMask allyMask = friendlyLayerMask.value != 0 ? friendlyLayerMask : (LayerMask)(1 << gameObject.layer);
        Vector3 delta = target - origin;
        float dist = delta.magnitude;
        if (dist <= 0.25f) return false;

        int count = Physics.SphereCastNonAlloc(origin, friendlyCheckRadius, delta / dist, rayBuffer, dist - 0.15f, allyMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform t = rayBuffer[i].transform;
            if (t == null || t == transform || t.IsChildOf(transform)) continue;
            if (player != null && (t == player || t.IsChildOf(player))) continue;
            EnemyAI ally = t.GetComponentInParent<EnemyAI>();
            if (ally != null && ally != this && !ally.IsDead())
                return true;
        }
        return false;
    }

    private bool HasShot()
    {
        Vector3 origin = SafeFireOrigin();
        Vector3 target = PlayerTarget();
        return Vector3.Distance(origin, target) <= maxShootRange &&
               CanFireLine(origin, target) &&
               !HasFriendlyInLineOfFire(origin, target);
    }

    private bool IsRushed() => FlatDistanceToPlayer() <= closeCombatRange && CanSeeOrSensePlayer();

    private bool CanSeeOrSensePlayer()
    {
        if (HasVisualContact) return true;
        return player != null && CanFireLine(transform.position + Vector3.up * eyeHeight, PlayerTarget());
    }

    private bool CanFireLine(Vector3 from, Vector3 to) =>
        !IsInsideSmoke && !SmokeGrenade.BlocksVision(from, to) && HasClearLine(from, to);

    private bool IsSpotHidden(Vector3 floor, float height) =>
        player != null && !HasClearLine(PlayerTarget(), floor + Vector3.up * height);

    private bool HasClearLine(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance <= 0.001f) return true;

        int count = Physics.RaycastNonAlloc(from, delta / distance, rayBuffer, distance, ObstacleMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform t = rayBuffer[i].transform;
            if (t == null || t == transform || t.IsChildOf(transform)) continue;
            if (player != null && (t == player || t.IsChildOf(player))) continue;
            return false;
        }
        return true;
    }

    private float FlatDistanceToPlayer()
    {
        if (player == null) return float.PositiveInfinity;
        Vector3 delta = player.position - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    private float FaceThreat() => RotateTowards(ThreatPosition() - transform.position, coverTurnSpeed);

    private float RotateTowards(Vector3 direction, float degreesPerSecond)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return 0f;
        Quaternion target = Quaternion.LookRotation(direction);
        float remaining = Quaternion.Angle(transform.rotation, target);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degreesPerSecond * Time.deltaTime);
        return remaining;
    }

    private void MoveTo(Vector3 point, float speed, float stoppingDistance)
    {
        if (!AgentReady()) return;
        NavMeshAgent.speed = speed;
        NavMeshAgent.stoppingDistance = stoppingDistance;
        NavMeshAgent.isStopped = false;
        NavMeshAgent.SetDestination(point);
    }

    private bool HasReachedPoint(Vector3 point, float tolerance)
    {
        if (!AgentReady() || NavMeshAgent.pathPending) return false;
        Vector3 delta = point - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude <= tolerance * tolerance) return true;
        return NavMeshAgent.hasPath && NavMeshAgent.pathStatus == NavMeshPathStatus.PathComplete &&
               NavMeshAgent.remainingDistance <= Mathf.Max(tolerance, NavMeshAgent.stoppingDistance);
    }

    private void StopAndClearPath()
    {
        StopAgent();
        if (!AgentReady()) return;
        if (NavMeshAgent.hasPath || NavMeshAgent.pathPending) NavMeshAgent.ResetPath();
        NavMeshAgent.velocity = Vector3.zero;
    }

    private void SetAgentRotation(bool value) { if (NavMeshAgent != null) NavMeshAgent.updateRotation = value; }
    private void RestoreAgentRotation() => SetAgentRotation(defaultUpdateRotation);

    private static bool SegmentNear(Vector3 a3, Vector3 b3, Vector3 p3, float clearance)
    {
        Vector2 a = new Vector2(a3.x, a3.z), b = new Vector2(b3.x, b3.z), p = new Vector2(p3.x, p3.z);
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return (p - (a + ab * t)).sqrMagnitude < clearance * clearance;
    }

    private static Vector3 ApplySpread(Vector3 direction, float degrees)
    {
        if (degrees <= 0.001f) return direction;
        Vector2 r = Random.insideUnitCircle * Mathf.Tan(degrees * Mathf.Deg2Rad);
        return (Quaternion.LookRotation(direction) * new Vector3(r.x, r.y, 1f)).normalized;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.25f, 0.25f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, closeCombatRange);
        if (!Application.isPlaying || currentCover == null) return;

        Gizmos.color = Color.blue;
        Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, hidePosition + Vector3.up * 0.5f);
        Gizmos.DrawWireSphere(hidePosition, 0.25f);
        if (exposure == Exposure.StepOut)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(peekPosition, 0.2f);
        }
    }
}
