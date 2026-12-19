using Godot;
using System;
using System.Collections.Generic;

namespace SpaceFleet;

/// <summary>One nearest-filtered sheet per team. Shared by the editor and every ship.</summary>
internal sealed class ModuleAtlas
{
    private static readonly Dictionary<uint,ModuleAtlas> Sheets = new();
    private const int Stride=512, Slot=48, Columns=10;
    private readonly Texture2D _sheet;
    private readonly Dictionary<(ModuleKind,int,bool),Rect2> _tiles = new();
    private readonly Dictionary<ModuleKind,Rect2> _heads = new();
    public static ModuleAtlas Get(Color color)
    {
        uint key=color.ToRgba32();
        if (!Sheets.TryGetValue(key,out var atlas)) Sheets[key]=atlas=new ModuleAtlas(color);
        return atlas;
    }
    public static void Release()
    {
        foreach (var sheet in Sheets.Values) sheet._sheet.Dispose();
        Sheets.Clear();
    }
    private ModuleAtlas(Color color)
    {
        int count=0;
        var pixels=new byte[Stride*768*4];
        var painter=new ModulePainter(pixels,Stride,color);
        Vector2I Next()
        {
            int id=count++;
            return new Vector2I(id%Columns,id/Columns)*Slot;
        }
        foreach(var k in ModuleCatalog.Kinds)
        {
            for(int mask=0;mask<(ModuleCatalog.IsHull(k)?16:1);mask++)
            for(int detail=0;detail<=1;detail++)
            {
                var at=Next();
                painter.Tile(k,at,mask,detail==1);
                _tiles[(k,mask,detail==1)]=new Rect2(at,ModuleCatalog.Size(k)*16);
            }
            if (!ModuleCatalog.Rotating(k)) continue;
            var center=Next()+new Vector2I(24,24);
            int scale=ModuleCatalog.Size(k).X;
            painter.Head(k,center,scale);
            var half=new Vector2I(12,12)*scale;
            _heads[k]=new Rect2(center-half,half*2);
        }
        using var img=Image.CreateFromData(Stride,768,false,Image.Format.Rgba8,pixels);
        _sheet=ImageTexture.CreateFromImage(img);
    }
    private void Blit(CanvasItem c,Vector2 center,float size,float angle,Rect2 src,Color tint,bool mirrored=false)
    {
        var world=src.Size*(size/16);
        bool rotated=angle!=0 || mirrored;
        if (rotated) c.DrawSetTransform(center,angle,mirrored ? new Vector2(1,-1) : Vector2.One);
        c.DrawTextureRectRegion(_sheet,new Rect2((rotated?Vector2.Zero:center)-world/2,world),src,tint);
        if (rotated) c.DrawSetTransform(Vector2.Zero);
    }
    public void Body(CanvasItem c,ModuleKind k,Vector2 at,float size,int turn,Color tint,int mask=0,bool close=true,bool mirrored=false)
    {
        Blit(c,at,size,ModuleCatalog.IsHull(k)?0:turn*Mathf.Pi/2,_tiles[(k,mask,close)],tint,mirrored && !ModuleCatalog.IsHull(k));
    }
    public void Wreck(CanvasItem c,ModulePlacement p,Vector2 at,float rotation,byte[]? tiles,int offset)
    {
        bool hull = ModuleCatalog.IsHull(p.Kind);
        int mask = 0;
        var tint = new Color(.58f,.61f,.67f);
        if (tiles != null && offset+3 < tiles.Length)
        {
            var skin = new Plating((ushort)(tiles[offset] | tiles[offset+1]<<8));
            mask = tiles[offset+2];
            if (skin.Marks != 0 || tiles[offset+3] != 0)
                tint = skin.ModuleTint(p,tiles[offset+3],true);
        }
        Blit(c,at,ModuleCatalog.CellSize,rotation+(hull ? 0 : p.Rotation*Mathf.Pi/2),
            _tiles[(p.Kind,mask,tiles!=null)],tint,!hull && p.Mirrored);
    }
    public void Head(CanvasItem c,ModuleKind k,Vector2 at,float size,float angle,Color tint,bool mirrored=false)
    {
        if (_heads.TryGetValue(k,out var src)) Blit(c,at,size,angle,src,tint,mirrored);
    }
    public void Preview(CanvasItem c,ModuleKind k,Vector2 center,float size,int turn,Color color,bool mirrored=false)
    {
        Body(c,k,center,size,turn,color,mirrored:mirrored);
        Head(c,k,center,size,turn*Mathf.Pi/2,color,mirrored);
    }

    // Sample the original tiles for small library cards, preserving part silhouettes.
    public static Texture2D Icon(Blueprint blueprint)
    {
        int left=5,right=-5,top=5,bottom=-5;
        foreach(var p in blueprint.Modules)
        {
            left=Math.Min(left,p.X); right=Math.Max(right,p.Bounds.End.X);
            top=Math.Min(top,p.Y); bottom=Math.Max(bottom,p.Bounds.End.Y);
        }
        using var icon=Image.CreateEmpty(48,36,false,Image.Format.Rgba8);
        icon.Fill(Colors.Transparent);
        int cell=Math.Min(8,Math.Min(46/Math.Max(1,right-left),34/Math.Max(1,bottom-top)));
        int ox=(48-(right-left)*cell)/2,oy=(36-(bottom-top)*cell)/2;
        var pixels=new byte[48*48*4];
        var painter=new ModulePainter(pixels,48,ModuleCatalog.Blue);
        foreach(var p in blueprint.Modules)
        {
            Array.Clear(pixels);
            painter.Tile(p.Kind,Vector2I.Zero,0,false);
            var src=ModuleCatalog.Size(p.Kind)*16;
            if(ModuleCatalog.Rotating(p.Kind)) painter.Head(p.Kind,src/2,src.X/16);
            for (int y=0;y<p.Size.Y*cell;y++)
            for (int x=0;x<p.Size.X*cell;x++)
            {
                int u=(x*16+8)/cell,v=(y*16+8)/cell;
                var (sx,sy)=p.Rotation switch
                {
                    1=>(v,src.Y-1-u),2=>(src.X-1-u,src.Y-1-v),3=>(src.X-1-v,u),_=>(u,v)
                };
                if (p.Mirrored) sy=src.Y-1-sy;
                int b=(sy*48+sx)*4;
                if(pixels[b+3]!=0) icon.SetPixel(ox+(p.X-left)*cell+x,oy+(p.Y-top)*cell+y,Color.Color8(pixels[b],pixels[b+1],pixels[b+2]));
            }
        }
        return ImageTexture.CreateFromImage(icon);
    }
}
