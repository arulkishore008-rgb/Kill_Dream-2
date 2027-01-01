using System.Collections.Generic;
using UnityEngine;
using static Interfaces;

public class Taser : MonoBehaviour, Iweapon
{
    [Header("References")]
    private Camera playerCamera;

    [Header("Direct Shock")]
    public float meleeRange = 3f;
    public float shockPower = 10f;
    public float shockCooldown = 0.35f;
    public LayerMask shockLayers = ~0;
    public GameObject directShockEffect;

    [Header("Charged Throw")]
    public bool allowThrow = true;
    public GameObject ProjectilePrerfab;
    public Transform throwPoint;
    public LineRenderer trajectoryLine;
    [Min(0.1f)] public float minThrowDistance = 2f;
    [Min(0.1f)] public float maxThrowDistance = 10f;
    [Min(0f)] public float minArcHeight = 0.4f;
    [Min(0f)] public float maxArcHeight = 2.5f;
    [Min(0.05f)] public float minFlightDuration = 0.3f;
    [Min(0.05f)] public float maxFlightDuration = 0.8f;
    [Range(8, 96)] public int trajectorySamples = 40;
    [Min(0.005f)] public float projectileRadius = 0.07f;
    [Min(0f)] public float groundProbeDistance = 10f;
    public LayerMask trajectoryObstacleMask = ~0;
    public float MinChargetime = 0.4f;
    public float MaxChargetime = 1.5f;

    private float Chargetime;
    private float nextShockTime;
    private bool charging;
    private bool plannedImpact;
    private Inventorynew inventory;
    private fpsmovement movement;
    private readonly List<Vector3> points = new List<Vector3>(48);

    private float Charge => Mathf.Clamp01(Chargetime / Mathf.Max(0.05f, MaxChargetime));
    private Transform Owner => movement != null ? movement.transform : inventory != null ? inventory.transform : transform.root;

    [Header("Taser Range UI")]
    [SerializeField] private GameObject taserRangeUI;      
    [SerializeField] private float promptRange = 2.8f;     
    [SerializeField] private float promptRadius = 0.35f;   
    [SerializeField] private LayerMask targetMask;         
    [SerializeField] private LayerMask obstacleMask;       
    [SerializeField] private bool hideWhileAlreadyStunned = true;

    private bool wasTargetInRange;

    private void Awake()
    {
        movement = GetComponentInParent<fpsmovement>();
        inventory = GetComponentInParent<Inventorynew>();
        playerCamera = movement != null ? movement.Camera : Camera.main;
        if (trajectoryLine == null) trajectoryLine = GetComponentInChildren<LineRenderer>(true);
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

    private void Update()
    {
        UpdateTaserRangeUI();
        if (!IsHeld()) { CancelCharge(); return; }
        if (Input.GetMouseButtonDown(0) && !charging) Taserr();
        if (!allowThrow) { CancelCharge(); return; }
        if (Input.GetKeyDown(KeyCode.F)) { charging = true; Chargetime = 0f; }
        if (!charging) return;
        if (Input.GetKeyUp(KeyCode.F))
        {
            if (Chargetime >= Mathf.Max(0f, MinChargetime)) Throwables();
            else CancelCharge();
            return;
        }
        if (!Input.GetKey(KeyCode.F)) { CancelCharge(); return; }
        Chargetime = Mathf.Min(Chargetime + Time.deltaTime, Mathf.Max(0.05f, MaxChargetime));
    }

    private void LateUpdate()
    {
        if (!charging) return;
        bool valid = BuildPreview();
        ArcProjectile.ShowLine(trajectoryLine, points, valid);
    }



    private bool BuildPreview()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        points.Clear();
        if (playerCamera == null) return false;
        Vector3 start = throwPoint != null ? throwPoint.position : transform.position;
        float distance = Mathf.Lerp(minThrowDistance, Mathf.Max(minThrowDistance, maxThrowDistance), Charge);
        float height = Mathf.Lerp(minArcHeight, Mathf.Max(minArcHeight, maxArcHeight), Charge);
        Vector3 end = ArcProjectile.AimEndpoint(playerCamera, distance, groundProbeDistance, trajectoryObstacleMask, Owner);
        return ArcProjectile.BuildPath(points, start, end, height, trajectorySamples, projectileRadius, trajectoryObstacleMask, Owner, out plannedImpact);
    }

