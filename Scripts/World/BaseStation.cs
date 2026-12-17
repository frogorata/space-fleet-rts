using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class BaseStation : StaticBody2D, ICombatTarget
{
    [Signal] public delegate void DestroyedEventHandler(int team);
    public Team Team { get; private set; }
    public float Hp { get; private set; } = 6500;
    public float MaxHp { get; private set; } = 6500;
    public bool Alive => Hp > 0;
    public float Radius => 86;
    public Shipyard? Production { get; set; }
    public float LastDamaged { get; private set; } = -100;
    private GameManager _game = null!;
    private float _cooldown;
    private float _aim;
    public void Initialize(GameManager game, Team team, Vector2 at)
    {
        _game = game; Team = team; Position = at; Hp = MaxHp = game.Level.BaseHp;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } });
    }
    public void TickDefense(float dt)
    {
        if (!Alive) return; _cooldown -= dt;
        var target = _game.Combat.FindTarget(Team, Position, 530);
        if (target != null)
        {
            var aim = (target.GlobalPosition - Position).Angle();
            if (aim != _aim) { _aim = aim; QueueRedraw(); }
            if (_cooldown <= 0)
            {
                _cooldown = .58f;
                _game.Combat.Fire(Position + Vector2.Right.Rotated(_aim) * 70, target, target.AimPoint(Position), 38, Team, true);
            }
        }
    }
    public Vector2 AimPoint(Vector2 origin) => Position + (origin - Position).Normalized() * 65;
    public Vector2 ReceiveHit(float damage, Vector2 origin, Vector2 aim)
    {
        if (!Alive) return aim;
        Hp = Mathf.Max(0, Hp - damage); LastDamaged = _game.Elapsed; QueueRedraw();
        if (!Alive)
        {
            GetChild<CollisionShape2D>(0).SetDeferred(CollisionShape2D.PropertyName.Disabled,true);
            _game.Combat.AddDebris(Position, ModuleCatalog.ColorFor(Team), 50);
            _game.Combat.AddBurst(Position,ModuleCatalog.ColorFor(Team),190);
            AudioService.Instance?.Play(SoundCue.ShipBreak,Position);
            EmitSignal(SignalName.Destroyed, (int)Team);
            if (_game.Rules.Mode is (MatchMode.Classic or MatchMode.Attrition))
            {
                var survivors = _game.World.Bases.Where(b => b.Alive).ToArray();
                if (survivors.Length > 0 && survivors.All(b => _game.Rules.Allied(b.Team,survivors[0].Team)))
                    _game.EndMatch(survivors[0].Team);
            }
            Hide();
        }
        return aim;
    }
    public float Heading => _aim;
    public void ApplyReplica(float hp,float heading) { Hp = hp; _aim = heading; Visible = Alive; QueueRedraw(); }
    public override void _Ready() => TextureFilter = TextureFilterEnum.Nearest;
    public override void _Draw()
    {
        Color color = ModuleCatalog.ColorFor(Team);
        StationPainter.Command(this,color,_aim);
        DrawRect(new Rect2(-75,120,150,6),new Color("e2e8f0"));
        DrawRect(new Rect2(-75,120,150 * Hp / MaxHp,6),color);
        string title = _game.Rules.Positions != null ? _game.Rules.PositionName((int)Team) : Team == Team.Player ? L.T("01 / ОПЛОТ") : L.T("02 / РЕДУТ");
        DrawString(ThemeDB.FallbackFont,new Vector2(-75,-120),title,HorizontalAlignment.Left,-1,19,color);
        DrawString(ThemeDB.FallbackFont,new Vector2(-65,151),L.F("БАЗА · {0:0} HP",Hp),HorizontalAlignment.Left,-1,14,color);
    }
}
