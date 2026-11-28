using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class EnemySmellSense : MonoBehaviour
{
    [Header("Detection")]
    [Min(0.1f)] public float scanInterval = 0.35f;
    [Min(0.1f)] public float recognitionThreshold = 1.1f;
    [Min(0f)] public float sensitivity = 1.6f;
    [Min(0f)] public float suspicionDecay = 0.4f;
    public bool debugSmell;

    public float Suspicion => suspicion;
    public ScentEmitter CurrentScent => trackedScent;

    private EnemyAI enemy;
    private ScentEmitter trackedScent;
    private ScentEmitter.ScentType trackedType;
    private readonly Dictionary<ScentEmitter, int> reportedSourceTypes = new Dictionary<ScentEmitter, int>();
    private readonly List<ScentEmitter> expiredSources = new List<ScentEmitter>();
    private float suspicion;
    private float nextScanTime;
    private float lastScanTime;
    private float nextCleanupTime;

    private void Awake()
    {
        enemy = GetComponent<EnemyAI>();
    }

    private void OnEnable()
    {
        suspicion = 0f;
        trackedScent = null;
        reportedSourceTypes.Clear();
        nextScanTime = Time.time + Random.Range(0f, scanInterval);
        lastScanTime = Time.time;
        nextCleanupTime = Time.time + 15f;
    }

    private void Update()
    {
        if (enemy == null || enemy.IsDead())
            return;

        if (Time.time < nextScanTime)
            return;

        float delta = Mathf.Max(0f, Time.time - lastScanTime);
        lastScanTime = Time.time;
        nextScanTime = Time.time + Mathf.Max(0.1f, scanInterval);

        if (Time.time >= nextCleanupTime)
        {
            CleanupDestroyedEmitters();
            nextCleanupTime = Time.time + 15f;
        }

        EnemyAI.Enemystate state = enemy.DebugState;
        if (enemy.HasVisualContact ||
            (state != EnemyAI.Enemystate.Patrolling && state != EnemyAI.Enemystate.Returning))
        {
            suspicion = Mathf.MoveTowards(suspicion, 0f, suspicionDecay * delta);
            trackedScent = null;
            return;
        }

        ScentEmitter best = null;
        float bestStrength = 0f;
        foreach (ScentEmitter emitter in ScentEmitter.ActiveEmitters)
        {
            if (emitter == null || !emitter.isActiveAndEnabled || !emitter.isActive)
                continue;

            int bit = 1 << (int)emitter.scentType;
            if (reportedSourceTypes.TryGetValue(emitter, out int reported) && (reported & bit) != 0)
                continue;

            float strength = emitter.GetScentStrength(transform.position);
            if (strength <= bestStrength)
                continue;

            best = emitter;
            bestStrength = strength;
        }

        if (best == null)
        {
            suspicion = Mathf.MoveTowards(suspicion, 0f, suspicionDecay * delta);
            trackedScent = null;
            return;
        }

        if (trackedScent != best || trackedType != best.scentType)
        {
            trackedScent = best;
            trackedType = best.scentType;
            suspicion = 0f;
        }

        suspicion += bestStrength * sensitivity * delta;
        if (suspicion < recognitionThreshold)
            return;

        if (!enemy.TryInvestigateScent(best))
        {
            suspicion = recognitionThreshold * 0.75f;
            return;
        }

        int currentBit = 1 << (int)best.scentType;
        if (!reportedSourceTypes.TryGetValue(best, out int currentMask))
            currentMask = 0;
        reportedSourceTypes[best] = currentMask | currentBit;

        if (debugSmell)
            Debug.Log($"{name}: Detected {best.scentType} at {best.transform.position}; investigating without revealing player.", this);

        suspicion = 0f;
        trackedScent = null;
    }

    private void CleanupDestroyedEmitters()
    {
        expiredSources.Clear();
        foreach (KeyValuePair<ScentEmitter, int> pair in reportedSourceTypes)
        {
            if (pair.Key == null)
                expiredSources.Add(pair.Key);
        }

        foreach (ScentEmitter source in expiredSources)
            reportedSourceTypes.Remove(source);
    }
}
