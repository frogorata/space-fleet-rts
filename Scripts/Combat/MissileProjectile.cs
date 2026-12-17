using Godot;

namespace SpaceFleet;

public sealed class MissileProjectile
{
    public int Id { get; init; }
    public Vector2 Position { get; set; }
    public Vector2 Velocity { get; set; }
    public Team Team { get; init; }
    public ICombatTarget Target { get; init; } = null!;
    public float Damage { get; set; }
    public float DefenseDelay;
    public float Life { get; set; } = 4;
    public float Hp { get; set; } = 3;
}
