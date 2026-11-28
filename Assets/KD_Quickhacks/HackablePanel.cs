using System.Collections.Generic;
using UnityEngine;

namespace KillDream.Quickhacks
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class HackablePanel : MonoBehaviour
    {
        internal static readonly List<HackablePanel> Active = new List<HackablePanel>();

        [SerializeField] private string displayName = "Electrical panel";
        [SerializeField] private Collider scanCollider;
        [SerializeField] private Renderer statusIndicator;
        [Min(0.1f)] [SerializeField] private float distractRadius = 8f;
        [Min(0.1f)] [SerializeField] private float overloadRadius = 16f;
        [Min(0.1f)] [SerializeField] private float cooldown = 2f;
        [SerializeField] private AudioClip distractSound;
        [SerializeField] private AudioClip overloadSound;

        [SerializeField] private bool usePipelineMaterial;
        private AudioSource speaker;
        private MaterialPropertyBlock properties;
        private float readyAt;
        private float flashUntil;
        private bool flashing;

        public string DisplayName => displayName;
        public bool BurnedOut { get; private set; }
        public float WaitTime => Mathf.Max(0f, readyAt - Time.time);
        public Collider ScanCollider => scanCollider;
        public float NoiseRadius(bool overload) => overload ? overloadRadius : distractRadius;

        private void Awake()
        {
            if (scanCollider == null) scanCollider = GetComponentInChildren<Collider>();
            speaker = GetComponent<AudioSource>();
            speaker.spatialBlend = 1f;
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (usePipelineMaterial && pipeline != null && pipeline.defaultMaterial != null)
            {
                foreach (MeshRenderer part in GetComponentsInChildren<MeshRenderer>())
                    part.sharedMaterial = pipeline.defaultMaterial;
            }
            properties = new MaterialPropertyBlock();
            SetIndicator(new Color(0.08f, 0.84f, 0.68f));
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        internal bool Execute(bool overload)
        {
            if (!isActiveAndEnabled || BurnedOut || (!overload && WaitTime > 0f)) return false;

            BurnedOut = overload;
            readyAt = Time.time + cooldown;
            flashUntil = Time.time + (overload ? 0.22f : 0.65f);
            flashing = true;
            SetIndicator(overload ? new Color(1f, 0.25f, 0.02f) : Color.yellow);

            AudioClip clip = overload ? overloadSound : distractSound;
            speaker.Stop();
            if (clip != null) speaker.PlayOneShot(clip, overload ? 1f : 0.55f);
            SoundManager.MakeNoise(transform.position, NoiseRadius(overload), gameObject);
            return true;
        }

        private void Update()
        {
            if (!flashing || Time.time < flashUntil) return;
            flashing = false;
            SetIndicator(BurnedOut ? new Color(0.055f, 0.045f, 0.04f) : new Color(0.08f, 0.84f, 0.68f));
        }

        private void SetIndicator(Color color)
        {
            if (statusIndicator == null) return;
            statusIndicator.GetPropertyBlock(properties);
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_Color", color);
            statusIndicator.SetPropertyBlock(properties);
        }
    }
}
