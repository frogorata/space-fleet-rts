using Godot;
using System;

namespace SpaceFleet;

// Pixel coordinates are local to the part. Each logical cell has a 16×16 source tile.
internal sealed partial class ModulePainter
{
    private readonly Color _base, _trim, _dark;
    private static readonly Color Ink = new("091625"), Night = new("20364e"), Shadow = new("405973"),
        Steel = new("7290ac"), Rim = new("adc9db"), Light = new("e1f4ff"), Ice = new("55ffef"),
        Gold = new("ffbc50"), Amber = new("ff7847"), Violet = new("ba9bff");
    private readonly byte[] _pixels;
    private readonly int _stride;
    private int _x, _y;
    private readonly Color _team;
    private readonly ModelPack _pack;
    public ModulePainter(byte[] pixels,int stride,Color team,ModelPack? pack=null)
    {
        _pixels = pixels; _stride = stride;
        _team=team;
        _pack=pack ?? ModelPack.Active;
        (_base,_trim,_dark)=ModelPack.Paints(team);
    }

    private void Box(int x,int y,int w,int h,Color c)
    {
        byte r=(byte)c.R8, g=(byte)c.G8, b=(byte)c.B8;
        for (int j=0;j<h;j++)
        {
            int p = ((_y+y+j)*_stride + _x+x)*4;
            for (int i=0;i<w;i++)
            {
                _pixels[p++]=r; _pixels[p++]=g; _pixels[p++]=b; _pixels[p++]=255;
            }
        }
    }

    private void Disc(int x,int y,int radius,Color color)
    {
        for (int i=-radius;i<radius;i++)
        {
            int r = Mathf.RoundToInt(Mathf.Sqrt(radius*radius - (i+.5f)*(i+.5f)));
            Box(x-r,y+i,r*2,1,color);
        }
    }

    private static int Edge(ModuleKind kind,int y,int n) => kind switch
    {
        ModuleKind.ArmorCorner => y+1,
        ModuleKind.ArmorSlope => Math.Min(n,8+y),
        // The two halves sample one 32×16 diagonal, including identical 8-pixel mating edges.
        ModuleKind.ArmorRampBase => Math.Min(n,2*y+1),
        ModuleKind.ArmorRampTip => Math.Max(0,2*y+1-n),
        ModuleKind.ArmorWedge => n-Math.Abs(y*2-15)*3/4,
        ModuleKind.ArmorBevel => n-Math.Max(0,Math.Abs(y*2-15)/2-2),
        ModuleKind.ArmorFin => 2+y/2,
        _ => n
    };

