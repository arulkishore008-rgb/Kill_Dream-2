using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static Interfaces;

[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour, Ishockable
{
    public enum Enemystate
    {
        Patrolling,
        Investigating,
        Searching,
        Following,
        Processing,
        Attack,
        Dead,
        Returning,
        HitReact
    }

    [Header("References")]
    public Transform player;
    public Transform enemyrad;
    public Transform[] patrolpoints;
    public Transform Handenemy;
    public Transform TriggerPoint;
    public GameObject AlertImg;
    public LayerMask Player_Layer;
    public LayerMask SightMask;
    public LayerMask ObstacleMask;
    public Volume globalvolume;

    [Header("Alert Visual")]
    [SerializeField] private Color processingStartColor = new Color(1f, 0.953f, 0.690f, 1f);  // #FFF3B0
    [SerializeField] private Color processingEndColor = new Color(1f, 0.820f, 0.400f, 1f);    // #FFD166
    [SerializeField] private Color investigatingColor = new Color(1f, 0.624f, 0.110f, 1f);    // #FF9F1C
    [SerializeField] private Color searchingColor = new Color(0.851f, 0.702f, 0.263f, 1f);    // #D9B343
    [SerializeField] private Color followingColor = new Color(0.902f, 0.224f, 0.275f, 1f);    // #E63946
    [SerializeField] private Color attackColor = new Color(1f, 0.165f, 0.165f, 1f);           // #FF2A2A
    [SerializeField] private bool showAlertWhileShocked = true;
    [SerializeField] private Color shockedAlertColor = new Color(0.220f, 0.741f, 0.973f, 1f); // #38BDF8
    [Range(0f, 1f)][SerializeField] private float processingMinAlpha = 0.2f;
    [SerializeField] private bool useEaseInForProcessing = true;
    [Min(0.1f)][SerializeField] private float alertColorBlendSpeed = 8f;
    [Tooltip("Fade out smoothly during the final seconds of Searching before returning to patrol.")]
    [Min(0f)][SerializeField] private float searchFadeOutDuration = 1.0f;
    [SerializeField] private bool punchScaleOnAlert = true;
    [Min(1f)][SerializeField] private float alertPunchScale = 1.25f;
    [Min(0.05f)][SerializeField] private float alertPunchDuration = 0.18f;

    [Header("Patrol")]
    public float waittime = 2f;
    public float stopatdistance = 0.45f;
    public float patrolSpeed = 2.5f;
    public int currentpatrol_index;
    public bool is_Waiting;

    [Header("Vision")]
    public float detectradius = 12f;
    [Range(1f, 360f)] public float fovAngle = 160f;
    [Range(1f, 360f)] public float alertedFovAngle = 270f;
    public float closeAwarenessRadius = 3f;
    public float eyeHeight = 1.6f;
    public float playerTargetHeight = 1.2f;
    public float sightLostGrace = 1.6f;
    public bool debugSight;
    public float angle;

    [Header("Smoke Blindness")]
    [Min(0.1f)] public float smokeSearchSpeed = 1.5f;
    [Min(0.1f)] public float smokeSearchRadius = 2.5f;
    public bool IsInsideSmoke => SmokeGrenade.ContainsPoint(SmokeEyePosition) ||
        SmokeGrenade.ContainsPoint(transform.position + Vector3.up * (eyeHeight * 0.5f));
    private Vector3 SmokeEyePosition => enemyrad != null ? enemyrad.position : transform.position + Vector3.up * eyeHeight;
    private bool wasInsideSmoke;
    private Vector3 smokeSearchCenter;

    [Header("Chemical Smoke")]
    [Min(0f)] public float chemicalDamagePerSecond = 10f;
    [Min(0f)] public float chemicalGracePeriod = 1f;
    [Min(0.1f)] public float chemicalDamageInterval = 0.5f;
    public bool logSuffocation = true;
    public bool IsSuffocating { get; private set; }
    public float MaximumHealth { get; private set; }
    private float nextChemicalDamage;
    private bool wasChemicalExposure;
    private static readonly int SearchingHash = Animator.StringToHash("IsSearching");
    private static readonly int SuffocatingHash = Animator.StringToHash("IsSuffocating");
    private static readonly int ChemicalMoveSpeedHash = Animator.StringToHash("ChemicalMoveSpeed");
    private bool usesSearchingAnimation;
    private bool usesSuffocationAnimation;
    private bool usesChemicalMoveSpeed;
    private static readonly int SearchingStateHash = Animator.StringToHash("Base Layer.Searching");
    private static readonly int SuffocationStateHash = Animator.StringToHash("Base Layer.Suffocating");

    [Header("Smell Investigation")]
    [Min(0.5f)] public float petrolInspectionDistance = 1.5f;
    [Min(0.5f)] public float smokeInspectionDistance = 3.5f;

    [Header("Detection")]
    public float processingTime = 1.4f;
    public float suspicionDecayRate = 0.65f;
    public float turnSpeed = 540f;
    public float investigateTime = 1.1f;
    public float MaxinvestigatingTime = 8f;
    public float AlertTimer;
    public float investigateElapsed;

    [Header("Chase")]
    public float chaseSpeed = 6.5f;
    public float destinationRefreshInterval = 0.2f;
    public float destinationChangeThreshold = 0.55f;

    [Min(0f)] public float chaseLeadTime = 0.22f;
    [Min(0f)] public float maxChaseLead = 1.25f;

    [Header("Search")]
    public float searchDuration = 9f;
    public float searchRadius = 5f;
    [Range(1, 8)] public int searchPoints = 4;

    [Header("Melee Combat")]
    public float AttackRadius = 1.8f;
    public float attackExitBuffer = 0.4f;
    public float attackDamage = 15f;
    public float attackHitRadius = 0.6f;
    [Range(1f, 180f)] public float attackHitAngle = 110f;
    public float attackCooldown = 0.7f;
    public float maximumAttackDuration = 1.5f;
    public float fallbackHitTime = 0.4f;
    public bool useAnimationEvents = true;
    [Range(1, 3)] public int attackVariationCount = 3;
    [Tooltip("Normalized contact time for each child of Base Layer.MeleeAttack, in threshold order.")]
    [SerializeField] private float[] meleeContactTimes = { 0.38f, 0.48f, 0.42f };
    [Min(0.1f)] public float meleeHeightTolerance = 1.35f;
    [SerializeField] private bool avoidImmediateRepeat = true;
    public bool IsAttacked;

    [Header("Armed Enemy Knife Takedown")]
    [Tooltip("Use Assets/Knife/Model/Knife.prefab. Assign the visual prefab only.")]
    [SerializeField] private GameObject takedownKnifePrefab;
    [Tooltip("Optional surface marker. Place it on the back of the guard with its blue axis pointing outward.")]
    [SerializeField] private Transform takedownContact;
    [Tooltip("Rotate the mesh so its blade points along the thrust. Default assumes local +X points to the tip.")]
    [SerializeField] private Vector3 knifeModelEuler = new Vector3(0f, -90f, 0f);
    [Min(0.01f)][SerializeField] private float knifeEmbedDepth = 0.065f;
    [Min(0f)][SerializeField] private float knifeHoldTime = 0.32f;
    [Min(0.01f)][SerializeField] private float knifePullTime = 0.22f;
    [Range(0, 200)][SerializeField] private int bloodDroplets = 18;
    [SerializeField] private Color bloodColor = new Color(0.47f, 0.012f, 0.022f, 1f);

    [Header("Ragdoll Death")]
    [SerializeField] private EnemyRagdoll ragdoll;
    [Min(0f)] public float bulletDeathImpulse = 2f;
    [Min(0f)] public float takedownDeathImpulse = 1.5f;
    public bool IsBeingTakenDown { get; private set; }
    public bool HasActiveRagdoll => ragdoll != null && ragdoll.IsActive;
    private DeathContext pendingDeath;
    private bool deathPresentationPending;

    public bool TryLockForTakedown()
    {
        if (IsDead() || IsBeingTakenDown || !isActiveAndEnabled) return false;
        IsBeingTakenDown = true;
        StopShockVfx();
        ClearChemicalExposure();
        ClearCombatIdle();
        ClearPendingLegacyAttack();
        ReleaseAttackToken();
        ClearWaitingMovement();
        attackInProgress = false;
        ReleaseAttackFacing();
        HideAlertVisual();
        OnTakedownLockChanged(true);
        if (ragdoll != null) ragdoll.HoldPoseDrivers();
        return true;
    }

    public void ReleaseTakedownLock()
    {
        if (!IsBeingTakenDown) return;
        IsBeingTakenDown = false;
        if (!IsDead())
        {
            if (ragdoll != null) ragdoll.ReleasePoseDrivers();
            OnTakedownLockChanged(false);
        }
    }

    protected virtual void OnTakedownLockChanged(bool locked) { }
    protected virtual void OnDeathStarted() { }

    private Coroutine takedownSequence;
    private GameObject takedownKnife;
    private bool heldAnimator;
    private bool previousKeepState;
    private bool previousWriteDefaults;
    private ParticleSystem takedownBlood;
    private Mesh dropletMesh;

    [Header("Health And Hit Reaction")]
    public float health = 50f;
    public float hitStaggerThreshold = 12f;
    public float hitStaggerDuration = 0.35f;
    public float staggerImmunityTime = 0.65f;

    [Header("Electrical Shock")]
    [Tooltip("Multiplier applied to the incoming taser shock power when converting it to health damage.")]
    [Min(0f)] public float shockDamageMultiplier = 0.5f;
    [Tooltip("How long the enemy remains stunned after an electrical shock.")]
    [Min(0.1f)] public float shockStunDuration = 4f;

    [Header("Nearby Ally Alert")]
    public bool alertNearbyEnemies = true;
    public float allyAlertRadius = 12f;
    public float allyAlertCooldown = 8f;

    [Header("Hit Feedback")]
    public float MaxIntensity = 0.75f;
    public float hitVignetteDuration = 0.35f;

    [Header("Debug")]
    public bool logStateChanges;

    protected NavMeshAgent NavMeshAgent;
    protected Animator animator;

    [Header("Animation Binding")]
    [Tooltip("Assign the Animator on the rigged visual child. Existing enemies can keep their current Animator when empty.")]
    [SerializeField] protected Animator animationAnimator;

    private Enemystate _state = Enemystate.Patrolling;
    private readonly HashSet<int> animatorParameters = new HashSet<int>();
    private Vignette attackVignette;
    private Coroutine vignetteCoroutine;
    private float originalVignetteIntensity;
    private Color originalVignetteColor;
    private float patrolWaitRemaining;
    private float processingProgress;
    private float lastVisibleTime = float.NegativeInfinity;
    private float nextDestinationRefresh;
    private float investigateRemaining;
    private float searchElapsed;
    private float searchPauseRemaining;
    private float hitReactRemaining;
    private float returnElapsed;
    private float nextAllowedStagger;
    private float nextAttackTime;
    private float attackElapsed;
    private float lastAllyAlertTime = float.NegativeInfinity;
    private Vector3 sampledPlayerPosition;
    private Vector3 chaseVelocity;
    private bool hasChaseSample;
    private bool usesMeleeTree;
    private float previousSwingTime;
    private float approachBudget;
    private bool observedSwing;
    private bool usesMoveSpeed;
    private bool usesCombatIdle;
    private bool usesTraditionalMelee;
    private bool observedLegacySwing;
    private static readonly int CombatIdleHash = Animator.StringToHash("IsCombatIdle");
    private static readonly int CombatIdleStateHash = Animator.StringToHash("Base Layer.CombatIdle");
    private static readonly int LegacyMeleeStateHash = Animator.StringToHash("Base Layer.attack");
    private static readonly int MeleeStateHash = Animator.StringToHash("Base Layer.MeleeAttack");
    private static readonly int AttackBlendHash = Animator.StringToHash("AttackBlend");
    private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
    private int lastAttackIndex = -1;
    private int searchPointsVisited;
    private int returnPatrolIndex;
    private Vector3 lastKnownPosition;
    private Vector3 scentSourcePosition;
    private Vector3 scentInvestigationPosition;
    private ScentEmitter investigatedScent;
    private bool investigatingScent;
    private Vector3 destination;
    private Vector3 searchLookDirection;
    private bool hasKnownPosition;
    private bool targetVisible;
    private bool targetAlerted;
    private bool attackInProgress;
    private bool attackHitApplied;
    private bool searchingForPoint;
    private bool hasDestination;
    private bool warnedMissingDamageReceiver;
    private Transform cachedMeleeTarget;
    private Collider meleeBody;

    private static readonly int IsIdleHash = Animator.StringToHash("Isidle");
    private static readonly int IsWalkingHash = Animator.StringToHash("Iswalking");
    private static readonly int IsChasingHash = Animator.StringToHash("IsChasing");
    private static readonly int IsProcessingHash = Animator.StringToHash("IsProcessing");
    private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
    private static readonly int GrenadeDeathHash = Animator.StringToHash("GrenadeDeath");
    private static readonly int IsAttackingHash = Animator.StringToHash("Isattacking");
    private static readonly int AttackIndexHash = Animator.StringToHash("AttackIndex");
    private static readonly int HitReactHash = Animator.StringToHash("HitReact");

    // Alert visual runtime cache
    private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorShaderId = Shader.PropertyToID("_Color");
    private static readonly int TintColorShaderId = Shader.PropertyToID("_TintColor");
    private GameObject cachedAlertSource;
    private CanvasGroup alertCanvasGroup;
    private Graphic[] alertGraphics;
    private float[] alertGraphicBaseAlphas;
    private SpriteRenderer[] alertSprites;
    private float[] alertSpriteBaseAlphas;
    private Renderer[] alertRenderers;
    private float[] alertRendererBaseAlphas;
    private MaterialPropertyBlock alertPropertyBlock;
    private Vector3 alertBaseScale = Vector3.one;
    private Color currentAlertColor = Color.white;
    private float currentAlertAlpha;
    private bool alertVisualShowing;
    private Enemystate lastAlertVisualState = Enemystate.Patrolling;
    private float alertPunchTimer;

    [Header("Electrical Shock VFX")]
    [Tooltip("Drag SimpleLightningBoltPrefab from the Project folder (or a child GameObject on this enemy).")]
    [SerializeField] private GameObject shockStunPrefab;
    [SerializeField] private Vector3 shockVfxLocalOffset = new Vector3(0f, 1f, 0f);
    [SerializeField] private bool loopEffectForFullStun = true;
    [Tooltip("When enabled, arcs jump randomly between the enemy's humanoid bones during the stun.")]
    [SerializeField] private bool arcAcrossBodyBones = true;
    [Min(0.02f)][SerializeField] private float shockArcRefreshInterval = 0.05f;
    [Min(0f)][SerializeField] private float bodySurfaceJitter = 0.06f;

    private GameObject shockVfxInstance;
    private DigitalRuby.LightningBolt.LightningBoltScript[] shockBolts;
    private ParticleSystem[] shockParticleSystems;
    private readonly List<Transform> shockBodyBones = new List<Transform>();
    private bool shockBonesCached;
    private bool shockVfxInitialized;
    private float shockVfxEndTime;
    private float nextShockArcTime;
    private bool shockVfxActive;

    private static readonly HumanBodyBones[] ShockBonesList =
    {
        HumanBodyBones.Hips,
        HumanBodyBones.Spine,
        HumanBodyBones.Chest,
        HumanBodyBones.UpperChest,
        HumanBodyBones.Head,
        HumanBodyBones.LeftUpperArm,
        HumanBodyBones.LeftLowerArm,
        HumanBodyBones.LeftHand,
        HumanBodyBones.RightUpperArm,
        HumanBodyBones.RightLowerArm,
        HumanBodyBones.RightHand,
        HumanBodyBones.LeftUpperLeg,
        HumanBodyBones.LeftLowerLeg,
        HumanBodyBones.RightUpperLeg,
        HumanBodyBones.RightLowerLeg
    };

    public virtual Enemystate CurrentState
    {
        get => _state;
        set => _state = value;
    }

    private void CacheAlertVisuals()
    {
        if (AlertImg == null || cachedAlertSource == AlertImg) return;

        cachedAlertSource = AlertImg;
        alertBaseScale = AlertImg.transform.localScale;
        alertCanvasGroup = AlertImg.GetComponent<CanvasGroup>();

        Graphic rootGraphic = AlertImg.GetComponent<Graphic>();
        alertGraphics = rootGraphic != null
            ? new[] { rootGraphic }
            : AlertImg.GetComponentsInChildren<Graphic>(true);
        alertGraphicBaseAlphas = new float[alertGraphics.Length];
        for (int i = 0; i < alertGraphics.Length; i++)
            alertGraphicBaseAlphas[i] = alertGraphics[i].color.a > 0f ? alertGraphics[i].color.a : 1f;

        SpriteRenderer rootSprite = AlertImg.GetComponent<SpriteRenderer>();
        alertSprites = rootSprite != null
            ? new[] { rootSprite }
            : AlertImg.GetComponentsInChildren<SpriteRenderer>(true);
        alertSpriteBaseAlphas = new float[alertSprites.Length];
        for (int i = 0; i < alertSprites.Length; i++)
            alertSpriteBaseAlphas[i] = alertSprites[i].color.a > 0f ? alertSprites[i].color.a : 1f;

        Renderer rootRenderer = AlertImg.GetComponent<Renderer>();
        List<Renderer> filteredRenderers = new List<Renderer>();
        if (rootRenderer != null && !(rootRenderer is SpriteRenderer) && !(rootRenderer is ParticleSystemRenderer))
        {
            filteredRenderers.Add(rootRenderer);
        }
        else if (rootRenderer == null)
        {
            foreach (Renderer r in AlertImg.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SpriteRenderer) && !(r is ParticleSystemRenderer))
                    filteredRenderers.Add(r);
            }
        }

        alertRenderers = filteredRenderers.ToArray();
        alertRendererBaseAlphas = new float[alertRenderers.Length];
        for (int i = 0; i < alertRenderers.Length; i++)
        {
            float baseAlpha = 1f;
            Material mat = alertRenderers[i].sharedMaterial;
            if (mat != null)
            {
                if (mat.HasProperty(BaseColorShaderId))
                    baseAlpha = mat.GetColor(BaseColorShaderId).a;
                else if (mat.HasProperty(ColorShaderId))
                    baseAlpha = mat.GetColor(ColorShaderId).a;
                else if (mat.HasProperty(TintColorShaderId))
                    baseAlpha = mat.GetColor(TintColorShaderId).a;
            }
            alertRendererBaseAlphas[i] = baseAlpha > 0f ? baseAlpha : 1f;
        }

        if (alertRenderers.Length > 0 && alertPropertyBlock == null)
            alertPropertyBlock = new MaterialPropertyBlock();
    }

    private void UpdateAlertVisual()
    {
        if (AlertImg == null) return;
        CacheAlertVisuals();

        Enemystate state = CurrentState;
        bool isShockedHitReact = showAlertWhileShocked && state == Enemystate.HitReact && shockVfxActive;
        bool shouldShow = IsInvestigating() || state == Enemystate.Following || state == Enemystate.Attack || isShockedHitReact;

        if (!shouldShow)
        {
            HideAlertVisual();
            return;
        }

        Color targetColor = investigatingColor;
        float targetAlpha = 1f;
        bool snapColor = !alertVisualShowing;

        switch (state)
        {
            case Enemystate.Processing:
                {
                    float t = Mathf.Clamp01(processingProgress / Mathf.Max(0.01f, processingTime));
                    float alphaT = useEaseInForProcessing ? Mathf.Lerp(t, t * t, 0.5f) : t;
                    targetColor = Color.Lerp(processingStartColor, processingEndColor, t);
                    targetAlpha = Mathf.Lerp(processingMinAlpha, 1f, alphaT);
                    snapColor = true;
                    break;
                }

            case Enemystate.Investigating:
                targetColor = investigatingColor;
                targetAlpha = 1f;
                if (lastAlertVisualState == Enemystate.Processing)
                    snapColor = true;
                break;

            case Enemystate.Searching:
                targetColor = searchingColor;
                if (!IsInsideSmoke && searchFadeOutDuration > 0f)
                {
                    float remaining = Mathf.Max(0f, searchDuration - searchElapsed);
                    targetAlpha = remaining < searchFadeOutDuration
                        ? Mathf.Clamp01(remaining / searchFadeOutDuration)
                        : 1f;
                }
                else
                {
                    targetAlpha = 1f;
                }
                break;

            case Enemystate.Following:
                targetColor = followingColor;
                targetAlpha = 1f;
                snapColor = true;
                break;

            case Enemystate.Attack:
                targetColor = attackColor;
                targetAlpha = 1f;
                snapColor = true;
                break;

            case Enemystate.HitReact:
                targetColor = shockedAlertColor;
                targetAlpha = 1f;
                snapColor = true;
                break;
        }

        bool enteringCombat =
            (state == Enemystate.Following || state == Enemystate.Attack) &&
            lastAlertVisualState != Enemystate.Following &&
            lastAlertVisualState != Enemystate.Attack;

        if (!alertVisualShowing)
        {
            AlertImg.SetActive(true);
            alertVisualShowing = true;
        }

        if (punchScaleOnAlert && enteringCombat)
            alertPunchTimer = alertPunchDuration;

        if (snapColor)
        {
            currentAlertColor = targetColor;
        }
        else
        {
            float blend = 1f - Mathf.Exp(-alertColorBlendSpeed * Time.deltaTime);
            currentAlertColor = Color.Lerp(currentAlertColor, targetColor, blend);
        }

        currentAlertAlpha = targetAlpha;
        ApplyAlertColor(currentAlertColor, currentAlertAlpha);

        float scaleMultiplier = 1f;
        if (punchScaleOnAlert && alertPunchTimer > 0f)
        {
            alertPunchTimer = Mathf.Max(0f, alertPunchTimer - Time.deltaTime);
            float p = 1f - (alertPunchTimer / Mathf.Max(0.01f, alertPunchDuration));
            scaleMultiplier = Mathf.Lerp(alertPunchScale, 1f, Mathf.SmoothStep(0f, 1f, p));
        }
        AlertImg.transform.localScale = alertBaseScale * scaleMultiplier;

        lastAlertVisualState = state;
    }

    private void ApplyAlertColor(Color rgb, float alpha)
    {
        if (alertCanvasGroup != null)
            alertCanvasGroup.alpha = alpha;

        float uiAlphaMultiplier = alertCanvasGroup != null ? 1f : alpha;
        if (alertGraphics != null)
        {
            for (int i = 0; i < alertGraphics.Length; i++)
            {
                Graphic g = alertGraphics[i];
                if (g == null) continue;
                g.color = new Color(rgb.r, rgb.g, rgb.b, alertGraphicBaseAlphas[i] * uiAlphaMultiplier);
            }
        }

        if (alertSprites != null)
        {
            for (int i = 0; i < alertSprites.Length; i++)
            {
                SpriteRenderer sr = alertSprites[i];
                if (sr == null) continue;
                sr.color = new Color(rgb.r, rgb.g, rgb.b, alertSpriteBaseAlphas[i] * alpha);
            }
        }

        if (alertRenderers != null && alertPropertyBlock != null)
        {
            for (int i = 0; i < alertRenderers.Length; i++)
            {
                Renderer r = alertRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(alertPropertyBlock);
                Color c = new Color(rgb.r, rgb.g, rgb.b, alertRendererBaseAlphas[i] * alpha);
                Material mat = r.sharedMaterial;
                if (mat != null)
                {
                    if (mat.HasProperty(BaseColorShaderId))
                        alertPropertyBlock.SetColor(BaseColorShaderId, c);
                    if (mat.HasProperty(ColorShaderId))
                        alertPropertyBlock.SetColor(ColorShaderId, c);
                    if (mat.HasProperty(TintColorShaderId))
                        alertPropertyBlock.SetColor(TintColorShaderId, c);
                }
                else
                {
                    alertPropertyBlock.SetColor(BaseColorShaderId, c);
                    alertPropertyBlock.SetColor(ColorShaderId, c);
                }
                r.SetPropertyBlock(alertPropertyBlock);
            }
        }
    }

    private void HideAlertVisual()
    {
        if (AlertImg != null)
        {
            if (AlertImg.activeSelf)
                AlertImg.SetActive(false);
            if (cachedAlertSource == AlertImg)
                AlertImg.transform.localScale = alertBaseScale;
        }

        alertVisualShowing = false;
        alertPunchTimer = 0f;
        lastAlertVisualState = CurrentState;
    }

    private void InitShockVfxOnAwake()
    {
        if (shockVfxInitialized) return;
        shockVfxInitialized = true;

        shockVfxActive = false;
        shockVfxEndTime = 0f;
        nextShockArcTime = 0f;

        if (shockStunPrefab == null) return;

        // If assigned as a child inside the enemy prefab/scene, force it off immediately.
        if (shockStunPrefab.scene.IsValid())
        {
            shockVfxInstance = shockStunPrefab;
            CacheAndDisableShockEffects(shockVfxInstance);
            shockVfxInstance.SetActive(false);
        }
    }

    private void CacheAndDisableShockEffects(GameObject target)
    {
        shockBolts = target.GetComponentsInChildren<DigitalRuby.LightningBolt.LightningBoltScript>(true);
        foreach (var bolt in shockBolts)
        {
            bolt.StartActive = false;
            bolt.StopBolt();
        }

        shockParticleSystems = target.GetComponentsInChildren<ParticleSystem>(true);
        if (shockParticleSystems.Length > 0)
        {
            SkinnedMeshRenderer bodyMesh = GetComponentInChildren<SkinnedMeshRenderer>();
            foreach (ParticleSystem ps in shockParticleSystems)
            {
                var main = ps.main;
                main.playOnAwake = false;

                var shape = ps.shape;
                if (shape.enabled &&
                    shape.shapeType == ParticleSystemShapeType.SkinnedMeshRenderer &&
                    shape.skinnedMeshRenderer == null &&
                    bodyMesh != null)
                {
                    shape.skinnedMeshRenderer = bodyMesh;
                }

                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    private void CacheShockBodyBones()
    {
        if (shockBonesCached || animator == null) return;
        shockBonesCached = true;
        shockBodyBones.Clear();

        if (!animator.isHuman) return;

        foreach (HumanBodyBones bone in ShockBonesList)
        {
            Transform t = animator.GetBoneTransform(bone);
            if (t != null && !shockBodyBones.Contains(t))
                shockBodyBones.Add(t);
        }
    }

    private Vector3 GetRandomShockBodyPoint(int excludeIndex, out int pickedIndex)
    {
        pickedIndex = -1;
        if (shockBodyBones.Count >= 2)
        {
            int count = shockBodyBones.Count;
            int idx = UnityEngine.Random.Range(0, excludeIndex >= 0 ? count - 1 : count);
            if (excludeIndex >= 0 && idx >= excludeIndex)
                idx++;
            pickedIndex = idx;
            return shockBodyBones[idx].position + UnityEngine.Random.insideUnitSphere * bodySurfaceJitter;
        }

        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            Bounds b = capsule.bounds;
            return new Vector3(
                UnityEngine.Random.Range(b.min.x, b.max.x),
                UnityEngine.Random.Range(b.min.y + 0.15f, b.max.y - 0.1f),
                UnityEngine.Random.Range(b.min.z, b.max.z)
            );
        }

        return transform.position + Vector3.up * UnityEngine.Random.Range(0.25f, 1.75f) +
               UnityEngine.Random.insideUnitSphere * 0.25f;
    }

    private void TriggerBodyArcs()
    {
        if (shockBolts == null) return;
        foreach (var bolt in shockBolts)
        {
            if (bolt == null) continue;
            if (arcAcrossBodyBones)
            {
                Vector3 start = GetRandomShockBodyPoint(-1, out int firstIndex);
                Vector3 end = GetRandomShockBodyPoint(firstIndex, out _);
                bolt.SetEndpoints(start, end);
            }
            else
            {
                bolt.ClearCustomEndpoints();
            }
            bolt.Trigger();
        }
    }

    private void ActivateShockVfx(float duration)
    {
        InitShockVfxOnAwake();
        if (shockStunPrefab == null || duration <= 0f) return;

        if (shockVfxInstance == null)
        {
            if (!shockStunPrefab.scene.IsValid())
            {
                shockVfxInstance = Instantiate(shockStunPrefab, transform);
                shockVfxInstance.transform.localPosition = arcAcrossBodyBones ? Vector3.zero : shockVfxLocalOffset;
                shockVfxInstance.transform.localRotation = Quaternion.identity;
            }
            else
            {
                shockVfxInstance = shockStunPrefab;
            }

            CacheAndDisableShockEffects(shockVfxInstance);
        }

        CacheShockBodyBones();

        shockVfxActive = true;
        shockVfxEndTime = Mathf.Max(shockVfxEndTime, Time.time + duration);
        nextShockArcTime = Time.time + Mathf.Max(0.02f, shockArcRefreshInterval);
        shockVfxInstance.SetActive(true);

        if (shockBolts != null)
        {
            foreach (var bolt in shockBolts)
            {
                if (bolt == null) continue;
                if (arcAcrossBodyBones)
                {
                    Vector3 start = GetRandomShockBodyPoint(-1, out int firstIndex);
                    Vector3 end = GetRandomShockBodyPoint(firstIndex, out _);
                    bolt.SetEndpoints(start, end);
                }
                else
                {
                    bolt.ClearCustomEndpoints();
                }
                bolt.StartBolt();
            }
        }

        if (shockParticleSystems != null)
        {
            foreach (ParticleSystem ps in shockParticleSystems)
            {
                if (loopEffectForFullStun)
                {
                    var main = ps.main;
                    main.loop = true;
                }
                ps.Clear(true);
                ps.Play(true);
            }
        }
    }

    private void StopShockVfx()
    {
        if (shockBolts != null)
        {
            foreach (var bolt in shockBolts)
            {
                if (bolt != null) bolt.StopBolt();
            }
        }

        if (shockParticleSystems != null)
        {
            foreach (ParticleSystem ps in shockParticleSystems)
            {
                if (ps != null)
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (shockVfxInstance != null)
            shockVfxInstance.SetActive(false);

        shockVfxActive = false;
        shockVfxEndTime = 0f;
        nextShockArcTime = 0f;
    }

    private void UpdateShockVfx()
    {
        InitShockVfxOnAwake();
        if (!shockVfxActive || shockVfxInstance == null) return;

        if (IsDead() || IsBeingTakenDown || Time.time >= shockVfxEndTime)
        {
            StopShockVfx();
            return;
        }

        if (arcAcrossBodyBones && shockBolts != null && shockBolts.Length > 0 && Time.time >= nextShockArcTime)
        {
            nextShockArcTime = Time.time + Mathf.Max(0.02f, shockArcRefreshInterval);
            TriggerBodyArcs();
        }
    }

    public bool IsInCombat { get; private set; }
    protected virtual bool UsesMeleeCoordination => true;
    public virtual bool CanCoordinateCombat => isActiveAndEnabled && !IsDead() && !IsBeingTakenDown &&
        player != null && targetVisible && AgentReady() &&
        (CurrentState == Enemystate.Following || CurrentState == Enemystate.Attack) && !IsInsideSmoke;
    public bool HasAttackToken => CombatCoordinator.Instance == null || CombatCoordinator.Instance.HasToken(this);
    private bool coordinatorPriorityChanged;
    private int originalAvoidancePriority;
    private float nextWaitingRefresh;
    private bool waitingForToken;
    private bool waitingPreviousRotation;
    private NavMeshPath waitingFallbackPath;

    internal void SetCoordinatorPriority(bool active, int priority)
    {
        if (NavMeshAgent == null) return;
        if (active && !coordinatorPriorityChanged)
        {
            originalAvoidancePriority = NavMeshAgent.avoidancePriority;
            coordinatorPriorityChanged = true;
            NavMeshAgent.avoidancePriority = Mathf.Min(originalAvoidancePriority, priority);
        }
        else if (!active && coordinatorPriorityChanged)
        {
            NavMeshAgent.avoidancePriority = originalAvoidancePriority;
            coordinatorPriorityChanged = false;
        }
    }

    protected bool RequestAttackToken()
    {
        return CombatCoordinator.Instance == null || CombatCoordinator.Instance.RequestToken(this);
    }

    protected bool BeginTokenExecution(float duration)
    {
        return CombatCoordinator.Instance == null || CombatCoordinator.Instance.BeginExecution(this, duration);
    }

    protected void ReleaseAttackToken()
    {
        if (CombatCoordinator.Instance != null) CombatCoordinator.Instance.Cancel(this);
    }

    private void MoveToWaitingPosition(CombatCoordinator coordinator)
    {
        if (!AgentReady()) return;
        if (!waitingForToken)
        {
            waitingForToken = true;
            waitingPreviousRotation = NavMeshAgent.updateRotation;
            NavMeshAgent.updateRotation = false;
            nextWaitingRefresh = 0f;
            hasDestination = false;
            NavMeshAgent.ResetPath();
        }
        NavMeshAgent.speed = coordinator.waitingMoveSpeed;
        if (Time.time >= nextWaitingRefresh)
        {
            NavMeshAgent.stoppingDistance = 0.12f;
            nextWaitingRefresh = Time.time + Mathf.Max(0.1f, coordinator.positionRefreshInterval);
            if (coordinator.TryWaitingPosition(this, NavMeshAgent, out Vector3 point))
            {
                NavMeshAgent.isStopped = false;
                if (!NavMeshAgent.SetDestination(point)) StopAgent();
            }
            else if (TryWaitingPursuit(coordinator))
            {
                NavMeshAgent.isStopped = false;
            }
            else
            {
                NavMeshAgent.ResetPath();
                StopAgent();
            }
        }
        FacePosition(player.position);
    }

    private bool TryWaitingPursuit(CombatCoordinator coordinator)
    {
        float desired = coordinator.WaitingDistance(this);
        Vector3 offset = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);
        if (offset.magnitude <= desired + 0.7f) return false;
        if (!NavMesh.SamplePosition(player.position, out NavMeshHit sample, 1.5f, NavMeshAgent.areaMask)) return false;
        if (Mathf.Abs(sample.position.y - transform.position.y) > coordinator.floorTolerance) return false;
        if (waitingFallbackPath == null) waitingFallbackPath = new NavMeshPath();
        if (!NavMeshAgent.CalculatePath(sample.position, waitingFallbackPath) ||
            waitingFallbackPath.status != NavMeshPathStatus.PathComplete) return false;
        NavMeshAgent.stoppingDistance = desired;
        return NavMeshAgent.SetDestination(sample.position);
    }

    private void ClearWaitingMovement()
    {
        if (!waitingForToken) return;
        waitingForToken = false;
        if (NavMeshAgent != null) NavMeshAgent.updateRotation = waitingPreviousRotation;
        hasDestination = false;
        nextDestinationRefresh = 0f;
    }

    [Tooltip("Optional full Animator state path used while held for a takedown.")]
    public string takedownIdleState;
    public Animator BodyAnimator => animator;

    public int FindTakedownIdle()
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            return 0;
        if (!string.IsNullOrEmpty(takedownIdleState))
        {
            int selected = Animator.StringToHash(takedownIdleState);
            if (animator.HasState(0, selected)) return selected;
        }
        foreach (int hash in IdleStates)
            if (animator.HasState(0, hash)) return hash;
        return 0;
    }

    private static readonly int[] IdleStates = {
        Animator.StringToHash("Base Layer.TakedownIdle"), Animator.StringToHash("Base Layer.Idle"),
        Animator.StringToHash("Base Layer.IDLE"), Animator.StringToHash("Base Layer.idle"),
        Animator.StringToHash("Base Layer.Locomotion")
    };

    public Enemystate DebugState => CurrentState;
    public Vector3 LastKnownPlayerPosition => lastKnownPosition;
    public bool HasLastKnownPlayerPosition => hasKnownPosition;
    public bool HasVisualContact => targetVisible;
    public bool IsInvestigatingScent => investigatingScent;
    public Vector3 ScentSourcePosition => scentSourcePosition;

    public bool TryInvestigateScent(ScentEmitter source)
    {
        if (source == null || !source.isActive || IsDead() || IsBeingTakenDown || IsInsideSmoke || targetVisible || !AgentReady())
            return false;

        if (CurrentState != Enemystate.Patrolling && CurrentState != Enemystate.Returning)
            return false;

        Vector3 sourcePosition = source.transform.position;
        Vector3 away = Vector3.ProjectOnPlane(transform.position - sourcePosition, Vector3.up);
        if (away.sqrMagnitude < 0.001f)
            away = -transform.forward;

        away.Normalize();
        float standOff = source.scentType == ScentEmitter.ScentType.Smoke
            ? smokeInspectionDistance : petrolInspectionDistance;
        Vector3 requested = sourcePosition + away * standOff;

        if (!NavMesh.SamplePosition(requested, out NavMeshHit sampled, 1.75f, NavMeshAgent.areaMask))
            return false;

        if (source.scentType == ScentEmitter.ScentType.Smoke)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(sampled.position - sourcePosition, Vector3.up);
            if (horizontal.magnitude < standOff - 0.35f)
                return false;
        }

        NavMeshPath path = new NavMeshPath();
        if (!NavMeshAgent.CalculatePath(sampled.position, path) || path.status != NavMeshPathStatus.PathComplete)
            return false;

        investigatedScent = source;
        scentSourcePosition = sourcePosition;
        scentInvestigationPosition = sampled.position;
        investigatingScent = true;
        ChangeState(Enemystate.Investigating);
        return true;
    }

    protected virtual void Awake()
    {
        InitShockVfxOnAwake();
        CacheAlertVisuals();
        MaximumHealth = Mathf.Max(0.01f, health);
        NavMeshAgent = GetComponent<NavMeshAgent>();
        animator = animationAnimator != null ? animationAnimator : GetComponent<Animator>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        CacheAnimatorParameters();
        if (ragdoll == null) ragdoll = GetComponent<EnemyRagdoll>();
    }

    public virtual void Start()
    {
        if (CombatCoordinator.Instance == null)
            Debug.LogWarning($"{name}: No active CombatCoordinator; using independent attacks.", this);
        CacheAnimatorParameters();
        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
                player = playerObject.transform;
        }

        HideAlertVisual();

        if (globalvolume != null && globalvolume.profile != null && globalvolume.profile.TryGet(out attackVignette))
        {
            originalVignetteIntensity = attackVignette.intensity.value;
            originalVignetteColor = attackVignette.color.value;
        }

        if (AgentReady())
        {
            NavMeshAgent.speed = patrolSpeed;
            GoTonextpatrolpoint();
        }
        else
        {
            Debug.LogWarning($"{name}: Enemy has no valid NavMesh position.", this);
        }
    }

    protected virtual void OnEnable()
    {
        SoundManager.OnNoiseMade += HearNoise;
        CombatCoordinator.Register(this);
    }

    protected virtual void OnDisable()
    {
        StopShockVfx();
        HideAlertVisual();
        CombatCoordinator.Unregister(this);
        ClearChemicalExposure();
        ClearCombatIdle();
        ClearPendingLegacyAttack();
        attackInProgress = false;
        ClearWaitingMovement();
        ReleaseAttackFacing();
        SoundManager.OnNoiseMade -= HearNoise;
        if (takedownSequence != null)
        {
            StopCoroutine(takedownSequence);
            takedownSequence = null;
            ClearTakedownKnife();
            ReleaseTakedownPose();
            FinishDeathPresentation();
        }
        RestoreVignette();
    }

    public virtual void Update()
    {
        UpdateShockVfx();

        if (IsDead() || IsBeingTakenDown)
            return;

        bool inSmoke = IsInsideSmoke;
        targetVisible = !inSmoke && CanseePlayer();
        if (inSmoke && !wasInsideSmoke)
        {
            smokeSearchCenter = transform.position;
            investigatingScent = false;
            investigatedScent = null;
            if (!hasKnownPosition) RememberPosition(smokeSearchCenter);
            if (CurrentState == Enemystate.Searching)
            {
                searchElapsed = 0f;
                searchPointsVisited = 0;
                searchingForPoint = false;
                searchPauseRemaining = investigateTime;
                searchLookDirection = transform.forward;
                StopAgent();
            }
            if (logStateChanges) Debug.Log($"{name}: Smoke blindness active.", this);
        }
        else if (!inSmoke && wasInsideSmoke)
        {
            searchElapsed = 0f;
            searchPointsVisited = 0;
            if (CurrentState == Enemystate.Searching && AgentReady())
            {
                NavMeshAgent.speed = patrolSpeed;
                NavMeshAgent.stoppingDistance = 0.4f;
            }
            if (logStateChanges) Debug.Log($"{name}: Smoke blindness cleared.", this);
        }
        wasInsideSmoke = inSmoke;
        UpdateChemicalExposure();
        if (IsDead()) return;
        if ((inSmoke || IsSuffocating) && CurrentState != Enemystate.HitReact && CurrentState != Enemystate.Searching)
            ChangeState(Enemystate.Searching);
        if (inSmoke && CurrentState == Enemystate.Searching && AgentReady())
        {
            NavMeshAgent.speed = smokeSearchSpeed;
            NavMeshAgent.stoppingDistance = 0.3f;
        }
        if (targetVisible && player != null)
        {
            RememberPosition(player.position);
            lastVisibleTime = Time.time;
            targetAlerted = true;
        }

        if (IsSuffocating)
            HoldChemicalPosition();
        else
            StateMachine();
        UpdateAnimatorState();
        UpdateAlertVisual();
    }

    public virtual void StateMachine()
    {
        if (IsDead() || IsBeingTakenDown)
            return;

        switch (CurrentState)
        {
            case Enemystate.Patrolling:
                UpdatePatrol();
                if (targetVisible)
                    ChangeState(Enemystate.Processing);
                break;

            case Enemystate.Processing:
                UpdateProcessing();
                break;

            case Enemystate.Following:
                UpdateChase();
                break;

            case Enemystate.Attack:
                UpdateAttack();
                break;

            case Enemystate.Investigating:
                UpdateInvestigation();
                break;

            case Enemystate.Searching:
                UpdateSearch();
                break;

            case Enemystate.Returning:
                UpdateReturnToPatrol();
                break;

            case Enemystate.HitReact:
                UpdateHitReaction();
                break;
        }
    }

    private void UpdatePatrol()
    {
        if (!AgentReady())
            return;

        if (patrolpoints == null || patrolpoints.Length == 0)
        {
            StopAgent();
            return;
        }

        if (is_Waiting)
        {
            patrolWaitRemaining -= Time.deltaTime;
            if (patrolWaitRemaining <= 0f)
            {
                is_Waiting = false;
                GoTonextpatrolpoint();
            }
            return;
        }

        if (ReachedDestination(stopatdistance))
        {
            is_Waiting = true;
            patrolWaitRemaining = waittime;
            StopAgent();
            return;
        }

        if (!NavMeshAgent.hasPath && !NavMeshAgent.pathPending)
            GoTonextpatrolpoint();
    }

    private void UpdateProcessing()
    {
        StopAgent();
        FacePosition(targetVisible && player != null ? player.position : lastKnownPosition);

        if (targetVisible)
        {
            processingProgress += Time.deltaTime;
            if (processingProgress >= processingTime)
            {
                ChangeState(Enemystate.Following);
                AlertAllies();
            }
            return;
        }

        processingProgress = Mathf.Max(0f, processingProgress - suspicionDecayRate * Time.deltaTime);
        if (Time.time - lastVisibleTime > sightLostGrace)
            ChangeState(hasKnownPosition ? Enemystate.Investigating : Enemystate.Patrolling);
    }

    protected virtual void UpdateChase()
    {
        CombatCoordinator coordinator = CombatCoordinator.Instance;
        if (UsesMeleeCoordination && coordinator != null)
        {
            if (!CanCoordinateCombat)
                ReleaseAttackToken();
            else if (Time.time >= nextAttackTime &&
                InMeleeRange(coordinator.WaitingDistance(this) + coordinator.meleeRequestExtraRange))
                RequestAttackToken();
            else if (!HasAttackToken)
                ReleaseAttackToken();
        }
        if (ShouldEnterAttack())
        {
            ChangeState(Enemystate.Attack);
            return;
        }

        Following();

        if (!targetVisible && Time.time - lastVisibleTime >= sightLostGrace)
            ChangeState(Enemystate.Investigating);
    }

    protected virtual bool ShouldEnterAttack()
    {
        return targetVisible && HasAttackToken && InMeleeRange(AttackRadius);
    }

    private bool InMeleeRange(float radius)
    {
        if (player == null) return false;
        Vector3 targetPoint = player.position;
        if (usesMeleeTree)
        {
            if (cachedMeleeTarget != player)
            {
                cachedMeleeTarget = player;
                meleeBody = player.GetComponentInParent<CharacterController>();
                if (!meleeBody) meleeBody = player.GetComponentInParent<CapsuleCollider>();
                if (!meleeBody)
                {
                    foreach (var capsule in player.GetComponentsInChildren<CapsuleCollider>())
                    {
                        if (capsule.isTrigger || (Player_Layer.value & (1 << capsule.gameObject.layer)) == 0) continue;
                        meleeBody = capsule;
                        break;
                    }
                }
            }
            if (meleeBody && meleeBody.enabled && meleeBody.gameObject.activeInHierarchy && !meleeBody.isTrigger)
            {
                Bounds bounds = meleeBody.bounds;
                targetPoint = bounds.center;
                targetPoint.y = Mathf.Clamp(transform.position.y, bounds.min.y, bounds.max.y);
            }
        }
        Vector3 delta = targetPoint - transform.position;
        if (Mathf.Abs(delta.y) > meleeHeightTolerance) return false;
        delta.y = 0f;
        return delta.sqrMagnitude <= radius * radius;
    }

    protected float TimeSinceLastSight => Time.time - lastVisibleTime;

    private bool ShouldHoldMeleeRecovery()
    {
        return usesCombatIdle && UsesMeleeCoordination &&
            CurrentState == Enemystate.Following && !attackInProgress &&
            targetVisible && player != null && AgentReady() &&
            Time.time < nextAttackTime &&
            InMeleeRange(AttackRadius + Mathf.Max(0f, attackExitBuffer));
    }

    private void HoldMeleeRecoveryPosition()
    {
        ClearWaitingMovement();
        StopAgent();
        if (NavMeshAgent.hasPath || NavMeshAgent.pathPending)
            NavMeshAgent.ResetPath();
        hasDestination = false;
        nextDestinationRefresh = 0f;
        FacePosition(player.position);
    }

    public virtual void Following()
    {
        if (!AgentReady())
            return;

        if (ShouldHoldMeleeRecovery())
        {
            HoldMeleeRecoveryPosition();
            return;
        }

        CombatCoordinator coordinator = CombatCoordinator.Instance;
        if (coordinator != null && targetVisible && player != null && !HasAttackToken)
        {
            MoveToWaitingPosition(coordinator);
            return;
        }
        ClearWaitingMovement();
        float range = Mathf.Max(0.1f, AttackRadius);
        NavMeshAgent.stoppingDistance = range * 0.6f;
        if (!targetVisible || player == null)
        {
            hasChaseSample = false;
            if (hasKnownPosition)
                RequestDestination(lastKnownPosition);
            return;
        }

        Vector3 target = player.position;
        Vector3 offset = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        float pursuit = Mathf.InverseLerp(range, range + 3f, offset.magnitude);
        NavMeshAgent.speed = Mathf.Lerp(chaseSpeed * 0.65f, chaseSpeed, pursuit);

        if (hasChaseSample && Time.deltaTime > 0f)
        {
            Vector3 movement = Vector3.ProjectOnPlane(target - sampledPlayerPosition, Vector3.up);
            Vector3 velocity = Vector3.ClampMagnitude(movement / Time.deltaTime, 12f);
            chaseVelocity = Vector3.Lerp(chaseVelocity, velocity, 1f - Mathf.Exp(-10f * Time.deltaTime));
        }
        else
            chaseVelocity = Vector3.zero;

        hasChaseSample = true;
        sampledPlayerPosition = target;
        if (hasDestination && Time.time < nextDestinationRefresh)
            return;

        Vector3 lead = Vector3.ClampMagnitude(chaseVelocity * chaseLeadTime, maxChaseLead) * pursuit;
        if (lead.sqrMagnitude > 0.01f &&
            NavMesh.SamplePosition(target, out NavMeshHit ground, 2f, NavMeshAgent.areaMask))
        {
            Vector3 ahead = ground.position + lead;
            target = NavMesh.Raycast(ground.position, ahead, out NavMeshHit edge, NavMeshAgent.areaMask)
                ? edge.position : ahead;
        }

        RequestDestination(target);
        nextDestinationRefresh = Time.time + destinationRefreshInterval;
    }

    private void UpdateInvestigation()
    {
        if (targetVisible)
        {
            ChangeState(Enemystate.Following);
            AlertAllies();
            return;
        }

        investigateElapsed += Time.deltaTime;
        if ((!hasKnownPosition && !investigatingScent) || investigateElapsed >= MaxinvestigatingTime || ReachedDestination(0.75f) || PathIsUnreachable())
        {
            ChangeState(Enemystate.Searching);
            return;
        }

        if (AgentReady() && (!NavMeshAgent.hasPath && !NavMeshAgent.pathPending))
            RequestDestination(investigatingScent ? scentInvestigationPosition : lastKnownPosition, true);
    }

    private bool ToxicAt(Vector3 root)
    {
        return SmokeGrenade.ContainsToxicPoint(root + (SmokeEyePosition - transform.position)) ||
            SmokeGrenade.ContainsToxicPoint(root + Vector3.up * (eyeHeight * 0.5f));
    }

    private void UpdateChemicalExposure()
    {
        bool toxic = ToxicAt(transform.position);
        IsSuffocating = toxic;
        if (toxic && !wasChemicalExposure)
        {
            nextChemicalDamage = Time.time + Mathf.Max(0f, chemicalGracePeriod);
            ReleaseAttackToken();
            if (logSuffocation) Debug.Log($"[Chemical] {name}: Suffocation started.", this);
        }
        else if (!toxic && wasChemicalExposure)
        {
            searchElapsed = 0f;
            searchPointsVisited = 0;
            smokeSearchCenter = transform.position;
            searchingForPoint = false;
            searchPauseRemaining = investigateTime;
            if (AgentReady())
            {
                NavMeshAgent.ResetPath();
                NavMeshAgent.speed = IsInsideSmoke ? smokeSearchSpeed : patrolSpeed;
                StopAgent();
            }
            if (logSuffocation) Debug.Log($"[Chemical] {name}: Suffocation ended.", this);
        }
        wasChemicalExposure = toxic;
        if (!toxic || Time.time < nextChemicalDamage) return;
        float interval = Mathf.Max(0.1f, chemicalDamageInterval);
        nextChemicalDamage = Time.time + interval;
        float damage = Mathf.Max(0f, chemicalDamagePerSecond) * interval;
        if (damage <= 0f) return;
        health = Mathf.Max(0f, health - damage);
        if (logSuffocation) Debug.Log($"[Chemical] {name}: Suffocation tick, {health:0.0}/{MaximumHealth:0.0} HP.", this);
        if (health <= 0f) Die(false, DeathContext.Natural(transform.position));
    }

    private void ClearChemicalExposure()
    {
        IsSuffocating = false;
        wasChemicalExposure = false;
        if (usesSuffocationAnimation) SetAnimatorBool(SuffocatingHash, false);
        if (usesSearchingAnimation) SetAnimatorBool(SearchingHash, false);
        if (usesChemicalMoveSpeed) SetAnimatorFloat(ChemicalMoveSpeedHash, 0f, 0f);
    }

    public void OnCoughAnimationEvent()
    {
        if (IsSuffocating && !IsDead() && !IsBeingTakenDown && logSuffocation)
            Debug.Log($"[Chemical] {name}: Cough animation event.", this);
    }

    private void HoldChemicalPosition()
    {
        searchingForPoint = false;
        hasDestination = false;
        if (!AgentReady()) return;
        if (NavMeshAgent.hasPath || NavMeshAgent.pathPending)
            NavMeshAgent.ResetPath();
        StopAgent();
        NavMeshAgent.velocity = Vector3.zero;
    }

    private void UpdateSearch()
    {
        if (targetVisible)
        {
            ChangeState(Enemystate.Following);
            AlertAllies();
            return;
        }

        bool inSmoke = IsInsideSmoke;
        if (!inSmoke) searchElapsed += Time.deltaTime;
        if (!inSmoke && searchElapsed >= searchDuration)
        {
            ChangeState(Enemystate.Returning);
            return;
        }

        if (searchingForPoint)
        {
            if (ReachedDestination(0.6f) || PathIsUnreachable())
            {
                searchingForPoint = false;
                searchPauseRemaining = investigateTime;
                StopAgent();
                Vector2 randomDirection = UnityEngine.Random.insideUnitCircle.normalized;
                searchLookDirection = new Vector3(randomDirection.x, 0f, randomDirection.y);
            }
            return;
        }

        if (searchPauseRemaining > 0f)
        {
            searchPauseRemaining -= Time.deltaTime;
            FacePosition(transform.position + searchLookDirection);
            return;
        }

        if (!inSmoke && searchPointsVisited >= searchPoints)
        {
            ChangeState(Enemystate.Returning);
            return;
        }

        if (TryChooseSearchPoint(out Vector3 point))
        {
            searchPointsVisited++;
            searchingForPoint = RequestDestination(point, true);
        }
        else
        {
            searchPointsVisited++;
            searchPauseRemaining = investigateTime;
        }
    }

    private void UpdateReturnToPatrol()
    {
        returnElapsed += Time.deltaTime;
        if (targetVisible)
        {
            ChangeState(Enemystate.Processing);
            return;
        }

        if (patrolpoints == null || patrolpoints.Length == 0 || !AgentReady())
        {
            targetAlerted = false;
            ChangeState(Enemystate.Patrolling);
            return;
        }

        if (ReachedDestination(stopatdistance) || PathIsUnreachable() || returnElapsed >= MaxinvestigatingTime)
        {
            currentpatrol_index = (returnPatrolIndex + 1) % patrolpoints.Length;
            is_Waiting = true;
            patrolWaitRemaining = waittime;
            targetAlerted = false;
            ChangeState(Enemystate.Patrolling);
        }
    }

    private bool ownsAttackFacing;
    private bool previousAgentRotation;

    private void TakeAttackFacing()
    {
        if (!usesMeleeTree || ownsAttackFacing || !AgentReady()) return;
        previousAgentRotation = NavMeshAgent.updateRotation;
        NavMeshAgent.updateRotation = false;
        ownsAttackFacing = true;
    }

    private void ReleaseAttackFacing()
    {
        if (ownsAttackFacing && NavMeshAgent != null)
            NavMeshAgent.updateRotation = previousAgentRotation;
        ownsAttackFacing = false;
    }

    protected virtual void UpdateAttack()
    {
        if (CombatCoordinator.Instance != null && !HasAttackToken)
        {
            attackInProgress = false;
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + attackCooldown);
            ChangeState(Enemystate.Following);
            return;
        }
        StopAgent();
        TakeAttackFacing();

        if (!attackInProgress || (usesMeleeTree ? previousSwingTime < ActiveContactTime() : attackElapsed < 0.18f))
        {
            if (targetVisible && player != null)
                FacePosition(player.position);
            else if (hasKnownPosition)
                FacePosition(lastKnownPosition);
        }

        if (attackInProgress)
        {
            attackElapsed += Time.deltaTime;

            if (usesMeleeTree)
            {
                if (player != null && targetVisible && !attackHitApplied && previousSwingTime < 0.46f &&
                    approachBudget > 0f && AgentReady())
                {
                    Vector3 offset = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);
                    float step = Mathf.Min(approachBudget, 3f * Time.deltaTime, offset.magnitude - AttackRadius * 0.65f);
                    if (step > 0f && !NavMeshAgent.Raycast(transform.position + offset.normalized * step, out _) &&
                        !Physics.Raycast(transform.position + Vector3.up * eyeHeight * 0.6f, offset.normalized,
                            step + NavMeshAgent.radius, ObstacleMask, QueryTriggerInteraction.Ignore))
                    {
                        NavMeshAgent.Move(offset.normalized * step);
                        approachBudget -= step;
                    }
                }
                UpdateBlendTreeSwing();
                return;
            }

            if (!useAnimationEvents && !attackHitApplied && attackElapsed >= fallbackHitTime)
                AttackPlayer();

            if (usesTraditionalMelee)
                UpdateTraditionalSwing();
            else if (attackElapsed >= maximumAttackDuration)
                FinishSwing();

            return;
        }

        if (!targetVisible || !InMeleeRange(AttackRadius + (Time.time < nextAttackTime ? attackExitBuffer : 0f)))
        {
            ChangeState(Enemystate.Following);
            return;
        }

        if (Time.time >= nextAttackTime)
        {
            Vector3 direction = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);
            float startAngle = usesMeleeTree ? Mathf.Min(12f, attackHitAngle * 0.5f) : attackHitAngle * 0.5f;
            if (direction.sqrMagnitude < 0.001f || Vector3.Angle(transform.forward, direction) <= startAngle)
                BeginAttack();
        }
    }

    private void BeginAttack()
    {
        if (usesTraditionalMelee && LegacyAttackStateActive())
            return;

        if (attackInProgress || !HasAttackToken ||
            !BeginTokenExecution(Mathf.Max(0.5f, maximumAttackDuration) + 1f))
            return;

        attackInProgress = true;
        ClearCombatIdle();
        attackHitApplied = false;
        IsAttacked = false;
        attackElapsed = 0f;
        int variationCount = Mathf.Clamp(attackVariationCount, 1, 3);
        bool excludeLast = avoidImmediateRepeat && variationCount > 1 && lastAttackIndex >= 0 && lastAttackIndex < variationCount;
        int attackIndex = UnityEngine.Random.Range(0, excludeLast ? variationCount - 1 : variationCount);
        if (excludeLast && attackIndex >= lastAttackIndex)
            attackIndex++;
        lastAttackIndex = attackIndex;

        if (usesMeleeTree)
        {
            observedSwing = false;
            previousSwingTime = 0f;
            approachBudget = 0.55f;
            animator.SetFloat(AttackBlendHash, attackIndex);
            animator.CrossFadeInFixedTime(MeleeStateHash, 0.08f, 0, 0f);
            return;
        }

        SetAnimatorInt(AttackIndexHash, attackIndex);
        if (usesTraditionalMelee)
        {
            observedLegacySwing = false;
            animator.ResetTrigger(IsAttackingHash);
            ClearCombatIdle();
            SetAnimatorBool(IsIdleHash, false);
            SetAnimatorBool(IsWalkingHash, false);
            SetAnimatorBool(IsChasingHash, false);
            SetAnimatorBool(IsProcessingHash, false);
        }

        SetAnimatorTrigger(IsAttackingHash);
        if (logStateChanges)
            Debug.Log($"{name}: Legacy melee attack started (Isattacking trigger).", this);
    }

    private bool LegacyAttackStateActive()
    {
        if (animator == null || !animator.isActiveAndEnabled)
            return false;

        if (animator.GetCurrentAnimatorStateInfo(0).fullPathHash == LegacyMeleeStateHash)
            return true;

        return animator.IsInTransition(0) &&
            animator.GetNextAnimatorStateInfo(0).fullPathHash == LegacyMeleeStateHash;
    }

    private void UpdateTraditionalSwing()
    {
        if (LegacyAttackStateActive())
            observedLegacySwing = true;
        else if (observedLegacySwing)
        {
            FinishSwing();
            return;
        }

        if (attackElapsed >= Mathf.Max(0.5f, maximumAttackDuration))
        {
            if (logStateChanges)
                Debug.LogWarning($"{name}: Legacy attack timed out. Check attack transitions and Maximum Attack Duration.", this);
            ClearPendingLegacyAttack();
            FinishSwing();
        }
    }

    private void ClearPendingLegacyAttack()
    {
        if (usesTraditionalMelee && animator != null && animator.isActiveAndEnabled)
            animator.ResetTrigger(IsAttackingHash);
    }

    private float ActiveContactTime()
    {
        return meleeContactTimes != null && lastAttackIndex >= 0 && lastAttackIndex < meleeContactTimes.Length
            ? Mathf.Clamp(meleeContactTimes[lastAttackIndex], 0.01f, 0.94f) : 0.42f;
    }

    private void UpdateBlendTreeSwing()
    {
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (animator.IsInTransition(0))
        {
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
            if (next.fullPathHash == MeleeStateHash) state = next;
        }

        if (state.fullPathHash != MeleeStateHash)
        {
            if (observedSwing || attackElapsed >= Mathf.Max(0.3f, maximumAttackDuration))
                FinishSwing();
            return;
        }

        observedSwing = true;
        float contact = ActiveContactTime();
        if (!attackHitApplied && state.normalizedTime >= contact && previousSwingTime <= contact + 0.14f)
            ResolveMeleeContact();
        previousSwingTime = state.normalizedTime;
        if (state.normalizedTime >= 0.96f)
            FinishSwing();
    }

    public virtual void AttackPlayer()
    {
        // Legacy clips may send this event. The blend tree uses its own contact frame.
        if (!usesMeleeTree)
            ResolveMeleeContact();
    }

    private void ResolveMeleeContact()
    {
        if (IsBeingTakenDown || CurrentState != Enemystate.Attack || !attackInProgress || attackHitApplied || !HasAttackToken)
            return;

        if (!usesMeleeTree) attackHitApplied = true;
        Transform hitOrigin = Handenemy != null ? Handenemy : TriggerPoint != null ? TriggerPoint : transform;
        if (player == null || !CanseePlayer() || !InMeleeRange(AttackRadius + 0.05f))
            return;

        // The supplied Atackpoint is a torso marker. Sweep forward from its height.
        // Legacy event-driven rigs keep their bone-centred hit sphere.
        Vector3 from = hitOrigin.position;
        Vector3 to = from;
        if (usesMeleeTree)
        {
            from = transform.position;
            from.y = hitOrigin == transform ? from.y + eyeHeight * 0.6f : hitOrigin.position.y;
            to = from + transform.forward * Mathf.Max(0f, AttackRadius - attackHitRadius);
        }
        Collider[] hits = Physics.OverlapCapsule(from, to, attackHitRadius, Player_Layer, QueryTriggerInteraction.Collide);

        foreach (Collider hit in hits)
        {
            if (player == null || (hit != meleeBody && hit.transform != player && !hit.transform.IsChildOf(player)))
                continue;

            Vector3 targetDirection = hit.bounds.center - transform.position;
            targetDirection.y = 0f;
            if (targetDirection.sqrMagnitude > 0.001f && Vector3.Angle(transform.forward, targetDirection) > attackHitAngle * 0.5f)
                continue;

            Vector3 contact = hit.ClosestPoint(to);
            if (Physics.Linecast(from, contact, out RaycastHit blocker, ObstacleMask, QueryTriggerInteraction.Ignore)
                && blocker.collider != meleeBody && blocker.transform != player && !blocker.transform.IsChildOf(player))
                continue;

            IEnemyMeleeDamageable damageable = hit.GetComponentInParent<IEnemyMeleeDamageable>();
            if (damageable != null)
            {
                damageable.ReceiveEnemyMeleeDamage(attackDamage, contact);
            }
            else if (hit.GetComponentInParent<fpsmovement>() is fpsmovement playerHealth)
            {
                playerHealth.TakeDamage(attackDamage);
            }
            else
            {
                if (!warnedMissingDamageReceiver)
                    Debug.LogWarning($"{name}: Hit player collider {hit.name}, but found no health receiver.", this);
                warnedMissingDamageReceiver = true;
                continue;
            }

            attackHitApplied = true;
            IsAttacked = true;
            if (attackVignette != null)
            {
                if (vignetteCoroutine != null)
                    StopCoroutine(vignetteCoroutine);
                vignetteCoroutine = StartCoroutine(VignettePulse());
            }
            break;
        }
    }

    public void OnAttackAnimationFinished()
    {
        if (!usesMeleeTree && !usesTraditionalMelee)
            FinishSwing();
    }

    private void FinishSwing()
    {
        if (!attackInProgress)
            return;

        attackInProgress = false;
        nextAttackTime = Time.time + attackCooldown;
        if (CombatCoordinator.Instance != null)
        {
            ReleaseAttackToken();
            ChangeState(Enemystate.Following);
        }
    }

    private void UpdateHitReaction()
    {
        hitReactRemaining -= Time.deltaTime;
        StopAgent();
        if (hitReactRemaining <= 0f)
        {
            bool stillTracking = Time.time - lastVisibleTime <= sightLostGrace;
            ChangeState(stillTracking ? Enemystate.Following : hasKnownPosition ? Enemystate.Investigating : Enemystate.Patrolling);
        }
    }

    public void takeDamage(float amount) => takeDamage(amount, DeathContext.Natural(transform.position));

    public void TakeBulletDamage(float amount, Vector3 point, Vector3 direction)
    {
        takeDamage(amount, DeathContext.Directional(point, direction, bulletDeathImpulse));
    }

    public void takeDamage(float amount, DeathContext context)
    {
        if (amount <= 0f || IsDead() || IsBeingTakenDown)
            return;

        investigatingScent = false;
        investigatedScent = null;
        health = Mathf.Max(0f, health - amount);
        if (health <= 0f)
        {
            Die(false, context);
            return;
        }

        if (targetVisible && player != null && CanseePlayer())
            RememberPosition(player.position);
        else if (!hasKnownPosition)
            RememberPosition(transform.position);

        targetAlerted = true;

        if (amount >= hitStaggerThreshold && Time.time >= nextAllowedStagger)
        {
            nextAllowedStagger = Time.time + staggerImmunityTime;
            BeginHitReaction(hitStaggerDuration);
        }
        else if (CurrentState != Enemystate.Attack && CurrentState != Enemystate.HitReact)
        {
            ChangeState(targetVisible ? Enemystate.Following : Enemystate.Investigating);
        }
    }

    private void BeginHitReaction(float duration)
    {
        if (IsDead())
            return;

        hitReactRemaining = Mathf.Max(hitReactRemaining, duration);
        ChangeState(Enemystate.HitReact);
        SetAnimatorTrigger(HitReactHash);
    }

    public void Recieveshock(float shockpower)
    {
        if (IsDead() || IsBeingTakenDown || shockpower <= 0f)
            return;

        // Reuse the existing health/death pipeline so electrical damage behaves
        // consistently with bullets and other damage sources.
        float shockDamage = shockpower * Mathf.Max(0f, shockDamageMultiplier);
        if (shockDamage > 0f)
            takeDamage(shockDamage);

        // Damage may have killed the enemy. Otherwise apply the electrical stun
        // independently from the damage amount so the stun duration is predictable.
        if (IsDead() || IsBeingTakenDown)
            return;

        float stunDuration = Mathf.Max(0.1f, shockStunDuration);
        BeginHitReaction(stunDuration);
        ActivateShockVfx(stunDuration);
        if (logStateChanges)
            Debug.Log($"[Electrical] {name}: shocked for {shockDamage:0.0} damage, stunned for {stunDuration:0.0}s.", this);
    }

    // The player's animation supplies the knife motion for a synchronized takedown.
    public void PlayerTakedownContact()
    {
        if (!IsDead())
        {
            GetTakedownContact(out Vector3 contact, out Vector3 outward);
            EmitTakedownBlood(contact, outward, bloodDroplets);
        }
    }

    public void CompletePlayerTakedown()
    {
        GetTakedownContact(out Vector3 contact, out Vector3 outward);
        CompletePlayerTakedown(contact, -outward);
    }

    public void CompletePlayerTakedown(Vector3 contact, Vector3 pushDirection)
    {
        Die(false, DeathContext.Directional(contact, pushDirection, takedownDeathImpulse));
    }

    public bool HasPreviewKnife => takedownKnifePrefab != null;

    public IEnumerator PlayTakedownPreview(Action onContact)
    {
        GetTakedownContact(out Vector3 contact, out Vector3 outward);
        if (takedownKnifePrefab == null)
        {
            yield return new WaitForSeconds(0.16f);
            onContact?.Invoke();
            yield return new WaitForSeconds(knifeHoldTime + knifePullTime);
            yield break;
        }
        yield return PlayArmedTakedown(contact, outward, false, onContact);
    }

    public void ClearPlayerTakedownPreview() => ClearTakedownKnife();

    public void TakedownEnemy()
    {
        if (IsDead() || IsBeingTakenDown) return;
        if (!(this is ArmedEnemy) || !isActiveAndEnabled)
        {
            Die(false);
            return;
        }

        if (takedownKnifePrefab == null)
        {
            Debug.LogWarning($"{name}: Assign Takedown Knife Prefab to play the armed takedown.", this);
            Die(false);
            return;
        }

        GetTakedownContact(out Vector3 contact, out Vector3 outward);
        Die(false, DeathContext.Directional(contact, -outward, takedownDeathImpulse), true);
        if (animator != null && animator.isActiveAndEnabled)
        {
            previousKeepState = animator.keepAnimatorStateOnDisable;
            previousWriteDefaults = animator.writeDefaultValuesOnDisable;
            animator.keepAnimatorStateOnDisable = true;
            animator.writeDefaultValuesOnDisable = false;
            animator.enabled = false;
            heldAnimator = true;
        }
        takedownSequence = StartCoroutine(PlayArmedTakedown(contact, outward));
    }

    private void GetTakedownContact(out Vector3 contact, out Vector3 outward)
    {
        if (takedownContact != null)
        {
            contact = takedownContact.position;
            outward = takedownContact.forward;
            return;
        }

        outward = player != null
            ? Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up)
            : -transform.forward;
        outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : -transform.forward;
        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        if (capsule != null && capsule.enabled)
        {
            Bounds bounds = capsule.bounds;
            Vector3 back = bounds.center + Vector3.up * (bounds.extents.y * 0.42f);
            contact = capsule.ClosestPoint(back + outward * (bounds.extents.magnitude + 1f));
        }
        else
        {
            contact = transform.position + Vector3.up * (eyeHeight * 0.8f) + outward * 0.22f;
        }
    }

    private IEnumerator PlayArmedTakedown(Vector3 contact, Vector3 outward, bool legacy = true, Action onContact = null)
    {
        Vector3 inward = -outward;
        Vector3 up = Mathf.Abs(Vector3.Dot(inward, Vector3.up)) > 0.98f ? transform.right : Vector3.up;
        Quaternion rotation = Quaternion.LookRotation(inward, up) * Quaternion.Euler(knifeModelEuler);
        takedownKnife = Instantiate(takedownKnifePrefab, contact, rotation);
        float tipOffset = 0f;
        bool foundMesh = false;
        foreach (MeshFilter filter in takedownKnife.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds box = filter.sharedMesh.bounds;
            Transform part = filter.transform;
            Vector3 half = box.extents;
            float extent = Mathf.Abs(Vector3.Dot(part.TransformVector(Vector3.right * half.x), inward))
                         + Mathf.Abs(Vector3.Dot(part.TransformVector(Vector3.up * half.y), inward))
                         + Mathf.Abs(Vector3.Dot(part.TransformVector(Vector3.forward * half.z), inward));
            float front = Vector3.Dot(part.TransformPoint(box.center) - contact, inward) + extent;
            if (!foundMesh || front > tipOffset) tipOffset = front;
            foundMesh = true;
        }

        Vector3 atContact = contact + outward * tipOffset;
        Vector3 ready = atContact + outward * 0.28f;
        Vector3 embedded = atContact + inward * Mathf.Max(0.01f, knifeEmbedDepth);
        takedownKnife.transform.position = ready;
        yield return MoveTakedownKnife(ready, atContact, 0.1f);
        if (onContact != null) onContact();
        else EmitTakedownBlood(contact, outward, Mathf.CeilToInt(bloodDroplets / 3f));
        yield return MoveTakedownKnife(atContact, embedded, 0.06f);
        yield return new WaitForSeconds(Mathf.Max(0f, knifeHoldTime));

        float pullTime = Mathf.Max(0.02f, knifePullTime);
        float toSurface = Mathf.Max(0.01f, knifeEmbedDepth);
        float clearTime = pullTime * toSurface / (toSurface + 0.28f);
        yield return MoveTakedownKnife(embedded, atContact, clearTime);
        EmitTakedownBlood(contact, outward, bloodDroplets);
        yield return MoveTakedownKnife(atContact, ready, pullTime - clearTime);
        ClearTakedownKnife();
        if (legacy)
        {
            ReleaseTakedownPose();
            FinishDeathPresentation();
            takedownSequence = null;
        }
    }

    private IEnumerator MoveTakedownKnife(Vector3 from, Vector3 to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && takedownKnife != null)
        {
            yield return null;
            if (takedownKnife == null) yield break;
            elapsed += Time.deltaTime;
            takedownKnife.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
        }
    }

    private void ClearTakedownKnife()
    {
        if (takedownKnife == null) return;
        Destroy(takedownKnife);
        takedownKnife = null;
    }

    private void ReleaseTakedownPose()
    {
        if (!heldAnimator) return;
        heldAnimator = false;
        if (animator == null) return;
        animator.enabled = true;
        animator.keepAnimatorStateOnDisable = previousKeepState;
        animator.writeDefaultValuesOnDisable = previousWriteDefaults;
    }

    private void EmitTakedownBlood(Vector3 point, Vector3 outward, int count)
    {
        if (count <= 0) return;
        if (takedownBlood == null) CreateTakedownBlood();
        if (!takedownBlood.isPlaying) takedownBlood.Play();
        for (int i = 0; i < count; i++)
        {
            Vector3 direction = (outward + Vector3.up * 0.35f + UnityEngine.Random.insideUnitSphere * 0.8f).normalized;
            var drop = new ParticleSystem.EmitParams
            {
                position = point + outward * 0.012f,
                velocity = direction * UnityEngine.Random.Range(0.7f, 2.1f),
                startLifetime = UnityEngine.Random.Range(0.16f, 0.42f),
                startSize = UnityEngine.Random.Range(0.012f, 0.036f),
                rotation3D = Quaternion.FromToRotation(Vector3.up, direction).eulerAngles
            };
            takedownBlood.Emit(drop, 1);
        }
    }

    private void CreateTakedownBlood()
    {
        var effect = new GameObject("Takedown blood droplets");
        effect.layer = gameObject.layer;
        effect.transform.SetParent(transform, false);
        takedownBlood = effect.AddComponent<ParticleSystem>();
        takedownBlood.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = takedownBlood.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.5f;
        main.maxParticles = 64;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.gravityModifier = 0.8f;
        var emission = takedownBlood.emission;
        emission.enabled = false;
        var shape = takedownBlood.shape;
        shape.enabled = false;
        var shrink = takedownBlood.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        dropletMesh = new Mesh { name = "Takedown droplet" };
        dropletMesh.vertices = new[] { Vector3.up * 0.7f, Vector3.down * 0.55f,
            Vector3.left * 0.32f, Vector3.forward * 0.32f, Vector3.right * 0.32f, Vector3.back * 0.32f };
        dropletMesh.triangles = new[] { 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 2,
            1, 3, 2, 1, 4, 3, 1, 5, 4, 1, 2, 5 };
        dropletMesh.RecalculateNormals();
        dropletMesh.RecalculateBounds();
        var renderer = effect.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = dropletMesh;
        renderer.alignment = ParticleSystemRenderSpace.World;
        var pipeline = GraphicsSettings.currentRenderPipeline;
        renderer.sharedMaterial = pipeline != null && pipeline.defaultMaterial != null
            ? pipeline.defaultMaterial : Resources.GetBuiltinResource<Material>("Default-Material.mat");
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", bloodColor);
        tint.SetColor("_Color", bloodColor);
        renderer.SetPropertyBlock(tint);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private void OnDestroy()
    {
        if (dropletMesh != null) Destroy(dropletMesh);
    }

    public void GrenadeDeath()
    {
        if (!IsBeingTakenDown) Die(true, DeathContext.Natural(transform.position));
    }

    public void GrenadeDeath(Vector3 explosionCenter, float impulse, float radius)
    {
        if (!IsBeingTakenDown) Die(true, DeathContext.Explosion(explosionCenter, impulse, radius));
    }

    private void Die(bool grenadeDeath) => Die(grenadeDeath, DeathContext.Natural(transform.position));

    private void Die(bool grenadeDeath, DeathContext context, bool deferPresentation = false)
    {
        if (IsDead()) return;
        health = 0f;
        StopShockVfx();
        ClearChemicalExposure();
        CombatCoordinator.Unregister(this);
        ClearWaitingMovement();
        CurrentState = Enemystate.Dead;
        ClearCombatIdle();
        ClearPendingLegacyAttack();
        attackInProgress = false;
        StopAllCoroutines();
        vignetteCoroutine = null;
        RestoreVignette();
        StopAgent();
        ReleaseAttackFacing();
        if (NavMeshAgent != null) NavMeshAgent.enabled = false;
        HideAlertVisual();
        OnDeathStarted();
        pendingDeath = context;
        deathPresentationPending = true;
        pendingGrenadeAnimation = grenadeDeath;
        if (!deferPresentation) FinishDeathPresentation();
    }

    private bool pendingGrenadeAnimation;

    private void FinishDeathPresentation()
    {
        if (!deathPresentationPending) return;
        deathPresentationPending = false;
        if (ragdoll != null && ragdoll.Activate(pendingDeath, animator)) return;
        SetAnimatorBool(IsIdleHash, false);
        SetAnimatorBool(IsWalkingHash, false);
        SetAnimatorBool(IsChasingHash, false);
        SetAnimatorBool(IsProcessingHash, false);
        SetAnimatorBool(pendingGrenadeAnimation ? GrenadeDeathHash : IsDeadHash, true);
    }

    public bool IsDead()
    {
        return CurrentState == Enemystate.Dead;
    }

    public bool IsInvestigating()
    {
        return CurrentState == Enemystate.Processing || CurrentState == Enemystate.Investigating || CurrentState == Enemystate.Searching;
    }

    public virtual void patrolling()
    {
        UpdatePatrol();
    }

    public virtual void GoTonextpatrolpoint()
    {
        if (IsDead() || IsBeingTakenDown || !AgentReady() || patrolpoints == null || patrolpoints.Length == 0)
            return;

        for (int i = 0; i < patrolpoints.Length; i++)
        {
            int index = currentpatrol_index % patrolpoints.Length;
            currentpatrol_index = (index + 1) % patrolpoints.Length;
            if (patrolpoints[index] != null)
            {
                is_Waiting = false;
                NavMeshAgent.speed = patrolSpeed;
                NavMeshAgent.stoppingDistance = stopatdistance;
                RequestDestination(patrolpoints[index].position, true);
                return;
            }
        }
    }

    public virtual IEnumerator waitatpoints()
    {
        is_Waiting = true;
        StopAgent();
        yield return new WaitForSeconds(waittime);
        if (!IsDead() && !IsBeingTakenDown && CurrentState == Enemystate.Patrolling)
            GoTonextpatrolpoint();
    }

    public virtual bool CanseePlayer()
    {
        if (player == null || IsDead() || IsInsideSmoke)
            return false;

        Vector3 origin = SmokeEyePosition;
        Vector3 target = player.position + Vector3.up * playerTargetHeight;
        if (SmokeGrenade.BlocksVision(origin, target))
        {
            if (debugSight) Debug.DrawLine(origin, target, Color.gray);
            return false;
        }
        Vector3 direction = target - origin;
        float distance = direction.magnitude;
        if (distance <= 0.001f || distance > detectradius)
            return false;

        float allowedFov = targetAlerted ? alertedFovAngle : fovAngle;
        if (targetAlerted && distance <= closeAwarenessRadius)
            allowedFov = 360f;

        if (allowedFov < 359.9f && Vector3.Angle(transform.forward, direction) > allowedFov * 0.5f)
            return false;

        if (Physics.Raycast(origin, direction.normalized, out RaycastHit hit, distance, ObstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform != player && !hit.transform.IsChildOf(player))
            {
                if (debugSight)
                    Debug.DrawLine(origin, hit.point, Color.red);
                return false;
            }
        }

        if (debugSight)
            Debug.DrawLine(origin, target, Color.green);

        return true;
    }

    public void ReceiveAllyAlert(Vector3 reportedPosition)
    {
        if (IsDead() || IsBeingTakenDown || IsInsideSmoke || CurrentState == Enemystate.Attack || CurrentState == Enemystate.Following || CurrentState == Enemystate.HitReact)
            return;

        investigatingScent = false;
        investigatedScent = null;
        RememberPosition(reportedPosition);
        targetAlerted = true;
        ChangeState(Enemystate.Investigating);
    }

    private void AlertAllies()
    {
        if (!alertNearbyEnemies || !hasKnownPosition || Time.time - lastAllyAlertTime < allyAlertCooldown)
            return;

        lastAllyAlertTime = Time.time;
        Collider[] nearby = Physics.OverlapSphere(transform.position, allyAlertRadius);
        HashSet<EnemyAI> contacted = new HashSet<EnemyAI>();

        foreach (Collider collider in nearby)
        {
            EnemyAI ally = collider.GetComponentInParent<EnemyAI>();
            if (ally == null || ally == this || !contacted.Add(ally))
                continue;

            ally.ReceiveAllyAlert(lastKnownPosition);
        }
    }

    private void HearNoise(NoiseEvent noise)
    {
        if (!isActiveAndEnabled || IsDead() || IsBeingTakenDown || IsInsideSmoke)
            return;

        if ((noise.position - transform.position).sqrMagnitude > noise.radius * noise.radius)
            return;

        if (CurrentState == Enemystate.Attack || CurrentState == Enemystate.HitReact)
            return;

        if (targetVisible)
            return;

        investigatingScent = false;
        investigatedScent = null;
        RememberPosition(noise.position);
        targetAlerted = true;

        if (CurrentState == Enemystate.Following || CurrentState == Enemystate.Processing)
            return;

        if (CurrentState == Enemystate.Investigating)
        {
            RequestDestination(lastKnownPosition);
            return;
        }

        ChangeState(Enemystate.Investigating);
    }

    protected virtual void ChangeState(Enemystate nextState)
    {
        if (IsDead() || IsBeingTakenDown) return;
        if (IsInsideSmoke && nextState != Enemystate.HitReact && nextState != Enemystate.Dead)
            nextState = Enemystate.Searching;
        if (CurrentState == nextState) return;

        if (CurrentState == Enemystate.Attack)
        {
            ClearPendingLegacyAttack();
            ReleaseAttackFacing();
            attackInProgress = false;
        }

        if (nextState != Enemystate.Attack &&
            (nextState != Enemystate.Following || CurrentState == Enemystate.Attack))
            ReleaseAttackToken();
        ClearWaitingMovement();
        hasChaseSample = false;
        Enemystate previousState = CurrentState;
        CurrentState = nextState;
        if (nextState == Enemystate.Following || nextState == Enemystate.Attack || nextState == Enemystate.HitReact)
            IsInCombat = true;
        else if (nextState == Enemystate.Patrolling)
            IsInCombat = false;
        if (nextState == Enemystate.Patrolling || nextState == Enemystate.Processing ||
            nextState == Enemystate.Following || nextState == Enemystate.Attack)
        {
            investigatingScent = false;
            investigatedScent = null;
        }
        if (logStateChanges)
            Debug.Log($"{name}: {previousState} -> {nextState}", this);

        switch (nextState)
        {
            case Enemystate.Patrolling:
                if (AgentReady())
                    NavMeshAgent.speed = patrolSpeed;
                break;

            case Enemystate.Processing:
                processingProgress = 0f;
                StopAgent();
                break;

            case Enemystate.Following:
                hasDestination = false;
                if (AgentReady())
                {
                    NavMeshAgent.speed = chaseSpeed;
                    NavMeshAgent.stoppingDistance = Mathf.Max(0.05f, AttackRadius * 0.75f);
                    if (ShouldHoldMeleeRecovery())
                        HoldMeleeRecoveryPosition();
                    else
                        NavMeshAgent.isStopped = false;
                }
                break;

            case Enemystate.Attack:
                StopAgent();
                nextAttackTime = Mathf.Max(nextAttackTime, Time.time);
                break;

            case Enemystate.Investigating:
                investigateElapsed = 0f;
                if ((hasKnownPosition || investigatingScent) && AgentReady())
                {
                    NavMeshAgent.speed = patrolSpeed * 1.3f;
                    NavMeshAgent.stoppingDistance = 0.4f;
                    RequestDestination(investigatingScent ? scentInvestigationPosition : lastKnownPosition, true);
                }
                break;

            case Enemystate.Searching:
                searchElapsed = 0f;
                searchPointsVisited = 0;
                searchingForPoint = false;
                searchPauseRemaining = investigateTime;
                searchLookDirection = transform.forward;
                StopAgent();
                break;

            case Enemystate.Returning:
                returnElapsed = 0f;
                if (AgentReady() && patrolpoints != null && patrolpoints.Length > 0)
                {
                    returnPatrolIndex = FindNearestPatrolPoint();
                    if (patrolpoints[returnPatrolIndex] != null)
                    {
                        NavMeshAgent.speed = patrolSpeed;
                        NavMeshAgent.stoppingDistance = stopatdistance;
                        RequestDestination(patrolpoints[returnPatrolIndex].position, true);
                    }
                }
                break;

            case Enemystate.HitReact:
                StopAgent();
                break;
        }

        OnStateChanged(previousState, nextState);
    }

    protected virtual void OnStateChanged(Enemystate previousState, Enemystate nextState)
    {
    }

    private bool TryChooseSearchPoint(out Vector3 result)
    {
        result = transform.position;
        if (!AgentReady() || (!hasKnownPosition && !investigatingScent))
            return false;

        NavMeshPath path = new NavMeshPath();
        bool inSmoke = IsInsideSmoke;
        Vector3 center = inSmoke ? smokeSearchCenter : investigatingScent ? scentSourcePosition : lastKnownPosition;
        float radius = inSmoke ? smokeSearchRadius : searchRadius;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
            Vector3 candidate = center + new Vector3(offset.x, 0f, offset.y);
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMeshAgent.areaMask))
                continue;

            if (ToxicAt(hit.position)) continue;

            if (investigatingScent && investigatedScent != null && investigatedScent.scentType == ScentEmitter.ScentType.Smoke)
            {
                Vector3 fromSource = Vector3.ProjectOnPlane(hit.position - scentSourcePosition, Vector3.up);
                if (fromSource.magnitude < smokeInspectionDistance - 0.35f)
                    continue;
            }

            if (NavMeshAgent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete && !SearchPathCrossesToxic(path))
            {
                result = hit.position;
                return true;
            }
        }

        return false;
    }

    private bool SearchPathCrossesToxic(NavMeshPath path)
    {
        Vector3 previous = transform.position;
        Vector3 eyeOffset = SmokeEyePosition - transform.position;
        Vector3 torsoOffset = Vector3.up * (eyeHeight * 0.5f);
        foreach (Vector3 corner in path.corners)
        {
            if (SmokeGrenade.ToxicIntersectsSegment(previous + eyeOffset, corner + eyeOffset) ||
                SmokeGrenade.ToxicIntersectsSegment(previous + torsoOffset, corner + torsoOffset)) return true;
            previous = corner;
        }
        return false;
    }

    private int FindNearestPatrolPoint()
    {
        int result = 0;
        float nearest = float.PositiveInfinity;

        for (int i = 0; i < patrolpoints.Length; i++)
        {
            if (patrolpoints[i] == null)
                continue;

            float sqrDistance = (patrolpoints[i].position - transform.position).sqrMagnitude;
            if (sqrDistance < nearest)
            {
                nearest = sqrDistance;
                result = i;
            }
        }

        return result;
    }

    private bool RequestDestination(Vector3 target, bool force = false)
    {
        if (!AgentReady())
            return false;

        if (!force && hasDestination && NavMeshAgent.hasPath && (target - destination).sqrMagnitude < destinationChangeThreshold * destinationChangeThreshold)
            return true;

        if (!force && hasDestination && Time.time < nextDestinationRefresh)
            return true;

        if (force)
            hasDestination = false;

        nextDestinationRefresh = Time.time + destinationRefreshInterval;
        if (!NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, NavMeshAgent.areaMask))
            return false;

        NavMeshAgent.isStopped = false;
        bool accepted = NavMeshAgent.SetDestination(hit.position);
        if (accepted)
        {
            destination = hit.position;
            hasDestination = true;
        }
        return accepted;
    }

    private bool ReachedDestination(float tolerance)
    {
        if (!AgentReady() || NavMeshAgent.pathPending || !hasDestination)
            return false;

        float allowedDistance = Mathf.Max(tolerance, NavMeshAgent.stoppingDistance);
        if (NavMeshAgent.hasPath && !float.IsInfinity(NavMeshAgent.remainingDistance))
            return NavMeshAgent.remainingDistance <= allowedDistance;

        return Vector3.Distance(transform.position, destination) <= allowedDistance;
    }

    private bool PathIsUnreachable()
    {
        return AgentReady() && !NavMeshAgent.pathPending && NavMeshAgent.hasPath && NavMeshAgent.pathStatus != NavMeshPathStatus.PathComplete;
    }

    protected bool AgentReady()
    {
        return NavMeshAgent != null && NavMeshAgent.isActiveAndEnabled && NavMeshAgent.isOnNavMesh;
    }

    protected void StopAgent()
    {
        if (AgentReady())
            NavMeshAgent.isStopped = true;
    }

    private void RememberPosition(Vector3 position)
    {
        lastKnownPosition = position;
        hasKnownPosition = true;
    }

    protected void FacePosition(Vector3 point)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f)
            return;

        Quaternion facing = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
    }

    private void CacheAnimatorParameters()
    {
        animatorParameters.Clear();
        usesMeleeTree = false;
        usesMoveSpeed = false;
        usesCombatIdle = false;
        usesTraditionalMelee = false;
        usesSearchingAnimation = false;
        usesSuffocationAnimation = false;
        usesChemicalMoveSpeed = false;
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        bool hasLegacyAttackTrigger = false;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            animatorParameters.Add(parameter.nameHash);
            if (parameter.nameHash == SearchingHash && parameter.type == AnimatorControllerParameterType.Bool)
                usesSearchingAnimation = animator.HasState(0, SearchingStateHash);
            if (parameter.nameHash == SuffocatingHash && parameter.type == AnimatorControllerParameterType.Bool)
                usesSuffocationAnimation = animator.HasState(0, SuffocationStateHash);
            if (parameter.nameHash == ChemicalMoveSpeedHash && parameter.type == AnimatorControllerParameterType.Float)
                usesChemicalMoveSpeed = true;
            if (parameter.nameHash == IsAttackingHash && parameter.type == AnimatorControllerParameterType.Trigger)
                hasLegacyAttackTrigger = true;
            if (parameter.nameHash == CombatIdleHash && parameter.type == AnimatorControllerParameterType.Bool)
                usesCombatIdle = animator.HasState(0, CombatIdleStateHash);
            if (parameter.nameHash == MoveSpeedHash && parameter.type == AnimatorControllerParameterType.Float)
                usesMoveSpeed = true;
            if (parameter.nameHash == AttackBlendHash && parameter.type == AnimatorControllerParameterType.Float)
                usesMeleeTree = animator.HasState(0, MeleeStateHash);
        }
        usesTraditionalMelee = UsesMeleeCoordination && !usesMeleeTree && usesCombatIdle &&
            hasLegacyAttackTrigger && animator.HasState(0, LegacyMeleeStateHash);
        // Contact timing must advance even when the player looks away during a swing.
        if (usesMeleeTree || usesTraditionalMelee)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    protected void SetAnimatorBool(int hash, bool value)
    {
        if (animator != null && animatorParameters.Contains(hash))
            animator.SetBool(hash, value);
    }

    protected void SetAnimatorInt(int hash, int value)
    {
        if (animator != null && animatorParameters.Contains(hash))
            animator.SetInteger(hash, value);
    }

    protected void SetAnimatorTrigger(int hash)
    {
        if (animator != null && animatorParameters.Contains(hash))
            animator.SetTrigger(hash);
    }

    protected void SetAnimatorFloat(int hash, float value, float dampTime)
    {
        if (animator != null && animatorParameters.Contains(hash))
            animator.SetFloat(hash, value, dampTime, Time.deltaTime);
    }

    protected virtual void UpdateAnimatorState()
    {
        Enemystate current = CurrentState;
        bool patrolMoving = current == Enemystate.Patrolling && !is_Waiting &&
            patrolpoints != null && patrolpoints.Length > 0 && AgentReady() && !NavMeshAgent.isStopped &&
            NavMeshAgent.velocity.sqrMagnitude > 0.0025f;
        bool walking = patrolMoving || current == Enemystate.Investigating || current == Enemystate.Searching || current == Enemystate.Returning;
        bool waitingIdle = current == Enemystate.Following && waitingForToken &&
            (!AgentReady() || NavMeshAgent.isStopped || NavMeshAgent.velocity.sqrMagnitude < 0.04f);
        bool chasing = current == Enemystate.Following && !waitingForToken;
        walking |= current == Enemystate.Following && waitingForToken && !waitingIdle;
        bool processing = current == Enemystate.Processing;
        bool idle = waitingIdle || (current == Enemystate.Patrolling && !patrolMoving) || (current == Enemystate.Attack && !attackInProgress) || current == Enemystate.HitReact || (current == Enemystate.Searching && !searchingForPoint);

        bool stationary = AgentReady() &&
            (NavMeshAgent.isStopped || NavMeshAgent.velocity.sqrMagnitude < 0.04f);
        bool nearCombat = usesCombatIdle && UsesMeleeCoordination && current == Enemystate.Following &&
            InMeleeRange(AttackRadius + Mathf.Max(0f, attackExitBuffer));
        bool recovering = ShouldHoldMeleeRecovery();
        bool combatIdle = usesCombatIdle && UsesMeleeCoordination && targetVisible &&
            !IsBeingTakenDown && !IsDead() && !attackInProgress &&
            (recovering || (stationary &&
            (waitingIdle || nearCombat || current == Enemystate.Attack)));

        bool suffocation = usesSuffocationAnimation && IsSuffocating && !IsDead() && !IsBeingTakenDown;
        bool searchAnimation = usesSearchingAnimation && current == Enemystate.Searching && !suffocation;
        bool specialAnimation = suffocation || searchAnimation;
        if (usesSearchingAnimation) SetAnimatorBool(SearchingHash, searchAnimation);
        if (usesSuffocationAnimation) SetAnimatorBool(SuffocatingHash, suffocation);
        if (usesChemicalMoveSpeed) SetAnimatorFloat(ChemicalMoveSpeedHash, 0f, 0.12f);
        if (usesCombatIdle)
            SetAnimatorBool(CombatIdleHash, combatIdle && !specialAnimation);
        if (usesMoveSpeed)
            SetAnimatorFloat(MoveSpeedHash, AgentReady() ? NavMeshAgent.velocity.magnitude : 0f, 0.12f);
        SetAnimatorBool(IsIdleHash, idle && !combatIdle && !specialAnimation);
        SetAnimatorBool(IsWalkingHash, walking && !combatIdle && !specialAnimation && !(current == Enemystate.Searching && !searchingForPoint));
        SetAnimatorBool(IsChasingHash, chasing && !combatIdle && !specialAnimation);
        SetAnimatorBool(IsProcessingHash, processing && !specialAnimation);
    }

    private void ClearCombatIdle()
    {
        if (usesCombatIdle)
            SetAnimatorBool(CombatIdleHash, false);
    }

    public virtual void IdleAnimation()
    {
        ClearCombatIdle();
        SetAnimatorBool(IsIdleHash, true);
    }

    private IEnumerator VignettePulse()
    {
        float duration = Mathf.Max(0.05f, hitVignetteDuration);
        float elapsed = 0f;

        while (elapsed < duration && attackVignette != null)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            attackVignette.color.value = Color.Lerp(originalVignetteColor, Color.red, Mathf.Sin(progress * Mathf.PI));
            attackVignette.intensity.value = Mathf.Lerp(originalVignetteIntensity, MaxIntensity, Mathf.Sin(progress * Mathf.PI));
            yield return null;
        }

        RestoreVignette();
        vignetteCoroutine = null;
    }

    private void RestoreVignette()
    {
        if (attackVignette == null)
            return;

        attackVignette.intensity.value = originalVignetteIntensity;
        attackVignette.color.value = originalVignetteColor;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = enemyrad != null ? enemyrad.position : transform.position + Vector3.up * eyeHeight;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(origin, detectradius);

        Vector3 left = Quaternion.Euler(0f, -fovAngle * 0.5f, 0f) * transform.forward;
        Vector3 right = Quaternion.Euler(0f, fovAngle * 0.5f, 0f) * transform.forward;
        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(origin, left * detectradius);
        Gizmos.DrawRay(origin, right * detectradius);

        if (hasKnownPosition)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(lastKnownPosition, 0.4f);
        }

        if (investigatingScent)
        {
            Gizmos.color = new Color(1f, 0.65f, 0.2f);
            Gizmos.DrawWireSphere(scentSourcePosition, 0.5f);
            Gizmos.DrawLine(transform.position, scentInvestigationPosition);
        }

        if (Handenemy != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(Handenemy.position, attackHitRadius);
            if (Application.isPlaying && usesMeleeTree)
            {
                Vector3 start = transform.position;
                start.y = Handenemy.position.y;
                Vector3 end = start + transform.forward * Mathf.Max(0f, AttackRadius - attackHitRadius);
                Gizmos.DrawLine(start, end);
                Gizmos.DrawWireSphere(end, attackHitRadius);
            }
        }
    }
}

public interface IEnemyMeleeDamageable
{
    void ReceiveEnemyMeleeDamage(float damage, Vector3 hitPoint);
}