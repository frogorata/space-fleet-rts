using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class Minimap : Control
{
    private GameManager _game = null!;
    private bool _dragging;
    private float _redrawClock;
    private readonly StyleBoxFlat _night = UiKit.Box("000000","24506a",0);
    public void Initialize(GameManager game)
    {
        _game = game; CustomMinimumSize = new Vector2(270,150); MouseDefaultCursorShape = CursorShape.Cross;
        TooltipText = L.T("Нажмите или перетащите, чтобы переместить камеру");
    }
    public override void _Process(double delta) { _redrawClock -= GameManager.RealDelta(delta); if (_redrawClock <= 0) { _redrawClock = .05f; QueueRedraw(); } }
    public override void _GuiInput(InputEvent @event)
    {
        if (_game.InputController.PatrolMode && @event is InputEventMouseButton { Pressed:true } click &&
            click.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            _dragging = false;
            if (click.ButtonIndex == MouseButton.Right) _game.InputController.CancelMode();
            else _game.InputController.AddPatrolPoint(click.Position / Size * _game.World.MapSize,click.ShiftPressed);
            AcceptEvent();
            return;
        }
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { _dragging = b.Pressed; if (b.Pressed) Jump(b.Position); AcceptEvent(); }
        if (@event is InputEventMouseMotion m && _dragging && (m.ButtonMask & MouseButtonMask.Left) != 0) Jump(m.Position);
    }
    public void Jump(Vector2 local) => _game.Camera.Focus(local / Size * _game.World.MapSize);
    public override void _Draw()
    {
        if (_game == null) return;
        DrawStyleBox(_night,new Rect2(Vector2.Zero,Size));
        Vector2 Map(Vector2 p) => p / _game.World.MapSize * Size;
        for (int i = 1; i < 4; i++) DrawLine(new Vector2(Size.X * i / 4,0),new Vector2(Size.X * i / 4,Size.Y),new Color("223149"));
        foreach (var rock in _game.World.Asteroids) DrawCircle(Map(rock.Position),Mathf.Max(1.2f,rock.Radius / _game.World.MapSize.X * Size.X),new Color("637087"));
        foreach (var p in _game.World.Points) { var pos = Map(p.Position); DrawCircle(pos,4,p.Guarded ? VisualStyle.Amber : p.Owner == Team.Neutral ? VisualStyle.Violet : ModuleCatalog.ColorFor(p.Owner)); if (p.Contested) DrawArc(pos,6,0,Mathf.Tau,12,VisualStyle.Amber,1.4f,true); }
        foreach (var wreck in _game.Strategy.Wrecks)
            if (wreck.Design == null && _game.World.CanSee(_game.LocalTeam,wreck.Position))
                DrawRect(new Rect2(Map(wreck.Position)-Vector2.One*2,Vector2.One*4),UiKit.Muted,false);
        foreach (var b in _game.World.Bases.Where(b => b.Alive && (b.Team == _game.LocalTeam || _game.World.CanSee(_game.LocalTeam,b.Position)))) DrawRect(new Rect2(Map(b.Position) - Vector2.One * 4,Vector2.One * 8),ModuleCatalog.ColorFor(b.Team));
        foreach (var y in _game.World.Yards.Where(y => y.Team == _game.LocalTeam || _game.World.CanSee(_game.LocalTeam,y.Position))) DrawArc(Map(y.Position),3,0,Mathf.Tau,8,ModuleCatalog.ColorFor(y.Team),1.4f,true);
        foreach (var d in _game.World.RepairDocks.Where(d => d.Team == _game.LocalTeam || _game.World.CanSee(_game.LocalTeam,d.Position))) { var p = Map(d.Position); DrawLine(p - Vector2.Right * 3,p + Vector2.Right * 3,VisualStyle.Cyan,2); DrawLine(p - Vector2.Down * 3,p + Vector2.Down * 3,VisualStyle.Cyan,2); }
        foreach (var mine in _game.Strategy.Installations.Where(s => s.Kind == InstallationKind.Mine && _game.World.CanSee(_game.LocalTeam,s.Position)))
            DrawCircle(Map(mine.Position),3,ModuleCatalog.ColorFor(mine.Team));
        foreach (var s in _game.World.Ships) if (s.Alive && (s.Team == _game.LocalTeam || _game.World.CanSee(_game.LocalTeam,s.Position))) DrawCircle(Map(s.Position),s.Selected ? 3 : 2,ModuleCatalog.ColorFor(s.Team));
        foreach (var contact in _game.Network.Contacts.Where(c => c.Kind == TacticalEvent.Battle && c.Expires > _game.Elapsed))
            TacticalAlerts.DrawMarker(this,Map(contact.Position),TacticalEvent.Battle,.85f);
        var route=_game.InputController.PatrolPoints;
        for (int i=0;i<route.Count;i++)
        {
            var point=Map(route[i]);
            if (i>0) DrawLine(Map(route[i-1]),point,UiKit.Mint,1);
            DrawCircle(point,3,UiKit.Mint);
        }
        var view = GetViewportRect().Size / _game.Camera.Zoom;
        var start = _game.Camera.Position - view / 2;
        var rect = new Rect2(Map(start),Map(view)).Intersection(new Rect2(Vector2.Zero,Size));
        DrawRect(rect,new Color(ModuleCatalog.Blue,.045f)); DrawRect(rect,new Color(ModuleCatalog.Blue,.65f),false,1.3f);
    }
}
