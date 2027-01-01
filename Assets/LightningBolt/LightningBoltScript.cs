//
// Lightning Bolt for Unity
// (c) 2016 Digital Ruby, LLC
// Source code may be used for personal or commercial projects.
// Source code may NOT be redistributed or sold.
//

using UnityEngine;
using System.Collections.Generic;

namespace DigitalRuby.LightningBolt
{
    public enum LightningBoltAnimationMode
    {
        None,
        Random,
        Loop,
        PingPong
    }

    [RequireComponent(typeof(LineRenderer))]
    public class LightningBoltScript : MonoBehaviour
    {
        [Tooltip("The game object where the lightning will emit from. If null, StartPosition is used.")]
        public GameObject StartObject;

        [Tooltip("The start position where the lightning will emit from. This is in world space if StartObject is null, otherwise this is offset from StartObject position.")]
        public Vector3 StartPosition;

        [Tooltip("The game object where the lightning will end at. If null, EndPosition is used.")]
        public GameObject EndObject;

        [Tooltip("The end position where the lightning will end at. This is in world space if EndObject is null, otherwise this is offset from EndObject position.")]
        public Vector3 EndPosition;

        [Range(0, 8)]
        [Tooltip("How many generations? Higher numbers create more line segments.")]
        public int Generations = 6;

        [Range(0.01f, 1.0f)]
        [Tooltip("How long each bolt should last before creating a new bolt. In ManualMode, the bolt will simply disappear after this amount of seconds.")]
        public float Duration = 0.05f;
        private float timer;

        [Range(0.0f, 1.0f)]
        [Tooltip("How chaotic should the lightning be? (0-1)")]
        public float ChaosFactor = 0.15f;

        [Tooltip("In manual mode, the trigger method must be called to create a bolt")]
        public bool ManualMode;

        [Tooltip("Leave unchecked for stun VFX so the bolt stays hidden until StartBolt() or Trigger() is called.")]
        public bool StartActive = false;

        [Range(1, 64)]
        [Tooltip("The number of rows in the texture. Used for animation.")]
        public int Rows = 1;

        [Range(1, 64)]
        [Tooltip("The number of columns in the texture. Used for animation.")]
        public int Columns = 1;

        [Tooltip("The animation mode for the lightning")]
        public LightningBoltAnimationMode AnimationMode = LightningBoltAnimationMode.PingPong;

        [HideInInspector]
        [System.NonSerialized]
        public System.Random RandomGenerator = new System.Random();

        private LineRenderer lineRenderer;
        private List<KeyValuePair<Vector3, Vector3>> segments = new List<KeyValuePair<Vector3, Vector3>>();
        private int startIndex;
        private Vector2 size;
        private Vector2[] offsets;
        private int animationOffsetIndex;
        private int animationPingPongDirection = 1;
        private bool orthographic;
        private bool initialized;
        private bool isEmitting;
        private bool useCustomEndpoints;
        private Vector3 customStart;
        private Vector3 customEnd;

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            orthographic = (Camera.main != null && Camera.main.orthographic);
            lineRenderer = GetComponent<LineRenderer>();
            lineRenderer.positionCount = 0;
            UpdateFromMaterialChange();
        }

        private void Awake()
        {
            EnsureInitialized();
            isEmitting = StartActive && !ManualMode;

            if (isEmitting)
            {
                timer = 0.0f;
                lineRenderer.enabled = true;
            }
            else
            {
                timer = Duration;
                lineRenderer.positionCount = 0;
                lineRenderer.enabled = false;
            }
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (!isEmitting)
            {
                timer = Duration;
                lineRenderer.positionCount = 0;
                lineRenderer.enabled = false;
            }
        }

        private void OnDisable()
        {
            isEmitting = false;
            if (lineRenderer != null)
            {
                lineRenderer.positionCount = 0;
                lineRenderer.enabled = false;
            }
        }

        private void Start()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            if (!isEmitting && !ManualMode)
                return;