    // Side bits are in texture space. Only bridge a seam if the silhouettes touch.
    private static int Border(ModulePlacement p,int side)
    {
        if (ModuleCatalog.IsHull(p.Kind) || p.Kind is ModuleKind.Armor or ModuleKind.HeavyArmor) return 0xffff;
        int local = (side - p.Rotation + 4) % 4;
        if (p.Mirrored) local = (6 - local) % 4;
        int bits = 0;
        for (int i=0;i<16;i++)
        {
            int t = p.Mirrored ? 15-i : i;
            var (x,y) = local switch { 0 => (t,0), 1 => (15,t), 2 => (15-t,15), _ => (0,15-t) };
            if (x<Edge(p.Kind,y,16)) bits |= 1<<i;
        }
        return bits;
    }
    private static readonly Vector2I[] Sides = { Vector2I.Up,Vector2I.Right,Vector2I.Down,Vector2I.Left };
    internal static int Join(ModulePlacement p,System.Collections.Generic.IReadOnlyList<ModulePlacement> parts)
    {
        bool hull = ModuleCatalog.IsHull(p.Kind);
        if (!hull && !ModuleCatalog.IsArmor(p.Kind)) return 0;
        int mask=0;
        for(int side=0;side<4;side++)
        {
            int edge=Border(p,side);
            if ((edge & (edge-1))==0) continue;
            int n=p.Size.X;
            for(int i=0;i<n;i++)
            {
                var cell=p.Cell+Sides[side]+(side switch
                {
                    0=>new Vector2I(i,0), 1=>new Vector2I(n-1,i),
                    2=>new Vector2I(i,n-1), _=>new Vector2I(0,i)
                });
                bool covered=false;
                for(int j=0;j<parts.Count;j++)
                {
                    var q=parts[j];
                    if (!q.Bounds.HasPoint(cell)) continue;
                    if (ModuleCatalog.IsHull(q.Kind)) covered=true;
                    else if (ModuleCatalog.IsArmor(q.Kind))
                    {
                        int opposite=Border(q,(side+2)%4);
                        // Adjacent edges run in opposite directions.
                        covered=true;
                        for(int k=0;k<16;k++)
                            if ((edge&(1<<k))!=0 && (opposite&(1<<(15-k)))==0) { covered=false; break; }
                    }
                    break;
                }
                if (!covered) continue;
                // Two nibbles fit the existing wreck byte. Walk each side clockwise.
                int local=hull ? side : (side-p.Rotation+4)%4;
                int half=side<2 ? i : n-1-i;
                if (!hull && p.Mirrored) { local=(6-local)%4; half=n-1-half; }
                mask |= 1<<(local+half*4);
            }
        }
        return mask;
    }
    private void Armor(ModuleKind kind,int n,int join,bool close)
    {
        if (kind is ModuleKind.ArmorRampBase or ModuleKind.ArmorRampTip)
        {
            for(int y=0;y<n;y++)
            {
                int w=Edge(kind,y,n);
                for(int x=0;x<w;x++)
                {
                    int distance=y-(x+1)/2-(kind==ModuleKind.ArmorRampTip ? n/2 : 0);
                    var color=distance switch { 0=>Ink, 1=>_trim, 2=>_base, 3=>Night, 4=>Shadow, 5=>Rim, _=>Steel };
                    if ((x==0 && (join&8)==0) || (x==n-1 && (join&2)==0) || (y==n-1 && (join&4)==0))
                        color=Ink;
                    else if (distance>3 && y==n-2 && (join&4)==0) color=Shadow;
                    Box(x,y,1,1,color);
                }
            }
            return;
        }
        for (int y=0;y<n;y++)
        {
            int w=Edge(kind,y,n);
            bool top=(join&1)==0, bottom=(join&4)==0, left=(join&8)==0;
            bool right=w<n || (join&2)==0;
            if ((top && y==0) || (bottom && y==n-1)) { Box(0,y,w,1,Ink); continue; }
            Box(0,y,w,1,top && y==1 ? Light : bottom && y==n-2 ? Shadow : Steel);
            if (left) { Box(0,y,1,1,Ink); if (w>2) Box(1,y,1,1,Rim); }
            if (right)
            {
                Box(w-1,y,1,1,Ink);
                if (w>=4) Box(w-3,y,2,1,y<3 ? _trim : _base);
                if (w>=6) Box(w-4,y,1,1,Rim);
                if (close && w>=9 && y>2 && y<n-2) Box(w-6,y,2,1,Shadow);
            }
            else Box(n-1,y,1,1,Shadow);
            if (close && y==n-1 && !bottom) Box(0,y,w,1,Shadow);
        }
        if (!close) return;
        if (n==32)
        {
            // Inset octagonal glacis, reinforced corners and a recessed team stripe.
            for(int y=4;y<28;y++)
            {
                int x=4+Math.Max(0,Math.Abs(y*2-31)/2-7);
                Box(x,y,32-2*x,1,Night);
                if (y is 4 or 27) continue;
                Box(x+1,y,30-2*x,1,y<16 ? Rim : Shadow);
                if (y>6 && y<25) Box(x+2,y,28-2*x,1,Steel);
            }
            Box(8,14,16,5,Night); Box(9,15,14,2,_base); Box(9,15,14,1,_trim);
            for(int i=0;i<4;i++)
            {
                int x=9+i%2*12,y=9+i/2*12;
                Box(x,y,2,2,Shadow); Box(x,y,2,1,Light);
            }
        }
        else if (Edge(kind,10,n)>=9)
        {
            Box(3,10,3,2,Shadow); Box(3,10,3,1,_trim);
        }
    }
    private void Frame(int n,int join,bool close)
    {
        // Sloped shoulders around a raised, matte deck.
        Box(0,0,n,n,Steel);
        if (close)
        {
            if ((join&1)==0) Box(0,2,n,2,new Color("89a7bf"));
            if ((join&4)==0) Box(0,n-4,n,2,new Color("516b87"));
            if ((join&2)==0) Box(n-3,1,1,n-2,new Color("506e8d"));
            if ((join&8)==0) Box(2,1,1,n-3,new Color("92b1cb"));
        }
        if ((join&1)==0) { Box(0,0,n,2,Ink); Box(0,1,n,1,Rim); }
        if ((join&2)==0) { Box(n-2,0,2,n,Shadow); Box(n-1,0,1,n,Ink); }
        if ((join&4)==0) { Box(0,n-2,n,2,Night); Box(0,n-1,n,1,Ink); }
        if ((join&8)==0) { Box(0,0,1,n,Ink); Box(1,1,1,n-2,Rim); }
        // Compact brackets stay inside each panel even when the outside frame joins.
        int inset=n==32 ? 4 : 3;
        int length=n==32 ? 6 : 3;
        for(int i=0;i<4;i++)
        {
            bool left=(i&1)==0, top=i<2;
            int x=left ? inset : n-1-inset, y=top ? inset : n-1-inset;
            int startX=left ? x : x-length+1, startY=top ? y : y-length+1;
            if (close)
            {
                Box(startX,y+1,length,1,Shadow);
                Box(x+1,startY,1,length,Shadow);
            }
            Box(startX,y,length,1,_base);
            Box(x,startY,1,length,_base);
            if (close) Box(x,y,1,1,_trim);
        }
        if (n==32)
        {
            Box(10,10,12,12,Shadow);
            Box(11,11,10,10,Rim);
            Box(11,12,10,9,Steel);
            Box(14,14,4,4,_dark);
            Box(14,14,4,3,_base);
        }
    }

