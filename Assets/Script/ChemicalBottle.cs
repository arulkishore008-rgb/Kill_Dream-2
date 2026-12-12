using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class ChemicalBottle : MonoBehaviour
{
    public ChemicalArea chemicalAreaPrefab;
    public GameObject breakEffectPrefab;
    public AudioClip breakSound;
    [Min(0f)] public float noiseRadius = 8f;
    [Min(0.1f)] public float maximumLifetime = 12f;
    private bool armed;
    private bool broken;
    private float expires;
    private Transform owner;

    public void Arm(Transform thrower)
    {
        owner = thrower;
        armed = true;
        expires = Time.time + maximumLifetime;
        if (owner != null)
        {
            foreach (Collider own in GetComponentsInChildren<Collider>())
                foreach (Collider other in owner.GetComponentsInChildren<Collider>())
                    if (own != other) Physics.IgnoreCollision(own, other);
        }
    }

    private void Update()
    {
        if (armed && !broken && Time.time >= expires) Destroy(gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!armed || broken || (owner != null && collision.transform.IsChildOf(owner))) return;
        BreakAt(collision.contactCount > 0 ? collision.GetContact(0).point : transform.position);
    }

    public void BreakAt(Vector3 position)
    {
        if (!armed || broken) return;
        broken = true;
        if (chemicalAreaPrefab != null) Instantiate(chemicalAreaPrefab, position, Quaternion.identity);
        else Debug.LogWarning("[Chemical] Missing Chemical Area prefab.", this);
        if (breakEffectPrefab != null) Destroy(Instantiate(breakEffectPrefab, position, Quaternion.identity), 5f);
        if (breakSound != null) AudioSource.PlayClipAtPoint(breakSound, position);
        if (noiseRadius > 0f) SoundManager.MakeNoise(position, noiseRadius, gameObject);
        Destroy(gameObject);
    }
}
