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
        Interceptor, Emitter, Artillery, Artillery2, TurretIcon, InterceptorIcon, Command2, CommandGun2,
        IndustrialMine, FortressMine, LightGun, Drill0, Drill1, Drill2
    }
    internal const float Pixel = ModuleCatalog.CellSize/16f;
    private const int Slot=176, Columns=6;
    internal static int Half(Sprite id) => id switch
    {
        Sprite.Command or Sprite.CommandGun => 86, Sprite.Command2 or Sprite.CommandGun2 => 88,
        Sprite.Yard3 => 80, Sprite.Yard2 => 66,
        Sprite.Interceptor or Sprite.Emitter or Sprite.InterceptorIcon => 36,
        _ => 56
    };
    private static Rect2 Region(Sprite id) => new(Origin(id)+Vector2I.One*(Slot/2-Half(id)),Vector2.One*(2*Half(id)));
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
        foreach (var id in sprites) painter.Structure(id,Origin(id)+Vector2I.One*(Slot/2));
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
        return new AtlasTexture { Atlas = Sheet(team),Region = Region(id) };
    }
    public static void Release()
    {
        RuinPainter.Release();
        foreach (var sheet in Sheets.Values) sheet.Dispose();
        Sheets.Clear();
    }
    private static void Draw(CanvasItem canvas,Color team,Sprite id,float angle=0,StrategicEconomy.Wreck? wreck=null,float kick=0)
    {
        var src=Region(id);
        var size=src.Size*Pixel;
        var skin=wreck?.Structure is { } source ? new Plating(source.Marks) : canvas switch
        {
            Installation i=>i.Skin, BaseStation b=>b.Skin,
            RepairDock { Structure: { } i }=>i.Skin,
            Shipyard { Structure: { } i }=>i.Skin,
            _=>default
        };
        var material=skin.Marks!=0 || wreck!=null ? Plating.Material : null;
        if (canvas.Material!=material) canvas.Material=material;
        int radius=id switch
        {
            Sprite.Command or Sprite.CommandGun=>76, Sprite.Command2 or Sprite.CommandGun2=>87,
            Sprite.Yard1=>43, Sprite.Yard2=>52, Sprite.Yard3=>63,
            Sprite.Interceptor or Sprite.Emitter=>28, Sprite.Mount=>35, _=>44
        };
        if (wreck!=null || angle!=0) canvas.DrawSetTransform(wreck?.Position ?? Vector2.Zero,angle);
        // The hull is stationary. Its marks must not jump as the gun changes heading.
        var tint = wreck!=null ? skin.WreckTint(radius,angle) :
            id is Sprite.CommandGun or Sprite.CommandGun2 ? Colors.White : skin.Tint(radius,angle);
        canvas.DrawTextureRectRegion(Sheet(team),new Rect2(-size/2-Vector2.Right*kick,size),src,tint);
        if (wreck!=null || angle!=0) canvas.DrawSetTransform(Vector2.Zero);
    }

    internal static Sprite DrawWreck(Node2D canvas,StrategicEconomy.Wreck wreck,StrategicEconomy.Ruin source)
    {
        // Use the same layers and UVs as the living building. Only the head rotates.
        (Sprite hull,Sprite? head) = source.Kind is { } kind ? Parts(kind,source.Upgrade) :
            source.HeadquartersTier == 2 ? (Sprite.Command2,Sprite.CommandGun2) : (Sprite.Command,Sprite.CommandGun);
        var steel = new Color("667893");
        Draw(canvas,steel,hull,0,wreck);
        if (head.HasValue) Draw(canvas,steel,head.Value,wreck.Rotation,wreck);
        return hull;
    }
    public static void Command(CanvasItem c,Color team,float heading,float kick=0)
    {
        VisualStyle.Glow(c,Vector2.Zero,151,team,.26f);
        bool advanced = c is BaseStation { Tier:2 };
        Draw(c,team,advanced ? Sprite.Command2 : Sprite.Command);
        Draw(c,team,advanced ? Sprite.CommandGun2 : Sprite.CommandGun,heading,kick:kick);
    }
    // Physical dimensions of the slipway, independent of the sprite resolution.
    public static float YardScale(int tier) => tier switch { 3 => 2.9f, 2 => 2.4f, _ => 2f };
    public static void Yard(CanvasItem c,Color team,int tier)
    {
        float scale = YardScale(tier);
        VisualStyle.Glow(c,Vector2.Zero,45*scale,team,.22f);
        Draw(c,team,tier switch { 3=>Sprite.Yard3, 2=>Sprite.Yard2, _=>Sprite.Yard1 });
    }
    public static void Repair(CanvasItem c,Color team,int tier)
    {
        Draw(c,team,tier==2 ? Sprite.Hospital : Sprite.Repair);
        VisualStyle.Glow(c,Vector2.Zero,33,new Color("53ffc1"),.32f);
    }
    internal static (Sprite Hull,Sprite? Head) Parts(InstallationKind kind,InstallationUpgrade upgrade)
    {
        if (kind==InstallationKind.Interceptor) return (Sprite.Interceptor,Sprite.Emitter);
        if (upgrade==InstallationUpgrade.MineFortress) return (Sprite.FortressMine,Sprite.LightGun);
        if (kind==InstallationKind.Defense)
        {
            bool heavy=upgrade is InstallationUpgrade.Cannon2 or InstallationUpgrade.Laser2 or InstallationUpgrade.Missile2 or InstallationUpgrade.Artillery2;
            return (heavy ? Sprite.HeavyMount : Sprite.Mount,upgrade switch
            {
                InstallationUpgrade.Artillery => Sprite.Artillery, InstallationUpgrade.Artillery2 => Sprite.Artillery2,
                InstallationUpgrade.Cannon => Sprite.Cannon, InstallationUpgrade.Cannon2 => Sprite.Cannon2,
                InstallationUpgrade.Missile => Sprite.Missile, InstallationUpgrade.Missile2 => Sprite.Missile2,
                InstallationUpgrade.Laser => Sprite.Laser, InstallationUpgrade.Laser2 => Sprite.Laser2,
                _ => Sprite.Gun
            });
        }
        return (upgrade switch
        {
            InstallationUpgrade.Yard2 => Sprite.Yard2, InstallationUpgrade.Yard3 => Sprite.Yard3,
            InstallationUpgrade.Repair => Sprite.Repair, InstallationUpgrade.Repair2 => Sprite.Hospital,
            InstallationUpgrade.MineOutput => Sprite.Refinery, InstallationUpgrade.MineArmor => Sprite.Bunker,
            InstallationUpgrade.MineOutput3 => Sprite.IndustrialMine,
            InstallationUpgrade.Shield => Sprite.Shield, InstallationUpgrade.Shield2 => Sprite.ShieldArray,
            _ when kind==InstallationKind.Yard1 => Sprite.Yard1,
            _ => kind==InstallationKind.Mine ? Sprite.Mine : Sprite.Station
        },null);
    }
    public static void Building(CanvasItem c,InstallationKind kind,InstallationUpgrade upgrade,Color team,float heading,float charge,float kick=0,int extractionFrame=-1)
    {
        VisualStyle.Glow(c,Vector2.Zero,80,team,.18f);
        var (hull,head) = Parts(kind,upgrade);
        Draw(c,team,hull);
        if (kind==InstallationKind.Mine && extractionFrame>=0)
            Draw(c,team,Sprite.Drill0+extractionFrame);
        if (head is { } gun) Draw(c,team,gun,heading,kick:kick);
        if (charge>0) VisualStyle.Glow(c,Vector2.Zero,40,VisualStyle.Cyan,.58f*charge);
        if (upgrade is InstallationUpgrade.MineOutput or InstallationUpgrade.MineOutput3)
            VisualStyle.Glow(c,Vector2.Zero,34,new Color("ff9440"),.4f);
    }
}

