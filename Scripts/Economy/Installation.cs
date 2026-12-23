using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace SpaceFleet;

public partial class Installation : Node2D, ICombatTarget
{
    public const float BlastRadius = 390;
    public const float BlastDelay = 5;
    public int Serial { get; set; }
    public InstallationKind Kind { get; set; }
    public Team Team { get; set; }
    public InstallationUpgrade Upgrade { get; private set; }
    public InstallationUpgrades.Option? Pending { get; private set; }
    public float UpgradeRemaining { get; private set; }
    public bool RollingBack => Pending != null && Pending.Id == Upgrade;
    public float UpgradeProgress => Pending == null ? 0 : 1 - UpgradeRemaining / (RollingBack ? RollbackSeconds(Pending) : Pending.Duration);
    public static int RollbackSeconds(InstallationUpgrades.Option option) => (option.Duration+1)/2;
    public string Title => L.T(TitleKey);
    internal string TitleKey => UpgradeInfo?.Name ?? StrategicEconomy.NameOf(Kind);
    public InstallationUpgrades.Option? UpgradeInfo => Array.Find(InstallationUpgrades.For(Kind),option => option.Id == Upgrade);
    public float Hp { get; set; } = 450;
    internal DamageMeter? Meter { get; set; }
    internal Plating Skin;
    private void UpdatePlating(Plating skin,bool known=true)
    {
        if (Skin.Marks == skin.Marks) return;
        skin.UpdateHeat(Skin,known && skin.Depth > Skin.Depth);
        if (known && Alive && skin.Fracture>Skin.Fracture)
        {
            var normal=Plating.Direction(skin.Marks);
            System.Game.Combat.ShedPlates(Position+normal*ImpactRadius,normal,ModuleCatalog.ColorFor(Team),true);
        }
        Skin=skin;
        Yard?.QueueRedraw();
        Dock?.QueueRedraw();
    }
    public float MaxHp => Upgrade switch
    {
        InstallationUpgrade.MineArmor => 1100,
        InstallationUpgrade.MineFortress => 1800,
        InstallationUpgrade.MineOutput3 => 650,
        InstallationUpgrade.Yard3 => 1350,
        InstallationUpgrade.Yard2 or InstallationUpgrade.Repair2 or InstallationUpgrade.Shield2 => 950,
        InstallationUpgrade.Cannon2 or InstallationUpgrade.Missile2 or InstallationUpgrade.Laser2 or InstallationUpgrade.Artillery2 => 800,
        _ when Kind == InstallationKind.Yard1 => 650,
        _ when Kind == InstallationKind.Station => 580,
        _ => 450
    };
    public float Countdown { get; set; } = -1;
    public bool Alive => Hp > 0;
    public float LastDamaged { get; private set; } = -100;
    public CapturePoint? GuardPost { get; private set; }
    internal void SetGuard(CapturePoint point,InstallationUpgrade upgrade)
    {
        GuardPost = point;
        point.ChangeGuards(1);
        ChangeUpgrade(upgrade);
        Hp = upgrade == InstallationUpgrade.None ? 260 : 380;
    }

