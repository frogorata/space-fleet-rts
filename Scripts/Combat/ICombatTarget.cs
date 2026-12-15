using Godot;

namespace SpaceFleet;

public interface ICombatTarget
{
    Team Team { get; }
    bool Alive { get; }
    Vector2 GlobalPosition { get; }
    float Radius { get; }
    Vector2 AimPoint(Vector2 origin);
    Vector2 ReceiveHit(float damage, Vector2 origin, Vector2 aim);
}
