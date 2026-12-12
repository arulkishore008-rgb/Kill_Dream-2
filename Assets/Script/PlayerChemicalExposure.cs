using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(fpsmovement))]
public class PlayerChemicalExposure : MonoBehaviour
{
    public Transform breathingPoint;
    public Volume chemicalVolume;
    [Min(0f)] public float damagePerSecond = 5f;
    [Min(0f)] public float gracePeriod = 1f;
    [Min(0.1f)] public float damageInterval = 0.5f;
    [Min(0.01f)] public float fadeInSpeed = 1.5f;
    [Min(0.01f)] public float fadeOutSpeed = 2f;
    public bool logExposure;
    private fpsmovement player;
    private bool exposed;
    private float nextDamage;

    private void Awake()
    {
        player = GetComponent<fpsmovement>();
        if (chemicalVolume != null) chemicalVolume.weight = 0f;
    }

    private void Update()
    {
        Vector3 point = breathingPoint != null ? breathingPoint.position : player.Camera != null ? player.Camera.transform.position : transform.position + Vector3.up;
        bool inside = player.CurrentHealth > 0f && SmokeGrenade.ContainsToxicPoint(point);
        if (inside && !exposed)
        {
            nextDamage = Time.time + gracePeriod;
            if (logExposure) Debug.Log("[Chemical] Player suffocation started.", this);
        }
        if (!inside && exposed && logExposure) Debug.Log("[Chemical] Player suffocation ended.", this);
        exposed = inside;
        if (inside && Time.time >= nextDamage)
        {
            float interval = Mathf.Max(0.1f, damageInterval);
            nextDamage = Time.time + interval;
            player.TakeDamage(Mathf.Max(0f, damagePerSecond) * interval);
            if (player.CurrentHealth <= 0f) exposed = false;
        }
        if (chemicalVolume != null)
            chemicalVolume.weight = Mathf.MoveTowards(chemicalVolume.weight, exposed ? 1f : 0f,
                (exposed ? fadeInSpeed : fadeOutSpeed) * Time.deltaTime);
    }

    private void OnDisable()
    {
        exposed = false;
        if (chemicalVolume != null) chemicalVolume.weight = 0f;
    }
}
