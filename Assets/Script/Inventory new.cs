using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-50)]
public class Inventorynew : MonoBehaviour
{
    public static Inventorynew instance;

    private struct SavedWeaponAmmo
    {
        public int magazine;
        public int reserve;
    }

    [Header("Hand Equip Pose Rig")]
    [SerializeField] private FirstPersonHandPoseRig handPoseRig;

    [Header("Eight-Slot Hotbar")]
    public GameObject InventorySlotParent;
    public Transform Hand;
    public float equippedOpacity = 0.95f;
    public float NormalOpacity = 0.5f;
    public bool scrollSkipsEmptySlots = true;

    [Header("HUD")]
    [Tooltip("UI Image inside Canvas > HUD > Panel > Icon.")]
    [SerializeField] private Image EquippedItemIcon;
    [Tooltip("TMP_Text inside Canvas > HUD > Panel > ItemCountText showing stack quantity (e.g., x3).")]
    [SerializeField] private TMP_Text EquippedItemCountText;
    [Tooltip("{0} = stack count, {1} = item name. Use \"x{0}\" for \"x3\" or \"{1} x{0}\" for \"Grenade x3\".")]
    [SerializeField] private string countFormat = "x{0}";
    [Tooltip("Hide the count text when holding 1 item (SMG, Knife) and show it when holding 2 or more (Grenade x3).")]
    [SerializeField] private bool hideCountWhenSingle = true;

    [Header("Pickup Notification HUD")]
    [Tooltip("TMP_Text inside Canvas > HUD > PickupNotificationText.")]
    [SerializeField] private TMP_Text pickupNotificationText;
    [Tooltip("{0} = item name, {1} = picked up amount.")]
    [SerializeField] private string pickupFormat = "Picked up {0} x{1}";
    [Min(0.2f)][SerializeField] private float pickupDisplayDuration = 2f;
    [Min(0.05f)][SerializeField] private float pickupFadeDuration = 0.4f;

    [Header("SMG Hand Placement")]
    [Tooltip("Drag the SMG item used by the hotbar here.")]
    [SerializeField] private Items smgItem;
    [Tooltip("Move the SMG and both grips in holder axes, in metres. Negative Z brings them closer.")]
    [SerializeField] private Vector3 smgHoldOffset;
    [Tooltip("Move only the left wrist in SMG axes, in metres. Negative Z slides it toward the stock.")]
    [SerializeField] private Vector3 leftGripOffset;

    private Items heldGunItem;
    private Transform heldLeftGrip;
    private Vector3 mountedLocalPosition;
    private Vector3 authoredGripPosition;
    private bool offsetsApplied;
    private bool heldItemHiddenForLadder;

    [Header("Initial Loadout - Assign Three Weapon Items")]
    public Items[] startingWeapons = new Items[3];

    [Header("Pickup and Drop")]
    public Camera playerCamera;
    public float PickupRange = 4f;
    public LayerMask pickupRayMask = ~0;
    public Material HighlightMaterial;
    public float dropDistance = 1.5f;
    public float dropImpulse = 3f;

    [Header("Legacy Inventory List (read-only mirror of occupied slots)")]
    public List<Items> InventoryList = new List<Items>();

    private readonly List<Inventoryslot> inventoryslots = new List<Inventoryslot>();
    private readonly Dictionary<Items, SavedWeaponAmmo> savedAmmoByWeapon = new Dictionary<Items, SavedWeaponAmmo>();
    private int InventoryIndex;
    private GameObject CurrentHandItem;
    private EquippableGun currentEquippedGun;
    private PickupItem lookedAtItem;
    private Renderer highlightedRenderer;
    private Material[] savedMaterials;
    private fpsmovement playerMovement;
    private Items lastHudItem;
    private int lastHudAmount = -1;
    private float pickupNotificationTimer;