internal sealed partial class ModulePainter
{
    private static readonly Color Mint=new("4bf0aa"), Jade=new("168c81"), Plasma=new("8152df");

    // Map design coordinates to the shared 16 pixels per ship cell. Edges,
    // bevels and engraved lines are then drawn at single-pixel precision.
    private float _grid = 1;
    private int Px(int v) => Mathf.RoundToInt(v*_grid);
    private void PlateBox(int x,int y,int w,int h,Color c) =>
        Box(Px(x),Px(y),Px(x+w)-Px(x),Px(y+h)-Px(y),c);
    private void Ring(int x,int y,int r,Color c) => Disc(Px(x),Px(y),Px(r),c);
    private void Panel(int x,int y,int w,int h,Color face,int cut=2)
    {
        w=Px(x+w)-Px(x); h=Px(y+h)-Px(y);
        x=Px(x); y=Px(y); cut=Px(cut);
        for (int i=0;i<h;i++)
        {
            int dx=Math.Max(0,cut-Math.Min(i,h-1-i));
            Box(x+dx,y+i,w-2*dx,1,Ink);
            if (i==0 || i==h-1) continue;
            Box(x+dx+1,y+i,w-2*dx-2,1,i==1 ? face.Lightened(.46f) : i>=h-3 ? face.Darkened(.44f) : face);
            if (i>1 && i<h-3)
            {
                Box(x+dx+1,y+i,1,1,face.Lightened(.23f));
                Box(x+w-dx-2,y+i,1,1,face.Darkened(.24f));
            }
        }
        if (w<14 || h<11) return;
        foreach (int side in new[]{3,w-5})
        {
            Box(x+side,y+cut+1,2,2,Night);
            Box(x+side,y+h-cut-4,2,2,Night);
            Box(x+side,y+cut+1,1,1,Rim);
            Box(x+side,y+h-cut-4,1,1,Rim);
        }
    }

