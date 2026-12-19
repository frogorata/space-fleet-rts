using Godot;

namespace SpaceFleet;

/// <summary>A small fixed pool of faint drifting motes; no physics or particle nodes.</summary>
public partial class SpaceDust : Node2D
{
    private GameManager _game = null!;
    private readonly Vector2[] _positions = new Vector2[340];
    private float _clock;
    private ImageTexture? _stars;
    private const int Tile=768;
    public void Initialize(GameManager game)
    {
        _game = game; ZIndex = 0;
        ProcessMode = ProcessModeEnum.Always;
        using var rng = new RandomNumberGenerator { Seed = (ulong)(game.Level.Id * 81) };
        for (int i = 0; i < _positions.Length; i++) _positions[i] = new Vector2(rng.Randf(),rng.Randf());
        ProcessPriority=1;
        TextureRepeat=TextureRepeatEnum.Enabled;
        TextureFilter=TextureFilterEnum.Nearest;
        // A single tiled texture keeps the sky populated all the way to the window edges.
        using var sky=Image.CreateEmpty(Tile,Tile,false,Image.Format.Rgba8);
        for (int i=0;i<320;i++)
        {
            int x=rng.RandiRange(3,Tile-4),y=rng.RandiRange(3,Tile-4);
            float alpha=rng.RandfRange(.12f,.53f);
            sky.SetPixel(x,y,new Color(1,1,1,alpha));
            if (i%24!=0) continue;
            sky.SetPixel(x,y,new Color(1,1,1,.93f));
            for(int d=1;d<=2;d++)
            {
                var ray=new Color(1,1,1,d==1 ? .35f : .12f);
                sky.SetPixel(x-d,y,ray); sky.SetPixel(x+d,y,ray);
                sky.SetPixel(x,y-d,ray); sky.SetPixel(x,y+d,ray);
            }
        }
        _stars=ImageTexture.CreateFromImage(sky);
    }
    public override void _Process(double delta)
    {
        // Cancel foreground motion every frame between slower dust updates.
        Transform=GetCanvasTransform().AffineInverse();
        _clock-=GameManager.RealDelta(delta);
        if (_clock<=0) { _clock=.05f; QueueRedraw(); }
    }
    public override void _Draw()
    {
        if (_game.Camera == null) return;
        int count = _game.Settings.EffectsQuality == 0 ? 60 : _game.Settings.EffectsQuality == 1 ? 210 : 340;
        float time = _game.Elapsed;
        var view = GetViewportRect().Size;
        var eye = _game.Camera.Position;
        var light = VisualStyle.Dark ? new Color("bed9ff") : new Color("6984a4");
        if (_stars!=null)
        {
            var origin=(eye*.022f).Round().PosMod(Tile);
            DrawTextureRectRegion(_stars,new Rect2(Vector2.Zero,view),new Rect2(origin,view),
                new Color(light,VisualStyle.Dark ? .8f : .54f),false,false);
        }
        for (int i = 0; i < count; i++)
        {
            var p = _positions[i] * view - eye * (.03f + i % 3 * .045f) + new Vector2(time * (1 + i % 3),time * .45f);
            p = new Vector2(Mathf.PosMod(p.X,view.X),Mathf.PosMod(p.Y,view.Y));
            float fade = (.23f + .1f * Mathf.Sin(time * .64f + i)) * (VisualStyle.Dark ? 1 : .38f);
            if (i % 13 == 0 && VisualStyle.Dark) VisualStyle.Glow(this,p,6,light,fade * .56f);
            float radius=i % 7 == 0 ? 1.25f : .75f;
            DrawRect(new Rect2(p-Vector2.One*radius,Vector2.One*2*radius),new Color(light,fade));
        }
    }
}
