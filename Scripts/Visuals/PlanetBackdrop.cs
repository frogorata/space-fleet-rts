using Godot;
using System;

namespace SpaceFleet;

// Bake the surface and rings once. The camera only moves a single nearest-filtered quad.
public partial class PlanetBackdrop : Node2D
{
    private const int Radius = 96;
    private ImageTexture _texture = null!;
    private Vector2 _anchor;
    private bool _gasGiant;
    private const float NormalZoom=.85f;
    private const float WorldRadius=385;

    public void Initialize(GameManager game)
    {
        ProcessMode = ProcessModeEnum.Always;
        ProcessPriority=1;
        TextureFilter = TextureFilterEnum.Nearest;
        var location = game.Level.Id switch
        {
            5 => new Vector2(.53f,.34f),
            7 => new Vector2(.44f,.61f),
            8 => new Vector2(.46f,.40f),
            _ => new Vector2(.41f,.36f)
        };
        _anchor = game.Level.MapSize * location;
        _gasGiant = game.Level.Id == 8;
        _texture = Bake(game.Level.Id);
    }

    public override void _Process(double delta)
    {
        // Project a fixed point on a distant plane. The planet shrinks with the
        // battlefield but moves more slowly than the ships in the foreground.
        var canvas = GetCanvasTransform();
        var eye = canvas.AffineInverse()*GetViewportRect().GetCenter();
        float zoom = canvas.X.Length();
        float depth = (1+1.6f*NormalZoom)/(1+1.6f*zoom);
        Position = eye.Lerp(_anchor,.079f*depth);
        Scale = Vector2.One*(WorldRadius/Radius*depth);
    }

    public override void _Draw()
    {
        float opacity = _gasGiant ? .36f : .51f;
        DrawTexture(_texture,-_texture.GetSize()/2,new Color(1,1,1,opacity));
    }

    // The projected minor axis is 1/sqrt(14) of the major axis.
    // Positive v is the near half of the ring, towards the viewer (+Z).
    private static readonly float RingSlope = MathF.Sqrt(13);

    private static float RingOpacity(float radius)
    {
        if (radius is <= 1.22f or >= 2.32f or > 1.8f and < 1.86f or > 2.2f and < 2.24f) return 0;
        return (radius < 1.45f || radius > 2.13f ? .36f : .86f) + .1f*MathF.Cos(radius*74);
    }

    internal static float RingLight(Vector3 point, Vector3 sun)
    {
        // Closest point to the planet centre on the ray towards the sun.
        float distance = MathF.Max(0,-point.Dot(sun));
        float clearance = (point+sun*distance).Length();
        return Mathf.Lerp(.27f,1f,Mathf.SmoothStep(.95f,1.05f,clearance));
    }