    private void Hub(int r,Color color)
    {
        Ring(0,0,r,Ink); Ring(0,-1,r-2,Rim); Ring(0,0,r-2,Shadow);
        Ring(0,0,r-4,color); Ring(0,0,r-5,Ink);
    }
    private void Diamond(int r,Color shade,Color light)
    {
        for (int i=-r;i<r;i++)
        {
            int dx=r-Math.Abs(i);
            PlateBox(-dx,i,2*dx,1,i<0 ? light : shade);
            PlateBox(-dx,i,dx,1,i<0 ? Light : light);
        }
    }
    private void Pod(int x,int y,Color light)
    {
        Panel(x-6,y-6,12,12,_base,3);
        PlateBox(x-4,y-3,8,5,Ink); PlateBox(x-3,y-2,6,2,light);
        PlateBox(x-2,y+3,4,1,_trim);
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
        // More room for trusses, service bays and gantries, same rivet and lamp sizes.
        int rail=tier switch { 3=>41, 2=>34, _=>28 };
        int height=tier switch { 3=>59, 2=>49, _=>41 };
        int spine=rail+10;
        Panel(-spine,-height+7,spine*2,height*2-14,Steel,7);
        Box(-rail-2,-height+12,rail*2+4,2*height-24,Ink);
        for (int i=0;i<height-15;i+=7)
        for (int side=-1;side<=1;side+=2)
            Box(-rail,side*i,rail*2,1,Night);
        for (int s=-1;s<=1;s+=2)
        {
            int x=spine*s;
            Panel(x-8,-height,16,height*2,_base,5);
            Box(s*rail-1,12-height,2,height*2-24,Rim);
            Box(s*rail,12-height,1,height*2-24,Shadow);
            Panel(x-7,-16,14,32,Steel,3);
            Box(x-5,-12,10,24,Ink);
            for (int i=0;i<tier;i++)
            {
                int lamp=7*i-(tier-1)*7/2-2;
                Box(x-4,lamp,8,4,Ice);
                Box(x-4,lamp,8,1,Light);
            }
            for (int k=-1;k<=1;k+=2)
            {
                int y=k*(height-11);
                Panel(x-9,y-9,18,18,_dark,4);
                Panel(x-6,y-5,12,10,Steel);
                Box(x-4,y-2,8,4,Ink); Box(x-3,y-1,6,2,Gold);
                int reach=10+2*tier;
                int arm=s>0 ? rail+1-reach : -rail-1;
                Panel(arm,y-4,reach,9,Steel,2);
                Box(arm+2,y,reach-4,1,Ice);
                if (tier==1) continue;
                int pod=s*(tier==2 ? 56 : 65);
                int mount=k*(height-26);
                Panel(pod-8,mount-13,16,26,_base,4);
                Box(pod-5,mount-8,10,16,Night);
                for (int j=-6;j<=6;j+=3) Box(pod-4,mount+j,8,1,Steel);
                if (tier!=3) continue;
                Panel(70*s-7,mount-7,14,14,_dark,3);
                Box(70*s-4,mount-2,8,4,Ink);
                Box(70*s-3,mount-1,6,2,Ice);
            }
            if (tier==3)
            {
                int y=54*s;
                Panel(-34,y-6,68,12,Shadow);
                Panel(-25,y-10,50,20,_base,5);
                Panel(-20,y-6,40,12,Steel);
                Box(-17,y-4,34,8,Ink);
                for (int j=-2;j<=2;j++)
                {
                    Box(j*7-2,y-2,4,5,Gold);
                    Box(j*7-2,y-2,4,1,Light);
                }
                Panel(62*s-7,-18,14,36,Steel,4);
                Box(62*s-4,-13,8,26,Ink);
                for(int j=-10;j<=10;j+=5) Box(62*s-3,j,6,2,Ice);
            }
        }
        for (int i=-rail+6;i<rail-5;i+=6) Box(i,height-12,4,2,Gold);
    }

