using UnityEngine;
using static Interfaces;

/// <summary>
/// A wire endpoint that accepts both direct taser shocks and manual E input.
/// Attach one instance to each terminal GameObject.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class ElectricalWireTerminal : MonoBehaviour, Ishockable
{
    [Header("Electrical Connection")]
    [Tooltip("The ElectricalWire on the parent object. Auto-found in the parent if left empty.")]
    [SerializeField] private ElectricalWire connectedWire;

    [Tooltip("The ElectricalConductor this terminal is physically connected to.")]
    [SerializeField] private ElectricalConductor connectedConductor;

    [Header("Manual Interaction")]
    [SerializeField] private bool allowManualActivation = true;
    [Min(0f)] [SerializeField] private float manualShockPower = 10f;

    public ElectricalConductor ConnectedConductor => connectedConductor;

    private void Reset()
    {
        BoxCollider terminalCollider = GetComponent<BoxCollider>();
        if (terminalCollider != null)
            terminalCollider.isTrigger = false;

        connectedWire = GetComponentInParent<ElectricalWire>();
    }

    private void Awake()
    {
        if (connectedWire == null)
            connectedWire = GetComponentInParent<ElectricalWire>();
    }

    /// <summary>
    /// Called by the existing Taser's IShockable raycast when this terminal is hit.
    /// </summary>
    public void Recieveshock(float shockPower)
    {
        TryActivate(shockPower);
    }

    /// <summary>
    /// Called by fpsmovement when the player presses E while aiming at this terminal.
    /// </summary>
    public bool TryInteract()
    {
        if (!allowManualActivation)
            return false;

        return TryActivate(manualShockPower);
    }

    private bool TryActivate(float shockPower)
    {
        if (connectedWire == null)
            connectedWire = GetComponentInParent<ElectricalWire>();

        if (connectedWire == null)
        {
            Debug.LogWarning(name + ": No ElectricalWire was found on this terminal's parent.", this);
            return false;
        }

        return connectedWire.TryActivateFrom(this, shockPower);
    }

    private void OnValidate()
    {
        manualShockPower = Mathf.Max(0f, manualShockPower);
        if (connectedWire == null)
            connectedWire = GetComponentInParent<ElectricalWire>();
    }
}
