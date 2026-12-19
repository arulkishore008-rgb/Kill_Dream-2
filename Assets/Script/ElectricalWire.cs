using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A visible, directional electrical link between two ElectricalConductors.
/// Activating either terminal shocks its local conductor, animates current
/// along the cable, then shocks the conductor at the opposite terminal.
/// </summary>
[DisallowMultipleComponent]
public class ElectricalWire : MonoBehaviour
{
    [Header("Terminals")]
    [SerializeField] private ElectricalWireTerminal startTerminal;
    [SerializeField] private ElectricalWireTerminal endTerminal;

    [Header("Current Path")]
    [SerializeField] private LineRenderer currentLine;
    [Tooltip("Optional bends in left-to-right order. Leave empty for a straight wire.")]
    [SerializeField] private Transform[] pathPoints;
    [Min(0.1f)] [SerializeField] private float currentSpeed = 6f;
    [Min(0f)] [SerializeField] private float endVisualHold = 0.2f;

    [Header("Terminal Effects")]
    [SerializeField] private GameObject startSparksPrefab;
    [SerializeField] private GameObject endSparksPrefab;
    [Min(0.1f)] [SerializeField] private float effectLifetime = 2f;

    [Header("Debug")]
    [SerializeField] private bool logCurrentTravel = true;

    private bool isTravelling;
    private Coroutine travelRoutine;

    public bool IsTravelling => isTravelling;

    private void Awake()
    {
        if (currentLine != null)
        {
            currentLine.useWorldSpace = true;
            currentLine.enabled = false;
        }
    }

    /// <summary>
    /// Called by either terminal, whether the input came from a taser or E.
    /// </summary>
    public bool TryActivateFrom(ElectricalWireTerminal sourceTerminal, float shockPower)
    {
        if (!isActiveAndEnabled || isTravelling || sourceTerminal == null || shockPower <= 0f)
            return false;

        bool travellingFromStart;
        ElectricalWireTerminal destinationTerminal;

        if (sourceTerminal == startTerminal)
        {
            travellingFromStart = true;
            destinationTerminal = endTerminal;
        }
        else if (sourceTerminal == endTerminal)
        {
            travellingFromStart = false;
            destinationTerminal = startTerminal;
        }
        else
        {
            Debug.LogWarning(name + ": The activating terminal is not assigned as this wire's Start or End terminal.", this);
            return false;
        }

        ElectricalConductor sourceConductor = sourceTerminal.ConnectedConductor;
        ElectricalConductor destinationConductor = destinationTerminal != null
            ? destinationTerminal.ConnectedConductor
            : null;

        if (sourceConductor == null || destinationConductor == null)
        {
            Debug.LogWarning(name + ": Assign an ElectricalConductor to both wire terminals before activating this wire.", this);
            return false;
        }

        if (sourceConductor == destinationConductor)
        {
            Debug.LogWarning(name + ": Start and End terminals reference the same conductor. Assign two different endpoint conductors.", this);
            return false;
        }

        // Set this before shocking the source. This also prevents a terminal
        // inside the source volume from recursively starting the same wire.
        isTravelling = true;
        travelRoutine = StartCoroutine(TravelCurrent(
            travellingFromStart,
            sourceTerminal,
            destinationTerminal,
            sourceConductor,
            destinationConductor,
            shockPower));

        return true;
    }