    public bool NeedsRepair => Team != Team.Neutral && Alive && Countdown < 0 && Hp < MaxHp;
    public bool UnderFire => System.Game.Elapsed - LastDamaged < 4;
    public float RepairStep(float budget)
    {
        if (!NeedsRepair || UnderFire || budget <= 0 || System.Game.Network.IsClient) return 0;
        var economy = System.Game.Economy;
        double unitCost = SalvageValue * .5 / MaxHp;
        double cost = Math.Min(economy.Resources(Team),Math.Min(budget,MaxHp-Hp)*unitCost);
        if (cost <= 0 || !economy.Spend(Team,cost)) return 0;
        float before = Hp;
        Hp = Mathf.Min(MaxHp,Hp+(float)(cost/unitCost));
        var skin = Skin;
        skin.Restore(Hp/MaxHp);
        UpdatePlating(skin);
        QueueRedraw();
        return Hp-before;
    }
    public float Radius => 54;
    public const float CollisionRadius = 21;
    public Vector2 Site { get; init; }
    public bool BlocksMovement => Alive && Yard == null && Dock == null;
    public float Income => Kind != InstallationKind.Mine || !Alive ? 0 : Upgrade switch
    {
        InstallationUpgrade.MineArmor => 10, InstallationUpgrade.MineOutput => 18,
        InstallationUpgrade.MineFortress => 13, InstallationUpgrade.MineOutput3 => 28, _ => 8
    };
    public Shipyard? Yard { get; set; }
    public RepairDock? Dock { get; set; }
    public StrategicEconomy System { get; set; } = null!;
    public const float InterceptorRadius = 310;
    public const float MaxCharge = 100;
    public float Charge { get; private set; } = MaxCharge;
    internal bool TryIntercept(Vector2 point)
    {
        if (Kind != InstallationKind.Interceptor || !Alive || _cooldown > 0 || Charge < 20 ||
            Position.DistanceSquaredTo(point) > InterceptorRadius * InterceptorRadius ||
            !Navigation.Clear(System.Game.World,Position,point,0)) return false;
        Charge -= 20;
        _cooldown = InterceptReload;
        TurretAngle = (point - Position).Angle();
        QueueRedraw();
        return true;
    }
    private float _cooldown;
    private float _targetRetry;
    private ICombatTarget? _tracking;
    private const float InterceptReload = .30f;
    internal float ReloadRemaining => Mathf.Max(0,_cooldown);
    internal float ReloadProgress => 1 - Mathf.Clamp(ReloadRemaining /
        (Kind == InstallationKind.Interceptor ? InterceptReload : Weapon.Reload),0,1);
    public float TurretAngle { get; private set; }
    private float _shieldCooldown;
    public float Shield { get; private set; }
    public float ShieldCapacity => Upgrade switch { InstallationUpgrade.Shield => 900,InstallationUpgrade.Shield2 => 1600,_ => 0 };
    public float ShieldRadius => FieldRadius(Upgrade);
    public static float FieldRadius(InstallationUpgrade stage) => stage switch
    {
        InstallationUpgrade.Shield => 520, InstallationUpgrade.Shield2 => 720, _ => 0
    };
    public int SalvageValue => StrategicEconomy.Price(Kind) + (UpgradeInfo is { } stage
        ? stage.Cost + (Array.Find(InstallationUpgrades.For(Kind),o => o.Id == stage.Parent)?.Cost ?? 0) : 0);

    public bool Improve(InstallationUpgrade next) => System.Improve(new[] { this },next) == "";

    internal void BeginUpgrade(InstallationUpgrades.Option option)
    {
        Pending = option;
        UpgradeRemaining = option.Duration;
        QueueRedraw();
    }

    public bool CancelUpgrade(InstallationUpgrade expected)
    {
        if (!Alive || Pending == null || Pending.Id != expected) return false;
        if (!RollingBack) System.Game.Economy.Refund(Team,(int)(Pending.Cost * (1 - UpgradeProgress)));
        Pending = null;
        UpgradeRemaining = 0;
        QueueRedraw();
        return true;
    }

    public bool Rollback()
    {
        if (Team == Team.Neutral || !Alive || Pending != null || UpgradeInfo is not { } current) return false;
        Pending=current;
        UpgradeRemaining=RollbackSeconds(current);
        QueueRedraw();
        return true;
    }

    internal void ChangeUpgrade(InstallationUpgrade next)
    {
        if (Upgrade == next) return;
        float condition = Hp / MaxHp, previousShieldCapacity = ShieldCapacity;
        Upgrade = next;
        _targetRetry = 0;
        _tracking = null;
        if (!HasGun) _targets.Clear();
        Hp = MaxHp * condition;
        if (previousShieldCapacity == 0) Shield = ShieldCapacity;
        else Shield = Mathf.Min(Shield,ShieldCapacity);
        Yard?.SetTier(next == InstallationUpgrade.Yard3 ? 3 : next == InstallationUpgrade.Yard2 ? 2 : 1);
        System.RefreshDock(this);
        QueueRedraw();
    }

    public float Absorb(float damage)
    {
        float blocked = Mathf.Min(damage,Shield);
        Shield -= blocked;
        _shieldCooldown = 4;
        QueueRedraw();
        return damage - blocked;
    }

