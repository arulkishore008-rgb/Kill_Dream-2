using UnityEngine;

namespace KillDream
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class KDMeleeAnimationEvents : MonoBehaviour
    {
        private EnemyAI owner;
        private Transform leftHand;
        private Transform rightHand;

        private void Awake()
        {
            owner = GetComponentInParent<EnemyAI>();
            Animator rig = GetComponent<Animator>();
            if (rig.isHuman)
            {
                leftHand = rig.GetBoneTransform(HumanBodyBones.LeftHand);
                rightHand = rig.GetBoneTransform(HumanBodyBones.RightHand);
            }
        }

        public void StrikeContact(int handIndex)
        {
            if (owner == null || !owner.isActiveAndEnabled || owner.IsDead() || owner.player == null) return;
            Transform hand = handIndex == 0 ? leftHand : rightHand;
            if (hand == null || !owner.CanseePlayer()) return;
            owner.Handenemy = hand;
            owner.AttackPlayer();
        }

        public void StrikeRecovered()
        {
            if (owner != null && owner.isActiveAndEnabled)
                owner.OnAttackAnimationFinished();
        }
    }
}
