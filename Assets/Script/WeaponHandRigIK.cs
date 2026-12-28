using UnityEngine;

[RequireComponent(typeof(Animator))]
public class WeaponHandRigIK : MonoBehaviour
{
    public EnemyAI owner;
    public Transform leftHandGripTarget;
    [Range(0f, 1f)] public float maxWeight = 1f;
    [Min(1f)] public float blendSpeed = 10f;
    public bool disableWhileHidden = false;

    [Header("IK Tuning")]
    [Tooltip("Animator layer with IK Pass enabled (usually 0 for Base Layer).")]
    public int ikLayerIndex = 0;
    [Tooltip("Drop to 0 while positioning the palm, then raise back toward 1.")]
    [Range(0f, 1f)] public float rotationWeight = 1f;
    [Tooltip("Live wrist tweak applied on top of LeftHandGrip rotation.")]
    public Vector3 gripLocalEulerOffset = Vector3.zero;
    [Tooltip("Optional empty Transform placed below/outside the left elbow.")]
    public Transform leftElbowHint;
    [Range(0f, 1f)] public float elbowHintWeight = 0.7f;

    [Header("Runtime Debug (Read Only)")]
    [SerializeField] private bool ikCallbackActive;
    [SerializeField] private float currentWeight;

    private Animator animator;
    private Cover_Enemy coverOwner;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (owner == null) owner = GetComponentInParent<EnemyAI>();
        coverOwner = owner as Cover_Enemy;
    }

    private void OnDisable()
    {
        ikCallbackActive = false;
        currentWeight = 0f;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (animator == null || !animator.isHuman) return;
        if (layerIndex != ikLayerIndex) return;

        ikCallbackActive = true;
        if (coverOwner == null && owner is Cover_Enemy ce)
            coverOwner = ce;

        bool active = leftHandGripTarget != null &&
                      leftHandGripTarget.gameObject.activeInHierarchy &&
                      (owner == null || (!owner.IsDead() && !owner.IsBeingTakenDown &&
                       owner.CurrentState != EnemyAI.Enemystate.HitReact));

        if (active && disableWhileHidden && coverOwner != null &&
            (coverOwner.combatState == Cover_Enemy.CombatState.Hidden ||
             coverOwner.combatState == Cover_Enemy.CombatState.SettleIn))
            active = false;

        float targetWeight = active ? maxWeight : 0f;
        currentWeight = (owner != null && (owner.IsDead() || owner.IsBeingTakenDown))
            ? 0f
            : Mathf.MoveTowards(currentWeight, targetWeight, Time.deltaTime * blendSpeed);

        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, currentWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, currentWeight * rotationWeight);

        if (currentWeight > 0.001f && leftHandGripTarget != null)
        {
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftHandGripTarget.position);
            Quaternion targetRot = leftHandGripTarget.rotation * Quaternion.Euler(gripLocalEulerOffset);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, targetRot);
        }

        if (leftElbowHint != null && elbowHintWeight > 0f && currentWeight > 0.001f)
        {
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, currentWeight * elbowHintWeight);
            animator.SetIKHintPosition(AvatarIKHint.LeftElbow, leftElbowHint.position);
        }
        else
        {
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (leftHandGripTarget != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(leftHandGripTarget.position, 0.03f);
        }

        if (leftElbowHint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(leftElbowHint.position, 0.04f);
        }
    }
}