using System.Collections.Generic;
using UnityEngine;

public class ChemicalArea : MonoBehaviour
{
    [Min(0.1f)] public float radius = 3f;
    [Min(0.1f)] public float lifetime = 30f;
    public Vector3 centerOffset = new Vector3(0f, 0.25f, 0f);
    public bool logChemical = true;
    private static readonly List<ChemicalArea> active = new List<ChemicalArea>();
    private float expires;
    public Vector3 Center => transform.position + centerOffset;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAreas() => active.Clear();

    private void OnEnable()
    {
        expires = Time.time + Mathf.Max(0.1f, lifetime);
        if (!active.Contains(this)) active.Add(this);
        if (logChemical) Debug.Log("[Chemical] Area created.", this);
    }

    private void Update()
    {
        if (Time.time >= expires) Destroy(gameObject);
    }

    private void OnDisable() => active.Remove(this);

    public static bool Overlaps(Vector3 center, float cloudRadius)
    {
        foreach (ChemicalArea area in active)
        {
            if (area == null || Time.time >= area.expires) continue;
            float combined = Mathf.Max(0.1f, area.radius) + cloudRadius;
            if ((area.Center - center).sqrMagnitude <= combined * combined) return true;
        }
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(Center, radius);
    }
}
