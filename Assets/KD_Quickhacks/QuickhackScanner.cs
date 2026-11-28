using System.Collections.Generic;
using UnityEngine;

namespace KillDream.Quickhacks
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(fpsmovement))]
    public sealed class QuickhackScanner : MonoBehaviour
    {
        [SerializeField] private Camera scanCamera;
        [Min(1f)] [SerializeField] private float range = 18f;
        [Tooltip("Include panel colliders AND solid scenery so walls block scans.")]
        [SerializeField] private LayerMask visibilityMask = Physics.DefaultRaycastLayers;

        private fpsmovement player;
        private bool scanning;
        private bool overload;
        private HackablePanel target;
        private readonly List<Vector3> markers = new List<Vector3>();

        private void Awake()
        {
            player = GetComponent<fpsmovement>();
        }

        private void OnDisable() => Close();

        private void Close()
        {
            scanning = false;
            target = null;
            markers.Clear();
        }

        private void LateUpdate()
        {
            if (scanCamera == null) scanCamera = player.Camera;
            if (!player.isActiveAndEnabled || scanCamera == null || !scanCamera.isActiveAndEnabled ||
                player.IsInventoryOpen || player.IsTakedownLocked || player.IsGrappling || Time.timeScale <= 0f)
            {
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.CapsLock))
            {
                if (scanning) { Close(); return; }
                scanning = true;
            }
            if (!scanning) return;

            Ray aim = scanCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            HackablePanel next = FirstPanel(aim, range);
            if (next != target) overload = false;
            target = next;

            markers.Clear();
            foreach (HackablePanel panel in HackablePanel.Active)
            {
                if (panel == target || panel.BurnedOut || panel.ScanCollider == null || !panel.ScanCollider.enabled) continue;
                Vector3 point = panel.ScanCollider.bounds.center;
                Vector3 view = scanCamera.WorldToViewportPoint(point);
                if (view.z <= 0f || view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f) continue;
                Vector3 offset = point - aim.origin;
                float distance = offset.magnitude;
                if (distance <= range && distance > 0f && FirstPanel(new Ray(aim.origin, offset / distance), distance + 0.01f) == panel)
                    markers.Add(point);
            }

            if (target == null || target.BurnedOut) return;
            if (Input.GetKeyDown(KeyCode.LeftBracket) || Input.GetKeyDown(KeyCode.RightBracket))
                overload = !overload;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                target.Execute(overload);
        }

        private HackablePanel FirstPanel(Ray ray, float distance)
        {
            if (!Physics.Raycast(ray, out RaycastHit hit, distance, visibilityMask, QueryTriggerInteraction.Ignore)) return null;
            if (hit.transform.IsChildOf(player.transform))
            {
                float nearest = float.PositiveInfinity;
                foreach (RaycastHit candidate in Physics.RaycastAll(ray, distance, visibilityMask, QueryTriggerInteraction.Ignore))
                {
                    if (candidate.transform.IsChildOf(player.transform) || candidate.distance >= nearest) continue;
                    hit = candidate;
                    nearest = candidate.distance;
                }
                if (float.IsPositiveInfinity(nearest)) return null;
            }
            HackablePanel panel = hit.collider.GetComponentInParent<HackablePanel>();
            return panel != null && panel.isActiveAndEnabled ? panel : null;
        }

        private void OnGUI()
        {
            if (!scanning || scanCamera == null) return;
            Color saved = GUI.color;
            Rect viewport = scanCamera.pixelRect;
            float cx = viewport.center.x, cy = Screen.height - viewport.center.y;
            GUI.color = new Color(0.35f, 1f, 0.85f);
            foreach (Vector3 point in markers)
            {
                Vector3 screen = scanCamera.WorldToScreenPoint(point);
                GUI.Box(new Rect(screen.x - 10f, Screen.height - screen.y - 10f, 20f, 20f), "+");
            }
            GUI.Label(new Rect(cx - 5f, cy - 10f, 18f, 20f), "+");
            float width = Mathf.Min(300f, viewport.width);
            float x = Mathf.Clamp(cx + 28f, viewport.xMin, viewport.xMax - width);
            float y = Mathf.Clamp(cy + 22f, Screen.height - viewport.yMax, Mathf.Max(Screen.height - viewport.yMax, Screen.height - viewport.yMin - 134f));
            if (target == null)
                GUI.Box(new Rect(x, y, width, 30f), "Scanner   •   Aim at a marked panel");
            else if (target.BurnedOut)
                GUI.Box(new Rect(x, y, width, 30f), target.DisplayName + "   /   Burned out");
            else
            {
                GUI.Box(new Rect(x, y, width, 132f), target.DisplayName);
                string ready = target.WaitTime > 0f ? $"   ({target.WaitTime:0.0}s)" : "";
                GUI.Label(new Rect(x + 12, y + 25, width - 20, 23), (overload ? "    " : ">  ") + $"Distract   •   {target.NoiseRadius(false):0.#} m" + ready);
                GUI.Label(new Rect(x + 12, y + 49, width - 20, 23), (overload ? ">  " : "    ") + $"Overload   •   {target.NoiseRadius(true):0.#} m");
                GUI.Label(new Rect(x + 12, y + 74, width - 20, 23), overload ? "Permanently burns out this panel." : "Brief alarm. Panel stays usable.");
                GUI.Label(new Rect(x + 12, y + 102, width - 20, 23), "[ / ]  Select       Enter  Execute");
            }
            GUI.color = saved;
        }
    }
}