    private void Taserr()
    {
        if (playerCamera == null)
            playerCamera = Camera.main;

        if (playerCamera == null || Time.time < nextShockTime)
            return;

        nextShockTime = Time.time + shockCooldown;

        if (!Physics.Raycast(playerCamera.transform.position, playerCamera.transform.forward,
                out RaycastHit hit, meleeRange, shockLayers, QueryTriggerInteraction.Collide))
            return;

        Ishockable shockable = hit.collider.GetComponentInParent<Ishockable>();
        Iignitable ignitable = hit.collider.GetComponentInParent<Iignitable>();

        if (shockable != null)
            shockable.Recieveshock(shockPower);

        if (ignitable != null)
        {
            ignitable.Ignite(hit.point);
            Debug.Log("Taser ignited: " + hit.collider.name, this);
        }

        if (directShockEffect != null)
        {
            GameObject effect = Instantiate(directShockEffect,
                hit.point + hit.normal * 0.03f,
                Quaternion.LookRotation(hit.normal));
            Destroy(effect, 2f);
        }
    }

    public void useweapon()
    {
        Taserr();
    }

    public void Throwables()
    {
        if (!charging || !IsHeld() || !allowThrow) { CancelCharge(); return; }
        if (ProjectilePrerfab == null || ProjectilePrerfab.GetComponent<Rigidbody>() == null ||
            ProjectilePrerfab.GetComponent<TaserThrow>() == null)
        {
            Debug.LogWarning("Assign a taser projectile with Rigidbody and TaserThrow on its root.", this);
            CancelCharge();
            return;
        }
        if (!BuildPreview()) { CancelCharge(); return; }
        float duration = Mathf.Lerp(minFlightDuration, Mathf.Max(minFlightDuration, maxFlightDuration), Charge);
        GameObject projectile = Instantiate(ProjectilePrerfab, points[0], Quaternion.LookRotation(playerCamera.transform.forward));
        ArcProjectile flight = projectile.GetComponent<ArcProjectile>();
        if (flight == null) flight = projectile.AddComponent<ArcProjectile>();
        flight.Launch(points, Owner, trajectoryObstacleMask, projectileRadius, duration, true, plannedImpact);
        CancelCharge();
        inventory.ConsumeEquippedItem(1);
        inventory.Equipping();
    }

    private void CancelCharge()
    {
        charging = false;
        Chargetime = 0f;
        ArcProjectile.ShowLine(trajectoryLine, points, false);
    }

    private void OnDisable() => CancelCharge();
    private void OnApplicationFocus(bool focused) { if (!focused) CancelCharge(); }


    private void UpdateTaserRangeUI()
    {
        TaserRangeUI.SetVisible(HasShockableTargetInRange());
    }

    private bool HasShockableTargetInRange()
    {
        // Uncomment and match your battery variable name so the icon hides at 0 charges:
        // if (currentCharges < 1) return false;

        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return false;

        Vector3 origin = playerCamera.transform.position;
        Vector3 dir = playerCamera.transform.forward;

        if (!Physics.SphereCast(origin, promptRadius, dir, out RaycastHit hit,
                                promptRange, targetMask, QueryTriggerInteraction.Ignore))
            return false;

        if (obstacleMask.value != 0 &&
            Physics.Linecast(origin, hit.point, out RaycastHit blocker,
                             obstacleMask, QueryTriggerInteraction.Ignore) &&
            blocker.transform != hit.transform && !blocker.transform.IsChildOf(hit.transform))
            return false;

        Ishockable shockable = hit.collider.GetComponentInParent<Ishockable>();
        if (shockable == null) return false;

        EnemyAI enemy = hit.collider.GetComponentInParent<EnemyAI>();
        if (enemy != null)
        {
            if (enemy.IsDead() || enemy.IsBeingTakenDown)
                return false;

            if (hideWhileAlreadyStunned && enemy.CurrentState == EnemyAI.Enemystate.HitReact)
                return false;
        }

        return true;
    }

    private void onDisable()
    {
        TaserRangeUI.SetVisible(false);
    }
}
