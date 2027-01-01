using UnityEngine;

[RequireComponent(typeof(Animator))]
public class WeaponHandRigIK : MonoBehaviour
{
    public EnemyAI owner;
    public Transform leftHandGripTarget;
    [Range(0f, 1f)] public float maxWeight = 1f;
    [Min(1f)] public float blendSpeed = 10f;
    public bool disableWhileHidden = false;

    private Animator animator;
    private Cover_Enemy coverOwner;
    private float currentWeight;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (owner == null) owner = GetComponentInParent<EnemyAI>();
        coverOwner = owner as Cover_Enemy;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (animator == null || !animator.isHuman) return;

        bool suppressImmediate = owner != null && (owner.IsDead() || owner.IsBeingTakenDown || owner.IsSuffocating);
        bool active = !suppressImmediate &&
                      leftHandGripTarget != null &&
                      leftHandGripTarget.gameObject.activeInHierarchy &&
                      (owner == null || owner.CurrentState != EnemyAI.Enemystate.HitReact);

        if (active && disableWhileHidden && coverOwner != null &&
            (coverOwner.combatState == Cover_Enemy.CombatState.Hidden || coverOwner.combatState == Cover_Enemy.CombatState.SettleIn))
            active = false;

        float targetWeight = active ? maxWeight : 0f;
        currentWeight = suppressImmediate
            ? 0f
            : Mathf.MoveTowards(currentWeight, targetWeight, Time.deltaTime * blendSpeed);

        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, currentWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, currentWeight);

        if (currentWeight > 0.001f && leftHandGripTarget != null)
        {
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftHandGripTarget.position);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, leftHandGripTarget.rotation);
        }
    }
}