    private void Extractor(bool fast,bool armored)
    {
        // Twin ore lifts feed the smelter above and below the bore.
        Panel(-18,-19,36,38,armored ? Steel : _dark,8);
        Hub(19,_base);
        for (int s=-1;s<=1;s+=2)
        {
            int x=s*18;
            Panel(x-6,-15,12,30,armored ? Steel : _base,4);
            Panel(x-4,-10,8,20,Night,2);
            for (int i=-2;i<=2;i++)
            {
                PlateBox(x-3,i*3-1,6,2,fast ? Amber : Shadow);
                PlateBox(x-3,i*3-1,5,1,fast ? Gold : Rim);
            }
            int y=s*20;
            Panel(-11,y-6,22,12,Steel,4);
            Panel(-8,y-5,16,10,_dark,2);
            PlateBox(-6,y-3,12,6,Ink);
            for (int i=-1;i<=1;i++) PlateBox(4*i-1,y-2,2,4,fast ? Amber : Gold);
            for (int v=-1;v<=1;v+=2)
            {
                int a=16*v,b=16*s;
                Panel(a-6,b-6,12,12,armored ? Steel : _base,3);
                Panel(a-4,b-4,8,8,armored ? _base : Night,2);
                PlateBox(a-2,b-2,4,3,armored ? Shadow : Ice);
                PlateBox(a-2,b-2,3,1,Light);
                if (armored) Panel(a-7,b+s*6-3,14,6,Steel,2);
            }
        }
        Hub(15,_trim);
        Ring(0,0,11,fast ? Amber : Steel);
        Ring(0,0,10,Ink); Ring(0,0,8,new Color("803b24")); Ring(0,0,6,Night);
        Diamond(5,Amber,Gold);
    }

    private void OreFlow(int phase)
    {
        // Three atlas frames, on the same damage mask as the stationary extractor.
        for (int i=0;i<6;i++)
        {
            var p=Vector2.Right.Rotated(Mathf.Tau*(i*3+phase)/18)*9;
            int x=Mathf.RoundToInt(p.X),y=Mathf.RoundToInt(p.Y);
            PlateBox(x-1,y-1,3,3,Amber); PlateBox(x-1,y-1,2,2,Gold);
        }
        for (int s=-1;s<=1;s+=2)
        {
            int y=s*(16+phase*2);
            PlateBox(-4,y-1,8,2,Gold);
            PlateBox(-2,y-1,4,1,Light);
        }
    }

    private void Service(bool large)
    {
        if (large) { Hub(25,Mint); Corners(16,Mint); }
        FrameArms(21,Mint);
        Hub(17,Mint);
        for (int s=-1;s<=1;s+=2)
        {
            for (int v=-1;v<=1;v+=2)
            {
                int x=s*13,y=v*13;
                Panel(x-5,y-5,10,10,Steel,3);
                PlateBox(x-3,y-2,6,4,Ink); PlateBox(x-2,y-1,4,2,Mint);
            }
            Panel(s*21-5,-9,10,18,_base,3);
            for (int j=-1;j<=1;j++) PlateBox(s*21-3,4*j-1,6,2,Mint);
        }
        Panel(-10,-10,20,20,Jade,5);
        PlateBox(-3,-8,6,16,Mint); PlateBox(-8,-3,16,6,Mint);
        PlateBox(-2,-6,4,12,Light); PlateBox(-6,-2,12,4,Light);
    }

    private void Projector(bool large)
    {
        Hub(large ? 25 : 22,Ice);
        Ring(0,0,large ? 18 : 15,Night);
        int count=large ? 6 : 3;
        for (int i=0;i<count;i++)
        {
            var p=Vector2.Up.Rotated(Mathf.Tau*i/count)*23;
            Pod(Mathf.RoundToInt(p.X),Mathf.RoundToInt(p.Y),Ice);
        }
        for (int i=0;i<16;i++)
        {
            var p=Vector2.Right.Rotated(Mathf.Tau*i/16)*16;
            PlateBox(Mathf.RoundToInt(p.X)-1,Mathf.RoundToInt(p.Y)-1,2,2,i%2==0 ? Ice : Steel);
        }
        Hub(15,_trim);
        Ring(0,0,9,_dark);
        Diamond(8,_base,Ice);
    }

