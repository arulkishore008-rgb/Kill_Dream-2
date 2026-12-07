using UnityEngine;

public struct DeathContext
{
    public Vector3 Point { get; private set; }
    public Vector3 Direction { get; private set; }
    public float Impulse { get; private set; }
    public float Radius { get; private set; }
    public bool IsExplosion { get; private set; }

    public static DeathContext Natural(Vector3 point) => new DeathContext { Point = point };

    public static DeathContext Directional(Vector3 point, Vector3 direction, float impulse)
    {
        return new DeathContext { Point = point, Direction = direction.normalized, Impulse = Mathf.Max(0f, impulse) };
    }

    public static DeathContext Explosion(Vector3 center, float impulse, float radius)
    {
        return new DeathContext { Point = center, Impulse = Mathf.Max(0f, impulse), Radius = Mathf.Max(0.01f, radius), IsExplosion = true };
    }
}
