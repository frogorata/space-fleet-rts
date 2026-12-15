using Godot;

namespace SpaceFleet;

public static class ModulePainter
{
    // Local outlines in half-cell units. The same geometry is used in the hangar, battle and wrecks.
    private static readonly Vector2[] Corner = { new(-1,-1),new(1,1),new(-1,1) };
    private static readonly Vector2[] Slope = { new(-1,-1),new(-.28f,-1),new(1,.28f),new(1,1),new(-1,1) };
    private static readonly Vector2[] Wedge = { new(-1,-1),new(-.5f,-1),new(1,0),new(-.5f,1),new(-1,1) };
    private static readonly Vector2[] Plate = { new(-1,-.77f),new(-.77f,-1),new(.77f,-1),new(1,-.77f),
        new(1,.77f),new(.77f,1),new(-.77f,1),new(-1,.77f) };

    public static Vector2[] Outline(ModuleKind kind,Vector2 center,float size,float rotation)
    {
        var points = kind switch { ModuleKind.ArmorCorner => Corner,ModuleKind.ArmorSlope => Slope,ModuleKind.ArmorWedge => Wedge,_ => Plate };
        var result = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++) result[i] = center + points[i].Rotated(rotation) * (size * .49f);
        return result;
    }

    private static void DrawArmor(CanvasItem c,ModuleKind kind,Vector2 center,float size,float rotation,Color team,float health,int detail)
    {
        var outline = Outline(kind,center,size,rotation);
        Vector2 inner = Vector2.Zero;
        foreach (var p in outline) inner += p;
        inner /= outline.Length;
        var metal = team.Lerp(new Color("bccbda"),.55f).Darkened((1 - health) * .6f);
        c.DrawColoredPolygon(outline,VisualStyle.Navy.Darkened(.45f));
        for (int i = 0; i < outline.Length; i++) outline[i] = outline[i].Lerp(inner,.1f);
        c.DrawColoredPolygon(outline,metal);
        if (detail > 1)
        {
            for (int i = 0; i < outline.Length; i++)
            {
                var a = outline[i]; var b = outline[(i + 1) % outline.Length];
                var face = (b - a).Orthogonal().Dot(new Vector2(-1,-2)) > 0;
                c.DrawLine(a,b,face ? metal.Lightened(.5f) : metal.Darkened(.5f),size * .065f,true);
            }
        }
        var edge = kind == ModuleKind.ArmorCorner ? 0 : 1;
        var start = outline[edge].Lerp(inner,.38f);
        var end = outline[edge + 1].Lerp(inner,.38f);
        c.DrawLine(start,end,team.Darkened(.4f),size * .12f,true);
        c.DrawLine(start,start.Lerp(end,.55f),team.Lightened(.12f),size * .065f,true);
        if (health < .7f) Scar(c,inner,size * .6f,health,detail);
    }

    private static void Scar(CanvasItem c,Vector2 center,float size,float health,int detail)
    {
        var crack = new[] { center + new Vector2(-.32f,.27f) * size,center + new Vector2(.04f,.04f) * size,
            center + new Vector2(-.07f,-.09f) * size,center + new Vector2(.25f,-.36f) * size };
        c.DrawPolyline(crack,new Color("301f29"),size * .14f,true);
        if (detail > 1 && health < .45f) c.DrawPolyline(crack,new Color("ff8545"),size * .047f,true);
    }

    public static void Draw(CanvasItem c, ModuleKind kind, Vector2 center, float size, float rotation, Color team, float health = 1, float turretAngle = 0, bool thrusting = false,int detail = 2,float time = 0)
    {
        if (ModuleCatalog.IsArmor(kind)) { DrawArmor(c,kind,center,size,rotation,team,health,detail); return; }
        float r = size * .47f;
        var rect = new Rect2(center - Vector2.One * r, Vector2.One * r * 2);
        var fill = team.Lerp(new Color("c4d2df"),kind == ModuleKind.Hull ? .37f : .65f).Darkened((1 - health) * .6f);
        c.DrawRect(rect.Grow(size * .03f),new Color("101e32"));
        if (detail > 1) c.DrawColoredPolygon(Outline(kind,center,size * .9f,0),fill);
        else c.DrawRect(rect,fill);
        c.DrawLine(center + new Vector2(-.32f,-.39f) * size,center + new Vector2(.32f,-.39f) * size,fill.Lightened(.55f),size * .065f);
        c.DrawLine(center + new Vector2(-.34f,.36f) * size,center + new Vector2(.34f,.36f) * size,team.Darkened(.25f),size * .12f);
        Vector2 Dir(float angle) => Vector2.Right.Rotated(angle);
        switch (kind)
        {
            case ModuleKind.Cockpit:
                VisualStyle.Plate(c,center,size * .32f,new Color("102b44"),team,6,rotation);
                c.DrawLine(center - Dir(rotation) * size * .11f,center + Dir(rotation) * size * .15f,VisualStyle.Cyan,size * .24f,true);
                c.DrawCircle(center + Dir(rotation) * size * .09f,size * .065f,Colors.White);
                break;
            case ModuleKind.Fabricator:
                c.DrawRect(new Rect2(center - Vector2.One * size * .29f,Vector2.One * size * .58f),VisualStyle.Navy);
                c.DrawLine(center - Vector2.Right * size * .2f,center + Vector2.Right * size * .2f,VisualStyle.Amber,size * .10f);
                c.DrawLine(center - Vector2.Down * size * .2f,center + Vector2.Down * size * .2f,VisualStyle.Amber,size * .10f);
                break;
            case ModuleKind.Hull:
                c.DrawRect(new Rect2(center - Vector2.One * size * .23f, Vector2.One * size * .46f), team.Darkened(.3f));
                c.DrawLine(center - Vector2.Right * size * .12f,center + Vector2.Right * size * .12f,VisualStyle.Cyan,size * .1f,true);
                if (detail == 2) c.DrawCircle(center + new Vector2(-r * .65f,r * .65f),size * .045f,Colors.White);
                break;
            case ModuleKind.Engine:
                var dir = Dir(rotation);
                var side = dir.Orthogonal();
                var nozzle = center - dir * r * .9f;
                c.DrawLine(nozzle,center + dir * r * .68f,new Color("101e32"),size * .52f);
                c.DrawLine(nozzle,center + dir * r * .52f,team,size * .25f);
                c.DrawLine(nozzle - side * r * .6f,nozzle + side * r * .6f,VisualStyle.Cyan,size * .14f,true);
                if (thrusting)
                {
                    float length = size * (1.7f + Mathf.Sin(time * 18) * .19f);
                    if (detail > 1) VisualStyle.Glow(c,nozzle - dir * size * .36f,size * 1.1f,VisualStyle.Cyan,.54f);
                    var end = nozzle - dir * length;
                    c.DrawPolygon(new[] { nozzle + side * r * .63f,nozzle - side * r * .63f,end },
                        new[] { VisualStyle.Cyan,VisualStyle.Cyan,new Color(team,0) });
                    c.DrawLine(nozzle,nozzle.Lerp(end,.46f),Colors.White,size * .12f,true);
                    if (detail > 1) c.DrawCircle(nozzle.Lerp(end,.5f + .5f * (time * 3 % 1)),size * .06f,VisualStyle.Cyan);
                }
                break;
            case ModuleKind.Turret:
                c.DrawCircle(center, r * .67f, team.Darkened(.35f));
                c.DrawCircle(center, r * .43f, team.Lightened(.32f));
                c.DrawLine(center, center + Dir(turretAngle) * r * 1.12f,VisualStyle.Navy,size * .24f,true);
                c.DrawCircle(center,size * .07f,VisualStyle.Amber);
                break;
            case ModuleKind.Laser:
                c.DrawLine(center - Dir(rotation) * r * .6f, center + Dir(rotation) * r * .95f,team.Darkened(.3f),size * .32f,true);
                c.DrawLine(center - Dir(rotation) * r * .3f,center + Dir(rotation) * r * .8f,VisualStyle.Amber,size * .12f,true);
                c.DrawCircle(center + Dir(rotation) * r * .7f,size * .09f,Colors.White);
                break;
            case ModuleKind.Battery:
                for (int i = -1; i <= 1; i++)
                    c.DrawLine(center + new Vector2(i * r * .42f, -r * .55f), center + new Vector2(i * r * .42f, r * .55f),VisualStyle.Violet.Darkened(.1f),size * .14f,true);
                break;
            case ModuleKind.Ammo:
                for (int i = -1; i <= 1; i++)
                    c.DrawLine(center + new Vector2(i * r * .5f,-r * .5f),center + new Vector2(i * r * .5f,r * .5f),VisualStyle.Amber,size * .18f,true);
                break;
            case ModuleKind.Missile:
                for (int i = -1; i <= 1; i += 2)
                {
                    var at = center + Dir(rotation).Orthogonal() * r * .42f * i;
                    c.DrawLine(at - Dir(rotation) * r * .6f,at + Dir(rotation) * r * .6f,VisualStyle.Navy,size * .24f,true);
                    c.DrawCircle(at + Dir(rotation) * r * .65f,size * .09f,VisualStyle.Amber);
                }
                break;
            case ModuleKind.Flak:
                c.DrawCircle(center,r * .6f,VisualStyle.Navy);
                var axis = Dir(turretAngle); var normal = axis.Orthogonal() * size * .1f;
                c.DrawLine(center + normal,center + normal + axis * r,VisualStyle.Cyan,size * .12f,true);
                c.DrawLine(center - normal,center - normal + axis * r,VisualStyle.Cyan,size * .12f,true);
                break;
            case ModuleKind.Shield:
                c.DrawCircle(center,r * .55f,VisualStyle.Navy);
                c.DrawArc(center,r * .65f,0,Mathf.Tau,20,VisualStyle.Cyan,size * .12f,true);
                c.DrawCircle(center,r * .2f,Colors.White);
                break;
        }
        if (health < .7f) Scar(c,center,size,health,detail);
    }
}
