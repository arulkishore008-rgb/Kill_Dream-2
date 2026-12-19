using System.Collections.Generic;
using UnityEngine;
using static Interfaces;

/// <summary>
/// A conductive section of water or another explicitly connected conductor.
/// Place this on a dedicated trigger-volume GameObject with a BoxCollider.
/// Connected nodes form an undirected network: adding A to B is enough.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class ElectricalConductor : MonoBehaviour, Ishockable
{
    [Header("Conductive Network")]
    [Tooltip("Other conductive sections connected to this one. Connections work in both directions.")]
    [SerializeField] private List<ElectricalConductor> connectedConductors = new List<ElectricalConductor>();

    [Tooltip("The BoxCollider defining the area in which enemies/devices can be shocked.")]
    [SerializeField] private BoxCollider shockVolume;

    [Tooltip("Only colliders on these layers are considered for shock exposure.")]
    [SerializeField] private LayerMask shockableLayers = ~0;

    [Header("Feedback")]
    [SerializeField] private GameObject shockEffectPrefab;
    [Min(0.1f)] [SerializeField] private float effectLifetime = 2f;
    [SerializeField] private bool logShockEvents = true;

    private static readonly HashSet<ElectricalConductor> ActiveConductors =
        new HashSet<ElectricalConductor>();

    private void Reset()
    {
        shockVolume = GetComponent<BoxCollider>();
        if (shockVolume != null)
            shockVolume.isTrigger = true;
    }

    private void Awake()
    {
        if (shockVolume == null)
            shockVolume = GetComponent<BoxCollider>();

        if (shockVolume != null && !shockVolume.isTrigger)
        {
            Debug.LogWarning(
                name + ": ElectricalConductor's BoxCollider should be a trigger volume. It will not block movement.",
                this);
            shockVolume.isTrigger = true;
        }
    }

    private void OnEnable()
    {
        ActiveConductors.Add(this);
    }

    private void OnDisable()
    {
        ActiveConductors.Remove(this);
    }

    /// <summary>
    /// Allows the existing Taser direct-hit path to shock a conductor without
    /// changing Taser.cs. The discharge then travels through connected nodes.
    /// </summary>
    public void Recieveshock(float shockPower)
    {
        if (shockPower <= 0f || !isActiveAndEnabled)
            return;

        List<Ishockable> startingTargets = new List<Ishockable>(1) { this };
        Discharge(startingTargets, shockPower);
    }

    /// <summary>
    /// Shared entry point for an area discharge. Passing all initial targets
    /// together ensures an enemy hit directly and through water is only shocked once.
    /// </summary>
    public static void Discharge(IEnumerable<Ishockable> initialTargets, float shockPower)
    {
        if (initialTargets == null || shockPower <= 0f)
            return;

        HashSet<Ishockable> shockedTargets = new HashSet<Ishockable>();
        HashSet<ElectricalConductor> visitedConductors = new HashSet<ElectricalConductor>();
        Queue<ElectricalConductor> pendingConductors = new Queue<ElectricalConductor>();

        foreach (Ishockable target in initialTargets)
        {
            if (target == null)
                continue;

            ElectricalConductor conductor = target as ElectricalConductor;
            if (conductor != null)
            {
                pendingConductors.Enqueue(conductor);
            }
            else if (shockedTargets.Add(target))
            {
                target.Recieveshock(shockPower);
            }
        }

        while (pendingConductors.Count > 0)
        {
            ElectricalConductor current = pendingConductors.Dequeue();
            if (current == null || !current.isActiveAndEnabled || !visitedConductors.Add(current))
                continue;

            current.PlayShockEffect();
            int affectedCount = current.ShockObjectsInside(shockPower, shockedTargets);

            if (current.logShockEvents)
            {
                Debug.Log(
                    "[Electrical] " + current.name + " conducted a shock to " + affectedCount + " new target(s).",
                    current);
            }

            foreach (ElectricalConductor connected in current.GetConnectedConductors())
            {
                if (connected != null && !visitedConductors.Contains(connected))
                    pendingConductors.Enqueue(connected);
            }
        }
    }

    private int ShockObjectsInside(float shockPower, HashSet<Ishockable> alreadyShocked)
    {
        if (shockVolume == null)
            return 0;

        Transform volumeTransform = shockVolume.transform;
        Vector3 scale = volumeTransform.lossyScale;
        Vector3 halfExtents = Vector3.Scale(
            shockVolume.size * 0.5f,
            new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        Vector3 worldCenter = volumeTransform.TransformPoint(shockVolume.center);

        Collider[] overlaps = Physics.OverlapBox(
            worldCenter,
            halfExtents,
            volumeTransform.rotation,
            shockableLayers,
            QueryTriggerInteraction.Collide);

        int affectedCount = 0;
        foreach (Collider overlap in overlaps)
        {
            if (overlap == null || overlap == shockVolume)
                continue;

            // A conductor is only reached through an explicit network connection,
            // never merely because two trigger volumes happen to overlap.
            Ishockable target = overlap.GetComponentInParent<Ishockable>();
            if (target == null || target is ElectricalConductor)
                continue;

            if (alreadyShocked.Add(target))
            {
                target.Recieveshock(shockPower);
                affectedCount++;
            }
        }

        return affectedCount;
    }

    private IEnumerable<ElectricalConductor> GetConnectedConductors()
    {
        // Outgoing references.
        for (int i = 0; i < connectedConductors.Count; i++)
        {
            ElectricalConductor connected = connectedConductors[i];
            if (connected != null && connected != this && connected.isActiveAndEnabled)
                yield return connected;
        }

        // Incoming references make the graph undirected without requiring both
        // nodes to be configured twice in the Inspector.
        foreach (ElectricalConductor candidate in ActiveConductors)
        {
            if (candidate == null || candidate == this || !candidate.isActiveAndEnabled)
                continue;

            if (candidate.connectedConductors != null && candidate.connectedConductors.Contains(this))
                yield return candidate;
        }
    }

    private void PlayShockEffect()
    {
        if (shockEffectPrefab == null)
            return;

        GameObject effect = Instantiate(shockEffectPrefab, shockVolume != null ? shockVolume.bounds.center : transform.position,
            Quaternion.identity);
        Destroy(effect, Mathf.Max(0.1f, effectLifetime));
    }

    private void OnValidate()
    {
        if (shockVolume == null)
            shockVolume = GetComponent<BoxCollider>();

        if (shockVolume != null)
            shockVolume.isTrigger = true;

        if (connectedConductors == null)
            connectedConductors = new List<ElectricalConductor>();

        HashSet<ElectricalConductor> unique = new HashSet<ElectricalConductor>();
        for (int i = connectedConductors.Count - 1; i >= 0; i--)
        {
            ElectricalConductor candidate = connectedConductors[i];
            if (candidate == null || candidate == this || !unique.Add(candidate))
                connectedConductors.RemoveAt(i);
        }
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider volume = shockVolume != null ? shockVolume : GetComponent<BoxCollider>();
        if (volume == null)
            return;

        Gizmos.color = Color.cyan;
        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.matrix = volume.transform.localToWorldMatrix;
        Gizmos.DrawWireCube(volume.center, volume.size);
        Gizmos.matrix = previousMatrix;
    }
}
