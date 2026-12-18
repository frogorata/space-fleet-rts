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
    private readonly Node2D _body = new(), _heads = new();
    public void Initialize(GameManager game,ShipController ship)
    {
        _game = game; _ship = ship; ProcessMode = ProcessModeEnum.Always;
        TextureFilter = TextureFilterEnum.Nearest;
        AddChild(_body); AddChild(_heads);
        _body.Draw += DrawBody; _heads.Draw += DrawHeads;
        ship.Visible = false; // Visibility is resolved against fog before the first draw.
    }

    public void RefreshHull()
    {
        _body.QueueRedraw();
        _heads.QueueRedraw();
    }
    private void DrawBody()
    {
        if (Detail==0 || !_ship.Alive) return;
        var atlas=ModuleAtlas.Get(ModuleCatalog.ColorFor(_ship.Team));
        bool damaged = Detail==2 && _ship.Modules.Exists(m => m.Skin.Marks != 0);
        _body.Material = damaged ? Plating.Material : null;
        foreach (var m in _ship.Modules)
        {
            var p=m.Placement;
            int mask=0;
            if (ModuleCatalog.IsHull(p.Kind))
            {
                foreach (var neighbor in _ship.Modules)
                {
                    if (neighbor==m || !ModuleCatalog.IsHull(neighbor.Placement.Kind)) continue;
                    var b=neighbor.Placement.Bounds;
                    if (b.HasPoint(p.Cell+Vector2I.Up)) mask|=1;
                    if (b.HasPoint(p.Cell+Vector2I.Right*p.Size.X)) mask|=2;
                    if (b.HasPoint(p.Cell+Vector2I.Down*p.Size.Y)) mask|=4;
                    if (b.HasPoint(p.Cell+Vector2I.Left)) mask|=8;
                }
            }
            var tint=m.Wear switch { 2=>new Color(.49f,.42f,.42f),1=>new Color(.76f,.76f,.78f),_=>Colors.White };
            if (damaged)
            {
                bool hull=ModuleCatalog.IsHull(p.Kind);
                var size=ModuleCatalog.Size(p.Kind);
                tint=m.Skin.Tint(size.X+4*size.Y,hull ? 0 : p.Rotation*Mathf.Pi/2,!hull && p.Mirrored);
            }
            atlas.Body(_body,p.Kind,m.Offset,ModuleCatalog.CellSize,p.Rotation,tint,mask,Detail==2,p.Mirrored);
        }
    }
    private void DrawHeads()
    {
        if (Detail==0 || !_ship.Alive) return;
        var atlas=ModuleAtlas.Get(ModuleCatalog.ColorFor(_ship.Team));
        float t=_ship.VisualTime;
        foreach (var m in _ship.Modules)
        {
            var kind=m.Definition.Kind;
            if (ModuleCatalog.Rotating(kind))
            {
                float angle=Mathf.Round(m.AimAngle*32/Mathf.Tau)*Mathf.Tau/32;
                var metal=m.Wear==2 ? new Color(.53f,.43f,.39f) : Colors.White;
                atlas.Head(_heads,kind,m.Offset,ModuleCatalog.CellSize,angle,metal,m.Placement.Mirrored);
            }
            if (kind==ModuleKind.Engine && _thrust)
            {
                float flicker=Mathf.Sin(t*31+m.Offset.Y);
                float length=9+Mathf.Min(17,_ship.Velocity.Length()*.11f)+flicker*3;
                _heads.DrawSetTransform(m.Offset,m.AimAngle);
                if (Detail==2) VisualStyle.Glow(_heads,new Vector2(-14,0),20,VisualStyle.Cyan,.58f);
                _heads.DrawRect(new Rect2(-length-9,-2,length,4),new Color(.1f,.6f,1,.68f));
                _heads.DrawRect(new Rect2(-length*.55f-9,-3,length*.55f,6),VisualStyle.Cyan);
                _heads.DrawRect(new Rect2(-length*.35f-9,-1,length*.35f,2),Colors.White);
                _heads.DrawSetTransform(Vector2.Zero);
            }
            if (Detail==2 && m.Wear==2 && m.Skin.Marks!=0)
            {
                float f=Mathf.PosMod(t*2+m.Offset.X*.34f,1);
                var side=Plating.Direction(m.Skin.Marks);
                var fire=m.Offset+side*m.HitBox.Size*.33f;
                VisualStyle.Glow(_heads,fire,10+5*f,VisualStyle.Amber,.6f);
                _heads.DrawRect(new Rect2(fire+(side*12+side.Orthogonal()*4)*f,Vector2.One*2),new Color(1,.38f,.06f,1-f));
            }
        }
    }
    public override void _Process(double delta)
    {
        float dt = GameManager.RealDelta(delta);
        if (_game.Network.IsClient && !GetTree().Paused) _ship.InterpolateReplica(dt);
        // Keep selected ships' bars level between the slower detail updates.
        if (_ship.Selected && _ship.Visible && _barRotation != _ship.Rotation)
        {
            _barRotation = _ship.Rotation;
            _ship.QueueRedraw();
        }
        _clock -= dt; if (_clock > 0 || _game.Camera == null || !_ship.Alive) return; _clock = Detail == 2 ? .045f : .085f;
        float zoom = _game.Camera.Zoom.X;
        Vector2 viewSize = GetViewportRect().Size / _game.Camera.Zoom;
        bool onScreen = new Rect2(_game.Camera.Position - viewSize / 2,viewSize).Grow(_ship.Radius * 2).HasPoint(_ship.Position);
        onScreen = onScreen && (_ship.Team == _game.LocalTeam || _game.World.CanSee(_game.LocalTeam,_ship.Position));
        if (_ship.Visible != onScreen) _ship.Visible = onScreen;
        if (!onScreen) return;
        float iconThreshold = _game.Rules.Strategic ? .11f : .24f;
        Detail = _game.Settings.TacticalIcons && zoom < iconThreshold ? 0 : zoom < .7f || _game.Settings.EffectsQuality == 0 ? 1 : 2;
        _thrust = _ship.Velocity.LengthSquared() > 900;
        if (_lastDetail != Detail)
        {
            _body.Visible = _heads.Visible = Detail > 0;
            _body.QueueRedraw();
        }
        if (Detail > 0) _heads.QueueRedraw();
        if (_lastDetail < 0) _clock += _ship.Serial % 6 * .006f;
        _lastDetail = Detail;
        QueueRedraw(); _ship.QueueRedraw();
    }
    private int _lastDetail = -1;
    private bool _thrust;
    public override void _Draw()
    {
        if (_game.Camera == null || !_ship.Alive) return;
        Color color = ModuleCatalog.ColorFor(_ship.Team);
        if (!_ship.HasWeapons && !_ship.CanBuild && _ship.Interceptors.Count == 0)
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
