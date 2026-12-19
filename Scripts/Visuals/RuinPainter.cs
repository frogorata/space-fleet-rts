using Godot;
using System;
using System.Collections.Generic;
using Sprite = SpaceFleet.StationPainter.Sprite;

namespace SpaceFleet;

internal static class RuinPainter
{
    private const int Size = 208;
    private static readonly Dictionary<int,Texture2D> Cache = new();

    public static void Release()
    {
        foreach (var texture in Cache.Values) texture.Dispose();
        Cache.Clear();
    }

    public static void Draw(Node2D canvas,StrategicEconomy.Wreck wreck)
    {
        var center = wreck.Position;
        Sprite hull;
        if (wreck.Structure is { } source) hull = StationPainter.DrawWreck(canvas,wreck,source);
        else
        {
            // Only pre-placed map ruins have no combat history.
            int variant = wreck.Id % 3;
            hull = variant switch { 0 => Sprite.Command, 1 => Sprite.Yard3, _ => Sprite.ShieldArray };
            if (!Cache.TryGetValue(variant,out var texture))
                Cache[variant] = texture = Fracture(hull,variant);
            canvas.DrawSetTransform(center,variant * .47f,Vector2.One * StationPainter.Pixel);
            canvas.DrawTexture(texture,-Vector2.One * (Size/2));
            canvas.DrawSetTransform(Vector2.Zero);
        }
        float offset = hull switch
        {
            Sprite.Command or Sprite.Command2 => 128,
            Sprite.Yard3 or Sprite.Yard2 => 106,
            _ => 86
        };
        canvas.DrawString(ThemeDB.FallbackFont,center+new Vector2(-110,offset),
            L.F(wreck.Structure?.Abandoned==true ? "Заброшено · {0} спл." : "Руины · {0} спл.",(int)wreck.Resources),
            HorizontalAlignment.Center,220,15,ModuleCatalog.Ink);
    }

    private static Texture2D Fracture(Sprite hull,int variant)
    {
        var source = new byte[Size*Size*4];
        var painter = new ModulePainter(source,Size,new Color("667893"));
        var center = Vector2I.One*(Size/2);
        painter.Structure(hull,center);

        var pixels = new byte[source.Length];
        // Keep the centre identifiable. Break the outer ring, split a gantry
        // lengthwise or shear off a wing, depending on the impact direction.
        var random = new Random(733 + variant);
        int sx = variant == 1 ? -1 : 1, sy = variant == 2 ? -1 : 1;
        int radius = hull switch { Sprite.Command => 76, Sprite.Yard3 => 56, _ => 40 };
        for (int y = -88; y < 88; y++)
        for (int x = -88; x < 88; x++)
        {
            int p = ((y+center.Y)*Size+x+center.X)*4;
            if (source[p+3] == 0) continue;
            int a = sx*x + (variant == 2 ? -y : y/3) + y/6%3*3 + radius/3;
            int b = sy*y - (variant == 1 ? x/2 : -x/5) + x/5%4*2 - radius/2;
            if (variant == 0 && a >= 0) b = -100;
            if (variant == 1 && b <= 0) a = 100;
            int u = x - sx*radius/2, v = y + sy*radius/2;
            int crater = (int)Math.Sqrt(u*u+v*v) - radius/3 + (y/4+x/3)%4;
            int edge = Math.Min(crater,Math.Min(Math.Abs(a),Math.Abs(b)));
            int noise = random.Next(16);
            if (edge < 2 + noise/6 && (noise != 0 || crater < -4)) continue;
            int dx = a < 0 ? -6*sx : 0, dy = b > 0 ? 8*sy : 0;
            if (edge < 3 && noise == 0) { dx += random.Next(-7,8); dy += random.Next(-7,8); }
            int q = ((y+center.Y+dy)*Size+x+center.X+dx)*4;
            int luma = (source[p]*3 + source[p+1]*5 + source[p+2]*2)/10;
            int steel = luma*(edge < 7 ? 35 : a < 0 ? 56 : 70)/100;
            bool exposed = edge <= 5 && noise < 5 && (x+y)%3 != 0;
            pixels[q] = (byte)(exposed ? 128 + noise*23 : steel*4/5);
            pixels[q+1] = (byte)(exposed ? 69 + noise*18 : steel);
            pixels[q+2] = (byte)(exposed ? 40 + noise*12 : steel*6/5 + 9);
            pixels[q+3] = 255;
        }
        using var image = Image.CreateFromData(Size,Size,false,Image.Format.Rgba8,pixels);
        return ImageTexture.CreateFromImage(image);
    }
}