    private void Mount(bool heavy)
    {
        // Recessed azimuth bearing, with four load-bearing outriggers.
        Panel(-19,-19,38,38,_dark,9);
        Hub(heavy ? 23 : 19,Steel);
        for (int s=-1;s<=1;s+=2)
        {
            if (heavy)
            {
                Panel(-9,22*s-4,18,8,_base,3);
                for (int k=-1;k<=1;k++) PlateBox(4*k-1,22*s-2,2,3,Gold);
            }
            for (int v=-1;v<=1;v+=2)
            {
                int x=s*(heavy ? 17 : 14),y=v*(heavy ? 17 : 14);
                Panel(x-6,y-6,12,12,Steel,3);
                Panel(x-5,y-5,10,10,_base,3);
                PlateBox(x-3,y-2,6,4,Ink);
                PlateBox(x-2,y-1,4,2,heavy ? Gold : Ice);
            }
        }
        Hub(heavy ? 18 : 15,_base);
        Ring(0,0,heavy ? 12 : 9,Night);
    }

    private void RocketRack(bool heavy)
    {
        // Rockets point along +X. Individual rails and rear exhausts show the firing direction.
        Panel(-14,-10,26,20,Shadow,5);
        Panel(-15,-5,32,10,_base,3);
        PlateBox(-11,-3,19,6,Ink); PlateBox(-9,-2,7,4,_dark);
        PlateBox(1,-2,5,4,Amber); PlateBox(2,-1,4,2,Gold);
        PlateBox(11,-2,5,4,Night); PlateBox(13,-1,3,2,Ice);
        for (int side=-1;side<=1;side+=2)
        {
            int y=side*(heavy ? 11 : 9),r=heavy ? 9 : 7;
            Panel(-17,y-r,33,2*r,Steel,4);
            Panel(-14,y-r+1,28,2*r-2,_base,3);
            PlateBox(-12,y-r+2,25,2*r-4,Ink);
            for (int j=0;j<(heavy ? 3 : 2);j++)
            {
                int h=y+5*j-(heavy ? 5 : 2);
                PlateBox(-16,h-1,5,3,Night);
                PlateBox(-15,h-1,2,2,Amber);
                PlateBox(-10,h-2,3,5,_base);
                PlateBox(-7,h-1,12,3,Steel);
                PlateBox(-7,h-1,12,1,Light);
                PlateBox(-3,h-1,2,3,Shadow);
                PlateBox(5,h-2,2,5,Amber);
                PlateBox(7,h-1,3,3,Gold);
                PlateBox(10,h,2,1,Light);
            }
            PlateBox(-11,y+side*(r-1),20,1,_trim);
        }
    }

    private void Battery(StationPainter.Sprite id)
    {
        if (id is Sprite.Missile or Sprite.Missile2)
        {
            RocketRack(id==Sprite.Missile2);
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
            PlateBox(0,y-width,length,width*2,Ink);
            PlateBox(0,y-width+1,length-2,width*2-2,Steel);
            PlateBox(1,y-width+1,length-4,1,Light);
            if (laser)
            {
                Color glow=id==Sprite.CommandGun ? Ice : Violet;
                PlateBox(3,y-3,length-3,6,Night);
                PlateBox(4,y-2,length-4,4,glow);
                PlateBox(4,y-1,length-4,2,Light);
                for (int k=9;k<length-3;k+=5)
                {
                    PlateBox(k,y-5,2,10,Plasma);
                    PlateBox(k,y-4,2,2,glow);
                }
            }
            else
            {
                Panel(length-7,y-width,7,width*2,Shadow,1);
                PlateBox(length-4,y-width+1,2,2*width-2,Gold);
            }
        }
        for (int side=-1;side<=1;side+=2)
        {
            int y=side*(heavy ? 12 : 9);
            Panel(-9,y-3,heavy ? 22 : 18,7,_dark,2);
            PlateBox(-6,y-1,10,3,Steel);
            PlateBox(5,y-1,3,3,laser ? Violet : Amber);
        }
        int r=heavy ? 13 : 10;
        Panel(-r,-r,r+8,r*2,_base,4);
        Panel(-r+3,-r+4,11,r*2-8,Steel);
        for (int y=-r+7;y<r-5;y+=3) PlateBox(-r+5,y,6,2,Ink);
        PlateBox(4,-4,2,8,laser ? Ice : Gold);
    }

