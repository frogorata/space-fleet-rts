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
    public ModulePainter(byte[] pixels,int stride,Color team)
    {
        _pixels = pixels; _stride = stride;
        _base = team.Lightened(.11f); _trim = team.Lightened(.53f); _dark = team.Darkened(.45f);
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
        ModuleKind.ArmorSlope => Math.Min(n,6+y),
        ModuleKind.ArmorWedge => n-Math.Abs(y*2-15)*3/4,
        ModuleKind.ArmorBevel => n-Math.Max(0,Math.Abs(y*2-15)/2-2),
        ModuleKind.ArmorFin => 2+y/2,
        _ => n
    };

    private void Armor(ModuleKind kind,int n,bool close)
    {
        for (int y=0;y<n;y++)
        {
            int w=Edge(kind,y,n);
            Box(0,y,w,1,Ink);
            if (y==0 || y==n-1 || w<=2) continue;
            Box(1,y,w-2,1,y==1 ? Light : y==n-2 ? Shadow : Steel);
            if (w>4) Box(w-4,y,3,1,y<=2 ? _trim : _base);
            if (close && w>6) Box(w-6,y,1,1,Rim);
        }
        if (n==32)
            for(int i=0;i<3;i++)
            {
                Box(3,3+i*9,19,8,Shadow); Box(4,3+i*9,17,6,Rim);
                Box(5,4+i*9,15,5,Steel); Box(7,5+i*9,2,2,Ink);
            }
    }
    private void Frame(int n,int join,bool close)
    {
        Box(0,0,n,n,Steel);
        if ((join&1)==0) { Box(0,0,n,2,Ink); Box(0,1,n,1,Rim); }
        if ((join&2)==0) { Box(n-2,0,2,n,Shadow); Box(n-1,0,1,n,Ink); }
        if ((join&4)==0) { Box(0,n-2,n,2,Shadow); Box(0,n-1,n,1,Ink); }
        if ((join&8)==0) { Box(0,0,1,n,Ink); Box(1,1,1,n-2,Rim); }
        if (close)
        {
            Box(3,3,n-6,1,Rim); Box(3,4,1,n-7,Rim); Box(4,n-4,n-7,1,Shadow);
            Box(n-6,5,2,2,Shadow);
        }
        if (n==32)
        {
            Box(5,6,22,20,Shadow); Box(6,7,20,17,Night);
            for (int i=0;i<4;i++) { Box(8,9+i*4,16,2,Steel); Box(10,9+i*4,4,1,Rim); }
            Box(3,13,26,6,_dark); Box(3,13,26,4,_base); Box(3,13,26,1,_trim);
        }
        else
        {
            Box(6,0,4,n,_base); Box(6,0,1,n,_trim);
        }
    }

    public void Tile(ModuleKind kind,Vector2I at,int join,bool close)
    {
        (_x,_y)=(at.X,at.Y);
        var size=ModuleCatalog.Size(kind)*16;
        int w=size.X,h=size.Y;
        if (ModuleCatalog.IsArmor(kind)) { Armor(kind,w,close); return; }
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
