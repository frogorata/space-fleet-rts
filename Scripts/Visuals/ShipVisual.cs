using Godot;

namespace SpaceFleet;

/// <summary>Presentation updates independently of physics so camera LOD also works while paused.</summary>
public partial class ShipVisual : Node2D
{
    public int Detail { get; private set; } = 2;
    private ShipController _ship = null!;
    private GameManager _game = null!;
    private float _clock;
    private float _barRotation;
    public void Initialize(GameManager game,ShipController ship) { _game = game; _ship = ship; ProcessMode = ProcessModeEnum.Always; }
    public override void _Process(double delta)
    {
        if (_game.Network.IsClient) _ship.InterpolateReplica((float)delta);
        // Keep selected ships' bars level between the slower detail updates.
        if (_ship.Selected && _ship.Visible && _barRotation != _ship.Rotation)
        {
            _barRotation = _ship.Rotation;
            _ship.QueueRedraw();
        }
        _clock -= (float)delta; if (_clock > 0 || _game.Camera == null || !_ship.Alive) return; _clock = .075f;
        float zoom = _game.Camera.Zoom.X;
        Vector2 viewSize = GetViewportRect().Size / _game.Camera.Zoom;
        bool onScreen = new Rect2(_game.Camera.Position - viewSize / 2,viewSize).Grow(_ship.Radius * 2).HasPoint(_ship.Position);
        onScreen = onScreen && (_ship.Team == _game.LocalTeam || _game.World.CanSee(_game.LocalTeam,_ship.Position));
        if (_ship.Visible != onScreen) _ship.Visible = onScreen;
        if (!onScreen) return;
        float iconThreshold = _game.Rules.Strategic ? .11f : .24f;
        Detail = _game.Settings.TacticalIcons && zoom < iconThreshold ? 0 : zoom < .7f || _game.Settings.EffectsQuality == 0 ? 1 : 2;
        bool thrust = _ship.Velocity.LengthSquared() > 900;
        foreach (var module in _ship.Modules)
        {
            if (module.Visible != (Detail > 0)) module.Visible = Detail > 0;
            if (Detail > 0 && (_lastDetail != Detail ||
                module.Placement.Kind == ModuleKind.Engine && (thrust || _thrust) ||
                module.Placement.Kind is ModuleKind.Turret or ModuleKind.Flak && module.DrawnAngle != module.AimAngle ||
                Detail > 1 && module.Hp < module.Definition.HitPoints * .45f)) module.QueueRedraw();
        }
        _thrust = thrust;
        _lastDetail = Detail;
        QueueRedraw(); _ship.QueueRedraw();
    }
    private int _lastDetail = -1;
    private bool _thrust;
    public override void _Draw()
    {
        if (_game.Camera == null || !_ship.Alive) return;
        Color color = ModuleCatalog.ColorFor(_ship.Team);
        if (!_ship.HasWeapons && !_ship.CanBuild)
        {
            float scale = 1 / _game.Camera.Zoom.X;
            DrawSetTransform(Vector2.Zero,-_ship.Rotation);
            var at = new Vector2(0,-_ship.Radius - 12 * scale);
            DrawCircle(at,6 * scale,VisualStyle.Amber);
            DrawLine(at - Vector2.Up * 2 * scale,at + Vector2.Up * 3 * scale,VisualStyle.Navy,1.8f * scale,true);
            DrawCircle(at + Vector2.Down * 4 * scale,.8f * scale,VisualStyle.Navy);
            DrawSetTransform(Vector2.Zero);
        }
        if (Detail > 0)
        {
            if (_game.Settings.EffectsQuality > 0) VisualStyle.Glow(this,new Vector2(2,4),_ship.Radius * 1.5f,color,.16f);
            return;
        }
        float zoom = _game.Camera.Zoom.X, radius = Mathf.Max(_ship.Radius * .65f,9 / zoom);
        var shape = new[] { new Vector2(radius,0),new Vector2(-radius * .7f,-radius * .62f),new Vector2(-radius * .32f,0),new Vector2(-radius * .7f,radius * .62f) };
        VisualStyle.Glow(this,Vector2.Zero,radius * 1.8f,color,.3f);
        DrawColoredPolygon(shape,color); DrawPolyline(new[] { shape[0],shape[1],shape[2],shape[3],shape[0] },Colors.White,1 / zoom,true);
        if (_ship.InitialHp > 2000) DrawLine(new Vector2(-radius * .6f,-radius * .8f),new Vector2(-radius * .6f,radius * .8f),color,2 / zoom,true);
        if (_ship.Selected) DrawArc(Vector2.Zero,radius * 1.3f,0,Mathf.Tau,20,color,1.4f / zoom,true);
    }
}
