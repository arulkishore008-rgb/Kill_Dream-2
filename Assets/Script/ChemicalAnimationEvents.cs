using UnityEngine;

public class ChemicalAnimationEvents : MonoBehaviour
{
    public EnemyAI enemy;

    private void Awake()
    {
        if (enemy == null) enemy = GetComponentInParent<EnemyAI>();
    }

    public void OnCoughAnimationEvent()
    {
        if (enemy != null) enemy.OnCoughAnimationEvent();
    }
}
