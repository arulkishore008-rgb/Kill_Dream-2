using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody))]
public class LandMine : MonoBehaviour
{
    [Header("Blast")]
    [Min(0.1f)] public float MineRadius = 4f;
    [Min(0f)] public float MineBlastForce = 10f;
    [FormerlySerializedAs("EnemyLayer")] public LayerMask propBlastLayers = ~0;
    public bool triggerOnPlayer = true;
    public bool triggerOnEnemy = true;
    public bool killEnemies = true;
    [Min(0f)] public float playerBlastSpeed = 7f;
    [Min(0f)] public float playerLift = 2.5f;
    [Min(0f)] public float playerRecovery = 0.45f;
    [Min(0f)] public float playerDamage = 0f;

    [Header("Explosion VFX")]
    public GameObject ExplosionEffect;
    public Material fallbackParticleMaterial;
    [Min(0.1f)] public float effectLifetime = 5f;
    [Min(0f)] public float effectOffset = 0.05f;

    private bool placed;
    private bool exploded;

    public void Place()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.useGravity = false;
        body.isKinematic = true;
        body.constraints = RigidbodyConstraints.FreezeAll;
        placed = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!placed || exploded) return;
        fpsmovement player = other.GetComponentInParent<fpsmovement>();
        EnemyAI enemy = other.GetComponentInParent<EnemyAI>();
        if ((triggerOnPlayer && (player != null ? player.CurrentHealth > 0f : other.CompareTag("Player"))) ||
            (triggerOnEnemy && enemy != null && !enemy.IsDead())) MineExplode();
    }

    public void MineExplode()
    {
        if (exploded) return;
        exploded = true;
        Vector3 center = transform.position;
        float radius = Mathf.Max(0.1f, MineRadius);
        SpawnExplosionEffect(center + transform.up * effectOffset);
        HashSet<fpsmovement> players = new HashSet<fpsmovement>();
        HashSet<EnemyAI> enemies = new HashSet<EnemyAI>();
        HashSet<Rigidbody> props = new HashSet<Rigidbody>();
        Rigidbody mineBody = GetComponent<Rigidbody>();
        foreach (Collider nearby in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (nearby.transform.IsChildOf(transform)) continue;
            fpsmovement player = nearby.GetComponentInParent<fpsmovement>();
            if (player != null)
            {
                players.Add(player);
                continue;
            }
            EnemyAI enemy = nearby.GetComponentInParent<EnemyAI>();
            if (enemy != null)
            {
                enemies.Add(enemy);
                continue;
            }
            Rigidbody body = nearby.attachedRigidbody;
            if (body != null && body != mineBody && !body.isKinematic &&
                (propBlastLayers.value & (1 << nearby.gameObject.layer)) != 0) props.Add(body);
        }

        foreach (fpsmovement player in players)
        {
            if (player == null || player.CurrentHealth <= 0f) continue;
            Vector3 outward = Vector3.ProjectOnPlane(player.transform.position - center, Vector3.up);
            float falloff = Mathf.Clamp01(1f - outward.magnitude / radius);
            if (falloff <= 0f) continue;
            if (outward.sqrMagnitude < 0.001f) outward = -player.transform.forward;
            Vector3 velocityChange = (outward.normalized * playerBlastSpeed + Vector3.up * playerLift) * falloff;
            player.ApplyBlastKnockback(velocityChange, playerRecovery);
            if (playerDamage > 0f) player.TakeDamage(playerDamage * falloff);
        }

        if (killEnemies)
            foreach (EnemyAI enemy in enemies)
                if (enemy != null && !enemy.IsDead()) enemy.GrenadeDeath(center, MineBlastForce, radius);

        foreach (Rigidbody body in props)
            if (body != null && !body.isKinematic)
                body.AddExplosionForce(MineBlastForce, center, radius, 0.5f, ForceMode.Impulse);

        Destroy(gameObject);
    }

    private void SpawnExplosionEffect(Vector3 position)
    {
        if (ExplosionEffect != null)
        {
            GameObject effect = Instantiate(ExplosionEffect, position, transform.rotation);
            foreach (ParticleSystem particles in effect.GetComponentsInChildren<ParticleSystem>(true))
                if (particles.gameObject.activeInHierarchy) particles.Play(false);
            Destroy(effect, Mathf.Max(0.1f, effectLifetime));
            return;
        }

        if (fallbackParticleMaterial == null)
        {
            Debug.LogWarning("[LandMine] Assign Explosion Effect or Fallback Particle Material for blast VFX.", this);
            return;
        }

        GameObject root = new GameObject("Mine Explosion VFX");
        root.transform.position = position;
        CreateBurst(root.transform, "Flash", 12, 0.08f, 0.22f, 0.5f, 2f, 0.5f, 1.2f,
            new Color(1f, 0.65f, 0.12f, 1f), new Color(1f, 0.95f, 0.55f, 1f), 0f, false);
        CreateBurst(root.transform, "Sparks", 35, 0.2f, 0.65f, 3f, 7f, 0.025f, 0.09f,
            new Color(1f, 0.3f, 0.04f, 1f), new Color(1f, 0.82f, 0.3f, 1f), 0.8f, false);
        CreateBurst(root.transform, "Dust and Smoke", 28, 0.9f, 2.8f, 0.4f, 1.8f, 0.35f, 0.9f,
            new Color(0.19f, 0.17f, 0.15f, 0.65f), new Color(0.48f, 0.43f, 0.37f, 0.8f), -0.04f, true);
        Destroy(root, Mathf.Max(3.2f, effectLifetime));
    }

    private void CreateBurst(Transform parent, string objectName, int count, float lifeMin, float lifeMax,
        float speedMin, float speedMax, float sizeMin, float sizeMax, Color colorMin, Color colorMax,
        float gravity, bool smoke)
    {
        GameObject child = new GameObject(objectName);
        child.transform.SetParent(parent, false);
        ParticleSystem ps = child.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = new ParticleSystem.MinMaxGradient(colorMin, colorMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.08f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var fading = ps.colorOverLifetime;
        fading.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(smoke ? 0.15f : 1f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fading.color = new ParticleSystem.MinMaxGradient(gradient);
        var sizing = ps.sizeOverLifetime;
        sizing.enabled = true;
        sizing.size = new ParticleSystem.MinMaxCurve(1f, smoke ? AnimationCurve.Linear(0f, 0.4f, 1f, 2.3f) : AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = fallbackParticleMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Play(false);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.DrawWireSphere(transform.position, MineRadius);
    }
}
