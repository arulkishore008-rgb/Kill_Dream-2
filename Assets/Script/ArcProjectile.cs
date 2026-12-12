using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class ArcProjectile : MonoBehaviour
{
    private Rigidbody body;
    private List<Vector3> path;
    private Transform owner;
    private LayerMask obstacleMask;
    private float radius;
    private float speed;
    private int nextPoint;
    private bool flying;
    private bool releaseToPhysics;
    private TaserThrow taser;
    private ChemicalBottle chemical;
    private bool plannedImpact;
    private static readonly RaycastHit[] hitBuffer = new RaycastHit[64];
    private static readonly Collider[] overlapBuffer = new Collider[64];

    public static Vector3 Point(Vector3 start, Vector3 end, float height, float t)
    {
        return Vector3.Lerp(start, end, t) + Vector3.up * (Mathf.Sin(Mathf.PI * t) * height);
    }

    private static bool Ignore(Collider c, Transform owner, Transform projectile)
    {
        return c == null || (owner != null && c.transform.IsChildOf(owner)) ||
            (projectile != null && c.transform.IsChildOf(projectile));
    }

    public static bool FirstHit(Vector3 from, Vector3 to, float radius, LayerMask mask,
        Transform owner, Transform projectile, out RaycastHit closest)
    {
        closest = default;
        Vector3 delta = to - from;
        float length = delta.magnitude;
        if (length <= 0.00001f) return false;
        float best = float.PositiveInfinity;
        int count = radius > 0f
            ? Physics.SphereCastNonAlloc(from, radius, delta / length, hitBuffer, length, mask, QueryTriggerInteraction.Ignore)
            : Physics.RaycastNonAlloc(from, delta / length, hitBuffer, length, mask, QueryTriggerInteraction.Ignore);
        RaycastHit[] hits = hitBuffer;
        if (count == hitBuffer.Length)
        {
            hits = radius > 0f
                ? Physics.SphereCastAll(from, radius, delta / length, length, mask, QueryTriggerInteraction.Ignore)
                : Physics.RaycastAll(from, delta / length, length, mask, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (Ignore(hit.collider, owner, projectile) || hit.distance >= best) continue;
            closest = hit;
            best = hit.distance;
        }
        return best < float.PositiveInfinity;
    }

    public static bool ClearAt(Vector3 point, float radius, LayerMask mask, Transform owner, Transform projectile)
    {
        float r = Mathf.Max(0.005f, radius);
        int count = Physics.OverlapSphereNonAlloc(point, r, overlapBuffer, mask, QueryTriggerInteraction.Ignore);
        Collider[] hits = overlapBuffer;
        if (count == overlapBuffer.Length)
        {
            hits = Physics.OverlapSphere(point, r, mask, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }
        for (int i = 0; i < count; i++)
            if (!Ignore(hits[i], owner, projectile)) return false;
        return true;
    }

    public static Vector3 AimEndpoint(Camera camera, float distance, float groundProbe, LayerMask mask, Transform owner)
    {
        Vector3 start = camera.transform.position;
        Vector3 end = start + camera.transform.forward * distance;
        if (FirstHit(start, end, 0f, mask, owner, null, out RaycastHit aimHit)) return aimHit.point;
        if (groundProbe > 0f && FirstHit(end, end + Vector3.down * groundProbe, 0f, mask, owner, null, out RaycastHit floor))
            return floor.point;
        return end;
    }

    public static bool BuildPath(List<Vector3> points, Vector3 start, Vector3 end, float height,
        int samples, float radius, LayerMask mask, Transform owner, out bool impact)
    {
        impact = false;
        points.Clear();
        if (!ClearAt(start, radius, mask, owner, null)) return false;
        points.Add(start);
        int count = Mathf.Clamp(samples, 8, 96);
        for (int i = 1; i <= count; i++)
        {
            Vector3 previous = points[points.Count - 1];
            Vector3 next = Point(start, end, height, (float)i / count);
            if (FirstHit(previous, next, radius, mask, owner, null, out RaycastHit hit))
            {
                Vector3 delta = next - previous;
                points.Add(previous + delta.normalized * Mathf.Max(0f, hit.distance - 0.005f));
                impact = true;
                break;
            }
            points.Add(next);
        }
        return points.Count > 1;
    }

    public static void ShowLine(LineRenderer line, List<Vector3> points, bool visible)
    {
        if (line == null) return;
        line.enabled = visible && points.Count > 1;
        line.positionCount = line.enabled ? points.Count : 0;
        if (!line.enabled) return;
        line.useWorldSpace = true;
        for (int i = 0; i < points.Count; i++) line.SetPosition(i, points[i]);
    }

    public void Launch(List<Vector3> points, Transform player, LayerMask mask, float castRadius,
        float duration, bool allowPhysicsAfterArc, bool willHit = false)
    {
        body = GetComponent<Rigidbody>();
        taser = GetComponent<TaserThrow>();
        chemical = GetComponent<ChemicalBottle>();
        path = new List<Vector3>(points);
        owner = player;
        obstacleMask = mask;
        radius = Mathf.Max(0.005f, castRadius);
        releaseToPhysics = allowPhysicsAfterArc;
        plannedImpact = willHit;
        float length = 0f;
        for (int i = 1; i < path.Count; i++) length += Vector3.Distance(path[i - 1], path[i]);
        speed = length / Mathf.Max(0.05f, duration);
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;
        body.useGravity = false;
        body.detectCollisions = false;
        body.position = path[0];
        nextPoint = 1;
        flying = true;
    }

    private void FixedUpdate()
    {
        if (!flying) return;
        float budget = speed * Time.fixedDeltaTime;
        Vector3 position = body.position;
        while (nextPoint < path.Count)
        {
            Vector3 goal = path[nextPoint];
            float distance = Vector3.Distance(position, goal);
            if (distance <= 0.00001f) { nextPoint++; continue; }
            Vector3 next = Vector3.MoveTowards(position, goal, budget);
            if (FirstHit(position, next, radius, obstacleMask, owner, transform, out RaycastHit hit))
            {
                position += (next - position).normalized * Mathf.Max(0f, hit.distance - 0.005f);
                body.position = position;
                Finish(true);
                return;
            }
            position = next;
            budget -= Mathf.Min(budget, distance);
            if ((position - goal).sqrMagnitude <= 0.00000001f) nextPoint++;
            if (budget <= 0f) break;
        }
        if (nextPoint >= path.Count)
        {
            body.position = position;
            Finish(plannedImpact);
        }
        else body.MovePosition(position);
    }

    private void Finish(bool impact)
    {
        flying = false;
        body.detectCollisions = true;
        if (chemical != null && impact)
        {
            chemical.BreakAt(body.position);
            return;
        }
        if (taser != null && impact)
        {
            taser.TriggerAreaShock();
            return;
        }
        if (releaseToPhysics || taser != null || chemical != null)
        {
            body.isKinematic = false;
            body.useGravity = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }
}
