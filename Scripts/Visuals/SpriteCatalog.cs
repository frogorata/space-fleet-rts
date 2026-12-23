using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Sprite = SpaceFleet.StationPainter.Sprite;

namespace SpaceFleet;

// A model is an image layer in its unrotated local coordinate system.
// Grid=4 stores all 16 edge connections, row-major. The pivot stays in the centre.
internal sealed record SpriteSlot(string Path, Vector2I Size, Action<ModulePainter,Vector2I,int> Paint, int Grid=1)
{
    public Vector2I SheetSize => Size*Grid;
}

internal static class SpriteCatalog
{
    internal const int Cell = 16;
    private static SpriteSlot Body(ModuleKind k,bool close)
    {
        var size=ModuleCatalog.Size(k)*Cell;
        string folder=close ? "ships" : "far";
        return new SpriteSlot($"{folder}/{k}.png",size,(p,center,mask)=>p.Tile(k,center-size/2,mask,close),
            ModuleCatalog.IsHull(k) || ModuleCatalog.IsArmor(k) ? 4 : 1);
    }
    public static readonly Dictionary<ModuleKind,SpriteSlot> Bodies = ModuleCatalog.Kinds.ToDictionary(k=>k,k=>Body(k,true));
    public static readonly Dictionary<ModuleKind,SpriteSlot> Far = ModuleCatalog.Kinds.ToDictionary(k=>k,k=>Body(k,false));
    public static readonly Dictionary<ModuleKind,SpriteSlot> Heads = ModuleCatalog.Kinds.Where(ModuleCatalog.Rotating)
        .ToDictionary(k=>k,k=>new SpriteSlot($"heads/{k}.png",Vector2I.One*(24*ModuleCatalog.Size(k).X),
            (p,center,_)=>p.Head(k,center,ModuleCatalog.Size(k).X)));
    public static readonly Dictionary<Sprite,SpriteSlot> Stations = Enum.GetValues<Sprite>()
        .Where(s=>s is not (Sprite.TurretIcon or Sprite.InterceptorIcon))
        .ToDictionary(s=>s,s=>new SpriteSlot($"stations/{s}.png",Vector2I.One*(2*StationPainter.Half(s)),
            (p,center,_)=>p.Structure(s,center)));
    public static IEnumerable<SpriteSlot> Main => Bodies.Values.Concat(Heads.Values).Concat(Stations.Values);
    public static IEnumerable<SpriteSlot> All => Main.Concat(Far.Values);

    // Reuse the game's painter for templates and previews. Scratch space also covers
    // clipped overscan on the outer edges of some of the procedural station layers.
    public static Image Render(SpriteSlot slot,ModelPack pack,Color team,int mask=0)
    {
        const int stride=208;
        var pixels=new byte[stride*stride*4];
        var painter=new ModulePainter(pixels,stride,team,pack);
        var center=Vector2I.One*(stride/2);
        var start=center-slot.Size/2;
        slot.Paint(painter,center,mask);
        using var img=Image.CreateFromData(stride,stride,false,Image.Format.Rgba8,pixels);
        return img.GetRegion(new Rect2I(start,slot.Size));
    }
}