    internal void AdvanceUpgrade(float delta)
    {
        if (!Alive || Pending == null) return;
        UpgradeRemaining = Mathf.Max(0,UpgradeRemaining - delta);
        if (UpgradeRemaining == 0)
        {
            var completed = Pending;
            bool rollback = RollingBack;
            Pending = null;
            ChangeUpgrade(rollback ? completed.Parent : completed.Id);
            if (rollback) System.Game.Economy.Refund(Team,completed.Cost/2);
            System.Game.Network.Notice(Team,L.Message(rollback ? "{0} · откат завершён" : "{0} · улучшение завершено",TitleKey),SoundCue.Build);
        }
        QueueRedraw();
    }

    private int _extractionFrame = -1;
    public override void _PhysicsProcess(double delta)
    {
        if (System.Game.Finished) return;
        if (Kind==InstallationKind.Mine)
        {
            int frame = Alive && Team!=Team.Neutral && System.Game.Camera.Zoom.X>=.42f
                ? ((int)(System.Game.Elapsed * (Upgrade==InstallationUpgrade.MineOutput3 ? 9 : 6))+Serial)%3 : -1;
            if (frame!=_extractionFrame) { _extractionFrame=frame; QueueRedraw(); }
        }
        if (System.Game.Network.IsClient) return;
        if (Countdown >= 0)
        {
            Countdown -= (float)delta;
            QueueRedraw();
            if (Countdown <= 0) System.Blast(this);
            return;
        }
        if (!Alive) return;
        AdvanceUpgrade((float)delta);
        if (Team != Team.Neutral && ShieldCapacity > 0 && Shield < ShieldCapacity)
        {
            _shieldCooldown -= (float)delta;
            if (_shieldCooldown <= 0)
            {
                Shield = Mathf.Min(ShieldCapacity,Shield + (Upgrade == InstallationUpgrade.Shield2 ? 100 : 55) * (float)delta);
                QueueRedraw();
            }
        }
        if (_cooldown > 0)
        {
            _cooldown = Mathf.Max(0,_cooldown - (float)delta);
            QueueRedraw();
        }
        if (Kind == InstallationKind.Interceptor)
        {
            if (Charge < MaxCharge)
            {
                Charge = Mathf.Min(MaxCharge,Charge + 10 * (float)delta);
                QueueRedraw();
            }
            return;
        }
        if (HasGun) TrackTurret((float)delta);
    }

