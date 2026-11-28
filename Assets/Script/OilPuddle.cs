
using System.Collections.Generic;
using UnityEngine;
using static Interfaces;

public class OilPuddle : MonoBehaviour, Iignitable
{
    [Header("Oil Spreading")]
    public float startRadius = 0.2f;
    public float maxRadius = 2.5f;
    public float spreadSpeed = 0.5f;
    public float thickness = 0.01f;

    [Header("Fire")]
    public GameObject fireEffectPrefab;
    public float burnDuration = 8f;
    public float fireDamagePerSecond = 15f;
    public float damageHeight = 1.5f;
    public LayerMask enemyLayer;

    public bool IsBurning { get; private set; }

    private float currentRadius;
    public float CurrentRadius => currentRadius;
    private float burnTimer;
    private GameObject activeFire;

    private readonly Collider[] hitBuffer = new Collider[32];
    private readonly HashSet<EnemyAI> damagedEnemies = new HashSet<EnemyAI>();

    private void Awake()
    {
        currentRadius = Mathf.Clamp(startRadius, 0.01f, maxRadius);
        UpdateSize();
    }

    private void Update()
    {
        currentRadius = Mathf.MoveTowards(
            currentRadius,
            maxRadius,
            spreadSpeed * Time.deltaTime
        );

        UpdateSize();

        if (!IsBurning)
            return;

        burnTimer -= Time.deltaTime;

        if (burnTimer <= 0f)
        {
            BurnOut();
            return;
        }

        DamageEnemies();
    }

    private void UpdateSize()
    {
        transform.localScale = new Vector3(
            currentRadius * 2f,
            thickness,
            currentRadius * 2f
        );
    }


    public void Ignite(Vector3 ignitionPoint)
    {
        if (IsBurning)
            return;

        IsBurning = true;

        ScentEmitter scent = GetComponent<ScentEmitter>();

        if (scent != null)
            scent.SetBurning(true);

        burnTimer = burnDuration;

        if (fireEffectPrefab != null)
        {
            activeFire = Instantiate(
                fireEffectPrefab,
                transform.position + Vector3.up * 0.05f,
                Quaternion.Euler(-90f, 0f, 0f)
            );

            OilFireVisual fireVisual =
                activeFire.GetComponent<OilFireVisual>();

            if (fireVisual != null)
            {
                fireVisual.Initialize(this);
            }
        }

        Debug.Log("Oil has caught fire!", this);
    }

    private void DamageEnemies()
    {
        damagedEnemies.Clear();

        Vector3 center = transform.position;
        Vector3 bottom = center + Vector3.up * 0.1f;
        Vector3 top = center + Vector3.up * damageHeight;

        int count = Physics.OverlapCapsuleNonAlloc(
            bottom,
            top,
            currentRadius,
            hitBuffer,
            enemyLayer,
            QueryTriggerInteraction.Collide
        );

        for (int i = 0; i < count; i++)
        {
            Collider hit = hitBuffer[i];

            if (hit == null)
                continue;

            EnemyAI enemy = hit.GetComponentInParent<EnemyAI>();

            if (enemy == null || enemy.IsDead())
                continue;

            if (!damagedEnemies.Add(enemy))
                continue;

            Vector3 enemyPosition = enemy.transform.position;
            Vector3 offset = enemyPosition - center;
            offset.y = 0f;

            if (offset.sqrMagnitude > currentRadius * currentRadius)
                continue;

            enemy.takeDamage(
                fireDamagePerSecond * Time.deltaTime
            );
        }
    }

    private void BurnOut()
    {
        IsBurning = false;

        if (activeFire != null)
            Destroy(activeFire);

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (activeFire != null)
            Destroy(activeFire);
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying)
            return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(
            transform.position,
            currentRadius
        );
    }
}
