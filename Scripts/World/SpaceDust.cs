using Godot;

namespace SpaceFleet;

/// <summary>A small fixed pool of faint drifting motes; no physics or particle nodes.</summary>
public partial class SpaceDust : Node2D
{
    private GameManager _game = null!;
    private readonly Vector2[] _positions = new Vector2[340];
    private float _clock;
    public void Initialize(GameManager game)
    {
        _game = game; ZIndex = 0;
        ProcessMode = ProcessModeEnum.Always;
        var rng = new RandomNumberGenerator { Seed = (ulong)(game.Level.Id * 81) };
        for (int i = 0; i < _positions.Length; i++) _positions[i] = new Vector2(rng.Randf(),rng.Randf());
    }
    public override void _Process(double delta) { _clock -= (float)delta; if (_clock <= 0) { _clock = .05f; QueueRedraw(); } }
    public override void _Draw()
    {
        if (_game.Camera == null) return;
        int count = _game.Settings.EffectsQuality == 0 ? 60 : _game.Settings.EffectsQuality == 1 ? 210 : 340;
        float time = _game.Elapsed;
        var view = GetViewportRect().Size;
        var inverse = GetCanvasTransform().AffineInverse();
        var eye = _game.Camera.Position;
        var light = VisualStyle.Dark ? new Color("bed9ff") : new Color("6984a4");
        float zoom = _game.Camera.Zoom.X;
        for (int i = 0; i < count; i++)
        {
            var p = _positions[i] * view - eye * (.03f + i % 3 * .045f) + new Vector2(time * (1 + i % 3),time * .45f);
            p = inverse * new Vector2(Mathf.PosMod(p.X,view.X),Mathf.PosMod(p.Y,view.Y));
            if (p.X < 0 || p.Y < 0 || p.X > _game.Level.MapSize.X || p.Y > _game.Level.MapSize.Y) continue;
            float fade = (.23f + .1f * Mathf.Sin(time * .64f + i)) * (VisualStyle.Dark ? 1 : .38f);
            if (i % 13 == 0 && VisualStyle.Dark) VisualStyle.Glow(this,p,6 / zoom,light,fade * .56f);
            DrawCircle(p,(i % 7 == 0 ? 1.35f : .8f) / zoom,new Color(light,fade));
        }
    }
}