    public void Tile(ModuleKind kind,Vector2I at,int join,bool close)
    {
        if (!close && _pack.Stamp(SpriteCatalog.Far[kind],_pixels,_stride,_team,at,join)) return;
        var body=SpriteCatalog.Bodies[kind];
        if (_pack.Stamp(body,_pixels,_stride,_team,at,join)) return;
        (_x,_y)=(at.X,at.Y);
        var size=body.Size;
        int w=size.X,h=size.Y;
        if (ModuleCatalog.IsArmor(kind)) { Armor(kind,w,join,close); return; }
        if (ModuleCatalog.IsHull(kind)) { Frame(w,join,close); return; }
        Box(0,0,w,h,Ink); Box(1,1,w-2,h-2,Shadow);
        Box(1,1,w-2,2,_trim); Box(1,h-4,w-2,3,_dark); Box(1,h-4,w-2,1,_base);
        if (close) { Box(2,4,1,h-9,Steel); Box(w-3,4,1,h-9,Steel); }
        if (ModuleCatalog.Rotating(kind))
        {
            Disc(w/2,h/2,w/2-1,Ink); Disc(w/2,h/2,w/2-2,Steel); Disc(w/2,h/2,w/2-3,Night);
            return;
        }
        switch (kind)
        {
            case ModuleKind.Cockpit:
                Box(1,2,12,12,_base); Box(2,3,10,10,Ink); Box(12,5,2,6,Ink);
                Box(5,4,5,8,_dark); Box(7,4,3,8,Ice); Box(10,6,3,4,Ice);
                Box(7,4,2,3,Light); Box(2,6,2,4,_trim);
                break;
            case ModuleKind.Engine:
                Box(0,2,8,12,Ink); Box(0,4,3,8,Ice); Box(1,6,2,4,Light);
                Box(5,3,8,10,_base); Box(5,9,8,4,_dark); Box(5,3,8,2,_trim);
                for (int i=0;i<3;i++) Box(6+i*3,5,1,6,Night);
                break;
            case ModuleKind.Laser:
            case ModuleKind.Railgun:
                int mid=h/2;
                Box(2,3,w-2,h-6,Ink); Box(2,mid-2,w-2,4,kind==ModuleKind.Laser ? Ice : Violet);
                Box(4,mid-1,w-5,1,Light);
                for (int s=-1;s<=1;s+=2)
                {
                    int y=s<0 ? 3 : mid+2;
                    Box(4,y,w-5,mid-5,Steel); Box(4,y,w-5,2,Rim);
                    if (w>16)
                    {
                        Panel(3,y,12,mid-5,_base);
                        Box(6,y+4,6,3,Night); Box(7,y+4,4,1,Ice);
                        for (int i=0;i<5;i++)
                        {
                            int x=16+i*5;
                            Box(x,y+1,4,9,Ink); Box(x+1,y+2,2,7,Plasma);
                            Box(x+1,y+3,2,4,Violet);
                        }
                        Panel(w-7,y,7,mid-5,Shadow);
                        Box(w-4,y+3,2,5,Violet);
                    }
                    else
                    {
                        Box(3,y,5,mid-5,_base);
                        Box(10,y,2,mid-5,Night); Box(13,y,2,mid-5,Ice);
                    }
                }
                break;
            case ModuleKind.Shield:
                Disc(8,8,7,Ink); Disc(8,8,6,_base); Disc(8,8,5,Night);
                for(int y=0;y<8;y++){int r=Math.Min(y,7-y); Box(7-r,4+y,r*2+2,1,Ice);}
                Box(7,7,2,2,Light);
                break;
            case ModuleKind.Battery:
            case ModuleKind.Ammo:
                Box(3,3,10,10,Ink);
                for(int i=0;i<3;i++)
                {
                    if(kind==ModuleKind.Ammo) { Box(4+i*3,5,2,7,Gold); Box(4+i*3,9,2,2,Amber); }
                    else { Box(4,4+i*3,8,2,Violet); Box(4,4+i*3,2,2,Light); }
                }
                break;
            case ModuleKind.Fabricator:
                Box(2,3,12,10,Night); Box(6,3,4,10,Gold); Box(3,6,10,4,Gold);
                Box(7,6,2,4,Light); Box(12,4,3,2,Ice); Box(12,10,3,2,Ice);
                break;
        }
    }

