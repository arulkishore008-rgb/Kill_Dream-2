using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public class CombatCoordinator : MonoBehaviour
{
    public static CombatCoordinator Instance { get; private set; }

    [Header("Attack Coordination")]
    [Tooltip("Delay between ranged attacks (ArmedEnemy and Cover_Enemy).")]
    [Min(0f)] public float globalAttackDelay = 0.5f;
    [Tooltip("Repeat cooldown for ranged enemies.")]
    [Min(0f)] public float repeatAttackCooldown = 1.5f;
    [Min(0f)] public float meleeAttackDelay = 0.18f;
    [Min(0f)] public float meleeRepeatAttackCooldown = 0.65f;
    [Min(0.5f)] public float approachTimeout = 4f;
    [Min(0.1f)] public float meleeRequestExtraRange = 2f;
    [Min(0.1f)] public float requestExpiry = 0.75f;
    [Range(0, 99)] public int attackerAvoidancePriority = 20;

    [Header("Separation Steering")]
    [Min(0.1f)] public float separationRadius = 2f;
    [Min(0f)] public float separationStrength = 1.5f;
    [Tooltip("Outer edge of the melee waiting band, not a mandatory retreat distance.")]
    [Min(0.1f)] public float meleeWaitingDistance = 2.2f;
    [Min(0f)] public float waitingDistanceTolerance = 0.25f;
    [Min(0.1f)] public float waitingMoveSpeed = 3.5f;
    [Min(0.1f)] public float positionRefreshInterval = 0.3f;
    [Min(0.05f)] public float navMeshSampleRadius = 0.5f;
    [Min(0.1f)] public float maxWaitingStep = 2.5f;
    [Min(0.1f)] public float floorTolerance = 1.2f;

    [Header("Debug")]
    public bool logTokenTransfers;
    public bool showSeparationGizmos;
    [SerializeField] private EnemyAI meleeTokenOwner;
    [SerializeField] private bool meleeExecutingAttack;
    [SerializeField] private int meleeWaitingCount;
    [SerializeField] private float meleeTokenTimeRemaining;
    [SerializeField] private EnemyAI armedTokenOwner;
    [SerializeField] private bool armedExecutingAttack;
    [SerializeField] private int armedWaitingCount;
    [SerializeField] private float armedTokenTimeRemaining;

    private sealed class Request
    {
        public EnemyAI enemy;
        public float lastSeen;
    }

    private sealed class TokenLane
    {
        public readonly string name;
        public readonly List<Request> waiting = new List<Request>();
        public EnemyAI owner;
        public bool executing;
        public float expiresAt;
        public float nextGrantTime;

        public TokenLane(string name)
        {
            this.name = name;
        }
    }

    private static readonly HashSet<EnemyAI> enemies = new HashSet<EnemyAI>();
    private readonly TokenLane melee = new TokenLane("Melee");
    private readonly TokenLane armed = new TokenLane("Ranged");
    private readonly Dictionary<EnemyAI, float> repeatUntil = new Dictionary<EnemyAI, float>();
    private static readonly float[] angles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 180f };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        enemies.Clear();
    }

    private void OnEnable()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("Only one CombatCoordinator is supported. Disabling duplicate.", this);
            enabled = false;
            return;
        }
        Instance = this;
        ResetLane(melee);
        ResetLane(armed);
        RefreshDebug();
    }

    private void OnDisable()
    {
        if (Instance != this) return;
        ResetLane(melee);
        ResetLane(armed);
        repeatUntil.Clear();
        RefreshDebug();
        Instance = null;
    }

    private void ResetLane(TokenLane lane)
    {
        EndOwner(lane, false);
        lane.waiting.Clear();
        lane.nextGrantTime = Time.time;
    }

    private TokenLane GetLane(EnemyAI enemy)
    {
        return (enemy is ArmedEnemy || enemy is Cover_Enemy) ? armed : melee;
    }

    public static void Register(EnemyAI enemy)
    {
        if (enemy != null) enemies.Add(enemy);
    }

    public static void Unregister(EnemyAI enemy)
    {
        if (ReferenceEquals(enemy, null)) return;
        enemies.Remove(enemy);
        if (Instance == null) return;
        Instance.Cancel(enemy);
        Instance.repeatUntil.Remove(enemy);
    }

    private void Update()
    {
        Maintain(melee);
        Maintain(armed);
        RefreshDebug();
    }

    private void RefreshDebug()
    {
        meleeTokenOwner = melee.owner;
        meleeExecutingAttack = melee.executing;
        meleeWaitingCount = melee.waiting.Count;
        meleeTokenTimeRemaining = melee.owner != null ? Mathf.Max(0f, melee.expiresAt - Time.time) : 0f;
        armedTokenOwner = armed.owner;
        armedExecutingAttack = armed.executing;
        armedWaitingCount = armed.waiting.Count;
        armedTokenTimeRemaining = armed.owner != null ? Mathf.Max(0f, armed.expiresAt - Time.time) : 0f;
    }

    private void Maintain(TokenLane lane)
    {
        if (!ReferenceEquals(lane.owner, null) &&
            (lane.owner == null || !lane.owner.CanCoordinateCombat || Time.time >= lane.expiresAt))
            EndOwner(lane, true);

        for (int i = lane.waiting.Count - 1; i >= 0; i--)
        {
            Request request = lane.waiting[i];
            if (request.enemy == null || !request.enemy.CanCoordinateCombat ||
                Time.time - request.lastSeen > Mathf.Max(requestExpiry, 0.1f))
                lane.waiting.RemoveAt(i);
        }
    }

    public bool HasToken(EnemyAI enemy)
    {
        if (enemy == null) return false;
        TokenLane lane = GetLane(enemy);
        Maintain(lane);
        return lane.owner == enemy;
    }

    public bool RequestToken(EnemyAI enemy)
    {
        if (enemy == null) return false;
        TokenLane lane = GetLane(enemy);
        Maintain(lane);
        if (!enemy.CanCoordinateCombat) return false;
        if (lane.owner == enemy) return true;
        if (repeatUntil.TryGetValue(enemy, out float until) && Time.time < until) return false;

        Request request = lane.waiting.Find(entry => entry.enemy == enemy);
        if (request == null)
        {
            request = new Request { enemy = enemy };
            lane.waiting.Add(request);
        }
        request.lastSeen = Time.time;
        if (lane.owner != null || Time.time < lane.nextGrantTime || lane.waiting[0].enemy != enemy)
            return false;

        lane.waiting.RemoveAt(0);
        lane.owner = enemy;
        lane.executing = false;
        lane.expiresAt = Time.time + Mathf.Max(0.5f, approachTimeout);
        enemy.SetCoordinatorPriority(true, attackerAvoidancePriority);
        if (logTokenTransfers) Debug.Log($"[Combat][{lane.name}] Granted to {enemy.name}", enemy);
        return true;
    }

    public bool BeginExecution(EnemyAI enemy, float duration)
    {
        if (!HasToken(enemy)) return false;
        TokenLane lane = GetLane(enemy);
        if (!lane.executing)
        {
            lane.executing = true;
            lane.expiresAt = Time.time + Mathf.Max(0.1f, duration);
        }
        return true;
    }

    public void Cancel(EnemyAI enemy)
    {
        if (ReferenceEquals(enemy, null)) return;
        CancelInLane(melee, enemy);
        CancelInLane(armed, enemy);
    }

    private void CancelInLane(TokenLane lane, EnemyAI enemy)
    {
        lane.waiting.RemoveAll(entry => ReferenceEquals(entry.enemy, enemy));
        if (ReferenceEquals(lane.owner, enemy)) EndOwner(lane, true);
    }

    private void EndOwner(TokenLane lane, bool applyDelay)
    {
        EnemyAI previous = lane.owner;
        lane.owner = null;
        lane.executing = false;
        lane.expiresAt = 0f;
        if (previous != null)
        {
            previous.SetCoordinatorPriority(false, attackerAvoidancePriority);
            if (applyDelay) repeatUntil[previous] = Time.time + Mathf.Max(0f, lane == melee ? meleeRepeatAttackCooldown : repeatAttackCooldown);
            if (logTokenTransfers) Debug.Log($"[Combat][{lane.name}] Released by {previous.name}", previous);
        }
        else if (!ReferenceEquals(previous, null))
        {
            repeatUntil.Remove(previous);
        }
        if (applyDelay) lane.nextGrantTime = Time.time + Mathf.Max(0f, lane == melee ? meleeAttackDelay : globalAttackDelay);
    }

    public float WaitingDistance(EnemyAI enemy)
    {
        return Mathf.Max(meleeWaitingDistance, enemy.AttackRadius + 0.15f);
    }

    private bool IsNeighbour(EnemyAI self, EnemyAI other, Vector3 position)
    {
        return other != null && other != self && other.isActiveAndEnabled && !other.IsDead() &&
            !other.IsBeingTakenDown && other.player == self.player &&
            Mathf.Abs(other.transform.position.y - position.y) <= floorTolerance;
    }

    public Vector3 Separation(EnemyAI self, NavMeshAgent agent)
    {
        Vector3 origin = agent.nextPosition;
        Vector3 sum = Vector3.zero;
        float radius = Mathf.Max(0.1f, separationRadius);
        foreach (EnemyAI other in enemies)
        {
            if (!IsNeighbour(self, other, origin)) continue;
            Vector3 delta = origin - other.transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance >= radius || agent.Raycast(other.transform.position, out _)) continue;
            Vector3 away = distance > 0.01f ? delta / distance :
                (self.GetInstanceID() < other.GetInstanceID() ? Vector3.right : Vector3.left);
            sum += away * (1f - distance / radius);
        }
        return Vector3.ClampMagnitude(sum, 1f) * Mathf.Max(0f, separationStrength);
    }

    public float CrowdingPenalty(EnemyAI self, NavMeshAgent agent, Vector3 position)
    {
        float cost = 0f;
        float radius = Mathf.Max(0.1f, separationRadius);
        foreach (EnemyAI other in enemies)
        {
            if (!IsNeighbour(self, other, position)) continue;
            Vector3 delta = position - other.transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance >= radius || NavMesh.Raycast(position, other.transform.position, out _, agent.areaMask)) continue;
            float overlap = 1f - distance / radius;
            cost += overlap * overlap;
        }
        return cost * Mathf.Max(0f, separationStrength);
    }

    public bool TryWaitingPosition(EnemyAI self, NavMeshAgent agent, out Vector3 result)
    {
        result = agent.nextPosition;
        if (self.player == null || !agent.isOnNavMesh) return false;

        Vector3 origin = agent.nextPosition;
        Vector3 outward = origin - self.player.position;
        outward.y = 0f;
        float distance = outward.magnitude;
        outward = distance > 0.01f ? outward / distance : self.transform.right;

        float desired = WaitingDistance(self);
        float outer = desired + Mathf.Max(0f, waitingDistanceTolerance);
        float minimumRange = Mathf.Min(distance, Mathf.Max(0.1f, self.AttackRadius * 0.65f));
        float closeLimit = Mathf.Max(distance, self.AttackRadius + 0.15f);
        float radialError = distance > outer ? distance - desired : 0f;
        Vector3 radial = -outward * radialError;
        Vector3 separation = Separation(self, agent);
        Vector3 movement = Vector3.ClampMagnitude(radial + separation, maxWaitingStep);
        if (movement.sqrMagnitude < 0.04f) return false;

        float currentCrowding = CrowdingPenalty(self, agent, origin);
        float currentScore = -Mathf.Max(0f, distance - outer) - currentCrowding * 2f;
        float bestScore = currentScore + 0.12f;
        bool found = false;

        foreach (float angle in angles)
        {
            Vector3 step = Quaternion.AngleAxis(angle, Vector3.up) * movement;
            for (int scaleIndex = 0; scaleIndex < 2; scaleIndex++)
            {
                Vector3 requested = origin + step * (scaleIndex == 0 ? 1f : 0.5f);
                if (!NavMesh.SamplePosition(requested, out NavMeshHit sampled, navMeshSampleRadius, agent.areaMask)) continue;
                Vector3 point = sampled.position;
                if (Mathf.Abs(point.y - origin.y) > floorTolerance || agent.Raycast(point, out _)) continue;

                Vector3 offset = point - self.player.position;
                offset.y = 0f;
                float range = offset.magnitude;
                if (range < minimumRange - 0.05f) continue;
                float travel = Vector3.Distance(origin, point);
                if (travel < 0.15f) continue;

                float crowding = CrowdingPenalty(self, agent, point);
                float rangeCost = Mathf.Max(0f, range - outer);
                float retreatCost = Mathf.Max(0f, range - closeLimit) * 0.8f;
                float score = -rangeCost - crowding * 2f - retreatCost - travel * 0.12f;
                if (score <= bestScore) continue;

                bestScore = score;
                result = point;
                found = true;
            }
        }
        return found;
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;
        DrawTokenGizmo(melee.owner, Color.red);
        DrawTokenGizmo(armed.owner, Color.cyan);
        if (!showSeparationGizmos) return;
        Gizmos.color = Color.yellow;
        foreach (EnemyAI enemy in enemies)
            if (enemy != null && enemy.isActiveAndEnabled && !enemy.IsDead())
                Gizmos.DrawWireSphere(enemy.transform.position, separationRadius);
    }

    private void DrawTokenGizmo(EnemyAI owner, Color color)
    {
        if (owner == null) return;
        Gizmos.color = color;
        Gizmos.DrawWireSphere(owner.transform.position + Vector3.up, 0.45f);
        if (owner.player != null) Gizmos.DrawLine(owner.transform.position, owner.player.position);
    }
}