    private (int Range,int Damage,float Reload) Weapon => Upgrade switch
        {
            InstallationUpgrade.Artillery => (1300,105,4f),
            InstallationUpgrade.Artillery2 => (1550,145,3.6f),
            InstallationUpgrade.MineFortress => (360,12,.85f),
            InstallationUpgrade.Cannon => (400,17,.24f),
            InstallationUpgrade.Cannon2 => (465,23,.20f),
            InstallationUpgrade.Missile => (850,80,2.1f),
            InstallationUpgrade.Missile2 => (1050,120,1.8f),
            InstallationUpgrade.Laser => (590,54,.85f),
            InstallationUpgrade.Laser2 => (690,82,.70f),
            _ => (450,19,.9f)
        };
    public bool HasGun => Kind == InstallationKind.Defense || Upgrade == InstallationUpgrade.MineFortress;
    public float FireRange => HasGun ? Weapon.Range : 0;
    private readonly Queue<ICombatTarget> _targets=new();
    private float[]? _replicaTargets;
    private bool InReach(ICombatTarget target) => IsInstanceValid(target as GodotObject) && target.Alive &&
        !System.Game.World.Allied(Team,target.Team) && Position.DistanceSquaredTo(target.GlobalPosition)<=FireRange*FireRange &&
        System.Game.World.CanSee(Team,target.GlobalPosition);
    internal bool AssignTarget(ICombatTarget? target,bool append)
    {
        if (!Alive || !HasGun || (target!=null && !InReach(target))) return false;
        _targetRetry = 0;
        if (!append) _targets.Clear();
        if (target==null || _targets.Contains(target)) return true;
        if (_targets.Count>=16) return false;
        _targets.Enqueue(target);
        return true;
    }
    internal float[]? FireOrders()
    {
        if (System.Game.Network.IsClient) return _replicaTargets;
        if (_targets.Count==0) return null;
        var points=new List<float>(_targets.Count*2);
        foreach (var target in _targets)
            if (InReach(target)) { points.Add(target.GlobalPosition.X); points.Add(target.GlobalPosition.Y); }
        return points.ToArray();
    }
    private void TrackTurret(float dt)
    {
        var (range,damage,reload)=Weapon;
        // Refresh acquisition at a lower rate, but follow the bearing every tick.
        _targetRetry -= dt;
        if (_targetRetry <= 0 || _tracking is { Alive:false })
        {
            _targetRetry = .15f;
            while (_targets.TryPeek(out var next) && (!InReach(next) ||
                !Navigation.Clear(System.Game.World,Position,next.AimPoint(Position),0))) _targets.Dequeue();
            _tracking = _targets.TryPeek(out var manual) ? manual : System.Game.Combat.FindTarget(Team,Position,range);
        }
        if (_tracking is not { Alive:true } target || !IsInstanceValid(target as GodotObject)) return;
        var aim = _cooldown > 0 ? target.GlobalPosition : target.AimPoint(Position);
        float error = Mathf.AngleDifference(TurretAngle,(aim-Position).Angle());
        float step = dt * 5.2f;
        if (Mathf.Abs(error) > .001f)
        {
            TurretAngle = Mathf.Wrap(TurretAngle + Mathf.Clamp(error,-step,step),-Mathf.Pi,Mathf.Pi);
            QueueRedraw();
        }
        if (_cooldown > 0 || Mathf.Abs(error) > step + .025f ||
            Position.DistanceSquaredTo(target.GlobalPosition) > range*range ||
            (_targets.Count > 0 && !InReach(target))) return;
        if (!Navigation.Clear(System.Game.World,Position,aim,0)) return;
        QueueRedraw();
        _cooldown = reload;
        if (Upgrade is InstallationUpgrade.Missile or InstallationUpgrade.Missile2)
            System.Game.Combat.LaunchMissile(Position,target,damage,Team);
        else if (Upgrade is InstallationUpgrade.Artillery or InstallationUpgrade.Artillery2)
            System.Game.Combat.Fire(Position,target,aim,damage,Team,ModuleKind.Artillery,43);
        else System.Game.Combat.Fire(Position,target,aim,damage,Team,
            Upgrade is InstallationUpgrade.Laser or InstallationUpgrade.Laser2 ? ModuleKind.Laser : ModuleKind.Turret,34);
    }

    internal float ImpactRadius => Yard != null ? Yard.DockScale*19 : Kind==InstallationKind.Interceptor ? 24 : 36;
    public Vector2 AimPoint(Vector2 origin) => Position;
    public Vector2 ReceiveHit(float damage,Vector2 origin,Vector2 aim)
    {
        if (!Alive) return Position;
        if (Meter != null)
        {
            Meter.Record(System.Game.Elapsed,damage);
            return Position + (origin-Position).Normalized()*(ImpactRadius*Scale.X);
        }
        if (Kind == InstallationKind.Mine)
            System.Game.Network.Alert(Team,TacticalEvent.MineAttack,Position,"Шахта под атакой");
        if (damage > 0) LastDamaged = System.Game.Elapsed;
        var skin = Skin;
        skin.Strike(origin-Position,Hp/MaxHp,(Hp-damage)/MaxHp);
        UpdatePlating(skin);
        var impact = Position + (origin-Position).Normalized()*ImpactRadius;
        Hp = Mathf.Max(0,Hp - damage);
        if (!Alive)
        {
            var shade = ModuleCatalog.ColorFor(Team);
            System.Game.Combat.AddBurst(Position,shade,98);
            System.Game.Combat.AddDebris(Position,shade,24);
            if (Upgrade is InstallationUpgrade.MineOutput or InstallationUpgrade.MineOutput3)
            {
                Countdown = BlastDelay;
                var shape = GetNodeOrNull<StaticBody2D>("StructureBody")?.GetChild<CollisionShape2D>(0);
                shape?.SetDeferred(CollisionShape2D.PropertyName.Disabled,true);
            }
            else
            {
                System.DestroyBuilding(this);
            }
        }
        QueueRedraw();
        return impact;
    }