    public void Head(ModuleKind kind,Vector2I center,int scale)
    {
        (_x,_y)=(center.X,center.Y);
        var head=SpriteCatalog.Heads[kind];
        if (_pack.Stamp(head,_pixels,_stride,_team,center-head.Size/2)) return;
        // Keep barrel tips inside the atlas' 24/48 px head slot.
        int r=6*scale;
        Disc(0,0,r,Ink); Disc(0,0,r-1,_dark);
        if (kind==ModuleKind.Interceptor)
        {
            Panel(-5,-5,9,10,_base);
            Disc(-1,0,4,Night); Disc(-1,0,3,Mint); Disc(-1,0,1,Light);
            for (int s=-1;s<=1;s+=2)
            {
                Box(2,s*3-1,6,3,Ink); Box(3,s*3,5,1,Mint);
            }
            return;
        }
        if (kind==ModuleKind.Missile)
        {
            Panel(-6,-6,12,12,_base,3);
            Box(-4,-5,9,10,Ink);
            for (int j=0;j<2;j++) for(int i=0;i<2;i++)
            {
                int x=-3+i*4,y=-4+j*5;
                Box(x,y,3,3,Amber); Box(x,y,3,1,Gold); Box(x+1,y+1,1,1,Light);
            }
            return;
        }
        bool energy=ModuleCatalog.Family(kind)==WeaponFamily.Energy;
        int length=kind switch { ModuleKind.Cannon=>12, ModuleKind.Artillery=>23, ModuleKind.Flak=>9, _=>10*scale };
        bool pair=kind is ModuleKind.Flak or ModuleKind.TwinBlaster;
        int width=kind switch { ModuleKind.Artillery=>5, ModuleKind.Cannon or ModuleKind.TwinBlaster=>3, _=>2 };
        for (int i=0;i<(pair?2:1);i++)
        {
            int y=pair ? (i==0?-3:3)*scale : 0;
            Box(0,y-width,length,width*2,Ink);
            Box(1,y-width+1,length-2,width*2-2,energy ? Ice : Steel);
            Box(1,y-width+1,length-3,1,Light);
            if (energy)
            {
                for (int k=4*scale;k<length-2;k+=3*scale)
                    Box(k,y-width,scale,width*2,Violet);
                Box(length-2,y-width+1,2,width*2-2,Ice);
            }
            else if (kind==ModuleKind.Turret)
            {
                Box(2,y-3,6,6,Ink);
                for (int k=-2;k<=2;k+=2) Box(2,y+k,7,1,Rim);
                Box(5,y-3,2,6,_base);
            }
            else
            {
                Box(length-4,y-width,3,width*2,Shadow);
                Box(length-3,y-width+1,1,width*2-2,Gold);
                if (kind==ModuleKind.Artillery)
                {
                    Box(4,-3,10,6,Night); Box(6,-2,7,4,Rim);
                    Box(9,-5,2,10,Shadow); Box(9,-4,2,2,Light);
                }
            }
        }
        Panel(-r,-r+1,r+3,r*2-2,_base,2);
        Box(-r+2,-r+3,4*scale,2*r-6,Night);
        for (int y=-r+4;y<=r-4;y+=3)
            Box(-r+3,y,4*scale-2,1,energy ? Ice : Rim);
        if (scale==2)
        {
            Box(-10,-2,11,4,_dark); Box(-9,-1,9,2,energy ? Ice : Gold);
        }
    }
}
