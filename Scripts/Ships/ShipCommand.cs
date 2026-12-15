using Godot;

namespace SpaceFleet;

public readonly record struct ShipCommand(OrderKind Kind,Vector2 Destination,ICombatTarget? Target = null,bool PlayerAttack = false);
