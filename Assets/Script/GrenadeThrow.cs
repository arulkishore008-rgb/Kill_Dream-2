using System.Collections.Generic;
using UnityEngine;

public class GrenadeThrow : MonoBehaviour
{
    [Header("References")]
    public GameObject ProjectilePrefab;
    public Transform throwPoint;
    public LineRenderer trajectoryLine;

    [Header("Arc Throw")]
    [HideInInspector] public float MinChargetime = 0.5f;
    [Min(0.05f)] public float MaxChargetime = 1.5f;
    public float Chargetime;
    [Min(0.1f)] public float minThrowDistance = 3f;
    [Min(0.1f)] public float maxThrowDistance = 12f;
    [Min(0f)] public float minArcHeight = 0.5f;
    [Min(0f)] public float maxArcHeight = 3f;
    [Min(0.05f)] public float minFlightDuration = 0.35f;
    [Min(0.05f)] public float maxFlightDuration = 0.9f;
    [Range(8, 96)] public int trajectorySamples = 40;
    [Min(0.005f)] public float projectileRadius = 0.08f;
    [Min(0f)] public float groundProbeDistance = 10f;
    public LayerMask trajectoryObstacleMask = ~0;
    public bool releaseToPhysicsAfterArc = true;

    [Header("Mine Placement")]
    [Min(0.1f)] public float minPlacementRange = 1.8f;
    [Min(0.1f)] public float maxPlacementRange = 2.5f;
    [Min(0f)] public float mineSurfaceOffset = 0.05f;
    [Min(0f)] public float minimumMineSeparation = 0.65f;
    [Range(0f, 89f)] public float maximumGroundSlope = 35f;
    public LayerMask mineGroundMask = ~0;
    public Color validPlacementColor = Color.green;
    public Color invalidPlacementColor = Color.red;

    [Header("Fuse")]
    public float FuseRemaining;
    private bool charging;
    private float fuseStartedAt;
    private float initialFuse;
    private Inventorynew inventory;
    private fpsmovement movement;
    private readonly List<Vector3> points = new List<Vector3>(48);
    private Vector3 placementPosition;
    private Quaternion placementRotation;
    private Color normalStartColor;
    private Color normalEndColor;

    private void Awake()
    {
        inventory = GetComponentInParent<Inventorynew>();
        movement = GetComponentInParent<fpsmovement>();
        if (trajectoryLine == null) trajectoryLine = GetComponentInChildren<LineRenderer>(true);
        if (trajectoryLine != null)
        {
            normalStartColor = trajectoryLine.startColor;
            normalEndColor = trajectoryLine.endColor;
        }
        CancelCharge();
    }

    private bool IsHeld()
    {
        if (inventory == null || !inventory.isActiveAndEnabled || inventory.IsOpen ||
            Time.timeScale <= 0f || inventory.GetEquippedItemAmount() <= 0) return false;
        if (movement != null && (movement.IsTakedownLocked || movement.IsGrappling || movement.CurrentHealth <= 0f)) return false;
        GameObject held = inventory.CurrentHeldObject;
        return held != null && transform.IsChildOf(held.transform);
    }

    private Camera Aim => inventory != null && inventory.playerCamera != null ? inventory.playerCamera : Camera.main;
    private Transform Owner => movement != null ? movement.transform : inventory != null ? inventory.transform : transform.root;
    private Vector3 Origin => throwPoint != null ? throwPoint.position : transform.position;
    private bool IsSmoke => ProjectilePrefab != null && ProjectilePrefab.GetComponent<SmokeGrenade>() != null;
    private bool IsMine => ProjectilePrefab != null && ProjectilePrefab.GetComponent<LandMine>() != null;
    private float Charge => Mathf.Clamp01(Chargetime / Mathf.Max(0.05f, MaxChargetime));

    private bool BeginCharge()
    {
        if (Aim == null || ProjectilePrefab == null || ProjectilePrefab.GetComponent<Rigidbody>() == null)
        {
            Debug.LogWarning("Assign a camera and a projectile with Rigidbody on its root.", this);
            return false;
        }
        Grenade frag = ProjectilePrefab.GetComponent<Grenade>();
        SmokeGrenade smoke = ProjectilePrefab.GetComponent<SmokeGrenade>();
        LandMine mine = ProjectilePrefab.GetComponent<LandMine>();
        if ((frag != null ? 1 : 0) + (smoke != null ? 1 : 0) + (mine != null ? 1 : 0) != 1)
        {
            Debug.LogWarning("Projectile root must contain exactly one Grenade, SmokeGrenade or LandMine.", this);
            return false;
        }
        initialFuse = frag != null ? Mathf.Max(0f, frag.delay) : smoke != null ? Mathf.Max(0f, smoke.fuseDelay) : 0f;
        FuseRemaining = initialFuse;
        fuseStartedAt = Time.time;
        Chargetime = 0f;
        charging = true;
        return true;
    }

    private void Update()
    {
        if (!IsHeld()) { CancelCharge(); return; }
        if (Input.GetKeyDown(KeyCode.F)) BeginCharge();
        if (!charging) return;
        float heldTime = Mathf.Max(0f, Time.time - fuseStartedAt);
        Chargetime = Mathf.Min(heldTime, Mathf.Max(0.05f, MaxChargetime));
        FuseRemaining = IsMine ? 0f : IsSmoke ? initialFuse : Mathf.Max(0f, initialFuse - heldTime);
        if (!IsMine && !IsSmoke && FuseRemaining <= 0f)
        {
            SpawnCookedAtHand();
            return;
        }
        if (Input.GetKeyUp(KeyCode.F)) { Throwables(); return; }
        if (!Input.GetKey(KeyCode.F)) CancelCharge();
    }

