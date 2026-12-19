using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

public partial class BaseStation : StaticBody2D, ICombatTarget
{
    [Signal] public delegate void DestroyedEventHandler(int team);
    public Team Team { get; private set; }
    public float Hp { get; private set; } = 6500;
    public float MaxHp { get; private set; } = 6500;
    public bool Alive => Hp > 0;
    public const int UpgradeCost=10000;
    public int Tier { get; private set; }=1;
    public float Remaining { get; private set; }
    public float Duration => Tier==1 ? 18 : 9;
    public float Radius => Tier==1 ? 86 : 100;
    internal static Vector2 Mount(int side) => new(-42,side*52);
    public void RequestTierChange()
    {
        if (!Alive || !_game.Rules.Strategic || _game.Network.IsClient) return;
        if (Remaining>0)
        {
            if (Tier==1) _game.Economy.Refund(Team,(int)(UpgradeCost*Remaining/Duration));
            Remaining=0;
        }
        else if (Tier==2 || _game.Economy.Spend(Team,UpgradeCost)) Remaining=Duration;
        else _game.Network.Notice(Team,"Недостаточно ресурсов.");
        QueueRedraw();
    }
    private void SetTier(int tier)
    {
        if (tier==Tier) return;
        Tier=tier;
        float fraction=Hp/MaxHp;
        MaxHp=_game.Level.BaseHp*(Tier==2 ? 1.5f : 1);
        Hp=MaxHp*fraction;
        ((CircleShape2D)GetChild<CollisionShape2D>(0).Shape).Radius=Radius;
        QueueRedraw();
    }
    internal Plating Skin;
    public Shipyard? Production { get; set; }
    public float LastDamaged { get; private set; } = -100;
    private GameManager _game = null!;
    private float _cooldown;
    private float _auxCooldown;
    private float _aim;
    internal const float FireRange = 530;
    private readonly Queue<ICombatTarget> _targets = new();
    private float[]? _replicaOrders;
    private bool InReach(ICombatTarget target) => IsInstanceValid(target as GodotObject) && target.Alive &&
        !_game.World.Allied(Team,target.Team) && Position.DistanceSquaredTo(target.GlobalPosition)<=FireRange*FireRange &&
        _game.World.CanSee(Team,target.GlobalPosition);
    internal bool AssignTarget(ICombatTarget? target,bool append)
    {
        if (!Alive || (target!=null && !InReach(target))) return false;
        if (!append) _targets.Clear();
        if (target==null || _targets.Contains(target)) return true;
        if (_targets.Count>=16) return false;
        _targets.Enqueue(target);
        return true;
    }
    internal float[]? FireOrders()
    {
        if (_game.Network.IsClient) return _replicaOrders;
        if (_targets.Count==0) return null;
        return _targets.Where(InReach).SelectMany(t=>new[] { t.GlobalPosition.X,t.GlobalPosition.Y }).ToArray();
    }
    public void Initialize(GameManager game, Team team, Vector2 at)
    {
        _game = game; Team = team; Position = at; Hp = MaxHp = game.Level.BaseHp;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } });
    }
    // Keep the side's permanent index in World.Bases even when the HQ is absent.
    internal void SetSandboxBase(Vector2? at,int tier = 1)
    {
        if (_game.Sandbox == null) return;
        if (at.HasValue) Position = at.Value;
        _targets.Clear();
        Remaining = _cooldown = _auxCooldown = _aim = 0;
        LastDamaged = -100;
        Skin = default;
        SetTier(tier);
        Hp = at.HasValue ? MaxHp : 0;
        Visible = Alive;
        GetChild<CollisionShape2D>(0).Disabled = !Alive;
        Production!.Queue.Clear();
        Production.Initialize(_game,Team,Position,number:0,tier:0);
        QueueRedraw();
    }
    public void TickDefense(float dt)
    {
        if (!Alive) return;
        if (Remaining>0)
        {
            Remaining=Mathf.Max(0,Remaining-dt);
            if (Remaining==0)
            {
                if (Tier==2) _game.Economy.Refund(Team,UpgradeCost/2);
                SetTier(Tier==1 ? 2 : 1);
                _game.Network.Notice(Team,L.Message("Штаб T{0}",Tier),SoundCue.Build);
            }
            QueueRedraw();
        }
        _cooldown -= dt;
        _auxCooldown -= dt;
        if (_cooldown>.42f-dt || _auxCooldown>.26f-dt) QueueRedraw();
        while (_targets.TryPeek(out var queued) && !InReach(queued)) _targets.Dequeue();
        var target = _targets.TryPeek(out var manual) ? manual : _game.Combat.FindTarget(Team,Position,FireRange);
        if (target != null)
        {
            var aim = (target.GlobalPosition - Position).Angle();
            if (aim != _aim) { _aim = aim; QueueRedraw(); }
            if (_cooldown <= 0)
            {
                _cooldown = .58f;
                QueueRedraw();
                _game.Combat.Fire(Position + Vector2.Right.Rotated(_aim) * 70, target, target.AimPoint(Position), 38, Team, true);
            }
            if (Tier==2 && _auxCooldown<=0 && target.Alive && Position.DistanceTo(target.GlobalPosition)<=420)
            {
                _auxCooldown=.42f;
                for(int side=-1;side<=1 && target.Alive;side+=2)
                {
                    var mount=Position+Mount(side);
                    var point=target.AimPoint(mount);
                    if (Navigation.Clear(_game.World,mount,point,0))
                        _game.Combat.Fire(mount,target,point,14,Team,false);
                }
            }
        }
    }
    public Vector2 AimPoint(Vector2 origin) => Position + (origin - Position).Normalized() * 65;
    public Vector2 ReceiveHit(float damage, Vector2 origin, Vector2 aim)
    {
        if (!Alive) return aim;
        var skin = Skin;
        skin.Strike(origin-Position,Hp/MaxHp,(Hp-damage)/MaxHp);
        UpdateSkin(skin);
        Hp = Mathf.Max(0, Hp - damage); LastDamaged = _game.Elapsed; QueueRedraw();
        if (!Alive)
        {
            _targets.Clear();
            if (_game.Rules.Strategic)
            {
                Production!.Queue.Clear();
                _game.Strategy.Abandon(Team);
            }
            GetChild<CollisionShape2D>(0).SetDeferred(CollisionShape2D.PropertyName.Disabled,true);
            _game.Combat.AddDebris(Position, ModuleCatalog.ColorFor(Team), 50);
            _game.Combat.AddBurst(Position,ModuleCatalog.ColorFor(Team),190);
            AudioService.Instance?.Play(SoundCue.ShipBreak,Position);
            if (_game.Rules.Strategic)
                _game.Strategy.AddRuins(Position,340,new StrategicEconomy.Ruin(null,InstallationUpgrade.None,Skin.Marks,Tier),Heading);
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
    private void UpdateSkin(Plating skin,bool damage=true)
    {
        if (Skin.Marks == skin.Marks) return;
        skin.UpdateHeat(Skin,damage);
        if (damage && skin.Fracture>Skin.Fracture)
        {
            var side=Plating.Direction(skin.Marks);
            _game.Combat.ShedPlates(Position+side*65,side,ModuleCatalog.ColorFor(Team),true);
        }
        Skin=skin;
    }
    public void ApplyReplica(float hp,float heading,ushort marks=0,int tier=1,float remaining=0,float[]? orders=null)
    {
        _replicaOrders=orders;
        SetTier(tier);
        Remaining=remaining;
        UpdateSkin(new(marks),hp<Hp && Visible);
        Hp = hp; _aim = heading; Visible = Alive; QueueRedraw();
    }
    public override void _Ready() => TextureFilter = TextureFilterEnum.Nearest;
    public override void _Draw()
    {
        Color color = ModuleCatalog.ColorFor(Team);
        StationPainter.Command(this,color,_aim,ProjectileArt.Recoil(.58f-_cooldown,4));
        if (Tier==2)
            for(int side=-1;side<=1;side+=2)
            {
                var mount=Mount(side)-Vector2.Right.Rotated(_aim)*ProjectileArt.Recoil(.42f-_auxCooldown,2.5f);
                ModuleAtlas.Get(color).Head(this,ModuleKind.Turret,mount,ModuleCatalog.CellSize,_aim,Colors.White);
            }
        if (Remaining>0) DrawRect(new Rect2(-75,111,150*(1-Remaining/Duration),5),VisualStyle.Amber);
        DrawRect(new Rect2(-75,120,150,6),new Color("e2e8f0"));
        DrawRect(new Rect2(-75,120,150 * Hp / MaxHp,6),color);
        string title = _game.Rules.Positions != null ? _game.Rules.PositionName((int)Team) : Team == Team.Player ? L.T("01 / ОПЛОТ") : L.T("02 / РЕДУТ");
        DrawString(ThemeDB.FallbackFont,new Vector2(-75,-120),title,HorizontalAlignment.Left,-1,19,color);
        DrawString(ThemeDB.FallbackFont,new Vector2(-65,151),L.F("БАЗА · {0:0} HP",Hp),HorizontalAlignment.Left,-1,14,color);
    }
}
