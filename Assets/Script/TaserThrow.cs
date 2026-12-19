using System.Collections.Generic;
using UnityEngine;
using static Interfaces;

public class TaserThrow : MonoBehaviour
{
    [Header("Area Shock")]
    public float shockRadius = 4f;
    public float shockPower = 10f;
    public LayerMask affectedLayers = ~0;
    public GameObject electricalSparksEffect;

    private bool hasDischarged;

    private void OnCollisionEnter(Collision collision)
    {
        if (hasDischarged || collision.gameObject.CompareTag("Player"))
            return;

        TriggerAreaShock();
    }

    public void TriggerAreaShock()
    {
        hasDischarged = true;

        if (electricalSparksEffect != null)
        {
            GameObject sparks = Instantiate(electricalSparksEffect,
                transform.position, Quaternion.identity);
            Destroy(sparks, 4f);
        }

        Collider[] colliders = Physics.OverlapSphere(transform.position,
            shockRadius, affectedLayers, QueryTriggerInteraction.Collide);

        HashSet<Ishockable> shockTargets = new HashSet<Ishockable>();
        HashSet<Iignitable> ignitedObjects = new HashSet<Iignitable>();

        foreach (Collider nearbyCollider in colliders)
        {
            Ishockable shockable = nearbyCollider.GetComponentInParent<Ishockable>();
            if (shockable != null)
                shockTargets.Add(shockable);

            Iignitable ignitable = nearbyCollider.GetComponentInParent<Iignitable>();
            if (ignitable != null && ignitedObjects.Add(ignitable))
            {
                ignitable.Ignite(nearbyCollider.ClosestPoint(transform.position));
                Debug.Log("Thrown taser ignited: " + nearbyCollider.name, this);
            }
        }

        // Conductors and direct targets are discharged together. This shares
        // one de-duplication set across the whole event, preventing double shocks.
        ElectricalConductor.Discharge(shockTargets, shockPower);

        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, shockRadius);
    }
}
