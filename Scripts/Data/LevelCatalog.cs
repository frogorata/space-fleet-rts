using Godot;
using System.Collections.Generic;

namespace SpaceFleet;

public static class LevelCatalog
{
    public const int Count = 4;
    private static readonly Dictionary<int,LevelDefinition> Cache = new();
    public static LevelDefinition Get(int id)
    {
        id = Mathf.Clamp(id,1,Count);
        if (!Cache.TryGetValue(id,out var level)) Cache[id] = level = GD.Load<LevelDefinition>($"res://Resources/Levels/Level{id}.tres");
        return level;
    }
}
