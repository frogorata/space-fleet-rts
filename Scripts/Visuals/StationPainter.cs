using Godot;
using Sprite = SpaceFleet.StationPainter.Sprite;
using System;
using System.Collections.Generic;

namespace SpaceFleet;

// A team shares one sheet. Only weapon heads turn, leaving the platform and lighting fixed.
public static class StationPainter
{
    internal enum Sprite
    {
        Command, CommandGun, Mine, Refinery, Bunker, Yard1, Yard2, Yard3,
        Station, Repair, Hospital, Shield, ShieldArray, Mount, HeavyMount,
        Gun, Cannon, Cannon2, Missile, Missile2, Laser, Laser2,
        Interceptor, Emitter, Artillery, Artillery2, TurretIcon, InterceptorIcon
    }
    private const int Slot=64, Columns=6;
    private static readonly Dictionary<uint,Texture2D> Sheets = new();
    private static Vector2I Origin(Sprite id) => new((int)id%Columns*Slot,(int)id/Columns*Slot);
    private static Texture2D Sheet(Color team)
    {
        uint key=team.ToRgba32();
        if (Sheets.TryGetValue(key,out var texture)) return texture;
        var sprites=Enum.GetValues<Sprite>();
        int width=Slot*Columns, height=Slot*((sprites.Length+Columns-1)/Columns);
        var pixels=new byte[width*height*4];
        var painter=new ModulePainter(pixels,width,team);
        foreach (var id in sprites) painter.Structure(id,Origin(id)+Vector2I.One*32);
        using var img=Image.CreateFromData(width,height,false,Image.Format.Rgba8,pixels);
        return Sheets[key]=ImageTexture.CreateFromImage(img);
    }
    public static Texture2D Icon(InstallationKind kind,Color team)
    {
        var id = kind switch
        {
            InstallationKind.Mine => Sprite.Mine, InstallationKind.Yard1 => Sprite.Yard1,
            InstallationKind.Defense => Sprite.TurretIcon, InstallationKind.Interceptor => Sprite.InterceptorIcon,
            _ => Sprite.Station
        };
        return new AtlasTexture { Atlas = Sheet(team),Region = new Rect2(Origin(id),Vector2.One*Slot) };
    }
    public static void Release()
    {
        foreach (var sheet in Sheets.Values) sheet.Dispose();
        Sheets.Clear();
    }
    private static void Draw(CanvasItem canvas,Color team,Sprite id,float angle=0,float scale=2)
    {
        var size=Vector2.One*(Slot*scale);
        if (angle!=0) canvas.DrawSetTransform(Vector2.Zero,angle);
        canvas.DrawTextureRectRegion(Sheet(team),new Rect2(-size/2,size),new Rect2(Origin(id),Vector2.One*Slot));
        if (angle!=0) canvas.DrawSetTransform(Vector2.Zero);
    }
    public static void Command(CanvasItem c,Color team,float heading)
    {
        VisualStyle.Glow(c,Vector2.Zero,151,team,.26f);
        Draw(c,team,Sprite.Command,scale:3);
        Draw(c,team,Sprite.CommandGun,heading,3);
    }
    public static void Yard(CanvasItem c,Color team,int tier)
    {
        VisualStyle.Glow(c,Vector2.Zero,90,team,.22f);
        Draw(c,team,tier switch { 3=>Sprite.Yard3, 2=>Sprite.Yard2, _=>Sprite.Yard1 });
    }
    public static void Repair(CanvasItem c,Color team,int tier)
    {
        Draw(c,team,tier==2 ? Sprite.Hospital : Sprite.Repair);
        VisualStyle.Glow(c,Vector2.Zero,33,new Color("53ffc1"),.32f);
    }
    public static void Building(CanvasItem c,InstallationKind kind,InstallationUpgrade upgrade,Color team,float heading,float charge)
    {
        VisualStyle.Glow(c,Vector2.Zero,80,team,.18f);
        if (kind==InstallationKind.Interceptor)
        {
            Draw(c,team,Sprite.Interceptor,scale:1.55f);
            Draw(c,team,Sprite.Emitter,heading,1.55f);
            return;
        }
        if (kind==InstallationKind.Defense)
        {
            bool heavy=upgrade is InstallationUpgrade.Cannon2 or InstallationUpgrade.Laser2 or InstallationUpgrade.Missile2 or InstallationUpgrade.Artillery2;
            Draw(c,team,heavy ? Sprite.HeavyMount : Sprite.Mount);
            Draw(c,team,upgrade switch
            {
                InstallationUpgrade.Artillery => Sprite.Artillery, InstallationUpgrade.Artillery2 => Sprite.Artillery2,
                InstallationUpgrade.Cannon => Sprite.Cannon, InstallationUpgrade.Cannon2 => Sprite.Cannon2,
                InstallationUpgrade.Missile => Sprite.Missile, InstallationUpgrade.Missile2 => Sprite.Missile2,
                InstallationUpgrade.Laser => Sprite.Laser, InstallationUpgrade.Laser2 => Sprite.Laser2,
                _ => Sprite.Gun
            },heading);
            return;
        }
        Draw(c,team,upgrade switch
        {
            InstallationUpgrade.MineOutput => Sprite.Refinery, InstallationUpgrade.MineArmor => Sprite.Bunker,
            InstallationUpgrade.Shield => Sprite.Shield, InstallationUpgrade.Shield2 => Sprite.ShieldArray,
            _ => kind==InstallationKind.Mine ? Sprite.Mine : Sprite.Station
        });
        if (charge>0) VisualStyle.Glow(c,Vector2.Zero,40,VisualStyle.Cyan,.58f*charge);
        if (upgrade==InstallationUpgrade.MineOutput) VisualStyle.Glow(c,Vector2.Zero,34,new Color("ff9440"),.4f);
    }
}

