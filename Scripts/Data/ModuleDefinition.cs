using Godot;

namespace SpaceFleet;

public enum Team { Neutral = -1, Player = 0, Enemy = 1, Side3, Side4, Side5, Side6, Side7, Side8, Side9, Side10 }
// Append new kinds to preserve numeric IDs in saved blueprints.
public enum ModuleKind { Hull, Armor, Engine, Turret, Laser, Battery, Ammo, Missile, Flak, Shield, Cockpit, Fabricator,
    ArmorCorner, ArmorSlope, ArmorWedge, ArmorBevel, ArmorFin, HeavyHull, HeavyArmor, Cannon, Artillery, Blaster, TwinBlaster, Railgun, Interceptor,
    ArmorRampBase, ArmorRampTip }
public enum WeaponFamily { None, Kinetic, Energy, Missile }
public enum OrderKind { Idle, Move, AttackMove, Attack, Hold, Repair, Patrol }

[GlobalClass]
public partial class ModuleDefinition : Resource
{
    [Export] public ModuleKind Kind { get; set; }
    [Export] public string DisplayName { get; set; } = "";
    [Export] public float HitPoints { get; set; } = 100;
    [Export] public float Mass { get; set; } = 10;
    [Export] public int Cost { get; set; } = 25;
    [Export] public float Thrust { get; set; }
    [Export] public float Damage { get; set; }
    [Export] public float Reload { get; set; } = 1;
    [Export] public float Range { get; set; }
    [Export] public float ArcDegrees { get; set; } = 360;
    [Export] public float BuildPower { get; set; }
    [Export] public string Description { get; set; } = "";
}