    private IEnumerator TravelCurrent(
        bool travellingFromStart,
        ElectricalWireTerminal sourceTerminal,
        ElectricalWireTerminal destinationTerminal,
        ElectricalConductor sourceConductor,
        ElectricalConductor destinationConductor,
        float shockPower)
    {
        Vector3[] path = BuildPath(travellingFromStart);
        float totalDistance = CalculatePathLength(path);

        PlayTerminalEffect(sourceTerminal, travellingFromStart ? startSparksPrefab : endSparksPrefab);
        sourceConductor.Recieveshock(shockPower);

        if (currentLine != null)
        {
            currentLine.useWorldSpace = true;
            currentLine.enabled = true;
            SetCurrentLine(path, 0f);
        }
        else
        {
            Debug.LogWarning(name + ": Current Line is not assigned. The electrical logic will still run, but no travelling line will be visible.", this);
        }

        float travelledDistance = 0f;
        float safeSpeed = Mathf.Max(0.1f, currentSpeed);

        while (travelledDistance < totalDistance)
        {
            travelledDistance = Mathf.MoveTowards(
                travelledDistance,
                totalDistance,
                safeSpeed * Time.deltaTime);

            if (currentLine != null)
                SetCurrentLine(path, travelledDistance);

            yield return null;
        }

        // The destination only receives the discharge when the visible pulse
        // reaches its terminal.
        destinationConductor.Recieveshock(shockPower);
        PlayTerminalEffect(destinationTerminal, travellingFromStart ? endSparksPrefab : startSparksPrefab);

        if (logCurrentTravel)
        {
            Debug.Log("[ElectricalWire] Current travelled from " + sourceTerminal.name +
                      " to " + destinationTerminal.name + ".", this);
        }

        if (endVisualHold > 0f)
            yield return new WaitForSeconds(endVisualHold);

        if (currentLine != null)
            currentLine.enabled = false;

        isTravelling = false;
        travelRoutine = null;
    }

    private Vector3[] BuildPath(bool fromStart)
    {
        List<Vector3> points = new List<Vector3>();
        ElectricalWireTerminal first = fromStart ? startTerminal : endTerminal;
        ElectricalWireTerminal last = fromStart ? endTerminal : startTerminal;

        points.Add(first.transform.position);

        if (pathPoints != null)
        {
            if (fromStart)
            {
                for (int i = 0; i < pathPoints.Length; i++)
                {
                    if (pathPoints[i] != null)
                        points.Add(pathPoints[i].position);
                }
            }
            else
            {
                for (int i = pathPoints.Length - 1; i >= 0; i--)
                {
                    if (pathPoints[i] != null)
                        points.Add(pathPoints[i].position);
                }
            }
        }

        points.Add(last.transform.position);
        return points.ToArray();
    }

    private static float CalculatePathLength(Vector3[] path)
    {
        float length = 0f;
        for (int i = 0; i < path.Length - 1; i++)
            length += Vector3.Distance(path[i], path[i + 1]);
        return length;
    }

    private void SetCurrentLine(Vector3[] path, float travelledDistance)
    {
        if (currentLine == null || path == null || path.Length < 2)
            return;

        int segment = 0;
        float remainingDistance = travelledDistance;

        while (segment < path.Length - 2)
        {
            float segmentLength = Vector3.Distance(path[segment], path[segment + 1]);
            if (remainingDistance <= segmentLength)
                break;

            remainingDistance -= segmentLength;
            segment++;
        }

        float currentSegmentLength = Vector3.Distance(path[segment], path[segment + 1]);
        float segmentProgress = currentSegmentLength > 0.0001f
            ? Mathf.Clamp01(remainingDistance / currentSegmentLength)
            : 1f;

        currentLine.positionCount = segment + 2;
        for (int i = 0; i <= segment; i++)
            currentLine.SetPosition(i, path[i]);

        currentLine.SetPosition(segment + 1,
            Vector3.Lerp(path[segment], path[segment + 1], segmentProgress));
    }

    private void PlayTerminalEffect(ElectricalWireTerminal terminal, GameObject effectPrefab)
    {
        if (terminal == null || effectPrefab == null)
            return;

        GameObject effect = Instantiate(effectPrefab, terminal.transform.position, terminal.transform.rotation);
        Destroy(effect, Mathf.Max(0.1f, effectLifetime));
    }

    private void OnDisable()
    {
        if (travelRoutine != null)
            StopCoroutine(travelRoutine);

        travelRoutine = null;
        isTravelling = false;

        if (currentLine != null)
            currentLine.enabled = false;
    }

    private void OnValidate()
    {
        currentSpeed = Mathf.Max(0.1f, currentSpeed);
        effectLifetime = Mathf.Max(0.1f, effectLifetime);
        endVisualHold = Mathf.Max(0f, endVisualHold);
    }
}
