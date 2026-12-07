using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class SmokeGrenade : MonoBehaviour
{
    [Header("Smoke Settings")]
    [Min(0f)] public float fuseDelay = 1.5f;
    [Min(0.1f)] public float smokeRadius = 4f;
    [Min(0.1f)] public float smokeDuration = 12f;
    public Vector3 cloudOffset = new Vector3(0f, 1f, 0f);
    public GameObject smokeEffectPrefab;
    public AudioSource activationAudio;
    public bool logSmoke;

    private static readonly List<SmokeGrenade> activeClouds = new List<SmokeGrenade>();
    private bool armed;
    private bool activeCloud;
    private float activateAt;
    private float expireAt;
    private Vector3 cloudCenter;
    private GameObject smokeEffect;

    public bool IsSmokeActive => activeCloud && Time.time < expireAt;
    public Vector3 CloudCenter => activeCloud ? cloudCenter : transform.position + cloudOffset;
    public float CloudRadius => Mathf.Max(0.1f, smokeRadius);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetClouds() => activeClouds.Clear();

    public void Arm()
    {
        if (armed || activeCloud) return;
        armed = true;
        activateAt = Time.time + Mathf.Max(0f, fuseDelay);
    }

    private void Update()
    {
        if (armed && !activeCloud && Time.time >= activateAt)
            Deploy();
        if (activeCloud && Time.time >= expireAt)
        {
            ClearCloud();
            Destroy(gameObject);
        }
    }

    private void Deploy()
    {
        armed = false;
        cloudCenter = transform.position + cloudOffset;
        expireAt = Time.time + Mathf.Max(0.1f, smokeDuration);
        activeCloud = true;
        activeClouds.Add(this);

        if (smokeEffectPrefab != null)
        {
            smokeEffect = Instantiate(smokeEffectPrefab, cloudCenter, Quaternion.identity);
            foreach (ParticleSystem ps in smokeEffect.GetComponentsInChildren<ParticleSystem>(true))
                ps.Play();
        }
        else Debug.LogWarning("[Smoke] Assign a smoke effect prefab. The AI cloud is active but has no visuals.", this);

        if (activationAudio != null && activationAudio.clip != null)
            activationAudio.PlayOneShot(activationAudio.clip);
        if (logSmoke) Debug.Log("[Smoke] Cloud deployed.", this);
    }

    public static bool ContainsPoint(Vector3 point)
    {
        foreach (SmokeGrenade cloud in activeClouds)
            if (cloud != null && cloud.IsSmokeActive &&
                (point - cloud.cloudCenter).sqrMagnitude <= cloud.CloudRadius * cloud.CloudRadius)
                return true;
        return false;
    }

    public static bool BlocksVision(Vector3 from, Vector3 to)
    {
        Vector3 segment = to - from;
        float lengthSquared = segment.sqrMagnitude;
        foreach (SmokeGrenade cloud in activeClouds)
        {
            if (cloud == null || !cloud.IsSmokeActive) continue;
            float t = lengthSquared > 0.000001f
                ? Mathf.Clamp01(Vector3.Dot(cloud.cloudCenter - from, segment) / lengthSquared)
                : 0f;
            Vector3 nearest = from + segment * t;
            if ((nearest - cloud.cloudCenter).sqrMagnitude <= cloud.CloudRadius * cloud.CloudRadius)
                return true;
        }
        return false;
    }

    private void ClearCloud()
    {
        activeClouds.Remove(this);
        activeCloud = false;
        armed = false;
        if (smokeEffect != null) Destroy(smokeEffect);
        smokeEffect = null;
    }

    private void OnDisable() => ClearCloud();

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.gray;
        Gizmos.DrawWireSphere(CloudCenter, CloudRadius);
    }
}