            orthographic = (Camera.main != null && Camera.main.orthographic);
            if (timer <= 0.0f)
            {
                if (ManualMode)
                {
                    timer = Duration;
                    isEmitting = false;
                    lineRenderer.positionCount = 0;
                    lineRenderer.enabled = false;
                    return;
                }
                else
                {
                    Trigger();
                }
            }
            timer -= Time.deltaTime;
        }

        public void SetEndpoints(Vector3 startWorld, Vector3 endWorld)
        {
            customStart = startWorld;
            customEnd = endWorld;
            useCustomEndpoints = true;
        }

        public void ClearCustomEndpoints()
        {
            useCustomEndpoints = false;
        }

        public void StartBolt()
        {
            EnsureInitialized();
            isEmitting = true;
            timer = 0.0f;
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            lineRenderer.enabled = true;
            Trigger();
        }

        public void StopBolt()
        {
            EnsureInitialized();
            isEmitting = false;
            useCustomEndpoints = false;
            timer = Duration;
            lineRenderer.positionCount = 0;
            lineRenderer.enabled = false;
        }

        public void Trigger()
        {
            EnsureInitialized();
            if (lineRenderer == null) return;

            lineRenderer.enabled = true;
            timer = Mathf.Max(0.01f, Duration);

            Vector3 start, end;
            if (useCustomEndpoints)
            {
                start = customStart;
                end = customEnd;
            }
            else
            {
                start = StartObject == null ? StartPosition : StartObject.transform.position + StartPosition;
                end = EndObject == null ? EndPosition : EndObject.transform.position + EndPosition;
            }

            startIndex = 0;
            segments.Clear();
            GenerateLightningBolt(start, end, Generations, Generations, 0.0f);
            UpdateLineRenderer();
        }

        public void UpdateFromMaterialChange()
        {
            if (lineRenderer == null)
                lineRenderer = GetComponent<LineRenderer>();

            int safeColumns = Mathf.Max(1, Columns);
            int safeRows = Mathf.Max(1, Rows);
            size = new Vector2(1.0f / safeColumns, 1.0f / safeRows);
            if (lineRenderer != null && lineRenderer.sharedMaterial != null)
                lineRenderer.material.mainTextureScale = size;

            offsets = new Vector2[safeRows * safeColumns];
            for (int y = 0; y < safeRows; y++)
            {
                for (int x = 0; x < safeColumns; x++)
                {
                    offsets[x + (y * safeColumns)] = new Vector2((float)x / safeColumns, (float)y / safeRows);
                }
            }
        }

        private void GetPerpendicularVector(ref Vector3 directionNormalized, out Vector3 side)
        {
            if (directionNormalized == Vector3.zero)
            {
                side = Vector3.right;
                return;
            }

            float x = directionNormalized.x;
            float y = directionNormalized.y;
            float z = directionNormalized.z;
            float px, py, pz;
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y), az = Mathf.Abs(z);

            if (ax >= ay && ax >= az)
            {
                py = 1.0f;
                pz = 1.0f;
                px = -(y * py + z * pz) / x;
            }
            else if (ay >= az)
            {
                px = 1.0f;
                pz = 1.0f;
                py = -(x * px + z * pz) / y;
            }
            else
            {
                px = 1.0f;
                py = 1.0f;
                pz = -(x * px + y * py) / z;
            }
            side = new Vector3(px, py, pz).normalized;
        }

        private void GenerateLightningBolt(Vector3 start, Vector3 end, int generation, int totalGenerations, float offsetAmount)
        {
            const int maxSegments = 1000;

            if (generation < 0 || generation > 8)
                return;
            if (orthographic)
                start.z = end.z = Mathf.Min(start.z, end.z);

            segments.Add(new KeyValuePair<Vector3, Vector3>(start, end));
            if (generation == 0)
                return;

            Vector3 randomVector;
            if (offsetAmount <= 0.0f)
                offsetAmount = (end - start).magnitude * ChaosFactor;

            while (generation-- > 0 && segments.Count < maxSegments)
            {
                int previousStartIndex = startIndex;
                startIndex = segments.Count;
                for (int i = previousStartIndex; i < startIndex && segments.Count < maxSegments; i++)
                {
                    start = segments[i].Key;
                    end = segments[i].Value;

                    Vector3 midPoint = (start + end) * 0.5f;
                    RandomVector(ref start, ref end, offsetAmount, out randomVector);
                    midPoint += randomVector;

                    segments.Add(new KeyValuePair<Vector3, Vector3>(start, midPoint));
                    segments.Add(new KeyValuePair<Vector3, Vector3>(midPoint, end));
                }

                offsetAmount *= 0.5f;
            }
        }

        public void RandomVector(ref Vector3 start, ref Vector3 end, float offsetAmount, out Vector3 result)
        {
            if (orthographic)
            {
                Vector3 directionNormalized = (end - start).normalized;
                Vector3 side = new Vector3(-directionNormalized.y, directionNormalized.x, directionNormalized.z);
                float distance = ((float)RandomGenerator.NextDouble() * offsetAmount * 2.0f) - offsetAmount;
                result = side * distance;
            }
            else
            {
                Vector3 directionNormalized = (end - start).normalized;
                Vector3 side;
                GetPerpendicularVector(ref directionNormalized, out side);

                float distance = (((float)RandomGenerator.NextDouble() + 0.1f) * offsetAmount);
                float rotationAngle = ((float)RandomGenerator.NextDouble() * 360.0f);
                result = Quaternion.AngleAxis(rotationAngle, directionNormalized) * side * distance;
            }
        }

        private void SelectOffsetFromAnimationMode()
        {
            if (lineRenderer == null || lineRenderer.sharedMaterial == null || offsets == null || offsets.Length == 0)
                return;

            if (offsets.Length == 1 || AnimationMode == LightningBoltAnimationMode.None)
            {
                lineRenderer.material.mainTextureOffset = offsets[0];
                return;
            }

            int index;
            if (AnimationMode == LightningBoltAnimationMode.PingPong)
            {
                index = animationOffsetIndex;
                animationOffsetIndex += animationPingPongDirection;
                if (animationOffsetIndex >= offsets.Length)
                {
                    animationOffsetIndex = offsets.Length - 2;
                    animationPingPongDirection = -1;
                }
                else if (animationOffsetIndex < 0)
                {
                    animationOffsetIndex = 1;
                    animationPingPongDirection = 1;
                }
            }
            else if (AnimationMode == LightningBoltAnimationMode.Loop)
            {
                index = animationOffsetIndex++;
                if (animationOffsetIndex >= offsets.Length)
                    animationOffsetIndex = 0;
            }
            else
            {
                index = RandomGenerator.Next(0, offsets.Length);
            }

            lineRenderer.material.mainTextureOffset = (index >= 0 && index < offsets.Length) ? offsets[index] : offsets[0];
        }

        private void UpdateLineRenderer()
        {
            if (segments.Count == 0 || startIndex >= segments.Count)
            {
                lineRenderer.positionCount = 0;
                return;
            }

            int segmentCount = (segments.Count - startIndex) + 1;
            lineRenderer.positionCount = segmentCount;

            int index = 0;
            lineRenderer.SetPosition(index++, segments[startIndex].Key);

            for (int i = startIndex; i < segments.Count; i++)
                lineRenderer.SetPosition(index++, segments[i].Value);

            segments.Clear();
            SelectOffsetFromAnimationMode();
        }
    }
}