using Godot;
using System;
using System.Collections.Generic;

namespace SpaceFleet;

public static class VisualStyle
{
    public static bool Dark { get; private set; }
    public static Color Surface(string hex)
    {
        var color = new Color(hex);
        if (!Dark) return color;
        float light = (color.R + color.G + color.B) / 3;
        if (light < .65f) return color;
        var mapped = light > .97f ? new Color("131b28") : light > .91f ? new Color("192333") : light > .82f ? new Color("253247") : new Color("35465f");
        mapped.A = color.A; return mapped;
    }
    public static void SetDark(bool dark)
    {
        if (Dark == dark) return;
        Dark = dark; _background = null;
        RenderingServer.SetDefaultClearColor(dark ? Colors.Black : new Color("f9fbfd"));
    }
    public static readonly Color Cyan = new("53dfeb"), Amber = new("f2ba62"), Violet = new("9d8ce8"), Navy = new("233e60");
    private static readonly Dictionary<uint,Texture2D> Glows = new();
    private static Texture2D? _background;
    private static Texture2D? _knob;
    public static Texture2D SliderKnob => _knob ??= new GradientTexture2D
    {
        Width = 18,Height = 18,Fill = GradientTexture2D.FillEnum.Radial,FillFrom = new Vector2(.5f,.5f),FillTo = new Vector2(1,.5f),
        Gradient = new Gradient { Offsets = new[] { 0f,.58f,.66f,.86f,1f },Colors = new[] { Colors.White,Colors.White,ModuleCatalog.Blue,ModuleCatalog.Blue,new Color(ModuleCatalog.Blue,0) } }
    };
    public static Texture2D Background => _background ??= new GradientTexture2D
    {
        Width = 256,Height = 256,FillFrom = Vector2.Zero,FillTo = Vector2.One,
        Gradient = new Gradient { Offsets = new[] { 0f,.5f,1f },Colors = Dark ? new[] { new Color("080d15"),new Color("101925"),new Color("121321") } : new[] { new Color("edf7ff"),new Color("f9fbff"),new Color("f1eefb") } }
    };
    public static void Glow(CanvasItem canvas,Vector2 at,float radius,Color color,float opacity = .3f)
    {
        uint key = color.ToRgba32() >> 8;
        if (!Glows.TryGetValue(key,out var texture))
        {
            texture = new GradientTexture2D { Width = 96,Height = 96,Fill = GradientTexture2D.FillEnum.Radial,FillFrom = new Vector2(.5f,.5f),FillTo = new Vector2(1,.5f),
                Gradient = new Gradient { Offsets = new[] { 0f,.25f,1f },Colors = new[] { color,new Color(color,.55f),new Color(color,0) } } };
            Glows[key] = texture;
        }
        canvas.DrawTextureRect(texture,new Rect2(at - Vector2.One * radius,Vector2.One * radius * 2),false,new Color(1,1,1,opacity));
    }
    public static Vector2[] Polygon(Vector2 at,float radius,int sides = 6,float angle = -Mathf.Pi / 2)
    {
        var points = new Vector2[sides]; for (int i = 0; i < sides; i++) points[i] = at + Vector2.Right.Rotated(angle + i * Mathf.Tau / sides) * radius; return points;
    }
    public static void Plate(CanvasItem canvas,Vector2 at,float radius,Color fill,Color border,int sides = 6,float angle = -Mathf.Pi / 2)
    {
        var points = Polygon(at,radius,sides,angle); canvas.DrawColoredPolygon(points,fill);
        var outline = new Vector2[sides + 1]; Array.Copy(points,outline,sides); outline[sides] = points[0]; canvas.DrawPolyline(outline,border,1.8f,true);
    }
    public static void ReleaseResources()
    {
        BattleArt.Release(); ProjectileArt.Release(); Plating.Release(); ModuleAtlas.Release(); StationPainter.Release(); BlueprintIcons.Release();
        foreach (var texture in Glows.Values) texture.Dispose(); Glows.Clear(); _background?.Dispose(); _background = null; _knob?.Dispose(); _knob = null;
    }
}
