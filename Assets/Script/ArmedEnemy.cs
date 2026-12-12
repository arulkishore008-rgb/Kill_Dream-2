using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public class ArmedEnemy : EnemyAI
{
    protected override bool UsesMeleeCoordination => false;
    [Header("Weapon")]
    [SerializeField] private Transform firePoint;
    [SerializeField] private LayerMask bulletHitMask = ~0;
    [SerializeField] private ParticleSystem muzzleFlash;
    [SerializeField] private GameObject impactEffect;
    [SerializeField] private AudioSource shotAudio;
    [Min(0f)] public float shotDamage = 10f;
    [Min(1f)] public float bulletRange = 45f;
    [Range(0f, 15f)] public float spreadDegrees = 3f;
    [Range(0f, 10f)] public float movingSpreadBonus = 3f;
    [Min(0.05f)] public float aimTime = 0.8f;
    [Min(0.05f)] public float shotInterval = 0.2f;
    [Range(1, 12)] public int shotsPerBurst = 3;
    [Min(0.05f)] public float BurstCooldown = 1.5f;
    [Min(0f)] public float burstCooldownJitter = 0.7f;

    [Header("Dynamic Aim Accuracy")]
    [Range(0f, 25f)] public float maxSpread = 12f;
    [Min(0.1f)] public float aimTrackingSpeed = 4f;
    [Min(0.1f)] public float accuracyBuildUpTime = 2.5f;
    [Range(0f, 15f)] public float playerMovementSpreadBonus = 6f;
    [Min(0.1f)] public float speedForMaxMovementPenalty = 8f;
    public bool forceFirstShotMiss = true;
    [Min(0f)] public float warningResetTime = 1.25f;
    [Min(0.05f)] public float warningClearance = 0.35f;
    [SerializeField] private bool debugAimAccuracy;

    private Vector3 trackedAimPosition;
    private Vector3 previousPlayerPosition;
    private float lateralPlayerSpeed;
    private float aimExposure;
    private float lostSightAt = float.NegativeInfinity;
    private bool trackingAim;
    private bool warningShotPending = true;

    [Header("Combat Distance")]
    [Min(1f)] public float CombatRange = 15f;
    [Min(1f)] public float PreferredShootingDistance = 8f;
    [Min(0.5f)] public float MinimumCombatDistance = 4f;
    [Min(0f)] public float combatExitBuffer = 2f;
    [Min(0.1f)] public float distanceTolerance = 1.7f;
    [Min(0.1f)] public float combatMoveSpeed = 3.6f;

    [Header("Dynamic Repositioning")]
    [Min(0.5f)] public float repositionDistance = 4f;
    [Min(0.3f)] public float decisionIntervalMin = 1.7f;
    [Min(0.3f)] public float decisionIntervalMax = 2.7f;
    [Min(0.1f)] public float failedRepositionRetry = 0.9f;
    [Min(0.1f)] public float minimumStep = 0.45f;
    [Min(0.1f)] public float positionTolerance = 0.55f;
    [Min(0.1f)] public float stuckCheckInterval = 0.9f;
    [Min(0.01f)] public float stuckMinimumProgress = 0.18f;
    [SerializeField] private bool debugCombatMovement;

    [Header("Animation Layers")]
    [SerializeField] private string upperBodyLayerName = "Weapon UpperBody";
    [Min(0f)][SerializeField] private float upperBodyBlendSpeed = 10f;
    private int upperBodyLayerIndex = -1;
    private KillDream.KDArmedAimPitch weaponPresentation;
    private CapsuleCollider hitCapsule;
    private Transform aimPlayer;
    private Collider aimCollider;

    public Vector3 AimTargetPosition => trackingAim && CurrentState == Enemystate.Attack && !IsDead()
        ? trackedAimPosition : PlayerBodyAimPosition;

    private Vector3 PlayerBodyAimPosition
    {
        get
        {
            if (aimCollider != null && aimCollider.enabled && aimCollider.gameObject.activeInHierarchy)
            {
                Bounds body = aimCollider.bounds;
                return body.center + Vector3.up * (body.extents.y * 0.2f);
            }
            return player != null ? player.position + Vector3.up * playerTargetHeight : transform.position;
        }
    }

    private void RefreshAimTarget()
    {
        if (aimPlayer != player)
        {
            aimPlayer = player;
            ResetAimTracking(true);
            aimCollider = null;
            float largest = -1f;
            if (player != null)
                foreach (Collider candidate in player.GetComponentsInChildren<Collider>(true))
                {
                    if (!candidate.enabled || candidate.isTrigger || !candidate.gameObject.activeInHierarchy) continue;
                    float size = candidate.bounds.size.sqrMagnitude;
                    if (size <= largest) continue;
                    largest = size;
                    aimCollider = candidate;
                }
        }
        // The player pivot may be at the hips/camera instead of the feet.
        // Keep inherited perception and ranged shots aimed at its real body.
        if (player != null && aimCollider != null && aimCollider.enabled)
            playerTargetHeight = PlayerBodyAimPosition.y - player.position.y;
    }

    private static readonly int AIStateHash = Animator.StringToHash("AIState");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");
    private static readonly int IsIdleHash = Animator.StringToHash("Isidle");
    private static readonly int IsWalkingHash = Animator.StringToHash("Iswalking");
    private static readonly int IsChasingHash = Animator.StringToHash("IsChasing");
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");
    private static readonly int IsFiringHash = Animator.StringToHash("IsFiring");
    private static readonly int FireHash = Animator.StringToHash("Fire");

    private NavMeshPath candidatePath;
    private bool initialAgentRotation;
    private Vector3 combatDestination;
    private Vector3 previousProgressPosition;
    private float nextDecisionTime;
    private float nextShotTime;
    private float nextBurstTime;
    private float nextProgressCheck;
    private float firingIndicatorUntil;
    private int remainingShots;
    private bool movingToCombatPoint;
    private bool warnedMissingPlayerHealth;
    private int preferredStrafeSide = 1;
    private bool wasTooClose;

    protected override void Awake()
    {
        base.Awake();
        candidatePath = new NavMeshPath();
        hitCapsule = GetComponent<CapsuleCollider>();
        initialAgentRotation = NavMeshAgent != null && NavMeshAgent.updateRotation;

        if (animator != null)
        {
            // Navigation remains the only owner of world movement and rotation.
            animator.applyRootMotion = false;
            weaponPresentation = animator.GetComponent<KillDream.KDArmedAimPitch>();
            if (animator.runtimeAnimatorController != null && !string.IsNullOrEmpty(upperBodyLayerName))
                upperBodyLayerIndex = animator.GetLayerIndex(upperBodyLayerName);
            if (upperBodyLayerIndex >= 0)
                animator.SetLayerWeight(upperBodyLayerIndex, 0f);
        }
    }

    public override void Start()
    {
        base.Start();
        if (firePoint == null)
            Debug.LogWarning($"{name}: Assign a Fire Point for accurate weapon muzzle positioning.", this);
    }

    private bool aimDriverWasEnabled;

    protected override void OnTakedownLockChanged(bool locked)
    {
        if (locked)
        {
            remainingShots = 0;
            firingIndicatorUntil = 0f;
            movingToCombatPoint = false;
            ResetAimTracking(true);
        }
        if (weaponPresentation == null) return;
        if (locked)
        {
            aimDriverWasEnabled = weaponPresentation.enabled;
            weaponPresentation.enabled = false;
        }
        else weaponPresentation.enabled = aimDriverWasEnabled;
    }

    protected override void OnDeathStarted()
    {
        remainingShots = 0;
        movingToCombatPoint = false;
        if (weaponPresentation != null) weaponPresentation.enabled = false;
        if (animator != null && animator.isActiveAndEnabled && upperBodyLayerIndex >= 0)
            animator.SetLayerWeight(upperBodyLayerIndex, 0f);
    }

    protected override void OnDisable()
    {
        remainingShots = 0;
        firingIndicatorUntil = 0f;
        movingToCombatPoint = false;
        ResetAimTracking(true);
        base.OnDisable();
    }

    public override void Update()
    {
        if (IsBeingTakenDown || HasActiveRagdoll) return;
        RefreshAimTarget();
        base.Update();
        if (HasActiveRagdoll || (IsDead() && animator != null && !animator.isActiveAndEnabled)) return;

        // The base AI returns early after death; the presentation layer must
        // still fade out so a firing/aim pose cannot override the death clip.
        bool aiming = !IsDead() && CurrentState == Enemystate.Attack;
        SetAnimatorInt(AIStateHash, (int)CurrentState);
        SetAnimatorBool(IsAimingHash, aiming);
        if (IsDead())
        {
            if (hitCapsule != null && hitCapsule.enabled) hitCapsule.enabled = false;
            SetAnimatorFloat(SpeedHash, 0f, 0.08f);
            SetAnimatorBool(IsFiringHash, false);
        }

        if (animator != null && animator.isActiveAndEnabled && upperBodyLayerIndex >= 0)
        {
            float targetWeight = aiming ? 1f : 0f;
            animator.SetLayerWeight(upperBodyLayerIndex,
                Mathf.MoveTowards(animator.GetLayerWeight(upperBodyLayerIndex),
                    targetWeight, upperBodyBlendSpeed * Time.deltaTime));
        }
    }

    protected override bool ShouldEnterAttack()
    {
        return HasVisualContact && player != null && FlatDistance(transform.position, player.position) <= CombatRange;
    }

    public override void Following()
    {
        if (!AgentReady())
            return;

        NavMeshAgent.speed = chaseSpeed;
        NavMeshAgent.stoppingDistance = Mathf.Max(0.3f, PreferredShootingDistance - distanceTolerance);
        NavMeshAgent.updateRotation = initialAgentRotation;
        NavMeshAgent.isStopped = false;

        Vector3 destination = HasVisualContact && player != null ? player.position : LastKnownPlayerPosition;
        if (!HasVisualContact && !HasLastKnownPlayerPosition)
            return;

        if (!NavMeshAgent.pathPending && NavMesh.SamplePosition(destination, out NavMeshHit sample, 1.5f, NavMeshAgent.areaMask))
        {
            if (!NavMeshAgent.hasPath || (NavMeshAgent.destination - sample.position).sqrMagnitude > 0.64f)
                NavMeshAgent.SetDestination(sample.position);
        }
    }

    protected override void UpdateAttack()
    {
        if (player == null || !AgentReady())
        {
            LoseAimTracking();
            return;
        }

        if (!HasVisualContact)
        {
            LoseAimTracking();
            remainingShots = 0;
            movingToCombatPoint = false;
            StopAgent();
            if (TimeSinceLastSight >= sightLostGrace)
                ChangeState(Enemystate.Investigating);
            return;
        }

        float distance = FlatDistance(transform.position, player.position);
        if (distance > CombatRange + combatExitBuffer)
        {
            ChangeState(Enemystate.Following);
            return;
        }

        NavMeshAgent.updateRotation = false;
        NavMeshAgent.speed = combatMoveSpeed;
        NavMeshAgent.stoppingDistance = Mathf.Min(positionTolerance, 0.3f);
        UpdateAimTracking();
        FacePosition(AimTargetPosition);

        UpdateCombatMovement(distance);
        UpdateBurstFire();
    }

    protected override void OnStateChanged(Enemystate previousState, Enemystate nextState)
    {
        if (previousState == Enemystate.Attack && AgentReady())
            NavMeshAgent.updateRotation = initialAgentRotation;

        if (nextState == Enemystate.Attack)
        {
            ResetAimTracking(true);
            remainingShots = 0;
            movingToCombatPoint = false;
            nextBurstTime = Time.time + aimTime;
            nextShotTime = nextBurstTime;
            nextDecisionTime = Time.time + 0.15f;
            nextProgressCheck = Time.time + stuckCheckInterval;
            previousProgressPosition = transform.position;
            preferredStrafeSide = Random.value < 0.5f ? -1 : 1;
            wasTooClose = false;

            if (AgentReady())
            {
                NavMeshAgent.updateRotation = false;
                NavMeshAgent.speed = combatMoveSpeed;
                NavMeshAgent.stoppingDistance = 0.2f;
                NavMeshAgent.ResetPath();
                NavMeshAgent.isStopped = false;
            }
        }
        else
        {
            if (previousState == Enemystate.Attack)
                ResetAimTracking(true);
            remainingShots = 0;
            movingToCombatPoint = false;
        }
    }

    private void UpdateCombatMovement(float distance)
    {
        bool tooClose = distance < MinimumCombatDistance;
        if (tooClose && !wasTooClose)
        {
            movingToCombatPoint = false;
            nextDecisionTime = Time.time;
        }
        wasTooClose = tooClose;

        bool needNewPoint = !movingToCombatPoint || Time.time >= nextDecisionTime;

        if (movingToCombatPoint)
        {
            bool pathFailed = !NavMeshAgent.pathPending && NavMeshAgent.hasPath && NavMeshAgent.pathStatus != NavMeshPathStatus.PathComplete;
            bool arrived = !NavMeshAgent.pathPending && Vector3.Distance(transform.position, combatDestination) <= positionTolerance;

            if (Time.time >= nextProgressCheck)
            {
                bool stuck = Vector3.Distance(transform.position, previousProgressPosition) < stuckMinimumProgress;
                nextProgressCheck = Time.time + stuckCheckInterval;
                previousProgressPosition = transform.position;

                if (stuck && !arrived && !NavMeshAgent.pathPending)
                    pathFailed = true;
            }

            if (arrived || pathFailed)
            {
                movingToCombatPoint = false;
                needNewPoint = true;
            }
        }

        if (tooClose && !movingToCombatPoint)
            needNewPoint = true;

        if (!needNewPoint)
            return;

        if (Time.time < nextDecisionTime)
            return;

        if (TryChooseCombatPosition(tooClose, out Vector3 candidate))
        {
            combatDestination = candidate;
            NavMeshAgent.isStopped = false;
            movingToCombatPoint = NavMeshAgent.SetDestination(candidate);
            nextDecisionTime = Time.time + Random.Range(decisionIntervalMin, Mathf.Max(decisionIntervalMin, decisionIntervalMax));
            nextProgressCheck = Time.time + stuckCheckInterval;
            previousProgressPosition = transform.position;
        }
        else
        {
            movingToCombatPoint = false;
            NavMeshAgent.ResetPath();
            StopAgent();
            nextDecisionTime = Time.time + failedRepositionRetry;
        }
    }

    private bool TryChooseCombatPosition(bool retreat, out Vector3 bestPosition)
    {
        bestPosition = transform.position;
        if (!AgentReady() || player == null)
            return false;

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.001f)
            toPlayer = transform.forward;
        toPlayer.Normalize();

        Vector3 away = -toPlayer;
        Vector3 right = Vector3.Cross(Vector3.up, toPlayer).normalized;
        Vector3 side = right * preferredStrafeSide;

        Vector3[] directions = retreat
            ? new[] { away, (away + side * 0.7f).normalized, (away - side * 0.7f).normalized, side, -side }
            : new[] { side, -side, (side + away * 0.35f).normalized, (-side + away * 0.35f).normalized, away };

        float[] lengths = { 1f, 0.6f, 0.3f };
        float bestScore = float.NegativeInfinity;
        int selectedSide = preferredStrafeSide;

        foreach (float factor in lengths)
        {
            foreach (Vector3 direction in directions)
            {
                float step = repositionDistance * factor;
                Vector3 requested = transform.position + direction * step;
                float sampleRadius = Mathf.Min(0.65f, Mathf.Max(0.3f, step * 0.3f));

                if (!NavMesh.SamplePosition(requested, out NavMeshHit sampled, sampleRadius, NavMeshAgent.areaMask))
                    continue;

                Vector3 proposed = sampled.position;
                float travel = FlatDistance(transform.position, proposed);
                if (travel < minimumStep || travel < repositionDistance * factor * 0.45f)
                    continue;

                if (!NavMeshAgent.CalculatePath(proposed, candidatePath) || candidatePath.status != NavMeshPathStatus.PathComplete)
                    continue;

                float pathLength = CalculatePathLength(candidatePath);
                if (pathLength > travel * 2.2f + 1.25f)
                    continue;

                float playerDistance = FlatDistance(proposed, player.position);
                if (!retreat && playerDistance < MinimumCombatDistance * 0.8f)
                    continue;

                float distanceImprovement = retreat
                    ? playerDistance - FlatDistance(transform.position, player.position)
                    : -Mathf.Abs(playerDistance - PreferredShootingDistance);

                float score = distanceImprovement * 1.65f + travel * 0.16f - pathLength * 0.16f;
                score += Vector3.Dot(direction, side) * 0.35f;
                score += Random.Range(-0.12f, 0.12f);
                CombatCoordinator coordinator = CombatCoordinator.Instance;
                if (coordinator != null)
                {
                    score -= coordinator.CrowdingPenalty(this, NavMeshAgent, proposed) * 3f;
                    if (Mathf.Abs(proposed.y - transform.position.y) > coordinator.floorTolerance)
                        continue;
                    Vector3 muzzle = firePoint != null ? firePoint.position : transform.position + Vector3.up * eyeHeight + transform.forward * 0.35f;
                    if (ClearFiringLaneFrom(muzzle + proposed - transform.position)) score += 2f;
                }

                if (NavMesh.FindClosestEdge(proposed, out NavMeshHit edge, NavMeshAgent.areaMask))
                    score += Mathf.Min(edge.distance, 1.5f) * 0.3f;

                if (score <= bestScore)
                    continue;

                bestScore = score;
                bestPosition = proposed;
                float sideDot = Vector3.Dot(direction, right);
                selectedSide = Mathf.Abs(sideDot) > 0.2f ? (sideDot > 0f ? 1 : -1) : preferredStrafeSide;
            }

            if (bestScore > float.NegativeInfinity)
                break;
        }

        if (bestScore == float.NegativeInfinity)
            return false;

        preferredStrafeSide = selectedSide;
        if (debugCombatMovement)
            Debug.DrawLine(transform.position + Vector3.up * 0.3f, bestPosition + Vector3.up * 0.3f, Color.cyan, 1.5f);
        return true;
    }

    private float CalculatePathLength(NavMeshPath path)
    {
        float length = 0f;
        Vector3[] corners = path.corners;
        for (int i = 1; i < corners.Length; i++)
            length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    private void ResetAimTracking(bool resetWarning)
    {
        trackingAim = false;
        aimExposure = 0f;
        lateralPlayerSpeed = 0f;
        lostSightAt = float.NegativeInfinity;
        if (resetWarning)
            warningShotPending = true;
    }

    private void LoseAimTracking()
    {
        ReleaseAttackToken();
        firingIndicatorUntil = 0f;
        if (trackingAim)
            lostSightAt = Time.time;
        trackingAim = false;
        aimExposure = 0f;
        lateralPlayerSpeed = 0f;
        remainingShots = 0;
    }

    private void UpdateAimTracking()
    {
        Vector3 actualTarget = PlayerBodyAimPosition;
        if (!trackingAim)
        {
            if (!float.IsNegativeInfinity(lostSightAt) &&
                Time.time - lostSightAt >= warningResetTime)
                warningShotPending = true;

            trackingAim = true;
            trackedAimPosition = actualTarget;
            previousPlayerPosition = player.position;
            lateralPlayerSpeed = 0f;
            aimExposure = 0f;
            lostSightAt = float.NegativeInfinity;
            float readyAt = Time.time + Mathf.Max(0.05f, aimTime);
            nextShotTime = Mathf.Max(nextShotTime, readyAt);
            nextBurstTime = Mathf.Max(nextBurstTime, readyAt);
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 velocity = (player.position - previousPlayerPosition) / dt;
        previousPlayerPosition = player.position;
        Vector3 towardPlayer = actualTarget - transform.position;
        towardPlayer.y = 0f;
        Vector3 sidewaysAndVertical = towardPlayer.sqrMagnitude > 0.001f
            ? Vector3.ProjectOnPlane(velocity, towardPlayer.normalized) : velocity;
        float movementBlend = 1f - Mathf.Exp(-10f * dt);
        lateralPlayerSpeed = Mathf.Lerp(lateralPlayerSpeed, sidewaysAndVertical.magnitude, movementBlend);
        float aimBlend = 1f - Mathf.Exp(-Mathf.Max(0.1f, aimTrackingSpeed) * dt);
        trackedAimPosition = Vector3.Lerp(trackedAimPosition, actualTarget, aimBlend);
        aimExposure = Mathf.Min(Mathf.Max(0.1f, accuracyBuildUpTime), aimExposure + dt);

        if (debugAimAccuracy)
        {
            Vector3 origin = firePoint != null ? firePoint.position : transform.position + Vector3.up * eyeHeight;
            Debug.DrawLine(origin, actualTarget, Color.cyan);
            Debug.DrawLine(origin, trackedAimPosition, Color.yellow);
        }
    }

    private float CalculateDynamicSpread()
    {
        float focus = Mathf.Clamp01(aimExposure / Mathf.Max(0.1f, accuracyBuildUpTime));
        float baseSpread = Mathf.Lerp(Mathf.Max(maxSpread, spreadDegrees), spreadDegrees, focus);
        float movement = Mathf.Clamp01(lateralPlayerSpeed / Mathf.Max(0.1f, speedForMaxMovementPenalty));
        float spread = baseSpread + movement * playerMovementSpreadBonus;
        if (AgentReady() && NavMeshAgent.velocity.sqrMagnitude > 0.25f)
            spread += movingSpreadBonus;
        return Mathf.Clamp(spread, 0f, 25f);
    }

    private Vector3 GetWarningShotDirection(Vector3 origin, Vector3 fallback)
    {
        Vector3 center = PlayerBodyAimPosition;
        float radius = 0.6f;
        if (aimCollider != null && aimCollider.enabled)
        {
            Bounds bounds = aimCollider.bounds;
            center = bounds.center;
            radius = bounds.extents.magnitude;
        }

        Vector3 offset = center - origin;
        float distance = offset.magnitude;
        Vector3 forward = distance > 0.001f ? offset / distance : fallback;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        if (side.sqrMagnitude < 0.001f)
            side = Vector3.Cross(Vector3.right, forward);
        side.Normalize();
        if (Random.value < 0.5f) side = -side;

        float angle = Mathf.Asin(Mathf.Clamp((radius + warningClearance) /
            Mathf.Max(0.001f, distance), 0f, 1f));
        return (forward * Mathf.Cos(angle) + side * Mathf.Sin(angle)).normalized;
    }

    private void UpdateBurstFire()
    {
        if (!trackingAim || !HasVisualContact || IsDead())
        {
            ReleaseAttackToken();
            remainingShots = 0;
            return;
        }

        if (remainingShots > 0 && !HasAttackToken)
        {
            remainingShots = 0;
            ScheduleBurstCooldown();
            return;
        }

        if (Time.time < nextShotTime || Time.time < nextBurstTime)
            return;

        if (CombatCoordinator.Instance != null && !ClearFiringLane())
        {
            ReleaseAttackToken();
            if (remainingShots > 0) ScheduleBurstCooldown();
            remainingShots = 0;
            if (!movingToCombatPoint) nextDecisionTime = Time.time;
            return;
        }

        if (remainingShots <= 0)
        {
            if (!RequestAttackToken()) return;
            int burstSize = Mathf.Max(1, shotsPerBurst);
            float lease = (burstSize - 1) * Mathf.Max(0.05f, shotInterval) + 1f;
            if (!BeginTokenExecution(lease)) return;
            remainingShots = burstSize;
        }

        if (!HasAttackToken) return;
        ShootBullet();
        remainingShots--;
        nextShotTime = Time.time + Mathf.Max(0.05f, shotInterval);

        if (remainingShots <= 0)
        {
            ReleaseAttackToken();
            ScheduleBurstCooldown();
        }
    }

    private void ScheduleBurstCooldown()
    {
        nextBurstTime = Time.time + Mathf.Max(0.05f, BurstCooldown) + Random.Range(0f, Mathf.Max(0f, burstCooldownJitter));
    }

    private bool ClearFiringLane()
    {
        Vector3 origin = firePoint != null ? firePoint.position : transform.position + Vector3.up * eyeHeight + transform.forward * 0.35f;
        return ClearFiringLaneFrom(origin);
    }

    private bool ClearFiringLaneFrom(Vector3 origin)
    {
        Vector3 direction = PlayerBodyAimPosition - origin;
        float distance = direction.magnitude;
        if (distance < 0.01f || distance > bulletRange) return false;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction / distance, distance, bulletHitMask, QueryTriggerInteraction.Ignore);
        Collider nearest = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.distance >= nearestDistance) continue;
            nearest = hit.collider;
            nearestDistance = hit.distance;
        }
        return nearest == null || (player != null && nearest.transform.IsChildOf(player));
    }

    private void ShootBullet()
    {
        Vector3 muzzlePosition = firePoint != null
            ? firePoint.position
            : transform.position + Vector3.up * eyeHeight + transform.forward * 0.35f;
        Vector3 targetPosition = AimTargetPosition;
        Vector3 targetDirection = targetPosition - muzzlePosition;
        if (targetDirection.sqrMagnitude < 0.001f)
            return;

        float spread = CalculateDynamicSpread();
        bool warningShot = forceFirstShotMiss && warningShotPending;
        warningShotPending = false;

        Quaternion aim = Quaternion.LookRotation(targetDirection.normalized);
        Vector2 deviation = Random.insideUnitCircle * spread;
        Vector3 shotDirection = warningShot
            ? GetWarningShotDirection(muzzlePosition, targetDirection.normalized)
            : aim * Quaternion.Euler(deviation.x, deviation.y, 0f) * Vector3.forward;

        if (muzzleFlash != null)
            muzzleFlash.Play();
        if (shotAudio != null && shotAudio.clip != null)
            shotAudio.PlayOneShot(shotAudio.clip);

        SetAnimatorTrigger(FireHash);
        firingIndicatorUntil = Time.time + 0.12f;

        RaycastHit[] hits = Physics.RaycastAll(muzzlePosition, shotDirection, bulletRange, bulletHitMask, QueryTriggerInteraction.Ignore);
        float closestDistance = float.PositiveInfinity;
        Collider closestCollider = null;
        Vector3 closestPoint = muzzlePosition + shotDirection * bulletRange;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform))
                continue;

            if (hit.distance >= closestDistance)
                continue;

            closestDistance = hit.distance;
            closestCollider = hit.collider;
            closestPoint = hit.point;
        }

        if (closestCollider != null)
        {
            bool hitPlayer = player != null && (closestCollider.transform == player || closestCollider.transform.IsChildOf(player));
            if (impactEffect != null && !(warningShot && hitPlayer))
                Instantiate(impactEffect, closestPoint, Quaternion.LookRotation(-shotDirection));

            if (hitPlayer && !warningShot)
            {
                IEnemyRangedDamageable rangedHealth = closestCollider.GetComponentInParent<IEnemyRangedDamageable>();
                if (rangedHealth != null)
                    rangedHealth.ReceiveEnemyRangedDamage(shotDamage, closestPoint, shotDirection);
                else
                {
                    IEnemyMeleeDamageable existingHealth = closestCollider.GetComponentInParent<IEnemyMeleeDamageable>();
                    if (existingHealth != null)
                        existingHealth.ReceiveEnemyMeleeDamage(shotDamage, closestPoint);
                    else
                    {
                        // This project's FPS player already owns its health.
                        // Preserve custom receivers when present; otherwise use
                        // that existing health API, without requiring another
                        // damage component or applying the same hit twice.
                        fpsmovement playerHealth = closestCollider.GetComponentInParent<fpsmovement>();
                        if (playerHealth != null)
                            playerHealth.TakeDamage(shotDamage);
                        else if (!warnedMissingPlayerHealth)
                        {
                            warnedMissingPlayerHealth = true;
                            Debug.LogWarning($"{name}: Player was hit but has no compatible damage receiver or fpsmovement health component.", this);
                        }
                    }
                }
            }
        }

        if (weaponPresentation != null)
            weaponPresentation.ShowShot(muzzlePosition, closestPoint);

        if (debugCombatMovement || debugAimAccuracy)
            Debug.DrawRay(muzzlePosition, shotDirection * (float.IsInfinity(closestDistance) ? bulletRange : closestDistance), warningShot ? Color.green : Color.red, 0.4f);
    }

    protected override void UpdateAnimatorState()
    {
        base.UpdateAnimatorState();
        float speed = AgentReady() ? NavMeshAgent.velocity.magnitude : 0f;
        SetAnimatorFloat(SpeedHash, speed, 0.12f);

        if (CurrentState == Enemystate.Attack && AgentReady())
        {
            bool moving = NavMeshAgent.velocity.sqrMagnitude > 0.09f;
            SetAnimatorBool(IsIdleHash, !moving);
            SetAnimatorBool(IsWalkingHash, moving);
            SetAnimatorBool(IsChasingHash, false);
        }

        if (AgentReady())
        {
            Vector3 local = transform.InverseTransformDirection(NavMeshAgent.velocity);
            float normalizer = Mathf.Max(0.1f, CurrentState == Enemystate.Attack ? combatMoveSpeed : chaseSpeed);
            SetAnimatorFloat(MoveXHash, Mathf.Clamp(local.x / normalizer, -1f, 1f), 0.12f);
            SetAnimatorFloat(MoveYHash, Mathf.Clamp(local.z / normalizer, -1f, 1f), 0.12f);
        }
        else
        {
            SetAnimatorFloat(MoveXHash, 0f, 0.12f);
            SetAnimatorFloat(MoveYHash, 0f, 0.12f);
        }

        SetAnimatorBool(IsFiringHash, CurrentState == Enemystate.Attack && Time.time < firingIndicatorUntil);
    }

    public override void AttackPlayer()
    {
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private void OnDrawGizmosSelected()
    {
        if (player != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(player.position, PreferredShootingDistance);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(player.position, MinimumCombatDistance);
        }

        if (movingToCombatPoint)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(combatDestination, 0.35f);
            Gizmos.DrawLine(transform.position, combatDestination);
        }
    }
}

public interface IEnemyRangedDamageable
{
    void ReceiveEnemyRangedDamage(float damage, Vector3 hitPoint, Vector3 direction);
}
