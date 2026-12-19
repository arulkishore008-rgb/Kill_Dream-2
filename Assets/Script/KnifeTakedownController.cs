using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class KnifeTakedownController : MonoBehaviour
{
    [Header("References")]
    public Animator animator;
    public Inventorynew inventory;
    public fpsmovement movement;

    [Header("Takedown Settings")]
    public float maxTakedownDuration = 5f;
    [Min(0.02f)] public float alignmentDuration = 0.3f;
    [Min(0.05f)] public float maxAlignmentDistance = 2.5f;
    [Min(0f)] public float maximumHeightDifference = 0.7f;
    public bool usePlayerAnimation = true;
    public bool useGuardIdlePose;
    [HideInInspector] public bool allowCrouchedTakedown; // Legacy serialized field; takedowns now always require a completed stand-up.
    public bool requireKnifeEquipped = true;
    public LayerMask alignmentObstacleMask = ~0;
    public bool allowTargetOverlap = true;
    [Tooltip("Optional other input behaviours to pause during takedowns. Do not assign inventory, movement or Animator.")]
    public Behaviour[] additionalInputDrivers;
    public bool IsActive { get; private set; }
    public bool IsAligning => IsActive && !animating;

    private static readonly int Trigger = Animator.StringToHash("KnifeTakedown");
    private Rigidbody body;
    private CapsuleCollider capsule;
    private Wallrunning wallrun;
    private GrappleHook grapple;
    private readonly Dictionary<Behaviour, bool> pausedInputs = new Dictionary<Behaviour, bool>();
    private struct CollisionPair
    {
        public Collider playerCollider;
        public Collider enemyCollider;
    }

    private readonly List<CollisionPair> ignoredTargetPairs = new List<CollisionPair>();
    private EnemyAI target;
    private Transform anchor;
    private NavMeshAgent agent;
    private bool agentWasStopped;
    private bool agentUpdatedPosition;
    private bool agentUpdatedRotation;
    private Rigidbody guardBody;
    private RigidbodyConstraints guardConstraints;
    private readonly Dictionary<Animator, float> heldAnimators = new Dictionary<Animator, float>();
    private Animator poseAnimator;
    private AnimatorStateInfo previousPose;
    private bool changedPose;
    private bool wasKinematic;
    private bool wasGravity;
    private CollisionDetectionMode oldCollisionMode;
    private RigidbodyConstraints oldPlayerConstraints;
    private bool ownsBody;
    private bool animating;
    private bool impacted;
    private bool knifeRemoved;
    private float elapsed;
    private float started;
    private Vector3 from;
    private Vector3 goal;
    private Quaternion initialFacing;
    private Quaternion facing;
    private Coroutine preview;
    private bool playerAnimatorWasCullingChanged;
    private AnimatorCullingMode playerCulling;

    public bool HasKnifeEquipped => !requireKnifeEquipped || (inventory != null && inventory.CurrentHeldObject != null &&
        inventory.CurrentHeldObject.GetComponentInChildren<KnifeEquippedMarker>(true) != null);

    private void Awake()
    {
        if (movement == null) movement = GetComponent<fpsmovement>();
        if (movement != null) body = movement.GetComponent<Rigidbody>();
        if (body != null) capsule = body.GetComponent<CapsuleCollider>();
        wallrun = GetComponent<Wallrunning>();
        grapple = GetComponent<GrappleHook>();
        if (inventory == null && movement != null) inventory = movement.inventory;
        if (inventory == null) inventory = GetComponent<Inventorynew>();
        if (animator == null && movement != null) animator = movement.anim;
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    private Transform FindAnchor(EnemyAI enemy)
    {
        return enemy.transform.Find("TakeDownAnchor") ?? enemy.transform.Find("TakedownAnchor");
    }

    private bool HasThrowTrigger()
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return false;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
            if (parameter.nameHash == Trigger && parameter.type == AnimatorControllerParameterType.Trigger) return true;
        return false;
    }

    public string CheckStart(EnemyAI enemy, bool details, bool allowStandTransition = false)
    {
        if (!isActiveAndEnabled || IsActive) return "Controller disabled or busy.";
        if (movement == null || body == null || capsule == null || capsule.direction != 1) return "Assign player movement, Rigidbody and Y-axis CapsuleCollider.";
        if (!movement.isActiveAndEnabled || movement.CurrentHealth <= 0f) return "Player unavailable.";
        if (!HasKnifeEquipped) return "Equip the knife hand prefab with KnifeEquippedMarker.";
        if (!fpsmovement.Canjump) return "Player must be grounded.";
        if (!movement.IsPostureFullyStanding)
        {
            if (!allowStandTransition) return "Stand before takedown.";
            if (!movement.CanStand(enemy)) return "Not enough overhead clearance to stand before takedown.";
        }
        if (movement.IsGrappling || movement.IsInventoryOpen || (wallrun != null && wallrun.IsWallrunning)) return "Finish traversal and close inventory first.";
        if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead() || enemy.IsBeingTakenDown) return "Guard unavailable.";

        bool smokeDisoriented =
            enemy.IsInsideSmoke &&
            !enemy.HasVisualContact &&
            enemy.DebugState == EnemyAI.Enemystate.Searching;

        if (enemy.IsInCombat && !smokeDisoriented)
            return "Guard is in combat. Use smoke to break visual contact before takedown.";

        Transform marker = FindAnchor(enemy);
        if (marker == null) return "Add TakeDownAnchor as a direct child of the moving enemy root.";
        CapsuleCollider guardCapsule = enemy.GetComponent<CapsuleCollider>();
        float guardFeet = guardCapsule != null && guardCapsule.enabled ? guardCapsule.bounds.min.y : enemy.transform.position.y;
        if (Mathf.Abs(guardFeet - capsule.bounds.min.y) > maximumHeightDifference)
            return "Guard is on a different level (check capsule bases or height tolerance).";
        Vector3 offset = Vector3.ProjectOnPlane(marker.position - body.position, Vector3.up);
        if (offset.magnitude > maxAlignmentDistance) return $"Anchor is {offset.magnitude:F2} m away; increase Max Alignment Distance or move closer.";
        if (Vector3.ProjectOnPlane(marker.forward, Vector3.up).sqrMagnitude < 0.001f) return "Anchor must face horizontally.";
        if (Blocked(offset, out RaycastHit hit, enemy)) return $"Path to anchor blocked by {hit.collider.name}.";
        Vector3 destination = body.position + offset;
        if (Occupied(destination, enemy)) return "Anchor overlaps a collider. Move it farther behind the guard.";
        if (!HasGround(destination)) return "Anchor has no supporting ground.";
        return null;
    }

    private bool IsOwn(Collider c) => c != null && c.transform.IsChildOf(body.transform);

    private bool IsAllowedTarget(Collider c, EnemyAI enemy)
    {
        return allowTargetOverlap && c != null && enemy != null &&
               c.GetComponentInParent<EnemyAI>() == enemy;
    }

    private bool Blocked(Vector3 step, out RaycastHit hit, EnemyAI allowedTarget = null)
    {
        hit = default;
        float distance = step.magnitude;
        if (distance <= 0.001f) return false;
        foreach (RaycastHit candidate in body.SweepTestAll(step / distance, distance, QueryTriggerInteraction.Ignore))
        {
            Collider c = candidate.collider;
            if (c == null || IsOwn(c) || IsAllowedTarget(c, allowedTarget) || (alignmentObstacleMask.value & (1 << c.gameObject.layer)) == 0) continue;
            if (Vector3.Dot(candidate.normal, Vector3.up) > 0.65f) continue;
            hit = candidate;
            return true;
        }
        return false;
    }

    private bool Occupied(Vector3 position, EnemyAI allowedTarget = null)
    {
        Vector3 scale = capsule.transform.lossyScale;
        float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float half = Mathf.Max(radius, capsule.height * Mathf.Abs(scale.y) * 0.5f);
        Vector3 center = capsule.transform.TransformPoint(capsule.center) + (position - body.position);
        Vector3 top = center + Vector3.up * (half - radius);
        Vector3 bottom = center - Vector3.up * (half - radius);
        foreach (Collider c in Physics.OverlapCapsule(bottom, top, Mathf.Max(0.01f, radius - 0.025f), alignmentObstacleMask, QueryTriggerInteraction.Ignore))
            if (!IsOwn(c) && !IsAllowedTarget(c, allowedTarget)) return true;
        return false;
    }

    private bool HasGround(Vector3 position)
    {
        if (movement.Jumpchecktransform == null) return false;
        Vector3 check = movement.Jumpchecktransform.position + (position - body.position);
        return Physics.CheckSphere(check, movement.groundCheckRadius + 0.04f, movement.Ground, QueryTriggerInteraction.Ignore);
    }

    public bool TryBegin(EnemyAI enemy)
    {
        string reason = CheckStart(enemy, true);
        if (reason != null) { movement?.ReportTakedown(reason); return false; }
        target = enemy;
        anchor = FindAnchor(enemy);
        if (!enemy.TryLockForTakedown()) { target = null; anchor = null; return false; }
        IsActive = true;
        impacted = false;
        knifeRemoved = false;
        animating = false;
        elapsed = 0f;
        started = Time.time;
        movement.SetTakedownLocked(true);
        movement.SetTakedownPhase(fpsmovement.TakedownPhase.Aligning);
        HoldGuard();
        PauseInputs();
        IgnoreTargetCollisions();
        from = body.position;
        goal = anchor.position;
        goal.y = from.y;
        initialFacing = body.rotation;
        facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(anchor.forward, Vector3.up));
        wasKinematic = body.isKinematic;
        wasGravity = body.useGravity;
        oldCollisionMode = body.collisionDetectionMode;
        oldPlayerConstraints = body.constraints;
        if (!wasKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;
        body.constraints = oldPlayerConstraints & ~RigidbodyConstraints.FreezeRotationY;
        body.useGravity = false;
        ownsBody = true;
        movement.ReportTakedown("Aligning to " + enemy.name + ".");
        return true;
    }

    private void IgnoreTargetCollisions()
    {
        if (!allowTargetOverlap || target == null || body == null) return;
        Collider[] playerColliders = body.GetComponentsInChildren<Collider>();
        Collider[] enemyColliders = target.GetComponentsInChildren<Collider>();
        foreach (Collider playerCollider in playerColliders)
        {
            if (!playerCollider.enabled || playerCollider.isTrigger || playerCollider.attachedRigidbody != body) continue;
            foreach (Collider enemyCollider in enemyColliders)
            {
                if (!enemyCollider.enabled || enemyCollider.isTrigger || !IsAllowedTarget(enemyCollider, target)) continue;
                if (Physics.GetIgnoreCollision(playerCollider, enemyCollider)) continue;
                Physics.IgnoreCollision(playerCollider, enemyCollider, true);
                ignoredTargetPairs.Add(new CollisionPair
                {
                    playerCollider = playerCollider,
                    enemyCollider = enemyCollider
                });
            }
        }
    }

    private bool PairWouldOverlap(Vector3 position)
    {
        Vector3 offset = position - body.position;
        foreach (CollisionPair pair in ignoredTargetPairs)
        {
            Collider a = pair.playerCollider;
            Collider b = pair.enemyCollider;
            if (a == null || b == null || !a.enabled || !b.enabled ||
                !a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy) continue;
            if (Physics.GetIgnoreLayerCollision(a.gameObject.layer, b.gameObject.layer)) continue;
            if (Physics.ComputePenetration(a, a.transform.position + offset, a.transform.rotation,
                b, b.transform.position, b.transform.rotation, out _, out float depth) && depth > 0.001f)
                return true;
        }
        return false;
    }

    private bool TryReleasePosition(Vector3 candidate)
    {
        if (PairWouldOverlap(candidate) || Occupied(candidate) || !HasGround(candidate)) return false;
        if (Blocked(candidate - body.position, out _, target)) return false;
        body.position = candidate;
        Physics.SyncTransforms();
        return true;
    }

    private void RestoreTargetCollisions()
    {
        if (ignoredTargetPairs.Count == 0) return;
        if (ownsBody && body != null && capsule != null && movement != null && PairWouldOverlap(body.position))
        {
            Vector3 current = body.position;
            Vector3 start = from;
            start.y = current.y;
            float distance = Vector3.Distance(current, start);
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / 0.1f));
            bool found = false;
            for (int i = 1; i <= steps && !found; i++)
                found = TryReleasePosition(Vector3.Lerp(current, start, (float)i / steps));
            for (float radius = 0.2f; radius <= 1.61f && !found; radius += 0.2f)
            {
                for (int i = 0; i < 12 && !found; i++)
                {
                    float angle = i * Mathf.PI * 2f / 12f;
                    Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    found = TryReleasePosition(current + offset);
                }
            }
            if (!found)
                Debug.LogWarning("[Takedown] No clear grounded release position found. Restoring collision; physics may separate the characters.", this);
        }
        foreach (CollisionPair pair in ignoredTargetPairs)
        {
            Collider a = pair.playerCollider;
            Collider b = pair.enemyCollider;
            if (a != null && b != null && a.gameObject.activeInHierarchy && b.gameObject.activeInHierarchy)
                Physics.IgnoreCollision(a, b, false);
        }
        ignoredTargetPairs.Clear();
    }

    private void PauseInputs()
    {
        PauseInput(grapple);
        PauseInput(wallrun);
        if (additionalInputDrivers != null)
            foreach (Behaviour driver in additionalInputDrivers) PauseInput(driver);
    }

    private void PauseInput(Behaviour driver)
    {
        if (driver == null || driver == this || driver == movement || driver == inventory || driver is Animator || pausedInputs.ContainsKey(driver)) return;
        if (!driver.transform.IsChildOf(transform)) return;
        pausedInputs.Add(driver, driver.enabled);
        driver.enabled = false;
    }

    private void ResumeInputs()
    {
        foreach (var entry in pausedInputs)
            if (entry.Key != null && movement != null && movement.CurrentHealth > 0f) entry.Key.enabled = entry.Value;
        pausedInputs.Clear();
    }

    private void HoldGuard()
    {
        poseAnimator = target.BodyAnimator;
        changedPose = false;
        if (useGuardIdlePose && poseAnimator != null && poseAnimator.isActiveAndEnabled)
        {
            int idle = target.FindTakedownIdle();
            if (idle != 0)
            {
                previousPose = poseAnimator.GetCurrentAnimatorStateInfo(0);
                bool eventsEnabled = poseAnimator.fireEvents;
                poseAnimator.fireEvents = false;
                poseAnimator.Play(idle, 0, 0f);
                poseAnimator.Update(0f);
                poseAnimator.fireEvents = eventsEnabled;
                changedPose = true;
            }
        }
        foreach (Animator a in target.GetComponentsInChildren<Animator>())
        {
            if (!a.isActiveAndEnabled) continue;
            heldAnimators[a] = a.speed;
            a.speed = 0f;
        }
        if (poseAnimator != null && poseAnimator.isActiveAndEnabled && !heldAnimators.ContainsKey(poseAnimator))
        {
            heldAnimators[poseAnimator] = poseAnimator.speed;
            poseAnimator.speed = 0f;
        }
        agent = target.GetComponent<NavMeshAgent>();
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agentWasStopped = agent.isStopped;
            agentUpdatedPosition = agent.updatePosition;
            agentUpdatedRotation = agent.updateRotation;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            agent.updatePosition = false;
            agent.updateRotation = false;
        }
        else agent = null;
        guardBody = target.GetComponent<Rigidbody>();
        if (guardBody != null && !guardBody.isKinematic)
        {
            guardConstraints = guardBody.constraints;
            guardBody.constraints = RigidbodyConstraints.FreezeAll;
        }
        else guardBody = null;
    }

    private void FixedUpdate()
    {
        if (!IsActive || animating) return;
        if (anchor == null || target == null || target.IsDead() || !target.gameObject.activeInHierarchy)
        { Cancel("Guard or anchor unavailable."); return; }
        float duration = Mathf.Max(0.02f, alignmentDuration);
        if (elapsed >= duration)
        {
            if (Vector3.Distance(body.position, goal) <= 0.08f && Quaternion.Angle(body.rotation, facing) <= 4f)
                StartAnimation();
            else Cancel("Could not settle at anchor; check movement conflicts and Rigidbody.");
            return;
        }
        elapsed += Time.fixedDeltaTime;
        float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
        Vector3 next = Vector3.Lerp(from, goal, t);
        if (Blocked(next - body.position, out RaycastHit hit, target) || Occupied(next, target))
        { Cancel(hit.collider != null ? "Alignment blocked by " + hit.collider.name : "Alignment overlaps a collider."); return; }
        body.MovePosition(next);
        body.MoveRotation(Quaternion.Slerp(initialFacing, facing, t));
        movement.AlignTakedownView(t);
    }

    private void StartAnimation()
    {
        animating = true;
        started = Time.time;
        movement.SetTakedownPhase(fpsmovement.TakedownPhase.Stabbing);
        if (usePlayerAnimation && HasThrowTrigger())
        {
            playerCulling = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            playerAnimatorWasCullingChanged = true;
            animator.ResetTrigger(Trigger);
            animator.SetTrigger(Trigger);
            movement.ReportTakedown("KnifeTakedown trigger sent.");
        }
        else
        {
            movement.ReportTakedown(target.HasPreviewKnife ? "Using timed knife preview (no player animation)." : "Using timed preview without knife mesh. Assign Takedown Knife Prefab on EnemyAI for visual stab.");
            preview = StartCoroutine(TimedPreview());
        }
    }

    private IEnumerator TimedPreview()
    {
        yield return target.PlayTakedownPreview(TakedownImpact);
        preview = null;
        TakedownKnifeRemoved();
        TakedownFinished();
    }

    private void Update()
    {
        if (!IsActive) return;
        if (movement == null || !movement.isActiveAndEnabled || movement.CurrentHealth <= 0f || movement.IsGrappling || movement.IsInventoryOpen || !HasKnifeEquipped)
        { Cancel("Player state interrupted takedown."); return; }
        if (!animating) return;
        if (!knifeRemoved && (target == null || target.IsDead() || !target.gameObject.activeInHierarchy))
            Cancel("Guard became unavailable.");
        else if (Time.time - started > Mathf.Max(0.1f, maxTakedownDuration))
            Cancel("Timed out; check animation events.");
    }

    public void TakedownImpact()
    {
        if (!IsActive || !animating || impacted || target == null || target.IsDead()) return;
        impacted = true;
        target.PlayerTakedownContact();
        movement.SetTakedownPhase(fpsmovement.TakedownPhase.Impact);
        movement.ReportTakedown("TakedownImpact received.");
    }

    public void TakedownKnifeRemoved()
    {
        if (!IsActive || !animating || !impacted || knifeRemoved) return;
        knifeRemoved = true;
        if (movement != null) movement.SetTakedownPhase(fpsmovement.TakedownPhase.Withdrawal);
        EnemyAI victim = target;
        ReleaseGuard();
        if (victim != null && !victim.IsDead()) victim.CompletePlayerTakedown();
    }

    public void TakedownFinished()
    {
        if (!IsActive || !animating) return;
        if (!impacted) movement.ReportTakedown("Finished before impact; check TakedownImpact event.");
        else if (!knifeRemoved) TakedownKnifeRemoved();
        End();
    }

    public void CancelForPlayerDeath() { if (IsActive) Cancel("Player died."); }

    private void Cancel(string reason)
    {
        movement?.ReportTakedown(reason);
        End(true);
    }

    private void ReleaseGuard()
    {
        bool living = target != null && !target.IsDead();
        if (living)
        {
            foreach (var entry in heldAnimators)
                if (entry.Key != null) entry.Key.speed = entry.Value;
            if (!impacted && changedPose && poseAnimator != null && poseAnimator.isActiveAndEnabled && poseAnimator.HasState(0, previousPose.fullPathHash))
                poseAnimator.Play(previousPose.fullPathHash, 0, previousPose.normalizedTime);
        }
        heldAnimators.Clear();
        if (guardBody != null && living) guardBody.constraints = guardConstraints;
        guardBody = null;
        if (agent != null && living && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            if (agentUpdatedPosition) agent.nextPosition = agent.transform.position;
            agent.updatePosition = agentUpdatedPosition;
            agent.updateRotation = agentUpdatedRotation;
            agent.isStopped = agentWasStopped;
        }
        agent = null;
        poseAnimator = null;
        if (target != null) target.ReleaseTakedownLock();
    }

    private void End(bool cancelled = false)
    {
        if (!IsActive) return;
        if (preview != null) { StopCoroutine(preview); preview = null; }
        if (target != null) target.ClearPlayerTakedownPreview();
        if (impacted && !knifeRemoved) TakedownKnifeRemoved();
        else if (!knifeRemoved) ReleaseGuard();
        if (playerAnimatorWasCullingChanged && animator != null)
        {
            animator.cullingMode = playerCulling;
            animator.ResetTrigger(Trigger);
        }
        playerAnimatorWasCullingChanged = false;
        RestoreTargetCollisions();
        if (ownsBody && body != null)
        {
            body.constraints = oldPlayerConstraints;
            body.isKinematic = wasKinematic;
            body.useGravity = wasGravity;
            body.collisionDetectionMode = oldCollisionMode;
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }
        ownsBody = false;
        if (movement != null)
        {
            movement.SetTakedownLocked(false);
            movement.SetTakedownPhase(cancelled || movement.CurrentHealth <= 0f
                ? fpsmovement.TakedownPhase.None : fpsmovement.TakedownPhase.Recovery);
        }
        ResumeInputs();
        target = null;
        anchor = null;
        IsActive = false;
        animating = false;
        impacted = false;
        knifeRemoved = false;
    }

    private void OnDisable() { if (IsActive) End(true); }
}
