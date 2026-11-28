using UnityEngine;

public class GrenadeThrow : MonoBehaviour
{
    public GameObject ProjectilePrefab;
    [Min(0f)] public float throwForce = 2f;
    [Min(0f)] public float MinChargetime = 0.5f;
    [Min(0f)] public float MaxChargetime = 1.5f;
    public float Chargetime;
    private bool charging;
    private Inventorynew inventory;

    private void Awake()
    {
        inventory = GetComponentInParent<Inventorynew>();
    }

    private bool IsHeld()
    {
        if (inventory == null || !inventory.isActiveAndEnabled || inventory.IsOpen ||
            Time.timeScale <= 0f || inventory.GetEquippedItemAmount() <= 0) return false;
        GameObject held = inventory.CurrentHeldObject;
        return held != null && transform.IsChildOf(held.transform);
    }

    private void Update()
    {
        if (!IsHeld()) { CancelCharge(); return; }
        if (Input.GetKeyDown(KeyCode.F)) { charging = true; Chargetime = 0f; }
        if (!charging) return;
        if (Input.GetKeyUp(KeyCode.F))
        {
            Throwables();
            return;
        }
        if (!Input.GetKey(KeyCode.F)) { CancelCharge(); return; }
        Chargetime = Mathf.Min(Chargetime + Time.deltaTime, Mathf.Max(MinChargetime, MaxChargetime));
    }

    public void Throwables()
    {
        bool ready = charging && Chargetime >= Mathf.Max(0f, MinChargetime);
        CancelCharge();
        if (!ready || !IsHeld()) return;

        Camera aim = inventory.playerCamera != null ? inventory.playerCamera : Camera.main;
        if (aim == null || ProjectilePrefab == null ||
            ProjectilePrefab.GetComponent<Grenade>() == null || ProjectilePrefab.GetComponent<Rigidbody>() == null)
        {
            Debug.LogWarning("Assign a camera and a projectile with Grenade and Rigidbody on its root.", this);
            return;
        }

        GameObject projectile = Instantiate(ProjectilePrefab, transform.position, transform.rotation);
        Rigidbody body = projectile.GetComponent<Rigidbody>();
        body.isKinematic = false;
        body.AddForce(aim.transform.forward * throwForce, ForceMode.Impulse);
        body.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
        projectile.GetComponent<Grenade>().Arm();
        inventory.ConsumeEquippedItem(1);
    }

    private void CancelCharge() { charging = false; Chargetime = 0f; }
    private void OnDisable() => CancelCharge();
    private void OnApplicationFocus(bool focused) { if (!focused) CancelCharge(); }
}
