using UnityEngine;

public class AmmoPickup : MonoBehaviour
{
    [Tooltip("Bullets added to reserve ammo up to the gun's Max Reserve Ammo.")]
    [Min(1)] public int ammoAmount = 15;

    [Tooltip("Optional: Leave empty to refill whichever gun is equipped, or assign a specific weapon Item (e.g., SMG).")]
    public Items specificWeaponItem;

    [Tooltip("Label shown in the pickup notification if Specific Weapon Item is empty.")]
    public string pickupDisplayName = "Ammo";

    public AudioClip pickupSound;

    private void OnTriggerEnter(Collider other)
    {
        Inventorynew inv = other.GetComponentInParent<Inventorynew>();
        if (inv == null)
            return;

        int added = inv.AddReserveAmmo(ammoAmount, specificWeaponItem);
        if (added > 0)
        {
            string label = specificWeaponItem != null ? specificWeaponItem.name + " Ammo" : pickupDisplayName;
            inv.ShowPickupNotification(label, added);

            if (pickupSound != null)
                AudioSource.PlayClipAtPoint(pickupSound, transform.position);

            Destroy(gameObject);
        }
    }
}