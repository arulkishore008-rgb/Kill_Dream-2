using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class EnemyRagdoll : MonoBehaviour
{
    [Header("Ragdoll References")]
    [SerializeField] private Transform skeletonRoot;
    [SerializeField] private Rigidbody pelvis;
    [SerializeField] private Rigidbody[] boneBodies;
    [SerializeField] private Collider[] additionalAliveColliders;
    [SerializeField] private Behaviour[] poseDrivers;
    [SerializeField] private string corpseLayer = "Ragdoll";
    [Header("Physics")]
    [Min(0f)] [SerializeField] private float maximumImpulse = 8f;
    [SerializeField] private bool inheritAgentVelocity = true;
    [Min(0f)] [SerializeField] private float maximumInheritedSpeed = 4f;
    public bool IsActive { get; private set; }
    private bool ready;
    private Rigidbody rootBody;
    private Collider[] boneColliders;
    private Collider[] rootColliders;
    private Animator[] animators;
    private Vector3 recordedVelocity;
    private readonly Dictionary<Behaviour, bool> heldDrivers = new Dictionary<Behaviour, bool>();

    private void Awake()
    {
        rootBody = GetComponent<Rigidbody>();
        rootColliders = GetComponents<Collider>();
        animators = GetComponentsInChildren<Animator>(true);
        if (boneBodies == null || boneBodies.Length == 0)
        {
            if (skeletonRoot == null)
            {
                Debug.LogWarning("[Ragdoll] Assign Skeleton Root or Bone Bodies. Animation fallback remains available.", this);
                return;
            }
            boneBodies = skeletonRoot.GetComponentsInChildren<Rigidbody>(true);
        }
        var uniqueBodies = new HashSet<Rigidbody>();
        var validBodies = new List<Rigidbody>();
        var colliders = new HashSet<Collider>();
        foreach (Rigidbody body in boneBodies)
        {
            if (body == null || body == rootBody || !body.transform.IsChildOf(transform) || !uniqueBodies.Add(body)) continue;
            validBodies.Add(body);
            foreach (Collider c in body.GetComponentsInChildren<Collider>(true))
                if (c.attachedRigidbody == body && !c.isTrigger) colliders.Add(c);
        }
        boneBodies = validBodies.ToArray();
        boneColliders = new List<Collider>(colliders).ToArray();
        foreach (Rigidbody body in boneBodies)
        {
            body.isKinematic = true;
            body.useGravity = false;
            body.detectCollisions = false;
        }
        foreach (Collider c in boneColliders) c.enabled = false;
        if (pelvis == null || !uniqueBodies.Contains(pelvis) || boneBodies.Length < 3 || boneColliders.Length < 3)
        {
            Debug.LogWarning("[Ragdoll] Assign pelvis and at least three configured bone bodies/colliders. Using animation fallback.", this);
            return;
        }
        ready = true;
    }

    private void LateUpdate()
    {
        if (!ready || IsActive || !inheritAgentVelocity) return;
        var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        recordedVelocity = agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh
            ? Vector3.ClampMagnitude(agent.velocity, maximumInheritedSpeed) : Vector3.zero;
    }

    private bool IsDriver(Behaviour driver)
    {
        return driver != null && driver != this && !(driver is EnemyAI) &&
               !(driver is Animator) && !(driver is UnityEngine.AI.NavMeshAgent) &&
               driver.transform.IsChildOf(transform);
    }

    public void HoldPoseDrivers()
    {
        if (poseDrivers == null) return;
        foreach (Behaviour driver in poseDrivers)
        {
            if (!IsDriver(driver) || heldDrivers.ContainsKey(driver)) continue;
            heldDrivers.Add(driver, driver.enabled);
            driver.enabled = false;
        }
    }

    public void ReleasePoseDrivers()
    {
        if (IsActive) return;
        foreach (var entry in heldDrivers)
            if (entry.Key != null) entry.Key.enabled = entry.Value;
        heldDrivers.Clear();
    }

    public bool Activate(DeathContext context, Animator mainAnimator)
    {
        if (IsActive) return true;
        if (!ready) return false;
        IsActive = true;
        var poseTransforms = skeletonRoot != null ? skeletonRoot.GetComponentsInChildren<Transform>(true) : System.Array.ConvertAll(boneBodies, b => b.transform);
        var positions = new Vector3[poseTransforms.Length];
        var rotations = new Quaternion[poseTransforms.Length];
        for (int i = 0; i < poseTransforms.Length; i++)
        {
            positions[i] = poseTransforms[i].localPosition;
            rotations[i] = poseTransforms[i].localRotation;
        }
        HoldPoseDrivers();
        heldDrivers.Clear();
        foreach (Animator a in animators) DisableAnimator(a);
        DisableAnimator(mainAnimator);
        foreach (Collider c in rootColliders) if (c != null) c.enabled = false;
        if (additionalAliveColliders != null)
            foreach (Collider c in additionalAliveColliders) if (c != null && !System.Array.Exists(boneColliders, b => b == c)) c.enabled = false;
        if (rootBody != null)
        {
            if (!rootBody.isKinematic) { rootBody.linearVelocity = Vector3.zero; rootBody.angularVelocity = Vector3.zero; }
            rootBody.isKinematic = true;
            rootBody.detectCollisions = false;
        }
        int layer = LayerMask.NameToLayer(corpseLayer);
        for (int i = 0; i < poseTransforms.Length; i++)
        {
            poseTransforms[i].localPosition = positions[i];
            poseTransforms[i].localRotation = rotations[i];
        }
        foreach (Rigidbody body in boneBodies)
            if (layer >= 0) body.gameObject.layer = layer;
        foreach (Collider c in boneColliders)
        {
            if (layer >= 0) c.gameObject.layer = layer;
            c.enabled = true;
        }
        Physics.SyncTransforms();
        Vector3 velocity = inheritAgentVelocity ? recordedVelocity : Vector3.zero;
        foreach (Rigidbody body in boneBodies)
        {
            body.isKinematic = false;
            body.useGravity = true;
            body.detectCollisions = true;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
        }
        float impulse = Mathf.Clamp(context.Impulse, 0f, maximumImpulse);
        if (impulse <= 0f) return true;
        if (context.IsExplosion)
            pelvis.AddExplosionForce(impulse, context.Point, context.Radius, 0f, ForceMode.Impulse);
        else if (context.Direction.sqrMagnitude > 0.001f)
        {
            Rigidbody closest = pelvis;
            Vector3 closestPoint = pelvis.worldCenterOfMass;
            float best = float.PositiveInfinity;
            foreach (Collider c in boneColliders)
            {
                Vector3 point = c.ClosestPoint(context.Point);
                float distance = (point - context.Point).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                closest = c.attachedRigidbody;
                closestPoint = point;
            }
            closest.AddForceAtPosition(context.Direction * impulse, closestPoint, ForceMode.Impulse);
        }
        return true;
    }

    private static void DisableAnimator(Animator a)
    {
        if (a == null || !a.enabled) return;
        a.keepAnimatorStateOnDisable = true;
        a.writeDefaultValuesOnDisable = false;
        a.enabled = false;
    }
}
