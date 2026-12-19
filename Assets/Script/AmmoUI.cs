using TMPro;
using UnityEngine;

public class AmmoUI : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Leave empty — fpsmovement.SetEquippedGun assigns the live weapon automatically.")]
    [SerializeField] private EquippableGun targetGun;
    [Tooltip("Parent panel (e.g., Canvas > HUD > Ammo panel) hidden when no firearm is equipped.")]
    [SerializeField] private GameObject ammoPanel;
    [SerializeField] private TMP_Text magazineAmmoText;
    [SerializeField] private TMP_Text reserveAmmoText;

    [Header("Display Formatting")]
    [SerializeField] private string magazineFormat = "{0}";
    [SerializeField] private string reserveFormat = "/ {0}";
    [SerializeField] private bool hideWhenUnarmed = true;

    private void Awake()
    {
        if (ammoPanel == null && magazineAmmoText != null)
            ammoPanel = magazineAmmoText.transform.parent != null
                ? magazineAmmoText.transform.parent.gameObject
                : magazineAmmoText.gameObject;

        SetPanelVisible(!hideWhenUnarmed || targetGun != null);
    }

    private void OnEnable()
    {
        Subscribe(targetGun);
    }

    private void OnDisable()
    {
        Unsubscribe(targetGun);
    }

    public void SetTargetGun(EquippableGun newGun)
    {
        if (targetGun == newGun)
        {
            if (newGun != null)
                UpdateAmmoDisplay(newGun.magazineAmmo, newGun.reserveAmmo);
            else
                SetPanelVisible(!hideWhenUnarmed);
            return;
        }

        Unsubscribe(targetGun);
        targetGun = newGun;
        Subscribe(targetGun);
    }

    private void Subscribe(EquippableGun gun)
    {
        if (gun == null)
        {
            SetPanelVisible(!hideWhenUnarmed);
            return;
        }

        SetPanelVisible(true);
        gun.OnAmmoChanged += UpdateAmmoDisplay;
        UpdateAmmoDisplay(gun.magazineAmmo, gun.reserveAmmo);
    }

    private void Unsubscribe(EquippableGun gun)
    {
        if (gun != null)
            gun.OnAmmoChanged -= UpdateAmmoDisplay;
    }

    private void UpdateAmmoDisplay(int magazine, int reserve)
    {
        if (magazineAmmoText != null)
            magazineAmmoText.text = string.Format(magazineFormat, magazine);

        if (reserveAmmoText != null)
            reserveAmmoText.text = string.Format(reserveFormat, reserve);
    }

    private void SetPanelVisible(bool visible)
    {
        if (ammoPanel != null && ammoPanel.activeSelf != visible)
            ammoPanel.SetActive(visible);
    }
}