internal sealed partial class ModulePainter
{
    private static readonly Color Mint=new("4bf0aa"), Jade=new("168c81"), Plasma=new("8152df");

    // Bevels, seams and light from the upper left are baked at native resolution.
    private void Panel(int x,int y,int w,int h,Color face,int cut=2)
    {
        for (int i=0;i<h;i++)
        {
            int dx=Math.Max(0,cut-Math.Min(i,h-1-i));
            Box(x+dx,y+i,w-2*dx,1,Ink);
            if (i==0 || i==h-1) continue;
            Box(x+dx+1,y+i,w-2*dx-2,1,i==1 ? face.Lightened(.46f) : i>=h-3 ? face.Darkened(.44f) : face);
            if (i>1 && i<h-3) Box(x+dx+1,y+i,1,1,face.Lightened(.23f));
        }
    }

    private void Hub(int r,Color color)
    {
        Disc(0,0,r,Ink); Disc(0,-1,r-2,Rim); Disc(0,0,r-2,Shadow);
        Disc(0,0,r-4,color); Disc(0,0,r-5,Ink);
    }
    private void Diamond(int r,Color shade,Color light)
    {
        for (int i=-r;i<r;i++)
        {
            int dx=r-Math.Abs(i);
            Box(-dx,i,2*dx,1,i<0 ? light : shade);
            Box(-dx,i,dx,1,i<0 ? Light : light);
        }
    }
    private void Pod(int x,int y,Color light)
    {
        Panel(x-6,y-6,12,12,_base,3);
        Box(x-4,y-3,8,5,Ink); Box(x-3,y-2,6,2,light);
        Box(x-2,y+3,4,1,_trim);
    }
    private void FrameArms(int distance,Color lamp)
    {
        Panel(-distance,-5,distance*2,10,Steel);
        Panel(-5,-distance,10,distance*2,Steel);
        for (int s=-1;s<=1;s+=2)
        {
            Pod(s*distance,0,lamp);
            Pod(0,s*distance,lamp);
        }
    }
    private void Corners(int d,Color lamp)
    {
        for (int x=-1;x<=1;x+=2)
        for (int y=-1;y<=1;y+=2) Pod(d*x,d*y,lamp);
    }

    private void DryDock(int tier)
    {
        Panel(-23,-19,46,38,Steel,5);
        Box(-15,-16,30,32,Night);
        for (int i=-3;i<=3;i++) Box(-14,4*i,28,2,Ink);
        for (int s=-1;s<=1;s+=2)
        {
            int x=20*s;
            Panel(x-6,-23,12,46,_base,4);
            Panel(x-4,-12,8,24,Steel);
            Box(x-3,-9,6,18,Ink);
            for (int i=0;i<tier;i++) Box(x-2,5*i-(tier-1)*5/2-1,4,2,Ice);
            for (int k=-1;k<=1;k+=2)
            {
                int y=k*16;
                Panel(x-6,y-5,12,10,_dark);
                Box(x-3,y-2,6,2,Gold);
                int reach=7+tier*2;
                Panel(s>0 ? 17-reach : -17,y-3,reach,6,Steel,1);
                Box(s>0 ? 17-reach : -17,y-1,reach,1,Ice);
                if (tier>=2) Panel(26*s-4,k*10-6,8,12,_base);
            }
            if (tier==3)
            {
                Panel(-13,21*s-4,26,8,_base);
                Box(-9,21*s-2,18,4,Ink);
                for (int j=-2;j<=2;j++) Box(j*4-1,21*s-1,2,2,Gold);
            }
        }
        Box(-10,11,20,1,Gold);
    }

