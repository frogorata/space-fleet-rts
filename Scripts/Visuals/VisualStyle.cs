using Godot;
using System;
using System.Collections.Generic;

namespace SpaceFleet;

public static class VisualStyle
{
    public static readonly Color Cyan = new("53dfeb"), Amber = new("f2ba62"), Violet = new("9d8ce8"), Navy = new("233e60");
    private static readonly Dictionary<uint,Texture2D> Glows = new();
    private static Texture2D? _knob,_on,_off;
    public static Texture2D SliderKnob => _knob ??= Handle(null);
    public static Texture2D Switch(bool enabled) => enabled ? _on ??= Handle(true) : _off ??= Handle(false);
    private static Texture2D Handle(bool? enabled)
    {
        int w=enabled.HasValue ? 34 : 14;
        using var img=Image.CreateEmpty(w,16,false,Image.Format.Rgba8);
        var edge=enabled==false ? new Color("536779") : UiKit.Mint;
        img.Fill(edge);
        img.FillRect(new Rect2I(2,2,w-4,12),new Color("071523"));
        img.FillRect(new Rect2I(enabled==true ? w-12 : 4,4,8,8),enabled==false ? UiKit.Muted : UiKit.Mint);
        return ImageTexture.CreateFromImage(img);
    }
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
        foreach (var texture in Glows.Values) texture.Dispose(); Glows.Clear(); _knob?.Dispose(); _knob = null;
        _on?.Dispose(); _off?.Dispose(); _on=_off=null;
    }
}
