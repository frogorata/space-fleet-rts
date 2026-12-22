using Godot;
using System;
using System.Collections.Generic;

namespace SpaceFleet;

public static class ModuleCatalog
{
    public const float CellSize = 18;
    public const int MaxModules = 56;
    public static readonly Color Blue = new("2875dc");
    public static readonly Color Red = new("df5364");
    public static Color Ink => new(VisualStyle.Dark ? "dfe8f5" : "20324c");
    private static readonly Dictionary<ModuleKind, ModuleDefinition> Definitions = new();
    private static readonly Color[] SideColors =
    {
        new("40a67b"),new("b08af4"),new("df9a38"),new("42b7bc"),new("d56ac1"),new("9dab46"),new("e98465"),new("959cf2")
    };
    public static Color ColorFor(Team team) => team switch
    {
        Team.Player => Blue, Team.Enemy => Red, Team.Neutral => new Color("94a3b8"), _ => SideColors[(int)team - 2]
    };
    public static ModuleDefinition Get(ModuleKind kind)
    {
        if (!Definitions.TryGetValue(kind, out var definition))
        {
            definition = GD.Load<ModuleDefinition>($"res://Resources/Modules/{kind}.tres");
            Definitions[kind] = definition;
        }
        return definition;
    }
    public static IEnumerable<ModuleKind> Kinds => Enum.GetValues<ModuleKind>();
    public static Vector2I Size(ModuleKind kind,int rotation = 0) => kind switch
    {
        ModuleKind.Railgun => (rotation & 1) == 0 ? new(3,2) : new(2,3),
        ModuleKind.HeavyHull or ModuleKind.HeavyArmor or ModuleKind.Artillery or ModuleKind.TwinBlaster => new(2,2),
        _ => Vector2I.One
    };
    public static int Tier(ModuleKind kind) => kind switch
    {
        ModuleKind.Artillery or ModuleKind.Railgun => 3,
        ModuleKind.HeavyHull or ModuleKind.HeavyArmor or ModuleKind.TwinBlaster or ModuleKind.Cannon or ModuleKind.Shield or ModuleKind.Interceptor => 2,
        _ => 1
    };
    public static WeaponFamily Family(ModuleKind kind) => kind switch
    {
        ModuleKind.Turret or ModuleKind.Flak or ModuleKind.Cannon or ModuleKind.Artillery => WeaponFamily.Kinetic,
        ModuleKind.Blaster or ModuleKind.TwinBlaster or ModuleKind.Railgun or ModuleKind.Laser => WeaponFamily.Energy,
        ModuleKind.Missile => WeaponFamily.Missile,
        _ => WeaponFamily.None
    };
    public static bool IsHull(ModuleKind kind) => kind is ModuleKind.Hull or ModuleKind.HeavyHull;
    public static bool IsWeapon(ModuleKind kind) => Family(kind) != WeaponFamily.None || kind == ModuleKind.Interceptor;
    public static bool Rotating(ModuleKind kind) => IsWeapon(kind) && kind is not (ModuleKind.Laser or ModuleKind.Railgun);
    public static bool IsArmor(ModuleKind kind) => kind is ModuleKind.Armor or ModuleKind.ArmorCorner or ModuleKind.ArmorSlope or ModuleKind.ArmorWedge
        or ModuleKind.ArmorBevel or ModuleKind.ArmorFin or ModuleKind.HeavyArmor or ModuleKind.ArmorRampBase or ModuleKind.ArmorRampTip;
    public static bool NeedsAmmo(ModuleKind kind) => Family(kind) is WeaponFamily.Kinetic or WeaponFamily.Missile;
    public static int AmmoCost(ModuleKind kind) => kind switch
    {
        ModuleKind.Missile => 4, ModuleKind.Cannon => 3, ModuleKind.Artillery => 9, _ => NeedsAmmo(kind) ? 1 : 0
    };
    public static int EnergyCost(ModuleKind kind) => kind switch
    {
        ModuleKind.Interceptor => 12, ModuleKind.Laser => 14, ModuleKind.Blaster => 4, ModuleKind.TwinBlaster => 12, ModuleKind.Railgun => 90, _ => 0
    };
}
