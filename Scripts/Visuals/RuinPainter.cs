using Godot;

namespace SpaceFleet;

internal static class RuinPainter
{
    public static void Draw(Node2D canvas, StrategicEconomy.Wreck wreck)
    {
        var iron = new Color("424c62");
        var steel = new Color("8593a6");
        var soot = new Color("202534");
        var rust = new Color("bc754c");
        float unit = wreck.Resources > 200 ? 4 : 2.3f;
        var center = wreck.Position;
        void Panel(int x,int y,int w,int h,Color color) => canvas.DrawRect(new Rect2(x,y,w,h),color);
        for (int i = 0; i < 8; i++)
        {
            var outward = Vector2.Up.Rotated(i * Mathf.Tau/8 + wreck.Id);
            bool torn = i == 2 || i == 5;
            var drift = torn ? outward*unit*6 : Vector2.Zero;
            canvas.DrawSetTransform(center+drift,outward.Angle()+Mathf.Pi/2+(torn ? .4f : 0),Vector2.One*unit);
            Panel(-1,-14,2,12,iron);
            Panel(-5,-16,10,5,soot);
            Panel(-5,-16,8,2,steel);
            Panel(-4,-14,6,2,iron);
            if (i%3 == 0) Panel(-4,-13,3,1,rust);
            if (torn) { Panel(4,-17,2,1,steel); Panel(-6,-10,2,3,iron); }
            else if (i%4 == 0)
            {
                Panel(-7,-22,14,5,soot);
                for (int n = -6; n <= 3; n+=3) Panel(n,-21,2,3,new Color("486288"));
            }
        }
        canvas.DrawSetTransform(center,0,Vector2.One*unit);
        Panel(-5,-5,10,10,iron); Panel(-5,-5,8,1,steel);
        Panel(-4,-3,7,6,soot); Panel(-3,-2,2,3,rust); Panel(1,1,4,3,soot);
        canvas.DrawSetTransform(Vector2.Zero);
        canvas.DrawString(ThemeDB.FallbackFont,center+new Vector2(-110,unit*24+16),
            L.F("Руины · {0} спл.",(int)wreck.Resources),HorizontalAlignment.Center,220,15,ModuleCatalog.Ink);
    }
}
