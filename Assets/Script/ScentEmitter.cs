using System.Collections.Generic;
using UnityEngine;

public class ScentEmitter : MonoBehaviour
{
    public enum ScentType
    {
        Petrol,
        Smoke
    }

    private static readonly HashSet<ScentEmitter> emitters = new HashSet<ScentEmitter>();
    public static IReadOnlyCollection<ScentEmitter> ActiveEmitters => emitters;

    [Header("Scent Properties")]
    public ScentType scentType = ScentType.Petrol;
    [Min(0.1f)] public float detectionRadius = 6f;
    [Min(0f)] public float intensity = 0.6f;
    public bool isActive = true;

    private void OnEnable()
    {
        emitters.Add(this);
    }

    private void OnDisable()
    {
        emitters.Remove(this);
    }

    public void SetBurning(bool burning)
    {
        scentType = burning ? ScentType.Smoke : ScentType.Petrol;
        detectionRadius = burning ? 12f : 6f;
        intensity = burning ? 1f : 0.6f;
    }

    public float GetScentStrength(Vector3 enemyPosition)
    {
        if (!isActive || !isActiveAndEnabled)
            return 0f;

        float radius = Mathf.Max(0.1f, detectionRadius);
        float distance = Vector3.Distance(transform.position, enemyPosition);
        if (distance >= radius)
            return 0f;

        return intensity * (1f - distance / radius);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = scentType == ScentType.Petrol ? Color.yellow : Color.gray;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
