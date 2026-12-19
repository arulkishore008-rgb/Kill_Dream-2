using System;
using UnityEngine;

public class EquippableGun : MonoBehaviour
{
    public event Action<int, int> OnAmmoChanged;

    [Header("Hitscan Weapon")]
    public float damage = 20f;
    public float shotsPerSecond = 8f;
    public float range = 100f;
    public bool automaticFire = true;
    [Min(0f)] public float hipSpread = 1.5f;
    [Min(0f)] public float aimSpread = 0.15f;
    public float recoilPerShot = 1.2f;

    [Header("Magazine & Reserve Ammo")]
    [Min(1)] public int magazineCapacity = 30;
    [Min(0)] public int magazineAmmo = 30;
    [Min(0)] public int maxReserveAmmo = 90;
    [Min(0)] public int reserveAmmo = 90;
    [Min(0.1f)] public float reloadDuration = 1.4f;
    public AudioSource emptyClickAudio;
    public AudioSource reloadAudio;

    [Header("Aim-Down-Sights / Hand Holder Offset")]
    [Tooltip("Added to the Hand transform's initial local position while aiming.")]
    public Vector3 adsLocalPositionOffset = new Vector3(0f, -0.10f, 0.12f);
    [Tooltip("Rotation offset applied to the Hand transform's initial local rotation.")]
    public Vector3 adsLocalEulerOffset;

    [Header("Weapon-only Visuals and Audio")]
    public Transform muzzle;
    public ParticleSystem muzzleFlash;
    public GameObject impactEffect;
    public AudioSource fireAudio;

    private bool isReloading;
    private float reloadEndTime;

    public bool IsReloading => isReloading;
    public bool HasMagazineAmmo => magazineAmmo > 0;
    public bool CanReload => !isReloading && magazineAmmo < magazineCapacity && reserveAmmo > 0;
    public bool IsReserveFull => reserveAmmo >= maxReserveAmmo;

    private void OnEnable()
    {
        isReloading = false;
        NotifyAmmoChanged();
    }

    private void OnDisable()
    {
        isReloading = false;
    }

    private void Update()
    {
        if (isReloading && Time.time >= reloadEndTime)
        {
            CompleteReload();
        }
    }

    public bool TryConsumeAmmo(int amount = 1)
    {
        if (isReloading)
            return false;

        if (magazineAmmo < amount)
        {
            if (emptyClickAudio != null && !emptyClickAudio.isPlaying)
                emptyClickAudio.Play();

            return false;
        }

        magazineAmmo -= amount;
        NotifyAmmoChanged();
        return true;
    }

    public bool TryStartReload()
    {
        if (!CanReload)
            return false;

        isReloading = true;
        reloadEndTime = Time.time + Mathf.Max(0.05f, reloadDuration);

        if (reloadAudio != null)
            reloadAudio.Play();

        return true;
    }

    public void CancelReload()
    {
        isReloading = false;
    }

    private void CompleteReload()
    {
        isReloading = false;
        int needed = magazineCapacity - magazineAmmo;
        int transfer = Mathf.Min(needed, reserveAmmo);
        if (transfer <= 0)
            return;

        magazineAmmo += transfer;
        reserveAmmo -= transfer;
        NotifyAmmoChanged();
    }

    public int AddReserveAmmo(int amount)
    {
        if (amount <= 0 || IsReserveFull)
            return 0;

        int previousReserve = reserveAmmo;
        reserveAmmo = Mathf.Clamp(reserveAmmo + amount, 0, maxReserveAmmo);

        int added = reserveAmmo - previousReserve;
        if (added > 0)
            NotifyAmmoChanged();

        return added;
    }

    public void SetAmmoState(int mag, int reserve)
    {
        magazineAmmo = Mathf.Clamp(mag, 0, magazineCapacity);
        reserveAmmo = Mathf.Clamp(reserve, 0, maxReserveAmmo);
        NotifyAmmoChanged();
    }

    public void NotifyAmmoChanged()
    {
        OnAmmoChanged?.Invoke(magazineAmmo, reserveAmmo);
    }

    private void OnValidate()
    {
        shotsPerSecond = Mathf.Max(0.1f, shotsPerSecond);
        range = Mathf.Max(1f, range);
        hipSpread = Mathf.Max(0f, hipSpread);
        aimSpread = Mathf.Max(0f, aimSpread);
        magazineCapacity = Mathf.Max(1, magazineCapacity);
        magazineAmmo = Mathf.Clamp(magazineAmmo, 0, magazineCapacity);
        maxReserveAmmo = Mathf.Max(0, maxReserveAmmo);
        reserveAmmo = Mathf.Clamp(reserveAmmo, 0, maxReserveAmmo);
        reloadDuration = Mathf.Max(0.1f, reloadDuration);
    }
}