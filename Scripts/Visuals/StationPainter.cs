using Godot;

namespace SpaceFleet;

// All dimensions are local world units. The outer silhouette shows the branch even at fleet zoom.
public static class StationPainter
{
    private static readonly Color Ink = new("101b2c"), Steel = new("435977"), Edge = new("afc8dd"),
        Light = new("e4f3fc"), Mint = new("64efbc"), Heat = new("ff9050");
    private static readonly Vector2 O = Vector2.Zero;

    private static void Panel(CanvasItem c,Vector2 at,Vector2 half,float angle,Color face,float cut = 4)
    {
        float w = half.X, h = half.Y;
        Vector2 P(float x,float y) => at + new Vector2(x,y).Rotated(angle);
        var points = new[] { P(-w + cut,-h),P(w - cut,-h),P(w,-h + cut),P(w,h - cut),
            P(w - cut,h),P(-w + cut,h),P(-w,h - cut),P(-w,-h + cut) };
        c.DrawColoredPolygon(points,Ink);
        for (int i = 0; i < points.Length; i++) points[i] = points[i].Lerp(at,.12f);
        c.DrawColoredPolygon(points,face);
        c.DrawLine(points[0],points[1],face.Lightened(.4f),1.6f,true);
        c.DrawLine(points[4],points[5],face.Darkened(.45f),2,true);
    }

    private static void Hub(CanvasItem c,Color rim,float radius,int sides = 8)
    {
        VisualStyle.Plate(c,Vector2.Down * 3,radius + 2,Ink,Ink,sides,Mathf.Pi / sides);
        VisualStyle.Plate(c,O,radius,Steel,rim,sides,Mathf.Pi / sides);
        c.DrawCircle(O,radius * .79f,Ink);
        c.DrawArc(O,radius * .72f,0,Mathf.Tau,40,rim,1.8f,true);
    }

    private static void Pods(CanvasItem c,Color color,int count,float reach,float width,float depth,float angle,Color lamp)
    {
        for (int i = 0; i < count; i++)
        {
            float a = angle + Mathf.Tau * i / count;
            var d = Vector2.Right.Rotated(a);
            var n = d.Orthogonal();
            var at = d * reach;
            c.DrawLine(d * 10,at,Ink,width * 1.5f);
            Panel(c,at,new Vector2(depth,width),a,color);
            c.DrawLine(at - n * width * .7f,at + n * width * .7f,Ink,depth * .8f);
            c.DrawLine(at - n * width * .48f,at + n * width * .48f,lamp,2.5f,true);
        }
    }

    public static void Yard(CanvasItem c,Color team,int tier)
    {
        var metal = team.Lerp(Edge,.55f);
        VisualStyle.Glow(c,O,92,team,.24f);
        Panel(c,O,new Vector2(49,37),0,Steel,12);
        c.DrawRect(new Rect2(-34,-26,68,52),Ink);
        for (int j = -2; j <= 2; j++) c.DrawLine(new Vector2(-32,j * 9),new Vector2(32,j * 9),Steel,1);
        for (int side = -1; side <= 1; side += 2)
        {
            int x = side * 43;
            Panel(c,new Vector2(x,0),new Vector2(12,40 + tier * 3),0,metal,6);
            Panel(c,new Vector2(x,0),new Vector2(8,26),0,team);
            for (int i = 0; i < tier; i++)
            {
                var at = new Vector2(x,(i - (tier - 1) * .5f) * 11);
                c.DrawLine(at + Vector2.Left * 5,at + Vector2.Right * 5,Light,4);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var at = new Vector2(x,s * 33);
                c.DrawLine(at,at - Vector2.Right * side * (11 + tier * 7),Ink,7);
                c.DrawLine(at,at - Vector2.Right * side * (10 + tier * 7),VisualStyle.Cyan,2);
                if (tier >= 2) Panel(c,at + new Vector2(side * 9,-s * 6),new Vector2(9,11),0,team);
            }
        }
        if (tier == 3)
            for (int i = -1; i <= 1; i += 2)
                Panel(c,new Vector2(0,i * 37),new Vector2(20,8),0,VisualStyle.Amber);
        c.DrawLine(new Vector2(-27,22),new Vector2(27,22),VisualStyle.Amber,2);
    }

    public static void Repair(CanvasItem c,Color team,int tier)
    {
        if (tier == 2) Pods(c,team,4,43,12,12,Mathf.Pi / 4,Mint);
        Pods(c,team.Lerp(Edge,.6f),4,41,17,12,0,Mint);
        Hub(c,team,33);
        VisualStyle.Glow(c,O,31,Mint,.42f);
        c.DrawLine(Vector2.Left * 16,Vector2.Right * 16,Mint,10);
        c.DrawLine(Vector2.Up * 16,Vector2.Down * 16,Mint,10);
        c.DrawCircle(O,4,Light);
    }

