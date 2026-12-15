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
        string key = string.Join(";",blueprint.Modules.Select(m => $"{(int)m.Kind},{m.X},{m.Y},{m.Rotation}"));
        if (Cache.TryGetValue(key,out var texture)) return texture;
        using var picture = Image.CreateEmpty(48,36,false,Image.Format.Rgba8);
        picture.Fill(Colors.Transparent);
        int minX = blueprint.Modules.Select(m => m.X).DefaultIfEmpty(0).Min(), maxX = blueprint.Modules.Select(m => m.X).DefaultIfEmpty(0).Max();
        int minY = blueprint.Modules.Select(m => m.Y).DefaultIfEmpty(0).Min(), maxY = blueprint.Modules.Select(m => m.Y).DefaultIfEmpty(0).Max();
        int cell = Math.Min(7,Math.Min(44 / (maxX - minX + 1),32 / (maxY - minY + 1)));
        int left = (48 - (maxX - minX + 1) * cell) / 2, top = (36 - (maxY - minY + 1) * cell) / 2;
        foreach (var module in blueprint.Modules)
        {
            Color color = module.Kind switch { ModuleKind.Engine => VisualStyle.Cyan,ModuleKind.Turret or ModuleKind.Missile or ModuleKind.Laser or ModuleKind.Flak or ModuleKind.Fabricator => VisualStyle.Amber,ModuleKind.Battery => VisualStyle.Violet,ModuleKind.Shield => new Color("6ee8bd"),ModuleKind.Cockpit => Colors.White,_ => ModuleCatalog.Blue.Lightened(.35f) };
            var outline = ModuleCatalog.IsArmor(module.Kind)
                ? ModulePainter.Outline(module.Kind,Vector2.One * (cell - 1) / 2,cell,module.Rotation * Mathf.Pi / 2) : null;
            for (int y = 0; y < cell - 1; y++) for (int x = 0; x < cell - 1; x++)
            {
                if (outline != null && !Geometry2D.IsPointInPolygon(new Vector2(x + .5f,y + .5f),outline)) continue;
                picture.SetPixel(left + (module.X - minX) * cell + x,top + (module.Y - minY) * cell + y,color);
            }
        }
        texture = ImageTexture.CreateFromImage(picture);
        if (Cache.Count < 512) Cache[key] = texture;
        return texture;
    }
    public static void Release() { Cache.Clear(); }
}
