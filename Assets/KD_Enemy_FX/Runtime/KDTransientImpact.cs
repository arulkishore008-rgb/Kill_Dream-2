using UnityEngine;

namespace KillDream.Effects
{
    // The armed guard instantiates its impact without scheduling cleanup.
    public sealed class KDTransientImpact : MonoBehaviour
    {
        private void Start() => Destroy(gameObject, 1.2f);
    }
}