    public static void Building(CanvasItem c,InstallationKind kind,InstallationUpgrade upgrade,Color team,float heading,float charge)
    {
        var metal = team.Lerp(Edge,.58f);
        VisualStyle.Glow(c,O,78,team,.19f);
        if (kind == InstallationKind.Mine)
        {
            bool output = upgrade == InstallationUpgrade.MineOutput, armor = upgrade == InstallationUpgrade.MineArmor;
            var light = output ? Heat : VisualStyle.Amber;
            if (armor) VisualStyle.Plate(c,O,54,Steel,team,8,Mathf.Pi / 8);
            Pods(c,armor ? metal : team,output ? 6 : 4,41,armor ? 20 : 13,12,Mathf.Pi / 4,light);
            Hub(c,team,32,8);
            for (int i = 0; i < 3; i++)
                c.DrawArc(O,19,i * Mathf.Tau / 3,i * Mathf.Tau / 3 + 1.45f,10,light,4,true);
            VisualStyle.Plate(c,O,12,light,Light,4);
            if (output) VisualStyle.Glow(c,O,32,Heat,.65f);
            return;
        }
        if (kind == InstallationKind.Station)
        {
            bool field = upgrade is InstallationUpgrade.Shield or InstallationUpgrade.Shield2;
            bool large = upgrade == InstallationUpgrade.Shield2;
            if (!field)
            {
                Pods(c,metal,3,39,19,15,-Mathf.Pi / 2,VisualStyle.Amber);
                Hub(c,team,30,6);
                VisualStyle.Plate(c,O,14,Steel,Edge,6);
                c.DrawCircle(O,5,team);
                return;
            }
            var light = VisualStyle.Cyan.Lerp(Steel,1 - charge);
            c.DrawArc(O,48,0,Mathf.Tau,60,light,2,true);
            Pods(c,team,large ? 6 : 3,45,11,11,-Mathf.Pi / 2,light);
            Hub(c,metal,31,6);
            if (large) c.DrawArc(O,36,0,Mathf.Tau,48,light,2,true);
            VisualStyle.Plate(c,O,16,team,light,6);
            VisualStyle.Glow(c,O,32,light,.8f);
            c.DrawCircle(O,7,Light);
            return;
        }
        bool heavy = upgrade is InstallationUpgrade.Laser2 or InstallationUpgrade.Cannon2 or InstallationUpgrade.Missile2;
        bool rockets = upgrade is InstallationUpgrade.Missile or InstallationUpgrade.Missile2;
        bool laser = upgrade is InstallationUpgrade.Laser or InstallationUpgrade.Laser2;
        Color accent = rockets ? Heat : laser ? VisualStyle.Violet : VisualStyle.Cyan;
        if (heavy) VisualStyle.Plate(c,O,51,Steel,team,8,Mathf.Pi / 8);
        Pods(c,heavy ? metal : team,heavy ? 6 : 3,39,14,11,Mathf.Pi / 6,accent);
        Hub(c,team,31);
        var f = Vector2.Right.Rotated(heading);
        var side = f.Orthogonal();
        if (rockets)
        {
            for (int n = -1; n <= 1; n += 2)
            {
                var at = side * n * 13 + f * 5;
                Panel(c,at,new Vector2(24,11),heading,metal);
                for (int i = -1; i <= (heavy ? 1 : 0); i++)
                {
                    var port = at + f * (i * 12 + (heavy ? 0 : 6));
                    c.DrawCircle(port,5,Ink); c.DrawCircle(port,3,Heat);
                }
            }
        }
        else
        {
            Panel(c,O,new Vector2(19,15),heading,metal);
            int count = laser ? 2 : heavy ? 3 : upgrade == InstallationUpgrade.Cannon ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                var off = side * (i - (count - 1) * .5f) * (laser ? 18 : 10);
                var muzzle = off + f * (heavy ? 50 : 41);
                c.DrawLine(off,muzzle,Ink,9);
                c.DrawLine(off,muzzle,laser ? accent : Edge,4);
                c.DrawLine(muzzle - f * 7,muzzle,accent,6);
            }
            if (laser)
            {
                c.DrawLine(f * 9,f * 36,Light,4);
                VisualStyle.Glow(c,f * 34,heavy ? 25 : 16,accent,.95f);
            }
            VisualStyle.Plate(c,-f * 6,11,team,Ink,6,heading);
            c.DrawCircle(-f * 6,5,accent);
        }
    }
}