    private void CommandDeck()
    {
        // Four radial docking bays share a segmented pressure ring.
        Hub(70,_dark);
        Ring(0,0,62,Steel); Ring(0,0,60,Night);
        Ring(0,0,54,Ink); Ring(0,0,50,Shadow); Ring(0,0,48,Ink);
        for (int i=0;i<48;i++)
        {
            var p=Vector2.Right.Rotated(Mathf.Tau*i/48)*57;
            int x=Mathf.RoundToInt(p.X),y=Mathf.RoundToInt(p.Y);
            PlateBox(x-2,y-2,4,4,_dark);
            PlateBox(x-1,y-1,2,2,i%3==0 ? Gold : Ice);
        }
        for (int side=-1;side<=1;side+=2)
        {
            int x=side*60;
            Panel(x-16,-23,32,46,_base,7);
            Panel(x-11,-17,22,34,Steel,5);
            Panel(x-9,-14,18,28,Night,3);
            for (int k=-2;k<=2;k++)
            {
                PlateBox(x-7,k*5-2,14,4,Ink);
                PlateBox(x-6,k*5-2,12,2,k==0 ? Gold : Steel);
            }
            int y=side*61;
            Panel(-22,y-15,44,30,_base,7);
            Panel(-15,y-11,30,22,Shadow,4);
            PlateBox(-12,y-8,24,16,Ink);
            for (int k=-2;k<=2;k++)
            {
                PlateBox(k*5-1,y-6,3,12,Jade);
                PlateBox(k*5-1,y-6,3,8,Ice);
                PlateBox(k*5-1,y-6,3,2,Light);
            }
            for (int v=-1;v<=1;v+=2)
            {
                x=side*41; y=v*41;
                Panel(x-13,y-13,26,26,_dark,7);
                Panel(x-10,y-10,20,20,_base,5);
                Panel(x-7,y-6,14,12,Night,3);
                PlateBox(x-5,y-3,10,5,Amber); PlateBox(x-4,y-3,8,2,Gold);
            }
        }
        Hub(45,_base); Ring(0,0,38,Steel); Ring(0,0,36,Shadow);
        Ring(0,0,33,Ink); Ring(0,0,30,Jade); Ring(0,0,28,Ice); Ring(0,0,26,Night);
        for (int i=0;i<16;i++)
        {
            var p=Vector2.Right.Rotated(Mathf.Tau*i/16)*37;
            Panel(Mathf.RoundToInt(p.X)-4,Mathf.RoundToInt(p.Y)-4,9,9,_base,2);
        }
    }