    private static ImageTexture Bake(int map)
    {
        bool gas = map == 8;
        int width = gas ? 456 : 240;
        using var image = Image.CreateEmpty(width,240,false,Image.Format.Rgba8);
        using var noise = new FastNoiseLite { Seed = map*773,Frequency = .027f,FractalOctaves = 5 };
        var ocean = new Color(map switch { 5 => "652e40", 7 => "183c70", 8 => "ab6247", _ => "12477c" });
        var ground = new Color(map switch { 5 => "d35c37", 7 => "4caacf", 8 => "eab67d", _ => "25877e" });
        var high = new Color(map switch { 5 => "ffb460", 7 => "b0eeff", 8 => "ffdea2", _ => "9ac7a0" });
        var frost = new Color(map == 5 ? "ffcca2" : "deefff");
        var rim = new Color(map switch { 5 => "ff7848", 8 => "ffc488", _ => "59cdff" });
        var night = new Color(map == 5 ? "1d1225" : "0d1227");
        var sun = (gas ? new Vector3(-.89f,-.24f,.28f) : new Vector3(-.78f,-.5f,.28f)).Normalized();
        float tilt = map switch { 5 => .52f, 7 => -.4f, 8 => .31f, _ => -.22f };
        float sin = MathF.Sin(tilt), cos = MathF.Cos(tilt);
        var ringNormal = new Vector3(-sin*RingSlope,-cos*RingSlope,1);
        float sunHeight = ringNormal.Dot(sun);
        for (int j = 0; j < image.GetHeight(); j++)
        for (int i = 0; i < width; i++)
        {
            float x = (i-width/2f)/Radius, y = (j-120f)/Radius;
            float u = x*cos-y*sin, v = y*cos+x*sin;
            float r = MathF.Sqrt(x*x+y*y);
            float light = gas ? x*sun.X+y*sun.Y : -x*.78f-y*.5f;
            float ring = gas ? MathF.Sqrt(u*u+v*v*14) : 0;
            float opacity = gas && (v > 0 || r > 1) ? RingOpacity(ring) : 0;
            Color color;
            if (opacity > 0)
            {
                float bands = .5f+.18f*MathF.Sin(ring*51)+.16f*MathF.Cos(ring*93);
                float shadow = RingLight(new Vector3(x,y,v*RingSlope),sun);
                color = ground.Lerp(frost,bands).Darkened(1-shadow);
                color.A = opacity;
            }
            else if (r > 1)
            {
                if (r > 1.19f) continue;
                color = rim;
                color.A = MathF.Exp((1-r)*26)*Mathf.Clamp(.36f+light,.08f,.82f);
            }
            else
            {
                float z = MathF.Sqrt(MathF.Max(0,1-r*r));
                float n = noise.GetNoise3D(u*Radius,v*Radius,z*Radius);
                float detail = noise.GetNoise3D(u*280,v*280,z*280);
                if (gas)
                {
                    float storm = MathF.Sqrt((u+.3f)*(u+.3f)+4*(v-.24f)*(v-.24f));
                    float lat = v+.018f*n+.007f*detail+.033f*MathF.Sin(storm*54)*MathF.Exp(-storm*7);
                    float band = .54f+.25f*MathF.Sin(lat*17)+.14f*MathF.Cos(lat*41)+.08f*MathF.Sin(lat*147)+.07f*detail;
                    color = band < .35f ? ocean : band < .52f ? ground : band < .78f ? high : frost;
                    if (storm < .108f) color = storm < .074f ? ocean : ground;
                }
                else
                {
                    float h = n+detail*.18f;
                    color = h < -.18f ? ocean.Darkened(.22f) : h < -.02f ? ocean :
                        h < .045f ? ground.Lightened(.2f) : h < .24f ? ground : high;
                    float cloud = noise.GetNoise3D(u*88+64,v*210+n*28,z*138);
                    if (MathF.Abs(v)+n*.26f > (map == 7 ? .62f : .88f)) color = frost;
                    if (cloud > .17f) color = color.Lerp(frost,cloud > .34f ? .84f : .41f);
                }
                float dither = ((i+j)%2 == 0 ? .022f : -.022f);
                float sunlit = sun.Dot(new Vector3(x,y,z))+.035f*n+dither;
                float shade = MathF.Floor(10*Mathf.SmoothStep(-.16f,.86f,sunlit))/10;
                color = night.Lerp(color,.09f+shade*.91f);
                if (gas && sunlit > 0)
                {
                    // Project the surface towards the sun onto the same ring plane.
                    var point = new Vector3(x,y,z);
                    float t = -point.Dot(ringNormal)/sunHeight;
                    if (t > 0) color = color.Darkened(.27f*RingOpacity((point+sun*t).Length()));
                }
                float edge = MathF.Pow(1-z,3)*Mathf.Clamp(.45f+light,.15f,1);
                color = color.Lerp(rim,edge);
                if (r > .984f && light > .05f) color = rim.Lerp(frost,light*.74f);
            }
            image.SetPixel(i,j,color);
        }
        return ImageTexture.CreateFromImage(image);
    }
}
