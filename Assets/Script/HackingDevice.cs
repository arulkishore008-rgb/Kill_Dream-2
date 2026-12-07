using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class HackingDevice : MonoBehaviour
{
    [Header("Camera & Toggle")]
    public Camera targetCamera;
    [SerializeField] private KeyCode toggleKey = KeyCode.CapsLock;
    [SerializeField] private int toggleHackCount = 0;
    [SerializeField] private bool canhack = false;

    [Header("Raycast & Interaction")]
    [SerializeField] private LayerMask interactableLayer;
    [SerializeField] private float maxHackDistance = 15f;
    [SerializeField] private KeyCode interactKey = KeyCode.F;

    [Header("Post-Processing")]
    [SerializeField] private Volume postProcessVolume;

    [Header("Hacking UI")]
    [SerializeField] private GameObject overloadUI;

    [Header("Slow Motion")]
    [SerializeField, Range(0.1f, 1f)] private float hackingTimeScale = 0.5f;

    [Header("Hacking Audio")]
    [SerializeField] private AudioSource hackingAudioSource;
    [SerializeField] private AudioClip enterHackSound;
    [SerializeField] private AudioClip exitHackSound;

    private ColorAdjustments colorAdjustments;
    private RaycastHit currentHit;
    private bool hasInteractableTarget;
    private OverloadPanel currentPanel;
    private float previousTimeScale;
    private float previousFixedDeltaTime;
    private bool ownsTimeScale;

    private void Awake()
    {
        if (postProcessVolume != null && postProcessVolume.profile != null)
            postProcessVolume.profile.TryGet(out colorAdjustments);
    }

    private void OnEnable()
    {
        bool startInHackMode = toggleHackCount == 1;
        canhack = false;
        toggleHackCount = 0;
        SetColorAdjustmentsActive(false);
        ClearTarget();

        if (startInHackMode)
            SetHackingMode(true);
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
            SetHackingMode(!canhack);

        if (!canhack)
            return;

        CheckInteractableTarget();

        if (hasInteractableTarget && Input.GetKeyDown(interactKey))
        {
            InteractWithTarget(currentHit);
            ClearTarget();
        }
    }

    private void SetHackingMode(bool active)
    {
        if (active == canhack)
            return;

        if (active)
        {
            if (Time.timeScale <= 0f)
                return;

            previousTimeScale = Time.timeScale;
            previousFixedDeltaTime = Time.fixedDeltaTime;
            ownsTimeScale = true;

            Time.timeScale = hackingTimeScale;
            Time.fixedDeltaTime = previousFixedDeltaTime * (hackingTimeScale / previousTimeScale);
        }
        else
        {
            RestoreTimeScale();
            ClearTarget();
        }

        canhack = active;
        toggleHackCount = active ? 1 : 0;
        SetColorAdjustmentsActive(active);
        PlayHackSound(active ? enterHackSound : exitHackSound);
    }

    private void RestoreTimeScale()
    {
        if (!ownsTimeScale)
            return;

        Time.timeScale = previousTimeScale;
        Time.fixedDeltaTime = previousFixedDeltaTime;
        ownsTimeScale = false;
    }

    private void SetColorAdjustmentsActive(bool isActive)
    {
        if (colorAdjustments != null)
            colorAdjustments.active = isActive;
    }

    private void CheckInteractableTarget()
    {
        hasInteractableTarget = false;
        currentPanel = null;

        if (targetCamera != null)
        {
            Ray ray = new Ray(targetCamera.transform.position, targetCamera.transform.forward);
            Debug.DrawRay(ray.origin, ray.direction * maxHackDistance, Color.cyan);

            if (Physics.Raycast(ray, out currentHit, maxHackDistance, interactableLayer))
            {
                currentPanel = currentHit.collider.GetComponentInParent<OverloadPanel>();
                hasInteractableTarget = currentPanel != null && currentPanel.CanOverload;
            }
        }

        SetOverloadUI(hasInteractableTarget);
    }

    private void InteractWithTarget(RaycastHit hit)
    {
        if (currentPanel != null && currentPanel.CanOverload)
            currentPanel.Overload();
    }

    private void SetOverloadUI(bool active)
    {
        if (overloadUI != null && overloadUI.activeSelf != active)
            overloadUI.SetActive(active);
    }

    private void ClearTarget()
    {
        hasInteractableTarget = false;
        currentPanel = null;
        SetOverloadUI(false);
    }

    private void PlayHackSound(AudioClip clip)
    {
        if (hackingAudioSource != null && clip != null)
            hackingAudioSource.PlayOneShot(clip);
    }

    private void OnDisable()
    {
        RestoreTimeScale();
        canhack = false;
        toggleHackCount = 0;
        SetColorAdjustmentsActive(false);
        ClearTarget();
    }
}