    private void Citadel()
    {
        // Octagonal armour, paired reactor banks and independent gun wells.
        Panel(-75,-75,150,150,_dark,46);
        Panel(-71,-71,142,142,Steel,43);
        Panel(-67,-67,134,134,Night,40);
        Hub(64,_trim);
        for (int i=0;i<32;i++)
        {
            var p=Vector2.Right.Rotated(Mathf.Tau*i/32)*55;
            int x=Mathf.RoundToInt(p.X),y=Mathf.RoundToInt(p.Y);
            Panel(x-4,y-4,9,9,Shadow,2);
            PlateBox(x-2,y-1,5,2,i%4==0 ? Gold : _trim);
        }
        for (int s=-1;s<=1;s+=2)
        {
            int y=s*68;
            Panel(-24,y-18,48,36,_base,9);
            Panel(-17,y-13,34,26,Steel,5);
            PlateBox(-13,y-9,26,18,Ink);
            for (int k=-2;k<=2;k++)
            {
                PlateBox(k*5-1,y-7,3,14,Jade);
                PlateBox(k*5-1,y-6,3,10,Ice);
                PlateBox(k*5-1,y-6,3,3,Light);
            }
            int x=s*70;
            Panel(x-16,-32,32,64,_base,9);
            Panel(x-12,-23,24,46,Shadow,5);
            for (int k=-3;k<=3;k++)
            {
                PlateBox(x-8,k*5-2,16,4,Ink);
                PlateBox(x-7,k*5-2,14,2,k==0 ? Gold : Rim);
            }
            for (int side=-1;side<=1;side+=2)
            {
                Panel(x-9,side*33-7,18,14,Steel,4);
                PlateBox(x-5,side*33-2,10,4,Ink);
                PlateBox(x-4,side*33-1,8,2,Gold);
            }
            // T2 extends the four bays with shielded power trunks and perimeter radiators.
            for (int v=-1;v<=1;v+=2)
            {
                int a=33*v,b=66*s;
                Panel(a-9,b-11,18,22,_dark,5);
                Panel(a-6,b-8,12,16,Steel,3);
                for (int j=-1;j<=1;j++) PlateBox(a-4,b+j*4-1,8,2,Night);
                int u=v*68,w=s*43;
                Panel(u-8,w-8,16,16,_base,4);
                Panel(u-6,w-5,12,10,Night,3);
                PlateBox(u-4,w-2,8,4,Amber); PlateBox(u-4,w-2,8,2,Gold);
            }
            Panel(27,s*45-17,31,34,_base,8);
            Panel(32,s*45-12,21,24,Shadow,4);
            for (int k=-1;k<=1;k++)
            {
                PlateBox(36,s*45+5*k-2,13,4,Ink);
                PlateBox(37,s*45+5*k-1,11,2,Ice);
            }
            var mount=BaseStation.Mount(s)/StationPainter.Pixel;
            x=Mathf.RoundToInt(mount.X);
            y=Mathf.RoundToInt(mount.Y);
            Panel(x-19,y-18,38,36,_base,9);
            Ring(x,y,15,Ink); Ring(x,y,14,Rim); Ring(x,y,12,Shadow);
            PlateBox(x-17,y-5,2,10,Gold);
            PlateBox(x+15,y-5,2,10,Gold);
        }
        Hub(45,_base);
        Ring(0,0,38,Shadow); Ring(0,0,36,Ink);
        Ring(0,0,33,Jade); Ring(0,0,31,Ice); Ring(0,0,28,Night);
        for (int i=0;i<12;i++)
        {
            var p=Vector2.Right.Rotated(Mathf.Tau*i/12)*34;
            Panel(Mathf.RoundToInt(p.X)-4,Mathf.RoundToInt(p.Y)-4,9,9,Steel,2);
        }
    }

    private void CitadelGun()
    {
        Panel(0,-11,64,22,Steel,4);
        PlateBox(0,-6,63,12,Ink); PlateBox(0,-3,64,6,Ice); PlateBox(0,-1,64,2,Light);
        for (int s=-1;s<=1;s+=2)
        {
            Panel(12,s*10-4,47,8,_base);
            for (int i=0;i<5;i++) PlateBox(27+i*6,s*10-2,3,4,Gold);
        }
        Panel(55,-9,10,18,Shadow);
        PlateBox(59,-6,3,12,Ice);
        Panel(-25,-22,46,44,_base,10);
        Panel(-20,-17,35,34,Steel,8);
        Panel(-16,-13,27,26,Night,6);
        Diamond(9,Jade,Ice);
        PlateBox(-3,-3,6,6,Light);
    }

