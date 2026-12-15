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
    public void ApplyReplica(float hp) { Hp = hp; Visible = Alive; QueueRedraw(); }
    public override void _Draw()
    {
        Color color = ModuleCatalog.ColorFor(Team);
        VisualStyle.Glow(this,Vector2.Zero,160,color,.22f);
        DrawArc(Vector2.Zero,96,0,Mathf.Tau,80,new Color(color,.4f),2,true);
        DrawArc(Vector2.Zero,73,0,Mathf.Tau,64,VisualStyle.Navy,12,true);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.Tau / 6;
            var offset = Vector2.Right.Rotated(angle) * 73;
            var light = i % 2 == 0 ? VisualStyle.Cyan : VisualStyle.Amber;
            DrawArc(Vector2.Zero,88,angle + .34f,angle + .71f,12,color,5,true);
            DrawLine(offset * .55f,offset,VisualStyle.Navy,24);
            VisualStyle.Plate(this,offset,22,color.Lerp(Colors.White,.55f),color.Darkened(.35f),6,angle);
            VisualStyle.Plate(this,offset,15,VisualStyle.Navy,color,6,angle);
            DrawCircle(offset,6,light);
            VisualStyle.Glow(this,offset,19,light,.48f);
        }
        VisualStyle.Plate(this,Vector2.Down * 5,58,new Color(VisualStyle.Navy,.15f),new Color(VisualStyle.Navy,.1f));
        VisualStyle.Plate(this,Vector2.Zero,58,color.Lerp(Colors.White,.45f),color,6,0);
        VisualStyle.Plate(this,Vector2.Zero,40,VisualStyle.Navy,color.Lightened(.3f),6,0);
        DrawCircle(Vector2.Zero,25,color.Lightened(.4f));
        DrawArc(Vector2.Zero,30,0,Mathf.Tau,32,VisualStyle.Cyan,2,true);
        DrawLine(Vector2.Zero,Vector2.Right.Rotated(_aim) * 72,VisualStyle.Navy,10,true);
        DrawLine(Vector2.Right.Rotated(_aim) * 34,Vector2.Right.Rotated(_aim) * 72,VisualStyle.Cyan,3,true);
        DrawCircle(Vector2.Zero,9,Colors.White);
        DrawRect(new Rect2(-75,120,150,6),new Color("e2e8f0"));
        DrawRect(new Rect2(-75,120,150 * Hp / MaxHp,6),color);
        string title = _game.Rules.Positions != null ? _game.Rules.PositionName((int)Team) : Team == Team.Player ? L.T("01 / ОПЛОТ") : L.T("02 / РЕДУТ");
        DrawString(ThemeDB.FallbackFont,new Vector2(-75,-120),title,HorizontalAlignment.Left,-1,19,color);
        DrawString(ThemeDB.FallbackFont,new Vector2(-65,151),L.F("БАЗА · {0:0} HP",Hp),HorizontalAlignment.Left,-1,14,color);
    }
}
