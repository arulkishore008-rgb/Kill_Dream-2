using System.Collections.Generic;
using UnityEngine;

public class Grenade : MonoBehaviour
{
    [Min(0f)] public float delay = 3f;
    [Min(0f)] public float Radius = 4f;
    [Min(0f)] public float ExplosiveForce = 6f;
    public GameObject ExplosiveEffect;
    [Tooltip("Optional enemy collider filter. Nothing uses all layers, matching older prefabs.")]
    public LayerMask EnemyLayer;

    private bool armed;
    private bool exploded;
    private float timeRemaining;

    public void Arm()
    {
        if (armed || exploded) return;
        armed = true;
        timeRemaining = Mathf.Max(0f, delay);
    }

    private void Update()
    {
        if (!armed || exploded) return;
        timeRemaining -= Time.deltaTime;
        if (timeRemaining <= 0f) Explode();
    }

    public void Explode()
    {
        SoundManager.MakeNoise(transform.position, 25f, gameObject);

        if (!armed || exploded) return;
        exploded = true;
        Vector3 center = transform.position;
        if (ExplosiveEffect != null)
            Destroy(Instantiate(ExplosiveEffect, center, transform.rotation), 4f);

        var bodies = new HashSet<Rigidbody>();
        var enemies = new HashSet<EnemyAI>();
        foreach (Collider hit in Physics.OverlapSphere(center, Radius, ~0, QueryTriggerInteraction.Collide))
        {
            Rigidbody body = hit.attachedRigidbody;
            if (body != null && !body.isKinematic && bodies.Add(body))
                body.AddExplosionForce(ExplosiveForce, center, Radius);

            if (EnemyLayer.value != 0 && (EnemyLayer.value & (1 << hit.gameObject.layer)) == 0) continue;
            EnemyAI enemy = hit.GetComponentInParent<EnemyAI>();
            if (enemy != null && !enemy.IsDead() && enemies.Add(enemy))
                enemy.GrenadeDeath();
        }
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.DrawWireSphere(transform.position, Radius);
    }
}