    public void Structure(Sprite id,Vector2I center)
    {
        if (id is Sprite.TurretIcon or Sprite.InterceptorIcon)
        {
            Structure(id==Sprite.TurretIcon ? Sprite.Mount : Sprite.Interceptor,center);
            Structure(id==Sprite.TurretIcon ? Sprite.Gun : Sprite.Emitter,center);
            return;
        }
        var slot=SpriteCatalog.Stations[id];
        if (_pack.Stamp(slot,_pixels,_stride,_team,center-slot.Size/2)) return;
        (_x,_y)=(center.X,center.Y);
        _grid = id switch
        {
            Sprite.Yard1 or Sprite.Yard2 or Sprite.Yard3 or Sprite.Command2 or Sprite.CommandGun2 => 1,
            Sprite.Command => 1, Sprite.CommandGun => 2.45f/StationPainter.Pixel,
            Sprite.Interceptor or Sprite.Emitter or Sprite.InterceptorIcon => 1.55f/StationPainter.Pixel,
            _ => 2/StationPainter.Pixel
        };
        switch (id)
        {
            case Sprite.Interceptor:
                Hub(20,Jade); Corners(15,Mint); Hub(16,_base);
                break;
            case Sprite.Emitter:
                Panel(-13,-9,24,18,_base,4);
                Panel(1,-6,23,12,Jade,3);
                PlateBox(5,-3,19,6,Ink); PlateBox(6,-2,18,4,Mint); PlateBox(9,-1,15,2,Light);
                Ring(-4,0,8,Ink); Ring(-4,0,6,Jade); Ring(-4,0,4,Mint); Ring(-5,-1,2,Light);
                break;
            case Sprite.Artillery: case Sprite.Artillery2:
                bool siege = id == Sprite.Artillery2;
                Panel(-16,-13,27,26,_base,5);
                Panel(-8,-6,37,12,Steel);
                PlateBox(6,-3,20,5,Shadow); PlateBox(8,-2,16,2,Light);
                Panel(22,-7,9,14,Shadow); PlateBox(26,-5,2,10,Gold);
                PlateBox(29,-3,2,6,Ink);
                Panel(-4,-7,14,14,_dark,3);
                for (int i=0;i<3;i++) PlateBox(-2+i*4,-4,2,8,Steel);
                for (int s=-1;s<=1;s+=2)
                {
                    int y = s*10;
                    Panel(-14,y-4,siege ? 32 : 20,8,Steel);
                    for (int x=-11;x<(siege ? 14 : 3);x+=4) PlateBox(x,y-2,2,4,Amber);
                }
                Panel(-18,-7,13,14,_base,3);
                PlateBox(-15,-4,6,8,Night); PlateBox(-14,-3,2,6,siege ? Gold : Ice);
                break;
            case Sprite.Command2: Citadel(); break;
            case Sprite.CommandGun2: CitadelGun(); break;
            case Sprite.Command:
                CommandDeck();
                break;
            case Sprite.Drill0: case Sprite.Drill1: case Sprite.Drill2:
                OreFlow(id-Sprite.Drill0);
                break;
            case Sprite.IndustrialMine:
                Extractor(true,false);
                for (int side=-1;side<=1;side+=2)
                {
                    Panel(side*21-7,-19,14,38,Steel,4);
                    Panel(side*21-5,-15,10,30,_dark,3);
                    for (int row=-2;row<=2;row++)
                    {
                        PlateBox(side*21-3,row*5-1,6,3,Amber);
                        PlateBox(side*21-3,row*5-1,6,1,Gold);
                    }
                }
                Ring(0,0,10,Ink); Ring(0,0,9,Amber); Diamond(8,Gold,Light);
                break;
            case Sprite.FortressMine:
                Extractor(false,true);
                for (int sx=-1;sx<=1;sx+=2)
                for (int sy=-1;sy<=1;sy+=2)
                {
                    Panel(sx*18-9,sy*18-9,18,18,Steel,5);
                    Panel(sx*18-6,sy*18-6,12,12,_base,3);
                    PlateBox(sx*18-4,sy*18-2,8,4,Ink);
                    PlateBox(sx*18-3,sy*18-1,6,2,Gold);
                }
                Hub(12,Gold);
                break;
            case Sprite.LightGun:
                Panel(-8,-7,15,14,_base,3);
                Panel(1,-3,19,6,Steel,1);
                PlateBox(6,-1,12,2,Shadow);
                Panel(16,-4,5,8,Shadow,1);
                PlateBox(19,-2,1,4,Gold);
                Diamond(5,Amber,Gold);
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
                    PlateBox(x-5,y-3,10,5,Night); PlateBox(x-3,y-2,6,2,Gold);
                }
                for (int i=0;i<3;i++)
                {
                    var p=Vector2.Down.Rotated(i*Mathf.Tau/3)*17;
                    int x=Mathf.RoundToInt(p.X),y=Mathf.RoundToInt(p.Y);
                    Panel(x-6,y-5,12,10,Steel,3);
                    PlateBox(x-4,y-3,8,6,Ink);
                    PlateBox(x-3,y-2,6,3,_base); PlateBox(x-2,y-2,4,1,Ice);
                }
                Hub(13,_trim); Ring(0,0,7,_base); Ring(0,0,5,Night); Diamond(4,Jade,Ice);
                break;
            case Sprite.Repair: case Sprite.Hospital: Service(id==Sprite.Hospital); break;
            case Sprite.Shield: case Sprite.ShieldArray: Projector(id==Sprite.ShieldArray); break;
            case Sprite.Mount: case Sprite.HeavyMount: Mount(id==Sprite.HeavyMount); break;
            default: Battery(id); break;
        }
    }
}
