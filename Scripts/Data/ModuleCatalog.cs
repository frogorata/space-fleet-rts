using Godot;
using System;
using System.Collections.Generic;

namespace SpaceFleet;

public static class ModuleCatalog
{
    public const float CellSize = 18;
    public const int MaxModules = 40;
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
    public static string Symbol(ModuleKind kind) => kind switch
    {
        ModuleKind.Hull => "H", ModuleKind.Armor or ModuleKind.ArmorCorner or ModuleKind.ArmorSlope or ModuleKind.ArmorWedge => "A", ModuleKind.Engine => "E",
        ModuleKind.Turret => "T", ModuleKind.Laser => "L", ModuleKind.Battery => "B",
        ModuleKind.Ammo => "M", ModuleKind.Missile => "R", ModuleKind.Flak => "F", ModuleKind.Shield => "S", _ => "?"
    };
    public static bool IsWeapon(ModuleKind kind) => kind is ModuleKind.Turret or ModuleKind.Laser or ModuleKind.Missile or ModuleKind.Flak;
    public static bool IsArmor(ModuleKind kind) => kind is ModuleKind.Armor or ModuleKind.ArmorCorner or ModuleKind.ArmorSlope or ModuleKind.ArmorWedge;
    public static bool NeedsAmmo(ModuleKind kind) => kind is ModuleKind.Turret or ModuleKind.Missile or ModuleKind.Flak;
}
