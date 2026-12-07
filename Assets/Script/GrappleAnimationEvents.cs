using UnityEngine;

public class GrappleAnimationEvents : MonoBehaviour
{
    [SerializeField] private GrappleHook grappleHook;

    private void Awake()
    {
        if (grappleHook == null) grappleHook = GetComponentInParent<GrappleHook>();
    }

    public void OnGrappleThrow()
    {
        if (grappleHook != null) grappleHook.OnGrappleThrow();
    }
}
