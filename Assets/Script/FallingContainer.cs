using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class FallingContainer : MonoBehaviour
{
    [SerializeField] private LayerMask enemyLayer;

    [Header("Impact Audio")]
    [SerializeField] private AudioSource impactAudioSource;
    [SerializeField] private AudioClip impactSound;
    [SerializeField] private LayerMask groundLayer;

    private Rigidbody rb;
    private bool released;
    private bool wasFalling;
    private bool firstPhysicsStep;
    private bool impactPlayed;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
    }

    public void Release()
    {
        if (released)
            return;

        released = true;
        firstPhysicsStep = true;
        transform.SetParent(null, true);
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.WakeUp();
    }

    private void FixedUpdate()
    {
        if (!released)
            return;

        wasFalling = firstPhysicsStep ||
                     rb.GetPointVelocity(rb.worldCenterOfMass).y < -0.05f;
        firstPhysicsStep = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        CrushEnemy(other);
    }

    private void OnTriggerStay(Collider other)
    {
        CrushEnemy(other);
    }

    private void CrushEnemy(Collider other)
    {
        if (!released || !wasFalling || other == null)
            return;

        EnemyAI enemy = other.GetComponentInParent<EnemyAI>();

        if (enemy == null || enemy.IsDead())
            return;

        Transform target = other.transform;

        while (target != null)
        {
            if ((enemyLayer.value & (1 << target.gameObject.layer)) != 0)
            {
                enemy.takeDamage(float.MaxValue, DeathContext.Natural(other.ClosestPoint(rb.worldCenterOfMass)));
                return;
            }

            if (target == enemy.transform)
                return;

            target = target.parent;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!released)
            return;

        CrushEnemy(collision.collider);

        if (impactPlayed ||
            (groundLayer.value & (1 << collision.gameObject.layer)) == 0)
            return;

        impactPlayed = true;

        if (impactAudioSource != null && impactSound != null)
            impactAudioSource.PlayOneShot(impactSound);
    }
}
