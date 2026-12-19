using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class CapturePoint : Node2D
{
    [Signal] public delegate void OwnershipChangedEventHandler(int owner);
    public new Team Owner { get; private set; } = Team.Neutral;
    public string Code { get; private set; } = "";
    public float Control { get; private set; }
    public Team Controller { get; private set; } = Team.Neutral;
    public const float CaptureRadius = 145;
    public bool Contested { get; private set; }
    private int _guards;
    public bool Guarded => _guards > 0;
    internal void ChangeGuards(int delta) { _guards += delta; QueueRedraw(); }
    private GameManager _game = null!;
    private float _tick;
    private Team _capturing = Team.Neutral;
    public void Initialize(GameManager game, Vector2 at, string code) { _game = game; Position = at; Code = code; }
    public override void _PhysicsProcess(double delta)
    {
        if (_game.Finished || _game.Rules.Mining || Guarded) return;
        _tick += (float)delta; if (_tick < .2f) return;
        float dt = _tick; _tick = 0;
        var ships = _game.World.Nearby(Position, CaptureRadius).ToArray();
        if (_game.Rules.Positions != null) { TickCustom(ships,dt); return; }
        int blue = ships.Count(s => s.Team == Team.Player), red = ships.Count(s => s.Team == Team.Enemy);
        Contested = blue > 0 && red > 0;
        var capturing = Contested ? Team.Neutral : blue > 0 && Owner != Team.Player ? Team.Player
            : red > 0 && Owner != Team.Enemy ? Team.Enemy : Team.Neutral;
        if (capturing != Team.Neutral && capturing != _capturing)
        {
            _game.Network.Alert(capturing,TacticalEvent.Capture,Position,L.Message("Наш флот захватывает точку {0}",Code));
            if (Owner != Team.Neutral) _game.Network.Alert(Owner,TacticalEvent.Capture,Position,L.Message("Противник захватывает нашу точку {0}",Code));
        }
        _capturing = capturing;
        if (!Contested && (blue > 0 || red > 0))
        {
            float direction = blue > 0 ? 1 : -1;
            float strength = 1 + (Math.Min(3, Math.Max(blue,red)) - 1) * .2f;
            Control = Mathf.Clamp(Control + direction * dt / _game.Level.CaptureSeconds * strength, -1, 1);
            if ((Owner == Team.Player && Control <= 0) || (Owner == Team.Enemy && Control >= 0)) SetOwner(Team.Neutral);
            if (Control >= 1) SetOwner(Team.Player);
            if (Control <= -1) SetOwner(Team.Enemy);
        }
        QueueRedraw();
    }
    private void TickCustom(ShipController[] ships,float dt)
    {
        var sides = ships.GroupBy(s => _game.Rules.Group(s.Team)).Take(2).ToArray();
        Contested = sides.Length > 1;
        if (sides.Length == 1)
        {
            var group = sides[0];
            Team side = group.Select(s => s.Team).Min();
            if (Owner == Team.Neutral || !_game.Rules.Allied(side,Owner))
            {
                if (_capturing != side)
                {
                    _game.Network.Alert(side,TacticalEvent.Capture,Position,L.Message("Наш флот захватывает точку {0}",Code));
                    if (Owner != Team.Neutral) _game.Network.Alert(Owner,TacticalEvent.Capture,Position,L.Message("Противник захватывает нашу точку {0}",Code));
                }
                _capturing = side;
            }
            float step = dt / _game.Level.CaptureSeconds * (1 + (Math.Min(3,group.Count()) - 1) * .2f);
            if (Controller != Team.Neutral && !_game.Rules.Allied(side,Controller))
            {
                Control = Mathf.Max(0,Control - step);
                if (Control <= 0) { Controller = side; SetOwner(Team.Neutral); }
            }
            else
            {
                Controller = side;
                Control = Mathf.Min(1,Control + step);
                if (Control >= 1 && Owner == Team.Neutral) SetOwner(side);
            }
        }
        else _capturing = Team.Neutral;
        QueueRedraw();
    }

    public void ApplyReplica(Team owner,float control,bool contested,Team controller = Team.Neutral,bool guarded = false)
    {
        _guards = guarded ? 1 : 0;
        Owner = owner; Control = control; Contested = contested; Controller = controller; QueueRedraw();
    }
    private void SetOwner(Team team)
    {
        if (Owner == team) return; Owner = team; EmitSignal(SignalName.OwnershipChanged, (int)team);
        if (team != Team.Neutral) _game.Network.Alert(team,TacticalEvent.Captured,Position,L.Message("Точка {0} захвачена",Code));
        if (team == _game.LocalTeam) AudioService.Instance?.Play(SoundCue.Capture);
    }
    public override void _Draw()
    {
        Color color = Guarded ? VisualStyle.Amber : Owner == Team.Neutral ? VisualStyle.Violet : ModuleCatalog.ColorFor(Owner);
        DrawCircle(Vector2.Zero, CaptureRadius, new Color(color, .035f));
        DrawArc(Vector2.Zero, CaptureRadius, 0, Mathf.Tau, 80, new Color(color, .23f), 1, true);
        if (_game.Rules.Mining && _game.Strategy.MineRuins(Position) != null && _game.World.CanSee(_game.LocalTeam,Position))
        {
            DrawString(ThemeDB.FallbackFont,new Vector2(-32,-70),Code,HorizontalAlignment.Center,64,15,VisualStyle.Amber);
            return;
        }
        if (_game.Rules.Mining && _game.Strategy.Installations.Any(s => s.Kind == InstallationKind.Mine && s.Position == Position))
        {
            DrawString(ThemeDB.FallbackFont,new Vector2(-16,107),Code,HorizontalAlignment.Center,32,15,ModuleCatalog.Ink);
            return;
        }
        VisualStyle.Glow(this,Vector2.Zero,70,color,.28f);
        DrawCircle(Vector2.Zero,29,Colors.White); DrawArc(Vector2.Zero,29,0,Mathf.Tau,40,color,2,true);
        for (int i = 0; i < 3; i++)
        {
            Vector2 at = Vector2.Right.Rotated(i * Mathf.Tau / 3 + _game.Elapsed * .12f) * 48;
            DrawCircle(at,4,color); DrawArc(Vector2.Zero,47,i * Mathf.Tau / 3 + .2f,i * Mathf.Tau / 3 + 1.5f,20,new Color(color,.35f),1.6f,true);
        }
        Team controller = _game.Rules.Positions != null ? Controller : Control > 0 ? Team.Player : Team.Enemy;
        if (Mathf.Abs(Control) > .01f) DrawArc(Vector2.Zero, 37, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * Mathf.Abs(Control), 50, ModuleCatalog.ColorFor(controller), 4, true);
        var diamond = new[] { new Vector2(0,-12), new Vector2(12,0), new Vector2(0,12), new Vector2(-12,0) };
        DrawColoredPolygon(diamond,color); DrawPolyline(new[] { diamond[0],diamond[1],diamond[2],diamond[3],diamond[0] },color.Darkened(.25f),1.4f,true);
        DrawCircle(Vector2.Zero,4,VisualStyle.Amber);
        var font = ThemeDB.FallbackFont;
        DrawString(font,new Vector2(-13,76),Code,HorizontalAlignment.Left,-1,18,ModuleCatalog.Ink);
        string info = _game.Rules.Mining ? L.T("РУДА") : _game.Rules.Mode == MatchMode.Control ? L.T("1 ОЧКО/С") : L.F("+{0:0} / с",_game.Level.PointIncome);
        DrawString(font,new Vector2(-60,95),Guarded ? L.T("ОХРАНА") : Contested ? L.T("СПОР") : info,HorizontalAlignment.Center,120,12,color.Darkened(.2f));
    }
}
