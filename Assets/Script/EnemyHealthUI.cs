using UnityEngine;
using UnityEngine.UI;

public class EnemyHealthUI : MonoBehaviour
{
    public EnemyAI enemy;
    public Canvas worldCanvas;
    public Slider healthSlider;
    public Transform viewCamera;
    [Min(0f)] public float showAfterExposure = 2f;
    [Min(0.01f)] public float fillSpeed = 3f;
    private float visibleUntil;
    private float displayed = 1f;

    private void Awake()
    {
        if (enemy == null) enemy = GetComponentInParent<EnemyAI>();
        if (worldCanvas == null) worldCanvas = GetComponentInChildren<Canvas>(true);
        if (worldCanvas != null) worldCanvas.enabled = false;
        if (healthSlider != null) { healthSlider.minValue = 0f; healthSlider.maxValue = 1f; healthSlider.interactable = false; }
    }

    private void LateUpdate()
    {
        if (enemy == null || worldCanvas == null || healthSlider == null) return;
        if (enemy.IsSuffocating && !enemy.IsDead()) visibleUntil = Time.time + showAfterExposure;
        bool visible = !enemy.IsDead() && !enemy.IsBeingTakenDown && (enemy.IsSuffocating || Time.time < visibleUntil);
        worldCanvas.enabled = visible;
        float target = Mathf.Clamp01(enemy.health / Mathf.Max(0.01f, enemy.MaximumHealth));
        displayed = visible ? Mathf.MoveTowards(displayed, target, fillSpeed * Time.deltaTime) : target;
        healthSlider.SetValueWithoutNotify(displayed);
        if (!visible) return;
        if (viewCamera == null && Camera.main != null) viewCamera = Camera.main.transform;
        if (viewCamera != null) worldCanvas.transform.rotation = viewCamera.rotation;
    }
}
