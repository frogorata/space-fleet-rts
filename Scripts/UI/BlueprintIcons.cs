using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace SpaceFleet;

public static class BlueprintIcons
{
    private static readonly Dictionary<string,Texture2D> Cache = new();
    public static Texture2D Get(Blueprint blueprint)
    {
        string key = string.Join(";",blueprint.Modules.Select(m => $"{(int)m.Kind},{m.X},{m.Y},{m.Rotation},{m.Mirrored}"));
        if (Cache.TryGetValue(key,out var texture)) return texture;
        texture = ModuleAtlas.Icon(blueprint);
        if (Cache.Count < 512) Cache[key] = texture;
        return texture;
    }
    public static void Release() { foreach (var texture in Cache.Values) texture.Dispose(); Cache.Clear(); }
}
