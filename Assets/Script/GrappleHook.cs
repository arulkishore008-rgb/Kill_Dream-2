using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Rigidbody))]
public class GrappleHook : MonoBehaviour
{
    [Header("References")]
    public Transform camHolder;
    public Transform GunTip;
    public LineRenderer lr;
    public LayerMask Wall_Layer;
    public fpsmovement playerMovement;
    [SerializeField] private Transform leftHandHookOrigin;

    [Header("Settings")]
    public float maxChargeTime = 2f;
    public float maxGrappleDistance = 50f;
    public float flySpeed = 30f;
    public float arcHeight = 2f;
    public float maxArrivalDistance = 1.5f;
    public float MaxFOV = 8f;
    [SerializeField] private KeyCode grappleKey = KeyCode.Q;

    [Header("Grapple Energy")]
    [Min(0.01f)] public float maxGrappleEnergy = 100f;
    [Min(0.01f)] public float energyDrainRate = 30f;
    [Min(0f)] public float energyRechargeRate = 15f;
    [Min(0f)] public float rechargeDelay = 1.5f;
    [Min(0f)] public float minGrappleEnergy = 20f;
    [SerializeField] private float currentGrappleEnergy;
    public float CurrentGrappleEnergy => currentGrappleEnergy;

    [Header("Grapple UI")]
    [SerializeField] private Slider grappleBar;
    [SerializeField] private Image barFill;
    [Min(0.1f)][SerializeField] private float barLerpSpeed = 10f;
    [SerializeField] private Color readyColor = new Color(0.34f, 0.78f, 0.85f);
    [SerializeField] private Color lowColor = new Color(0.91f, 0.69f, 0.31f);
    [SerializeField] private Color emptyColor = new Color(0.89f, 0.26f, 0.25f);

    [Header("Throw Animation")]
    [SerializeField] private bool useThrowAnimation = false;
    [SerializeField] private Animator grappleAnimator;
    [SerializeField] private string throwTrigger = "GrappleThrow";
    [Min(0.1f)][SerializeField] private float throwEventTimeout = 2f;
    [SerializeField] private bool launchIfEventMissing = true;
    [Min(0.05f)][SerializeField] private float animationLaunchFallbackDelay = 0.35f;

    [SerializeField] private bool logGrappleChecks = true;

    public bool IsGrappling { get; private set; }
    public float flyProgress { get; private set; }
    public float flyDuration { get; private set; }

    private Rigidbody rb;
    private Wallrunning wallrunning;
    private float chargeTime;
    private bool charging;
    private bool awaitingThrow;
    private float throwTimer;
    private float rechargeTimer;
    private float activeGrappleCost;
    private Vector3 pendingHitPoint;
    private Vector3 ropeAnchor;
    private Vector3 grappleTarget;
    private Vector3 startPosition;
    private bool oldGravity;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        wallrunning = GetComponent<Wallrunning>();
        if (playerMovement == null) playerMovement = GetComponent<fpsmovement>();
        if (camHolder == null && playerMovement != null) camHolder = playerMovement.camHolder;
        if (grappleAnimator == null && playerMovement != null) grappleAnimator = playerMovement.anim;
        if (lr != null)
        {
            lr.enabled = false;
            lr.positionCount = 2;
            lr.useWorldSpace = true;
        }

        currentGrappleEnergy = Mathf.Max(0f, maxGrappleEnergy);
        if (grappleBar != null)
        {
            grappleBar.minValue = 0f;
            grappleBar.maxValue = Mathf.Max(0.01f, maxGrappleEnergy);
            grappleBar.wholeNumbers = false;
            grappleBar.interactable = false;
            grappleBar.SetValueWithoutNotify(currentGrappleEnergy);
        }
        UpdateGrappleBar(0f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        UpdateEnergy(dt);

        if (awaitingThrow)
        {
            if (playerMovement == null || !playerMovement.isActiveAndEnabled || playerMovement.CurrentHealth <= 0f ||
                playerMovement.IsTakedownLocked || playerMovement.IsInventoryOpen || rb.isKinematic)
            {
                CancelPendingThrow();
                Report("Pending grapple cancelled: player state changed.");
            }
            else
            {
                throwTimer -= dt;
                if (throwTimer <= 0f)
                {
                    if (launchIfEventMissing)
                    {
                        Report("No animation event received in time; attempting timed fallback launch.");
                        LaunchPendingGrapple();
                    }
                    else
                    {
                        CancelPendingThrow();
                        Debug.LogWarning("Grapple throw timed out. Check the OnGrappleThrow Animation Event and its receiver.", this);
                    }
                }
            }
        }

        if (!IsGrappling && !awaitingThrow)
        {
            if (Input.GetKeyDown(grappleKey))
            {
                charging = currentGrappleEnergy >= minGrappleEnergy;
                chargeTime = 0f;
                if (!charging) Report("Not enough energy to charge.");
            }

            if (charging && Input.GetKey(grappleKey))
                chargeTime = Mathf.Min(maxChargeTime, chargeTime + dt);

            if (charging && Input.GetKeyUp(grappleKey))
            {
                charging = false;
                if (chargeTime >= 0.1f) BeginThrow();
                else Report("Hold the grapple key for at least 0.1 seconds.");
            }
        }

        UpdateGrappleBar(dt);
    }

