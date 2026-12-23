using Godot;

namespace SpaceFleet;

// A single nearest-filtered atlas shared by all shots. Each sprite faces right.
internal static class ProjectileArt
{
    internal enum Sprite { Tracer, Shell, Siege, Plasma, Rocket, Flash }
    private const int W=32,H=16;
    private static ImageTexture? _atlas;
    internal static float Recoil(float age,float distance,float duration=.16f)
    {
        float remaining=1-Mathf.Clamp(age/duration,0,1);
        return distance*remaining*remaining;
    }
    internal static void Release() { _atlas?.Dispose(); _atlas=null; }

    private static ImageTexture Bake()
    {
        using var img=Image.CreateEmpty(W,H*6,false,Image.Format.Rgba8);
        var palette=new Color[] {
            new("101829"),new("354563"),new("7297b1"),new("c8e8f4"),Colors.White,
            new("bb3920"),new("ff7c21"),new("ffdb67"),new("4551df"),new("20caff"),new("8bffff")
        };
        void Paint(Sprite sprite,params string[] rows)
        {
            int y=(int)sprite*H+(H-rows.Length)/2;
            foreach (var row in rows)
            {
                for (int x=0;x<row.Length;x++)
                {
                    int index="nsmlwroybca".IndexOf(row[x]);
                    if (index>=0) img.SetPixel((W-row.Length)/2+x,y,palette[index]);
                }
                y++;
            }
        }
        Paint(Sprite.Tracer,
            "..ooyyyy.",
            "oyyywwwww",
            "..ooyyyy.");
        Paint(Sprite.Shell,
            "..nnnnnnnnn....",
            ".nllmlllwlyo...",
            "nymmsmmmllyyyo.",
            "nyssnsssmoyyyyo",
            ".nssnsssmooo...",
            "..nnnnnnnrr....");
        Paint(Sprite.Siege,
            "....nnnnnnnnnnnnnn......",
            ".nnnmllmsmllmlmllmooo...",
            "nmlmowwmsmwwmlmwwloyyy..",
            "nolmomlmsmllmlmllloywwyo",
            "nylmommmssmmmsmmmloyyyyy",
            "nosmrsssnssssnssssroyyoo",
            "nsssrsssnssssnssssrooo..",
            ".nnnnnnnnnnnnnnnnnrr....");
        Paint(Sprite.Plasma,
            "......bccccb....",
            "...bbccaaaaccb..",
            "..bccaaawwwaacb.",
            "bccaawwwwwwwaacb",
            "..bccaaawwwaacb.",
            "...bbccaaaaccb..",
            "......bccccb....");
        Paint(Sprite.Rocket,
            ".nnnn...................",
            ".nlmmnn.................",
            "..nslmmnnnnnnnnnnn......",
            ".nnnllloolllllrrrlnn....",
            "nmmswwwyywwwllrrrwwlnn..",
            "nyysllmoommlmlrrrlllmnn.",
            "noosmmmoommmmlrrrmmmsnn.",
            "nssnssmrrsssssrrrssnn...",
            ".nnnmmmnnnnnnnnnnnn.....",
            "..nslmn.................",
            ".nmmnn..................",
            ".nnn....................");
        Paint(Sprite.Flash,
            "..ww......w.............",
            "....ww...ww.............",
            ".....wwww....www........",
            "..wwwwwwwwwww...........",
            "wwwwwwwwwwwwwwwwwwwwwwww",
            "..wwwwwwwwwwwwww........",
            "....wwwwww...wwww.......",
            "...ww...ww..............",
            "..w......w..............");
        return ImageTexture.CreateFromImage(img);
    }

    internal static void Draw(CanvasItem canvas,Sprite sprite,Vector2 at,float angle,Color tint,float scale=1)
    {
        _atlas ??= Bake();
        canvas.DrawSetTransform(at,angle);
        var size=new Vector2(W,H)*scale;
        canvas.DrawTextureRectRegion(_atlas,new Rect2(-size/2,size),new Rect2(0,H*(int)sprite,W,H),tint);
        canvas.DrawSetTransform(Vector2.Zero);
    }
}
