
using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class OilFireVisual : MonoBehaviour
{
    [Header("Fire Spread")]
    public float initialRadius = 0.1f;
    public float spreadSpeed = 1.2f;

    private ParticleSystem fireParticles;
    private OilPuddle oilPuddle;
    private float currentFireRadius;

    private void Awake()
    {
        fireParticles = GetComponent<ParticleSystem>();
    }

    public void Initialize(OilPuddle puddle)
    {
        oilPuddle = puddle;
        currentFireRadius = initialRadius;

        ParticleSystem.ShapeModule shape = fireParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radiusThickness = 1f;
        shape.radius = currentFireRadius;

        fireParticles.Play();
    }

    private void Update()
    {
        if (oilPuddle == null)
            return;

        float targetRadius = oilPuddle.CurrentRadius;

        currentFireRadius = Mathf.MoveTowards(
            currentFireRadius,
            targetRadius,
            spreadSpeed * Time.deltaTime
        );

        ParticleSystem.ShapeModule shape = fireParticles.shape;
        shape.radius = currentFireRadius;
    }
}