    private void Extractor(bool fast,bool armored)
    {
        if (armored) Panel(-23,-23,46,46,Steel,10);
        if (fast)
        {
            Hub(23,Amber);
            Corners(16,Amber);
        }
        FrameArms(22,fast ? Amber : Gold);
        if (armored)
        {
            for (int sx=-1;sx<=1;sx+=2)
            for (int sy=-1;sy<=1;sy+=2)
            {
                Panel(16*sx-7,16*sy-7,14,14,_base,4);
                Box(16*sx-3,16*sy-2,6,3,_dark);
            }
        }
        Hub(18,_base);
        for (int i=0;i<8;i++)
        {
            var p=Vector2.Right.Rotated(i*Mathf.Pi/4)*11;
            Box(Mathf.RoundToInt(p.X)-1,Mathf.RoundToInt(p.Y)-1,2,2,fast ? Amber : Gold);
        }
        Disc(0,0,9,fast ? Amber : Shadow); Disc(0,0,8,Night);
        Diamond(6,fast ? Amber : new Color("ad562a"),Gold);
    }

    private void Service(bool large)
    {
        if (large) { Hub(25,Mint); Corners(16,Mint); }
        FrameArms(21,Mint);
        Hub(17,Mint);
        Panel(-10,-10,20,20,Jade,5);
        Box(-3,-8,6,16,Mint); Box(-8,-3,16,6,Mint);
        Box(-2,-6,4,12,Light); Box(-6,-2,12,4,Light);
    }

    private void Projector(bool large)
    {
        Hub(large ? 25 : 22,Ice);
        Disc(0,0,large ? 18 : 15,Night);
        int count=large ? 6 : 3;
        for (int i=0;i<count;i++)
        {
            var p=Vector2.Up.Rotated(Mathf.Tau*i/count)*23;
            Pod(Mathf.RoundToInt(p.X),Mathf.RoundToInt(p.Y),Ice);
        }
        Hub(15,_trim);
        Disc(0,0,9,_dark);
        Diamond(8,_base,Ice);
    }

    private void Mount(bool heavy)
    {
        Panel(-19,-19,38,38,Shadow,9);
        if (heavy) FrameArms(21,Gold);
        Corners(heavy ? 16 : 13,heavy ? Gold : Ice);
        Hub(heavy ? 19 : 16,_base);
        Disc(0,0,heavy ? 13 : 10,Night);
    }

    private void Battery(StationPainter.Sprite id)
    {
        if (id is Sprite.Missile or Sprite.Missile2)
        {
            bool large=id==Sprite.Missile2;
            Panel(-9,-12,18,24,_base,4);
            for (int s=-1;s<=1;s+=2)
            {
                int y=8*s;
                Panel(large ? -13 : -10,y-7,large ? 28 : 22,14,Steel,3);
                Box(large ? -10 : -7,y-5,large ? 22 : 16,9,Ink);
                for (int i=0;i<(large ? 3 : 2);i++)
                {
                    int x=(large ? -7 : -4)+i*8;
                    Disc(x,y,3,Amber); Disc(x,y-1,2,Gold); Box(x-1,y-2,2,1,Light);
                }
            }
            return;
        }
        bool laser=id is Sprite.Laser or Sprite.Laser2 or Sprite.CommandGun;
        bool heavy=id is Sprite.Cannon2 or Sprite.Laser2;
        int n=id switch { Sprite.Cannon2=>3, Sprite.Cannon or Sprite.Laser2=>2, _=>1 };
        int length=heavy ? 27 : 23;
        int width=laser ? 5 : n>1 ? 3 : 4;
        for (int j=0;j<n;j++)
        {
            int y=(2*j-n+1)*(laser ? 7 : 4);
            Box(0,y-width,length,width*2,Ink);
            Box(0,y-width+1,length-2,width*2-2,Steel);
            Box(1,y-width+1,length-4,1,Light);
            if (laser)
            {
                Color glow=id==Sprite.CommandGun ? Ice : Violet;
                Box(3,y-3,length-3,6,Night);
                Box(4,y-2,length-4,4,glow);
                Box(4,y-1,length-4,2,Light);
                for (int k=9;k<length-3;k+=5)
                {
                    Box(k,y-5,2,10,Plasma);
                    Box(k,y-4,2,2,glow);
                }
            }
            else
            {
                Panel(length-7,y-width,7,width*2,Shadow,1);
                Box(length-4,y-width+1,2,2*width-2,Gold);
            }
        }
        int r=heavy ? 13 : 10;
        Panel(-r,-r,r+8,r*2,_base,4);
        Panel(-r+3,-r+4,11,r*2-8,Steel);
        for (int y=-r+7;y<r-5;y+=3) Box(-r+5,y,6,2,Ink);
        Box(4,-4,2,8,laser ? Ice : Gold);
    }