    public bool IsOpen => false;
    public int SelectedIndex => InventoryIndex;
    public bool IsLookingAtPickup => lookedAtItem != null;
    public GameObject CurrentHeldObject => CurrentHandItem;
    public EquippableGun CurrentEquippedGun => currentEquippedGun;
    public Items SelectedItem => GetSelectedItem();

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogWarning("More than one Inventorynew exists. Keep a single player inventory.", this);
        }
        instance = this;
        playerMovement = GetComponent<fpsmovement>();

        if (handPoseRig == null) handPoseRig = GetComponent<FirstPersonHandPoseRig>();

        if (playerCamera == null && playerMovement != null) playerCamera = playerMovement.Camera;
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();

        if (pickupNotificationText != null)
        {
            pickupNotificationText.alpha = 0f;
            pickupNotificationText.gameObject.SetActive(false);
        }

        if (InventorySlotParent == null)
        {
            Debug.LogError("Assign InventorySlotParent with the eight Inventoryslot components.", this);
            enabled = false;
            return;
        }

        Inventoryslot[] discovered = InventorySlotParent.GetComponentsInChildren<Inventoryslot>(true);
        for (int i = 0; i < Mathf.Min(8, discovered.Length); i++) inventoryslots.Add(discovered[i]);
        if (discovered.Length > 8)
            Debug.LogWarning("More than eight hotbar Inventoryslot components were found. Only the first eight will be used.", this);
        if (inventoryslots.Count < 8)
            Debug.LogWarning("Eight hotbar slots are recommended. Found: " + inventoryslots.Count, this);
        if (Hand == null)
            Debug.LogError("Assign Hand to the transform that holds equipped hand prefabs.", this);
    }

    private void Start()
    {
        for (int i = 0; i < inventoryslots.Count; i++)
        {
            Items weapon = (i < 3 && startingWeapons != null && i < startingWeapons.Length)
                ? startingWeapons[i] : null;
            if (weapon == null)
            {
                inventoryslots[i].ClearSlot();
                continue;
            }
            inventoryslots[i].SetItem(weapon, 1);
            if (weapon.handPrefab == null || weapon.handPrefab.GetComponentInChildren<EquippableGun>(true) == null)
                Debug.LogWarning("Starting item " + weapon.name + " has no EquippableGun on its handPrefab; it will not aim or shoot.", this);
        }
        RefreshInventoryList();
        SelectSlot(0, true);
    }

    private void Update()
    {
        UpdateSmgPlacement();
        bool climbing = playerMovement != null && playerMovement.IsClimbing;
        if (climbing)
        {
            ClearHighlight();
        }
        else
        {
            DetectLookedAtItem();
            Pickup();
            HandleHotbar();
            HandleDropEquippeditem();
        }
        SyncEquippedItemHUD();
        UpdatePickupNotification();
    }

    public void SetHeldItemVisible(bool visible)
    {
        heldItemHiddenForLadder = !visible;
        if (CurrentHandItem != null && CurrentHandItem.activeSelf != visible)
            CurrentHandItem.SetActive(visible);

        handPoseRig?.SetHiddenForLadder(!visible);

        if (!visible)
            ClearHighlight();
    }
    public void ShowPickupNotification(string itemName, int amount)
    {
        if (pickupNotificationText == null || string.IsNullOrWhiteSpace(itemName) || amount <= 0)
            return;

        pickupNotificationText.text = string.Format(pickupFormat, itemName, amount);
        pickupNotificationText.alpha = 1f;
        pickupNotificationText.gameObject.SetActive(true);
        pickupNotificationTimer = Mathf.Max(0.2f, pickupDisplayDuration) + Mathf.Max(0.05f, pickupFadeDuration);
    }

    private void UpdatePickupNotification()
    {
        if (pickupNotificationText == null || pickupNotificationTimer <= 0f)
            return;

        pickupNotificationTimer -= Time.deltaTime;
        if (pickupNotificationTimer <= 0f)
        {
            pickupNotificationTimer = 0f;
            pickupNotificationText.alpha = 0f;
            pickupNotificationText.gameObject.SetActive(false);
            return;
        }

        float fadeDuration = Mathf.Max(0.05f, pickupFadeDuration);
        pickupNotificationText.alpha = pickupNotificationTimer < fadeDuration
            ? Mathf.Clamp01(pickupNotificationTimer / fadeDuration)
            : 1f;
    }

    public void HandleHotbar()
    {
        int count = Mathf.Min(8, inventoryslots.Count);
        for (int i = 0; i < count; i++)
        {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)))
            {
                SelectSlot(i);
                return;
            }
        }

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) < 0.001f || count == 0) return;

        int direction = scroll > 0f ? -1 : 1;
        for (int step = 1; step <= count; step++)
        {
            int candidate = (InventoryIndex + direction * step + count * 2) % count;
            if (!scrollSkipsEmptySlots || inventoryslots[candidate].Hasitem())
            {
                SelectSlot(candidate);
                return;
            }
        }
    }

    public void SelectSlot(int index, bool force = false)
    {
        if (index < 0 || index >= inventoryslots.Count || index >= 8) return;
        if (index == InventoryIndex && !force) return;
        InventoryIndex = index;
        Equipping();
        HotbarOpacity();
    }

    public void HotbarOpacity()
    {
        for (int i = 0; i < inventoryslots.Count; i++)
        {
            Image background = inventoryslots[i].GetComponent<Image>();
            if (background == null) continue;
            Color color = background.color;
            color.a = i == InventoryIndex ? equippedOpacity : NormalOpacity;
            background.color = color;
        }
    }

    private void SyncEquippedItemHUD()
    {
        Items currentItem = GetSelectedItem();
        int currentAmount = GetEquippedItemAmount();
        if (currentItem != lastHudItem || currentAmount != lastHudAmount)
            UpdateEquippedItemHUD();
    }

    public void UpdateEquippedItemHUD()
    {
        Items item = GetSelectedItem();
        int amount = GetEquippedItemAmount();
        lastHudItem = item;
        lastHudAmount = amount;

        if (EquippedItemIcon != null)
        {
            if (item != null && item.icon != null)
            {
                EquippedItemIcon.sprite = item.icon;
                EquippedItemIcon.enabled = true;
            }
            else
            {
                EquippedItemIcon.sprite = null;
                EquippedItemIcon.enabled = false;
            }
        }

        if (EquippedItemCountText != null)
        {
            bool showCount = item != null && amount > 0 && (!hideCountWhenSingle || amount > 1);
            if (showCount)
            {
                EquippedItemCountText.text = string.Format(countFormat, amount, item.name);
                EquippedItemCountText.enabled = true;
            }
            else
            {
                EquippedItemCountText.text = string.Empty;
                EquippedItemCountText.enabled = false;
            }
        }
    }

    private void SaveActiveGunAmmo()
    {
        if (heldGunItem == null || currentEquippedGun == null)
            return;

        savedAmmoByWeapon[heldGunItem] = new SavedWeaponAmmo
        {
            magazine = currentEquippedGun.magazineAmmo,
            reserve = currentEquippedGun.reserveAmmo
        };
    }

    public void Equipping()
    {


        SaveActiveGunAmmo();

        heldGunItem = null;
        heldLeftGrip = null;
        currentEquippedGun = null;
        offsetsApplied = false;

        if (playerMovement != null) playerMovement.SetEquippedGun(null, Hand);
        if (CurrentHandItem != null)
        {
            Destroy(CurrentHandItem);
            CurrentHandItem = null;
        }

        Items item = GetSelectedItem();
        UpdateEquippedItemHUD();

        if (item == null || item.handPrefab == null || Hand == null)
        {
            handPoseRig?.NotifyUnequipped();
            return;
        }

        if (item == null || item.handPrefab == null || Hand == null) return;

        CurrentHandItem = Instantiate(item.handPrefab, Hand);
        CurrentHandItem.transform.localPosition = Vector3.zero;
        CurrentHandItem.transform.localRotation = Quaternion.identity;

        EquippableGun gun = CurrentHandItem.GetComponentInChildren<EquippableGun>(true);
        currentEquippedGun = gun;
        heldGunItem = item;

        if (gun != null)
        {
            if (savedAmmoByWeapon.TryGetValue(item, out SavedWeaponAmmo stored))
            {
                gun.SetAmmoState(stored.magazine, stored.reserve);
            }
            else
            {
                savedAmmoByWeapon[item] = new SavedWeaponAmmo
                {
                    magazine = gun.magazineAmmo,
                    reserve = gun.reserveAmmo
                };
                gun.NotifyAmmoChanged();
            }
        }

        Transform holder = Hand;
        if (gun != null && playerMovement != null && playerMovement.TryGetComponent(out WeaponHandIK handIK))
            holder = handIK.MountGun(gun, CurrentHandItem.transform, Hand);
        if (gun != null && holder != Hand)
        {
            mountedLocalPosition = CurrentHandItem.transform.localPosition;
            heldLeftGrip = gun.transform.Find("KD_LeftWrist");
            if (heldLeftGrip != null) authoredGripPosition = heldLeftGrip.localPosition;
            UpdateSmgPlacement();
        }
        if (heldItemHiddenForLadder && CurrentHandItem != null)
            CurrentHandItem.SetActive(false);
        if (playerMovement != null) playerMovement.SetEquippedGun(gun, holder);
        handPoseRig?.NotifyEquipped(CurrentHandItem, gun != null);
    }

    public int AddReserveAmmo(int amount, Items targetWeaponItem = null)
    {
        if (amount <= 0) return 0;

        if (currentEquippedGun != null && (targetWeaponItem == null || heldGunItem == targetWeaponItem))
        {
            int added = currentEquippedGun.AddReserveAmmo(amount);
            if (added > 0)
                SaveActiveGunAmmo();
            return added;
        }

        if (targetWeaponItem != null && targetWeaponItem.handPrefab != null && HasItemInHotbar(targetWeaponItem))
        {
            EquippableGun prefabGun = targetWeaponItem.handPrefab.GetComponentInChildren<EquippableGun>(true);
            if (prefabGun == null) return 0;

            SavedWeaponAmmo state = savedAmmoByWeapon.TryGetValue(targetWeaponItem, out SavedWeaponAmmo stored)
                ? stored
                : new SavedWeaponAmmo { magazine = prefabGun.magazineAmmo, reserve = prefabGun.reserveAmmo };

            int clampedReserve = Mathf.Clamp(state.reserve + amount, 0, prefabGun.maxReserveAmmo);
            int added = clampedReserve - state.reserve;
            if (added > 0)
            {
                state.reserve = clampedReserve;
                savedAmmoByWeapon[targetWeaponItem] = state;
            }
            return added;
        }

        return 0;
    }

    private bool HasItemInHotbar(Items item)
    {
        foreach (Inventoryslot slot in inventoryslots)
            if (slot.Hasitem() && slot.GetItem() == item) return true;
        return false;
    }

    private void UpdateSmgPlacement()
    {
        if (heldGunItem == null || CurrentHandItem == null) return;
        bool selected = heldGunItem == smgItem;
        if (!selected && !offsetsApplied) return;

        Transform model = CurrentHandItem.transform;
        model.localPosition = mountedLocalPosition + MetresInParent(model.parent, selected ? smgHoldOffset : Vector3.zero);
        if (heldLeftGrip != null)
            heldLeftGrip.localPosition = authoredGripPosition + MetresInParent(heldLeftGrip.parent, selected ? leftGripOffset : Vector3.zero);
        offsetsApplied = selected;
    }

    private static Vector3 MetresInParent(Transform parent, Vector3 metres)
    {
        return parent.InverseTransformVector(parent.rotation * metres);
    }

    private Items GetSelectedItem()
    {
        if (InventoryIndex < 0 || InventoryIndex >= inventoryslots.Count) return null;
        Inventoryslot slot = inventoryslots[InventoryIndex];
        return slot.Hasitem() ? slot.GetItem() : null;
    }

    public void AddItem(Items itemToAdd, int amount)
    {
        int added = TryAddItem(itemToAdd, amount);
        if (added < amount)
            Debug.Log("Inventory full. Could not add " + (amount - added) + " units.", this);
    }

    public int TryAddItem(Items itemToAdd, int amount)
    {
        if (itemToAdd == null || amount <= 0) return 0;
        int remaining = amount;
        int stackLimit = Mathf.Max(1, itemToAdd.maxStacksize);

        foreach (Inventoryslot slot in inventoryslots)
        {
            if (!slot.Hasitem() || slot.GetItem() != itemToAdd) continue;
            int free = stackLimit - slot.GetAmount();
            if (free <= 0) continue;
            int toAdd = Mathf.Min(free, remaining);
            slot.SetItem(itemToAdd, slot.GetAmount() + toAdd);
            remaining -= toAdd;
            if (remaining == 0) break;
        }

        if (remaining > 0)
        {
            foreach (Inventoryslot slot in inventoryslots)
            {
                if (slot.Hasitem()) continue;
                int toAdd = Mathf.Min(stackLimit, remaining);
                slot.SetItem(itemToAdd, toAdd);
                remaining -= toAdd;
                if (remaining == 0) break;
            }
        }

        int inserted = amount - remaining;
        if (inserted > 0)
        {
            RefreshInventoryList();
            Items newSelectedItem = GetSelectedItem();
            if (CurrentHandItem == null && newSelectedItem != null)
                Equipping();
            else
                UpdateEquippedItemHUD();
        }
        return inserted;
    }

    public void AddItemToInventory(Items newItem) => AddItem(newItem, 1);

    private void RefreshInventoryList()
    {
        InventoryList.Clear();
        foreach (Inventoryslot slot in inventoryslots)
            if (slot.Hasitem()) InventoryList.Add(slot.GetItem());
    }

    public void Pickup()
    {
        if (lookedAtItem == null || !Input.GetKeyDown(KeyCode.E)) return;
        Items itemData = lookedAtItem.item;
        int originalAmount = lookedAtItem.amount;
        if (itemData == null || originalAmount <= 0) return;

        int added = TryAddItem(itemData, originalAmount);
        if (added == 0)
        {
            Debug.Log("Inventory is full. Pickup remains in the world.", this);
            return;
        }

        ShowPickupNotification(itemData.name, added);

        PickupItem picked = lookedAtItem;
        if (added >= originalAmount)
        {
            SetHighlightedItem(null);
            Destroy(picked.gameObject);
        }
        else
        {
            picked.amount = originalAmount - added;
        }
    }

    private void DetectLookedAtItem()
    {
        PickupItem found = null;
        if (playerCamera != null && Physics.Raycast(playerCamera.transform.position,
            playerCamera.transform.forward, out RaycastHit hit, PickupRange,
            pickupRayMask, QueryTriggerInteraction.Ignore))
        {
            found = hit.collider.GetComponentInParent<PickupItem>();
        }
        SetHighlightedItem(found);
    }

    private void SetHighlightedItem(PickupItem target)
    {
        if (target == lookedAtItem) return;
        ClearHighlight();
        lookedAtItem = target;
        if (target == null || HighlightMaterial == null) return;
        highlightedRenderer = target.GetComponentInChildren<Renderer>();
        if (highlightedRenderer == null) return;

        savedMaterials = highlightedRenderer.sharedMaterials;
        Material[] temporary = new Material[savedMaterials.Length];
        for (int i = 0; i < temporary.Length; i++) temporary[i] = HighlightMaterial;
        highlightedRenderer.sharedMaterials = temporary;
    }

    private void ClearHighlight()
    {
        if (highlightedRenderer != null && savedMaterials != null)
            highlightedRenderer.sharedMaterials = savedMaterials;
        highlightedRenderer = null;
        savedMaterials = null;
        lookedAtItem = null;
    }

    public void HandleDropEquippeditem()
    {
        if (!Input.GetKeyDown(KeyCode.G)) return;
        if (InventoryIndex < 0 || InventoryIndex >= inventoryslots.Count) return;
        Inventoryslot slot = inventoryslots[InventoryIndex];
        if (!slot.Hasitem()) return;
        Items itemData = slot.GetItem();
        if (itemData == null || itemData.Prefab == null || playerCamera == null)
        {
            Debug.LogWarning("Cannot drop item: assign its world Prefab and playerCamera.", this);
            return;
        }

        SaveActiveGunAmmo();

        Vector3 position = playerCamera.transform.position + playerCamera.transform.forward * dropDistance;
        GameObject dropped = Instantiate(itemData.Prefab, position, Quaternion.identity);
        PickupItem pickup = dropped.GetComponent<PickupItem>();
        if (pickup == null) pickup = dropped.GetComponentInChildren<PickupItem>();
        if (pickup == null) pickup = dropped.AddComponent<PickupItem>();
        pickup.item = itemData;
        pickup.amount = slot.GetAmount();

        Rigidbody body = dropped.GetComponent<Rigidbody>();
        if (body == null) body = dropped.AddComponent<Rigidbody>();
        if (dropped.GetComponentInChildren<Collider>() == null) dropped.AddComponent<BoxCollider>();
        body.isKinematic = false;
        body.AddForce((playerCamera.transform.forward + Vector3.up * 0.2f).normalized * dropImpulse,
            ForceMode.Impulse);

        slot.ClearSlot();
        RefreshInventoryList();
        Equipping();
        HotbarOpacity();
    }

    public void ConsumeEquippedItem(int amount = 1)
    {
        if (InventoryIndex < 0 || InventoryIndex >= inventoryslots.Count || amount <= 0) return;
        Inventoryslot slot = inventoryslots[InventoryIndex];
        if (!slot.Hasitem()) return;
        int remaining = slot.GetAmount() - amount;
        if (remaining <= 0)
        {
            slot.ClearSlot();
            Equipping();
        }
        else
        {
            slot.SetItem(slot.GetItem(), remaining);
            UpdateEquippedItemHUD();
        }
        RefreshInventoryList();
    }

    public int GetEquippedItemAmount()
    {
        if (InventoryIndex < 0 || InventoryIndex >= inventoryslots.Count) return 0;
        Inventoryslot slot = inventoryslots[InventoryIndex];
        return slot.Hasitem() ? slot.GetAmount() : 0;
    }

    private void OnDisable() => ClearHighlight();
    private void OnDestroy()
    {
        ClearHighlight();
        if (instance == this) instance = null;
    }
}