    public void ApplyReplica(MatchSnapshot.StationState state,bool known=true)
    {
        _replicaTargets=state.FireOrders;
        _cooldown=state.Reload;
        ChangeUpgrade(state.Upgrade);
        Pending = Array.Find(InstallationUpgrades.For(Kind),o => o.Id == state.Pending);
        UpgradeRemaining = state.Remaining;
        UpdatePlating(new(state.Marks),known);
        Hp = state.Health; Countdown = state.Timer; Shield = state.Shield; Charge = state.Charge; TurretAngle = state.TurretAngle; QueueRedraw();
    }

    public override void _Ready() => TextureFilter = TextureFilterEnum.Nearest;
    public override void _Draw()
    {
        if (Meter != null) { DamageMeter.DrawTarget(this); return; }
        if (Countdown >= 0)
        {
            float opacity = ((int)(Countdown * 8) % 2 == 0) ? .32f : .15f;
            var yellow = new Color("ffd451");
            DrawCircle(Vector2.Zero,BlastRadius,new Color(yellow,opacity));
            for (int i = 0; i < 32; i++)
                DrawArc(Vector2.Zero,BlastRadius,i * Mathf.Tau / 32,(i + 1) * Mathf.Tau / 32,5,i % 2 == 0 ? yellow : Colors.Black,9,true);
            DrawRect(new Rect2(-44,-103,88,36),new Color("141921"));
            DrawString(ThemeDB.FallbackFont,new Vector2(-34,-76),L.F("{0:0.0} с",Mathf.Max(0,Countdown)),HorizontalAlignment.Left,-1,25,yellow);
            return;
        }
        if (ShieldCapacity > 0)
        {
            float opacity = Shield / ShieldCapacity;
            DrawCircle(Vector2.Zero,ShieldRadius,new Color(VisualStyle.Cyan,.055f * opacity));
            DrawArc(Vector2.Zero,ShieldRadius,0,Mathf.Tau,96,new Color(VisualStyle.Cyan,.19f + .5f * opacity),2,true);
            DrawRect(new Rect2(-40,70,80,6),VisualStyle.Navy);
            DrawRect(new Rect2(-40,70,80 * opacity,6),VisualStyle.Cyan);
        }
        if (Kind == InstallationKind.Interceptor)
        {
            DrawRect(new Rect2(-40,70,80,6),VisualStyle.Navy);
            DrawRect(new Rect2(-40,70,80 * Charge / MaxCharge,6),new Color("58f7ae"));
        }
        if (Yard == null && Dock == null)
        {
            var color = Team == Team.Neutral ? VisualStyle.Amber : ModuleCatalog.ColorFor(Team);
            float kick=HasGun && _cooldown>0 && System.Game.Camera.Zoom.X>=.48f
                ? ProjectileArt.Recoil(Weapon.Reload-_cooldown,Weapon.Range>=1300 ? 6 : 3,
                    Upgrade is InstallationUpgrade.Artillery or InstallationUpgrade.Artillery2 ? .42f : .16f) : 0;
            StationPainter.Building(this,Kind,Upgrade,color,TurretAngle,ShieldCapacity > 0 ? Shield / ShieldCapacity : 0,kick,_extractionFrame);
            DrawString(ThemeDB.FallbackFont,new Vector2(-120,-68),(Team == Team.Neutral ? L.T("Страж") : Title).ToUpperInvariant(),HorizontalAlignment.Center,240,15,ModuleCatalog.Ink);
        }
        float barY = Yard == null ? 80 : Yard.LabelY+12;
        DrawRect(new Rect2(-40,barY,80,5),VisualStyle.Navy);
        DrawRect(new Rect2(-40,barY,80 * Hp / MaxHp,5),ModuleCatalog.ColorFor(Team));
        if (HasGun || Kind == InstallationKind.Interceptor)
        {
            DrawRect(new Rect2(-40,barY+8,80,4),VisualStyle.Navy);
            DrawRect(new Rect2(-40,barY+8,80 * ReloadProgress,4),VisualStyle.Cyan);
            barY += 7;
        }
        if (Pending != null)
        {
            DrawRect(new Rect2(-40,barY+9,80,5),VisualStyle.Navy);
            DrawRect(new Rect2(-40,barY+9,80 * UpgradeProgress,5),VisualStyle.Amber);
        }
    }
}