    private void LateUpdate()
    {
        if (!charging) return;
        bool valid = BuildPreview();
        if (trajectoryLine != null)
        {
            trajectoryLine.startColor = IsMine ? (valid ? validPlacementColor : invalidPlacementColor) : normalStartColor;
            trajectoryLine.endColor = IsMine ? trajectoryLine.startColor : normalEndColor;
        }
        ArcProjectile.ShowLine(trajectoryLine, points, valid || IsMine);
    }

    private bool BuildPreview()
    {
        points.Clear();
        Camera aim = Aim;
        if (aim == null) return false;
        if (IsMine)
        {
            Vector3 start = aim.transform.position;
            Vector3 end = start + aim.transform.forward * Mathf.Lerp(minPlacementRange, Mathf.Max(minPlacementRange, maxPlacementRange), Charge);
            points.Add(Origin);
            if (!ArcProjectile.FirstHit(start, end, 0f, trajectoryObstacleMask, Owner, null, out RaycastHit hit))
            {
                points.Add(end);
                return false;
            }
            points.Add(hit.point);
            if ((mineGroundMask.value & (1 << hit.collider.gameObject.layer)) == 0 ||
                Vector3.Angle(hit.normal, Vector3.up) > maximumGroundSlope) return false;
            placementPosition = hit.point + hit.normal * mineSurfaceOffset;
            if (Vector3.ProjectOnPlane(placementPosition - Owner.position, Vector3.up).magnitude < minimumMineSeparation) return false;
            Vector3 forward = Vector3.ProjectOnPlane(aim.transform.forward, hit.normal);
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(Owner.forward, hit.normal);
            if (forward.sqrMagnitude < 0.0001f) return false;
            placementRotation = Quaternion.LookRotation(forward, hit.normal);
            Vector3 clearance = hit.point + hit.normal * (Mathf.Max(projectileRadius, mineSurfaceOffset) + 0.015f);
            if (!ArcProjectile.ClearAt(clearance, projectileRadius, trajectoryObstacleMask, Owner, null)) return false;
            if (ArcProjectile.FirstHit(Origin, clearance, Mathf.Min(projectileRadius, 0.04f), trajectoryObstacleMask, Owner, null, out _)) return false;
            points[1] = placementPosition;
            return true;
        }
        float distance = Mathf.Lerp(minThrowDistance, Mathf.Max(minThrowDistance, maxThrowDistance), Charge);
        Vector3 target = ArcProjectile.AimEndpoint(aim, distance, groundProbeDistance, trajectoryObstacleMask, Owner);
        float height = Mathf.Lerp(minArcHeight, Mathf.Max(minArcHeight, maxArcHeight), Charge);
        return ArcProjectile.BuildPath(points, Origin, target, height, trajectorySamples, projectileRadius, trajectoryObstacleMask, Owner, out _);
    }

    public void Throwables()
    {
        if (!charging || !IsHeld()) { CancelCharge(); return; }
        if (!BuildPreview())
        {
            Debug.LogWarning("No valid throwable path or mine placement.", this);
            if (!IsMine && !IsSmoke) SpawnCookedAtHand();
            else CancelCharge();
            return;
        }
        if (IsMine)
        {
            GameObject mine = Instantiate(ProjectilePrefab, placementPosition, placementRotation);
            mine.GetComponent<LandMine>().Place();
            FinishUse();
            return;
        }
        float duration = Mathf.Lerp(minFlightDuration, Mathf.Max(minFlightDuration, maxFlightDuration), Charge);
        GameObject projectile = Instantiate(ProjectilePrefab, points[0], transform.rotation);
        ArcProjectile flight = projectile.GetComponent<ArcProjectile>();
        if (flight == null) flight = projectile.AddComponent<ArcProjectile>();
        flight.Launch(points, Owner, trajectoryObstacleMask, projectileRadius, duration, releaseToPhysicsAfterArc);
        ArmProjectile(projectile, FuseRemaining);
        FinishUse();
    }

    private void SpawnCookedAtHand()
    {
        if (!charging || !IsHeld() || ProjectilePrefab == null || IsMine || IsSmoke) { CancelCharge(); return; }
        GameObject projectile = Instantiate(ProjectilePrefab, Origin, transform.rotation);
        Rigidbody body = projectile.GetComponent<Rigidbody>();
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = FuseRemaining <= 0f;
        body.useGravity = FuseRemaining > 0f;
        ArmProjectile(projectile, FuseRemaining);
        FinishUse();
    }

    private static void ArmProjectile(GameObject projectile, float remaining)
    {
        SmokeGrenade smoke = projectile.GetComponent<SmokeGrenade>();
        if (smoke != null)
        {
            smoke.Arm();
            return;
        }
        Grenade frag = projectile.GetComponent<Grenade>();
        if (frag != null)
        {
            frag.delay = remaining;
            frag.Arm();
        }
    }

    private void FinishUse()
    {
        CancelCharge();
        inventory.ConsumeEquippedItem(1);
    }

    private void CancelCharge()
    {
        charging = false;
        Chargetime = 0f;
        FuseRemaining = 0f;
        ArcProjectile.ShowLine(trajectoryLine, points, false);
    }

    private void OnDisable() => CancelCharge();
    private void OnApplicationFocus(bool focused) { if (!focused) CancelCharge(); }
}
