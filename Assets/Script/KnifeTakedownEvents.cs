using UnityEngine;

public class KnifeTakedownEvents : MonoBehaviour
{
    [SerializeField] private KnifeTakedownController controller;

    private void Awake()
    {
        if (controller == null) controller = GetComponentInParent<KnifeTakedownController>();
    }

    public void TakedownImpact() => controller?.TakedownImpact();
    public void TakedownKnifeRemoved() => controller?.TakedownKnifeRemoved();
    public void TakedownFinished() => controller?.TakedownFinished();
}
