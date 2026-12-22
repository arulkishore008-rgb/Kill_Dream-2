using System.Collections.Generic;
using UnityEngine;

public class CoverPoint : MonoBehaviour
{
    public enum CoverHeight
    {
        Short,
        Tall
    }

    private static readonly List<CoverPoint> registeredCovers = new List<CoverPoint>();
    public static IReadOnlyList<CoverPoint> AllCovers => registeredCovers;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry()
    {
        registeredCovers.Clear();
    }

    [Header("Occupancy")]
    public bool isOccupied = false;
    public Transform currentOccupant;

    [Header("Cover Setup")]
    public CoverHeight coverHeight = CoverHeight.Short;

    [Tooltip("Optional collider of the actual wall/crate/pillar. Used to find the exact back surface behind the cover.")]
    public Collider coverCollider;

    [Tooltip("Fallback distance from this CoverPoint's center to its back surface when Cover Collider is empty.")]
    [Min(0.1f)] public float coverThicknessOffset = 0.85f;

    [Tooltip("Initial sideways distance when peeking around a Tall cover (or when a Short cover shot is blocked).")]
    [Min(0.3f)] public float peekSideOffset = 1.0f;

    private void OnEnable()
    {
        if (!registeredCovers.Contains(this))
            registeredCovers.Add(this);
    }

    private void OnDisable()
    {
        registeredCovers.Remove(this);
        isOccupied = false;
        currentOccupant = null;
    }

    public bool CanBeUsedBy(Transform requester)
    {
        return !isOccupied || currentOccupant == null || currentOccupant == requester;
    }

    public bool TryOccupy(Transform occupant)
    {
        if (occupant == null || !CanBeUsedBy(occupant))
            return false;

        isOccupied = true;
        currentOccupant = occupant;
        return true;
    }

    public void Release(Transform occupant)
    {
        if (currentOccupant == occupant || occupant == null)
        {
            isOccupied = false;
            currentOccupant = null;
        }
    }

    public bool TryGetBackCoverPosition(
        Vector3 playerPosition,
        float agentRadius,
        float extraPadding,
        out Vector3 coverPosition,
        out Vector3 awayFromPlayerDir)
    {
        Vector3 fromPlayer = transform.position - playerPosition;
        fromPlayer.y = 0f;

        if (fromPlayer.sqrMagnitude < 0.0001f)
        {
            coverPosition = transform.position;
            awayFromPlayerDir = transform.forward;
            awayFromPlayerDir.y = 0f;
            if (awayFromPlayerDir.sqrMagnitude < 0.0001f)
                awayFromPlayerDir = Vector3.forward;
            awayFromPlayerDir.Normalize();
            return false;
        }

        awayFromPlayerDir = fromPlayer.normalized;
        float clearance = Mathf.Max(0.05f, agentRadius) + Mathf.Max(0f, extraPadding);
        float floorY = transform.position.y;

        if (coverCollider != null && coverCollider.enabled && coverCollider.gameObject.activeInHierarchy)
        {
            Bounds bounds = coverCollider.bounds;
            floorY = bounds.min.y;

            float rayStartDist = bounds.extents.magnitude + 1f;
            Vector3 rayOrigin = new Vector3(transform.position.x, bounds.center.y, transform.position.z)
                                + awayFromPlayerDir * rayStartDist;
            Ray backRay = new Ray(rayOrigin, -awayFromPlayerDir);

            if (coverCollider.Raycast(backRay, out RaycastHit hit, rayStartDist + bounds.extents.magnitude))
            {
                coverPosition = new Vector3(hit.point.x, floorY, hit.point.z) + awayFromPlayerDir * clearance;
                return true;
            }
        }

        coverPosition = new Vector3(transform.position.x, floorY, transform.position.z)
                        + awayFromPlayerDir * (coverThicknessOffset + clearance);
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = coverHeight == CoverHeight.Tall ? Color.cyan : Color.green;
        Gizmos.DrawWireSphere(transform.position, 0.25f);

        Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.85f);
        Gizmos.DrawLine(transform.position - transform.right * peekSideOffset,
                        transform.position + transform.right * peekSideOffset);
        Gizmos.DrawWireSphere(transform.position - transform.right * peekSideOffset, 0.12f);
        Gizmos.DrawWireSphere(transform.position + transform.right * peekSideOffset, 0.12f);

        if (coverCollider == null)
        {
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, coverThicknessOffset);
        }
    }
}