    public void Structure(Sprite id,Vector2I center)
    {
        (_x,_y)=(center.X,center.Y);
        switch (id)
        {
            case Sprite.TurretIcon: Mount(false); Battery(Sprite.Gun); break;
            case Sprite.InterceptorIcon: Structure(Sprite.Interceptor,center); Structure(Sprite.Emitter,center); break;
            case Sprite.Interceptor:
                Hub(20,Jade); Corners(15,Mint); Hub(16,_base);
                break;
            case Sprite.Emitter:
                Panel(-13,-9,24,18,_base,4);
                Panel(1,-6,23,12,Jade,3);
                Box(5,-3,19,6,Ink); Box(6,-2,18,4,Mint); Box(9,-1,15,2,Light);
                Disc(-4,0,8,Ink); Disc(-4,0,6,Jade); Disc(-4,0,4,Mint); Disc(-5,-1,2,Light);
                break;
            case Sprite.Artillery: case Sprite.Artillery2:
                bool siege = id == Sprite.Artillery2;
                Panel(-16,-13,27,26,_base,5);
                Panel(-8,-6,37,12,Steel);
                Box(6,-3,20,5,Shadow); Box(8,-2,16,2,Light);
                Panel(22,-7,9,14,Shadow); Box(26,-5,2,10,Gold);
                for (int s=-1;s<=1;s+=2)
                {
                    int y = s*10;
                    Panel(-14,y-4,siege ? 32 : 20,8,Steel);
                    for (int x=-11;x<(siege ? 14 : 3);x+=4) Box(x,y-2,2,4,Amber);
                }
                Panel(-18,-7,13,14,_base,3);
                Box(-15,-4,6,8,Night); Box(-14,-3,2,6,siege ? Gold : Ice);
                break;
            case Sprite.Command:
                Hub(28,_trim);
                Corners(18,Gold);
                FrameArms(25,Ice);
                Hub(20,_base);
                Disc(0,0,13,Steel);
                Disc(0,0,11,Ice);
                break;
            case Sprite.Mine: case Sprite.Bunker: case Sprite.Refinery:
                Extractor(id==Sprite.Refinery,id==Sprite.Bunker);
                break;
            case Sprite.Yard1: case Sprite.Yard2: case Sprite.Yard3:
                DryDock(id-Sprite.Yard1+1);
                break;
            case Sprite.Station:
                Hub(19,_base);
                for (int i=0;i<3;i++)
                {
                    var p=Vector2.Up.Rotated(i*Mathf.Tau/3)*19;
                    int x=Mathf.RoundToInt(p.X),y=Mathf.RoundToInt(p.Y);
                    Panel(x-9,y-7,18,14,_base,4);
                    Box(x-5,y-3,10,5,Night); Box(x-3,y-2,6,2,Gold);
                }
                Hub(12,_trim); Disc(0,0,5,_base); Disc(0,0,2,Ice);
                break;
            case Sprite.Repair: case Sprite.Hospital: Service(id==Sprite.Hospital); break;
            case Sprite.Shield: case Sprite.ShieldArray: Projector(id==Sprite.ShieldArray); break;
            case Sprite.Mount: case Sprite.HeavyMount: Mount(id==Sprite.HeavyMount); break;
            default: Battery(id); break;
        }
    }
}
