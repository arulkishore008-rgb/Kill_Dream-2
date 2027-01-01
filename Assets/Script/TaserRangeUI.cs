using UnityEngine;

public class TaserRangeUI : MonoBehaviour
{
    public static TaserRangeUI Instance { get; private set; }

    [SerializeField] private GameObject promptImage;

    private bool currentVisible;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        currentVisible = false;

        if (promptImage != null)
            promptImage.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public static void SetVisible(bool visible)
    {
        if (Instance == null || Instance.promptImage == null) return;
        if (Instance.currentVisible == visible) return;

        Instance.currentVisible = visible;
        Instance.promptImage.SetActive(visible);
    }
}