    private void UpdateEnergy(float dt)
    {
        currentGrappleEnergy = Mathf.Clamp(currentGrappleEnergy, 0f, Mathf.Max(0f, maxGrappleEnergy));
        if (IsGrappling || awaitingThrow) return;

        float rechargeTime = Mathf.Max(0f, dt - rechargeTimer);
        rechargeTimer = Mathf.Max(0f, rechargeTimer - dt);
        currentGrappleEnergy = Mathf.Clamp(currentGrappleEnergy + energyRechargeRate * rechargeTime,
            0f, Mathf.Max(0f, maxGrappleEnergy));
    }

    private void UpdateGrappleBar(float dt)
    {
        if (grappleBar != null)
        {
            grappleBar.maxValue = Mathf.Max(0.01f, maxGrappleEnergy);
            float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, barLerpSpeed) * dt);
            float nextValue = Mathf.Lerp(grappleBar.value, currentGrappleEnergy, blend);
            if (Mathf.Abs(nextValue - currentGrappleEnergy) < 0.01f)
                nextValue = currentGrappleEnergy;
            grappleBar.SetValueWithoutNotify(nextValue);
        }

        if (barFill != null)
        {
            float fraction = maxGrappleEnergy > 0f ? currentGrappleEnergy / maxGrappleEnergy : 0f;
            barFill.color = fraction < 0.2f ? emptyColor : fraction < 0.4f ? lowColor : readyColor;
        }
    }

    private bool TryCalculateTravel(Vector3 anchor, out Vector3 destination, out float duration, out float cost)
    {
        destination = rb.position;
        duration = 0f;
        cost = 0f;
        if (camHolder == null || flySpeed <= 0f || maxGrappleEnergy <= 0f) return false;

        Vector3 aimOrigin = playerMovement != null && playerMovement.Camera != null ? playerMovement.Camera.transform.position : camHolder.position;
        Vector3 direction = anchor - aimOrigin;
        float distance = direction.magnitude;
        if (distance > maxGrappleDistance || distance <= Mathf.Max(0.01f, maxArrivalDistance)) return false;

        destination = anchor - direction.normalized * Mathf.Max(0f, maxArrivalDistance);
        duration = Mathf.Max(0.05f, Vector3.Distance(rb.position, destination) / flySpeed);
        cost = duration * Mathf.Max(0.01f, energyDrainRate);
        return currentGrappleEnergy >= Mathf.Max(minGrappleEnergy, cost);
    }

    private void Report(string message)
    {
        if (logGrappleChecks) Debug.Log("[Grapple] " + message, this);
    }

    private bool HasThrowTrigger()
    {
        if (grappleAnimator == null || !grappleAnimator.isActiveAndEnabled || grappleAnimator.runtimeAnimatorController == null)
            return false;
        foreach (AnimatorControllerParameter parameter in grappleAnimator.parameters)
            if (parameter.name == throwTrigger && parameter.type == AnimatorControllerParameterType.Trigger) return true;
        return false;
    }

    private void BeginThrow()
    {
        if (playerMovement == null || !playerMovement.isActiveAndEnabled || playerMovement.CurrentHealth <= 0f || playerMovement.IsTakedownLocked || playerMovement.IsInventoryOpen)
        { Report("Player movement unavailable, inventory open or takedown active."); return; }
        if (camHolder == null) camHolder = playerMovement.camHolder;
        if (camHolder == null)
        { Report("Assign Cam Holder."); return; }
        if (rb.isKinematic || flySpeed <= 0f || maxGrappleEnergy <= 0f || maxGrappleDistance <= 0f)
        { Report("Check Rigidbody (must be dynamic), Fly Speed, energy and range."); return; }
        Transform aim = playerMovement.Camera != null ? playerMovement.Camera.transform : camHolder;
        if (!Physics.Raycast(aim.position, aim.forward, out RaycastHit hit,
                maxGrappleDistance, Wall_Layer, QueryTriggerInteraction.Ignore))
        { Report("No valid grapple surface hit. Check Wall Layer and range."); return; }
        if (!TryCalculateTravel(hit.point, out _, out _, out _))
        { Report("Target too close, out of range or insufficient travel energy."); return; }

        if (useThrowAnimation && grappleAnimator == null) grappleAnimator = playerMovement.anim;
        bool canAnimate = useThrowAnimation && HasThrowTrigger();
        if (useThrowAnimation && !canAnimate && !launchIfEventMissing)
        {
            Report("Animator missing or Throw Trigger is not a valid Trigger parameter.");
            return;
        }

        pendingHitPoint = hit.point;
        awaitingThrow = true;
        throwTimer = launchIfEventMissing
            ? Mathf.Min(Mathf.Max(0.05f, animationLaunchFallbackDelay), Mathf.Max(0.1f, throwEventTimeout))
            : Mathf.Max(0.1f, throwEventTimeout);
        if (!canAnimate)
        {
            if (useThrowAnimation) Report("Animator or trigger unavailable; attempting immediate fallback launch.");
            LaunchPendingGrapple();
            return;
        }
        grappleAnimator.ResetTrigger(throwTrigger);
        grappleAnimator.SetTrigger(throwTrigger);
        Report($"Trigger '{throwTrigger}' sent to Animator '{grappleAnimator.name}' using controller '{grappleAnimator.runtimeAnimatorController.name}'. Waiting up to {throwTimer:F2}s for OnGrappleThrow.");
    }

    public void OnGrappleThrow()
    {
        if (!isActiveAndEnabled || !awaitingThrow || IsGrappling) return;
        Report("OnGrappleThrow animation event received.");
        LaunchPendingGrapple();
    }

    private void LaunchPendingGrapple()
    {
        if (!isActiveAndEnabled || !awaitingThrow || IsGrappling) return;
        awaitingThrow = false;
        throwTimer = 0f;
        if (playerMovement == null || !playerMovement.isActiveAndEnabled || playerMovement.CurrentHealth <= 0f || playerMovement.IsTakedownLocked || playerMovement.IsInventoryOpen || rb.isKinematic)
        { Report("Player state prevented grapple launch."); return; }
        if (!TryCalculateTravel(pendingHitPoint, out Vector3 destination, out float duration, out float cost))
        { Report("Target or energy changed before launch."); return; }

        Vector3 aimOrigin = playerMovement.Camera != null ? playerMovement.Camera.transform.position : camHolder.position;
        Vector3 toAnchor = pendingHitPoint - aimOrigin;
        if (Physics.Raycast(aimOrigin, toAnchor.normalized, out RaycastHit obstruction,
                toAnchor.magnitude, Wall_Layer, QueryTriggerInteraction.Ignore) &&
            Vector3.Distance(obstruction.point, pendingHitPoint) > 0.1f)
        { Report("Grapple target became obstructed."); return; }

        if (wallrunning != null) wallrunning.CancelWallrun();
        startPosition = rb.position;
        ropeAnchor = pendingHitPoint;
        grappleTarget = destination;
        flyDuration = duration;
        activeGrappleCost = cost;
        flyProgress = 0f;
        oldGravity = rb.useGravity;
        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;
        IsGrappling = true;
        Report("Grapple launched.");
        if (playerMovement != null) playerMovement.SetGrappleMovementLocked(true);
        if (lr != null)
        {
            lr.SetPosition(0, GetHookOrigin());
            lr.SetPosition(1, ropeAnchor);
            lr.enabled = true;
        }
    }

    private Vector3 GetHookOrigin()
    {
        if (leftHandHookOrigin != null) return leftHandHookOrigin.position;
        return GunTip != null ? GunTip.position : transform.position;
    }

    private void FixedUpdate()
    {
        if (!IsGrappling) return;
        float previousProgress = flyProgress;
        float duration = Mathf.Max(0.05f, flyDuration);
        flyProgress = Mathf.Clamp01(flyProgress + Time.fixedDeltaTime / duration);
        currentGrappleEnergy = Mathf.Clamp(currentGrappleEnergy - activeGrappleCost * (flyProgress - previousProgress),
            0f, Mathf.Max(0f, maxGrappleEnergy));
        float t = flyProgress;
        Vector3 destination = Vector3.Lerp(startPosition, grappleTarget, t);
        destination.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
        rb.MovePosition(destination);
        if (t >= 1f) StopGrapple();
    }

    private void LateUpdate()
    {
        if (IsGrappling && lr != null && lr.enabled)
        {
            lr.SetPosition(0, GetHookOrigin());
            lr.SetPosition(1, ropeAnchor);
        }
    }

    private void StopGrapple()
    {
        if (!IsGrappling) return;
        EndGrapple();
        if (playerMovement != null)
            playerMovement.AddFovKick(MaxFOV * Mathf.Clamp01(chargeTime / Mathf.Max(0.01f, maxChargeTime)));
    }

    private void EndGrapple()
    {
        IsGrappling = false;
        rechargeTimer = Mathf.Max(0f, rechargeDelay);
        if (rb != null)
        {
            rb.useGravity = oldGravity;
            rb.linearVelocity = Vector3.zero;
        }
        if (lr != null) lr.enabled = false;
        if (playerMovement != null) playerMovement.SetGrappleMovementLocked(false);
        if (useThrowAnimation && HasThrowTrigger()) grappleAnimator.ResetTrigger(throwTrigger);
    }

    private void CancelPendingThrow()
    {
        awaitingThrow = false;
        throwTimer = 0f;
        if (useThrowAnimation && HasThrowTrigger()) grappleAnimator.ResetTrigger(throwTrigger);
    }

    private void OnDisable()
    {
        charging = false;
        if (awaitingThrow) CancelPendingThrow();
        if (IsGrappling) EndGrapple();
        if (lr != null) lr.enabled = false;
    }
}
