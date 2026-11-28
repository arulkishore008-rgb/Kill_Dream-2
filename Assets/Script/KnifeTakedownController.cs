
using UnityEngine;

public class KnifeTakedownController : MonoBehaviour
{
    [Header("References")]
    public Animator animator;
    public Inventorynew inventory;
    public fpsmovement movement;

    [Header("Takedown Settings")]
    public float maxTakedownDuration = 5f;

    public bool IsActive { get; private set; }

    private EnemyAI targetEnemy;
    private float startTime;
    private bool impactApplied;

    private static readonly int TakedownTrigger =
        Animator.StringToHash("KnifeTakedown");

    public bool HasKnifeEquipped
    {
        get
        {
            if (inventory == null)
                return false;

            GameObject heldItem = inventory.CurrentHeldObject;

            return heldItem != null &&
                heldItem.GetComponentInChildren<KnifeEquippedMarker>(true) != null;
        }
    }

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (inventory == null)
            inventory = GetComponent<Inventorynew>();

        if (movement == null)
            movement = GetComponent<fpsmovement>();
    }

    public bool TryBegin(EnemyAI enemy)
    {
        if (IsActive || !HasKnifeEquipped)
            return false;

        if (enemy == null || enemy.IsDead())
            return false;

        if (animator == null || movement == null)
            return false;

        if (!fpsmovement.Canjump ||
            movement.IsGrappling ||
            movement.IsInventoryOpen)
            return false;

        targetEnemy = enemy;
        impactApplied = false;
        IsActive = true;
        startTime = Time.time;

        movement.SetTakedownLocked(true);

        animator.ResetTrigger(TakedownTrigger);
        animator.SetTrigger(TakedownTrigger);

        Debug.Log("Knife takedown started", this);

        return true;
    }

    public void TakedownImpact()
    {
        if (!IsActive || impactApplied)
            return;

        impactApplied = true;

        if (targetEnemy != null && !targetEnemy.IsDead())
        {
            targetEnemy.TakedownEnemy();
        }
    }

    public void TakedownFinished()
    {
        if (!IsActive)
            return;

        IsActive = false;
        targetEnemy = null;
        movement.SetTakedownLocked(false);

        Debug.Log("Knife takedown finished", this);
    }

    private void Update()
    {
        if (!IsActive)
            return;

        if (Time.time - startTime > maxTakedownDuration)
        {
            Debug.LogWarning("Takedown timed out", this);
            TakedownFinished();
        }
    }

    private void OnDisable()
    {
        if (IsActive && movement != null)
            movement.SetTakedownLocked(false);

        IsActive = false;
        targetEnemy = null;
    }
}
