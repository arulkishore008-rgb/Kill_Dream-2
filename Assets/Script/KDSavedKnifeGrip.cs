using UnityEngine;

namespace KillDream
{
    [DefaultExecutionOrder(500)]
    [DisallowMultipleComponent]
    public sealed class KDSavedKnifeGrip : MonoBehaviour
    {
        [SerializeField] private Inventorynew inventory;
        [SerializeField] private Transform mount;
        [SerializeField] private Transform[] fingers;
        [SerializeField] private Quaternion[] rotations;
        [SerializeField] private Vector3 knifePosition;
        [SerializeField] private Quaternion knifeRotation;
        [SerializeField] private Vector3 knifeScale;

        private Quaternion[] beforePose;
        private bool applied;
        private GameObject observed;
        private Transform knife;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private Vector3 originalScale;

#if UNITY_EDITOR
        public void Capture(Inventorynew owner, Transform knifeMount, Transform[] bones, Quaternion[] pose, Transform previewKnife)
        {
            inventory = owner;
            mount = knifeMount;
            fingers = bones;
            rotations = pose;
            knifePosition = previewKnife.localPosition;
            knifeRotation = previewKnife.localRotation;
            knifeScale = previewKnife.localScale;
        }
#endif

        private void Update()
        {
            // Give the Animator (including clips with no finger keys) the underlying pose each frame.
            ReleaseFingers();
        }

        private void LateUpdate()
        {
            var item = inventory != null ? inventory.CurrentHeldObject : null;
            if (item != observed)
            {
                ReleaseKnife();
                observed = item;
                if (item != null && item.GetComponentInChildren<KnifeEquippedMarker>(true) != null)
                {
                    knife = item.transform;
                    originalPosition = knife.localPosition;
                    originalRotation = knife.localRotation;
                    originalScale = knife.localScale;
                }
            }

            if (knife == null || mount == null || fingers == null || rotations == null ||
                fingers.Length != rotations.Length) return;
            if (knife.parent == mount)
            {
                knife.SetLocalPositionAndRotation(knifePosition, knifeRotation);
                knife.localScale = knifeScale;
            }
            else
            {
                knife.SetPositionAndRotation(mount.TransformPoint(knifePosition), mount.rotation * knifeRotation);
            }

            if (beforePose == null || beforePose.Length != fingers.Length) beforePose = new Quaternion[fingers.Length];
            for (int i = 0; i < fingers.Length; i++)
            {
                if (fingers[i] == null) continue;
                beforePose[i] = fingers[i].localRotation;
                fingers[i].localRotation = rotations[i];
            }
            applied = true;
        }

        private void ReleaseFingers()
        {
            if (!applied) return;
            for (int i = 0; i < fingers.Length; i++)
                if (fingers[i] != null && Quaternion.Angle(fingers[i].localRotation, rotations[i]) < 0.05f)
                    fingers[i].localRotation = beforePose[i];
            applied = false;
        }

        private void ReleaseKnife()
        {
            if (knife != null)
            {
                knife.SetLocalPositionAndRotation(originalPosition, originalRotation);
                knife.localScale = originalScale;
            }
            knife = null;
        }

        private void OnDisable()
        {
            ReleaseFingers();
            ReleaseKnife();
            observed = null;
        }
    }
}
