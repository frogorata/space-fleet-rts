using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace SpaceFleet;

public partial class ShipController : CharacterBody2D, ICombatTarget
{
    [Signal] public delegate void DestroyedEventHandler(int team);
    public Team Team { get; private set; }
    public bool Alive { get; private set; } = true;
    internal int SpatialIndex { get; set; }
    public float Radius { get; private set; }
    public string BlueprintName { get; private set; } = "";
    public Blueprint Design { get; private set; } = null!;
    internal List<ShipModule> Weapons { get; } = new();
    internal List<ShipModule> Interceptors { get; } = new();
    public bool HasWeapons => Weapons.Count > 0;
    public List<ShipModule> Fabricators { get; } = new();
    public bool CanBuild => Alive && Fabricators.Count != 0;
    private float _buildPower;
    public float BuildPower => Alive ? _buildPower : 0;
    public bool Mounted(ShipModule module) => !_game.Rules.Strategic ||
        Modules.Any(m => ModuleCatalog.IsHull(m.Placement.Kind) && m.Placement.Touches(module.Placement));
    public RepairDock? RepairStation { get; set; }
    private Vector2 _replicaPosition;
    private float _replicaAngle;
    public bool NeedsRepair => Alive && (Modules.Count < Design.Modules.Count || Hp < InitialHp - .05f);
    public float DesignRadius { get; private set; }
    private readonly Queue<ShipCommand> _orders = new();
    private Vector2[] _patrol = Array.Empty<Vector2>();
    private int _patrolIndex;
    private float? _arrivalFacing;
    public int PendingOrderCount => _orders.Count;
    public IEnumerable<Vector2> QueuedDestinations => _orders.Select(o => o.Destination);
    public readonly record struct RouteMarker(Vector2 Position,bool Attack,float TargetRadius = 0);
    private RouteMarker[]? _replicaRouteMarkers;
    public IEnumerable<RouteMarker> RouteMarkers()
    {
        if (_replicaRouteMarkers != null) return _replicaRouteMarkers;
        IEnumerable<ShipCommand> commands = _orders;
        if (Order is not (OrderKind.Idle or OrderKind.Hold))
            commands = commands.Prepend(new ShipCommand(Order,Destination,AttackTarget));
        else if (_orders.Count == 0) return Array.Empty<RouteMarker>();
        if (Order == OrderKind.Patrol && _orders.Count == 0)
        {
            for (int step=1;step<_patrol.Length;step++)
                commands = commands.Append(new ShipCommand(OrderKind.Patrol,_patrol[(_patrolIndex+step)%_patrol.Length]));
        }
        if (_resupplying) commands = commands.Prepend(new ShipCommand(OrderKind.Move,_supplyPoint));
        return commands.Select(command =>
        {
            var target = command.Target;
            if (command.Kind == OrderKind.Attack && target is Node2D node && GodotObject.IsInstanceValid(node) &&
                target.Alive && World.CanSee(Team,target.GlobalPosition))
                return new RouteMarker(target.GlobalPosition,true,target.Radius);
            return new RouteMarker(command.Destination,command.Kind == OrderKind.Attack);
        });
    }
    public Vector2 OrderEnd => _orders.Count > 0 ? _orders.Last().Destination : Order is OrderKind.Idle or OrderKind.Hold ? Position : Destination;
    public int Serial { get; private set; }
    public List<ShipModule> Modules { get; } = new();
    private ShipModule?[] _partsBySlot = Array.Empty<ShipModule?>();
    // Stable design order, including lost mounts. Only rotating heads cost a byte.
    internal byte[] Headings()
    {
        int count = 0;
        foreach (var m in Design.Modules) if (ModuleCatalog.Rotating(m.Kind)) count++;
        if (count == 0) return Array.Empty<byte>();
        var data = new byte[count];
        int index = 0;
        for (int i=0;i<_partsBySlot.Length;i++)
            if (ModuleCatalog.Rotating(Design.Modules[i].Kind))
                data[index++] = (byte)(Mathf.RoundToInt((_partsBySlot[i]?.AimAngle ?? 0) * (256 / Mathf.Tau)) & 255);
        return data;
    }
    // Omit intact tiles. Each entry holds the slot, two breach bytes and the scorch sector.
    // Bit 5 distinguishes a broken frame in an empty slot from soot on a live tile.
    // These records never enter module stats, weapon mounts or collision checks.
    private (ushort Marks,byte Side)[]? _frames;
    private (ushort Marks,byte Side)[] Frames => _frames ??= new (ushort,byte)[_partsBySlot.Length];
    internal bool HasFrames => _frames != null;
    internal IEnumerable<(ModulePlacement Placement,ushort Marks,byte Side)> BrokenFrames()
    {
        if (_frames == null) yield break;
        for (int i=0;i<_frames.Length;i++)
            if (_frames[i].Side!=0) yield return (Design.Modules[i],_frames[i].Marks,_frames[i].Side);
    }
    private void PruneFrames()
    {
        if (_frames == null) return;
        bool any=false;
        for (int i=0;i<_frames.Length;i++)
        {
            if (_frames[i].Side==0) continue;
            if (_partsBySlot[i]!=null || !Modules.Exists(m=>m.Placement.Touches(Design.Modules[i])))
                _frames[i]=default;
            else any=true;
        }
        if (!any) _frames=null;
    }
    internal byte[]? DamageMarks()
    {
        List<byte>? data = null;
        for (int i=0;i<_partsBySlot.Length;i++)
        {
            int marks = _partsBySlot[i]?.Skin.Marks ?? _frames?[i].Marks ?? 0;
            byte scorch = _partsBySlot[i]?.Scorch ?? _frames?[i].Side ?? 0;
            if (marks == 0 && scorch == 0) continue;
            data ??= new();
            data.Add((byte)i); data.Add((byte)marks); data.Add((byte)(marks>>8)); data.Add(scorch);
        }
        return data?.ToArray();
    }
    internal byte[]? FlakTimers()
    {
        List<byte>? timers = null;
        for (int slot = 0;slot < _partsBySlot.Length;slot++)
        {
            if (_partsBySlot[slot] is not { Definition.Kind:ModuleKind.Flak,Cooldown:>0 } gun) continue;
            timers ??= new();
            timers.Add((byte)slot);
            timers.Add((byte)Mathf.Clamp(Mathf.CeilToInt(gun.Cooldown*100),1,255));
        }
        return timers?.ToArray();
    }
    public float[] ModuleHealth()
    {
        var health = new float[_partsBySlot.Length];
        for (int i = 0; i < health.Length; i++) health[i] = _partsBySlot[i]?.Hp ?? 0;
        return health;
    }
    public ShipStats Stats { get; private set; }
    public float Hp => Modules.Sum(m => m.Hp);
    public float InitialHp { get; private set; }
    public float Ammo { get; private set; }
    public float AmmoCapacity { get; private set; }
    public float Energy { get; private set; }
    public float EnergyCapacity { get; private set; }
    public float Shield { get; private set; }
    public float ShieldCapacity { get; private set; }
    public float ShieldRadius => Radius + 14;
    private readonly List<Vector2> _route = new();
    private Vector2 _routeGoal = new(-10000,-10000);
    public bool Selected { get; set; }
    private OrderKind _order;
    public OrderKind Order
    {
        get => _order;
        private set
        {
            if (_order==value) return;
            _order=value;
            if (CanBlockTraffic && Alive) World.TrafficCandidates.Add(this);
            else World.TrafficCandidates.Remove(this);
        }
    }
    internal bool CanBlockTraffic => Order is OrderKind.Idle or OrderKind.Hold or OrderKind.Repair;
    public Vector2 Destination { get; private set; }
    public ICombatTarget? AttackTarget { get; private set; }
    public ICombatTarget? AutoTarget { get; set; }
    public float LastDamaged { get; private set; } = -100;
    private float _lastShieldHit = -100;
    public float WeaponRange { get; private set; }
    public bool OutOfAmmo
    {
        get
        {
            bool usesAmmo = false;
            foreach (var m in Weapons)
            {
                if (!ModuleCatalog.NeedsAmmo(m.Placement.Kind)) continue;
                if (CanFire(m.Placement.Kind)) return false;
                usesAmmo = true;
            }
            return usesAmmo;
        }
    }
    private bool CanFire(ModuleKind weapon) => ModuleCatalog.EnergyCost(weapon) > 0 ? EnergyCapacity >= ModuleCatalog.EnergyCost(weapon)
        : !ModuleCatalog.NeedsAmmo(weapon) || Ammo >= ModuleCatalog.AmmoCost(weapon);
    public float EngagementRange
    {
        get
        {
            float range = float.MaxValue;
            foreach (var m in Weapons) if (CanFire(m.Placement.Kind)) range = Mathf.Min(range,m.Definition.Range);
            return range == float.MaxValue ? 0 : range;
        }
    }
    private bool _resupplying;
    private bool _playerAttack;
    private Vector2 _supplyPoint;
    public bool Resupplying => _resupplying;
    private CollisionShape2D _collider = null!;
    private GameManager _game = null!;
    public WorldManager World => _game.World;
    private bool _tightRoute;
    private float _routeRetry, _progressClock = 2, _detourTime;
    private Vector2 _progressAnchor, _detour;
    private bool _adjustedArrival;
    private bool _partialRoute;
    public ShipVisual Visual { get; private set; } = null!;
    internal Vector2 Pivot { get; private set; }
    public float VisualTime => _game.Elapsed;
    internal void ShedPlate(ShipModule part,Plating skin)
    {
        var side=Plating.Direction(skin.Marks);
        _game.Combat.ShedPlates(ToGlobal(part.Offset+side*part.HitBox.Size*.4f),
            side.Rotated(Rotation),ModuleCatalog.ColorFor(Team),false);
    }
    public void Initialize(GameManager game, Team team, Blueprint blueprint, Vector2 position, int serial)
    {
        _game = game; Team = team; Design = blueprint.Copy(); BlueprintName = blueprint.DisplayName; Serial = serial;
        Position = position; Destination = position; _progressAnchor = position; Rotation = team == Team.Enemy ? Mathf.Pi : 0;
        Visual = new ShipVisual(); Visual.Initialize(game,this); AddChild(Visual);
        Pivot = Design.Pivot;
        _partsBySlot = new ShipModule?[Design.Modules.Count];
        foreach (var placement in blueprint.Modules)
        {
            int slot = Modules.Count;
            var module = new ShipModule(); module.Initialize(this, placement); Modules.Add(module);
            _partsBySlot[slot] = module;
        }
        _collider = new CollisionShape2D { Shape = new CircleShape2D() }; AddChild(_collider);
        Recalculate(); DesignRadius = Radius; InitialHp = Hp; Ammo = AmmoCapacity; Energy = EnergyCapacity; Shield = ShieldCapacity;
    }
    private void Recalculate()
    {
        PruneFrames();
        // Mounts only change when modules are added, detached or destroyed.
        Visual.RebuildMasks();
        Visual.RefreshHull();
        Weapons.Clear();
        Interceptors.Clear();
        Fabricators.Clear();
        _buildPower = WeaponRange = 0;
        foreach (var m in Modules)
        {
            if (m.Definition.Kind == ModuleKind.Interceptor && Mounted(m)) Interceptors.Add(m);
            if (m.Definition.Damage > 0 && Mounted(m))
            {
                Weapons.Add(m);
                WeaponRange = Mathf.Max(WeaponRange,m.Definition.Range);
            }
            if (m.Definition.BuildPower > 0 && Mounted(m))
            {
                Fabricators.Add(m);
                _buildPower += m.Definition.BuildPower;
            }
        }
        if (!HasWeapons) WeaponRange = 100;
        Stats = Blueprint.Calculate(Modules.Select(m => m.Definition));
        Radius = Modules.Select(m => m.Placement.RadiusFrom(Pivot)).DefaultIfEmpty(12).Max();
        ((CircleShape2D)_collider.Shape).Radius = Radius;
        AmmoCapacity = Modules.Count(m => m.Placement.Kind == ModuleKind.Ammo) * 120;
        EnergyCapacity = Modules.Count(m => m.Placement.Kind == ModuleKind.Battery) * 100;
        ShieldCapacity = EnergyCapacity > 0 ? Modules.Count(m => m.Placement.Kind == ModuleKind.Shield) * 180 : 0;
        Ammo = Mathf.Min(Ammo,AmmoCapacity); Energy = Mathf.Min(Energy,EnergyCapacity); Shield = Mathf.Min(Shield,ShieldCapacity);
        _route.Clear();
    }
    public void GiveOrder(OrderKind kind, Vector2 destination, ICombatTarget? target = null,bool append = false,bool playerAttack = false)
    {
        if (!Alive) return;
        if (append && (Order is not (OrderKind.Idle or OrderKind.Hold) || _game.Strategy.Busy(this)))
        {
            if (_orders.Count < 64) _orders.Enqueue(new ShipCommand(kind,destination,target,playerAttack));
            return;
        }
        StartOrder(kind,destination,target,playerAttack,!append);
    }
    internal void Patrol(Vector2[] route)
    {
        StartOrder(OrderKind.Patrol,route[0],null,false,true);
        _patrol = route;
        _patrol[0] = Destination;
    }
    // Moving between work sites must preserve waypoints queued after the job.
    internal void ApproachSite(Vector2 destination) => StartOrder(OrderKind.Move,destination,null,false,false);

    private void StartOrder(OrderKind kind,Vector2 destination,ICombatTarget? target,bool playerAttack,bool replace)
    {
        var resolved = _game.World.NavigablePosition(destination, Radius + 5);
        if (kind != OrderKind.Patrol && !playerAttack && replace && _orders.Count == 0 && kind == Order && resolved.DistanceTo(Destination) < 20 && ReferenceEquals(target,AttackTarget)) return;
        if (replace) _orders.Clear();
        _playerAttack = playerAttack;
        _routeRetry = 0;
        _resupplying = false;
        _arrivalFacing = null;
        _patrolIndex = 0;
        _patrol = kind == OrderKind.Patrol ? new[] { resolved,Position } : Array.Empty<Vector2>();
        _detourTime = 0; _progressClock = 2; _progressAnchor = Position;
        Order = kind; Destination = resolved; AttackTarget = target; AutoTarget = null; _route.Clear(); _routeGoal = new(-10000,-10000);
    }
    public void MoveInFormation(Vector2 destination,float facing)
    {
        GiveOrder(OrderKind.Move,destination);
        _arrivalFacing = facing;
    }
    public void ApplyReplica(MatchSnapshot.ShipState state,bool known=true)
    {
        _replicaPosition = new Vector2(state.X,state.Y); _replicaAngle = state.Angle;
        if (_game.ManualPause)
        {
            Position = _replicaPosition;
            Rotation = _replicaAngle;
            Velocity = Vector2.Zero;
        }
        Order = state.Order; Destination = new Vector2(state.DX,state.DY);
        _replicaRouteMarkers = state.Markers?.Select(m => new RouteMarker(new Vector2(m.X,m.Y),m.Attack,m.TargetRadius)).ToArray();
        _orders.Clear();
        for (int i = 0; i < state.Route.Length; i += 2)
            _orders.Enqueue(new ShipCommand(OrderKind.Move,new Vector2(state.Route[i],state.Route[i + 1])));
        bool changed = false;
        int heading = 0, scar = 0, flak = 0;
        for (int i = 0; i < Design.Modules.Count; i++)
        {
            var placement = Design.Modules[i];
            var part = _partsBySlot[i];
            bool existing = known && part!=null;
            int head = ModuleCatalog.Rotating(placement.Kind) ? heading++ : -1;
            float hp = state.Health[i];
            ushort marks=0;
            byte scorch=0;
            if (state.Scars is { } data && scar+3<data.Length && data[scar]==i)
            {
                marks=(ushort)(data[scar+1] | data[scar+2]<<8);
                scorch=data[scar+3];
                scar+=4;
            }
            if (hp <= 0)
            {
                var frame = (scorch & Plating.FrameFlag)!=0 ? (marks,scorch) : default;
                if ((_frames?[i] ?? default) != frame)
                {
                    Frames[i] = frame;
                    changed = true;
                }
                if (part != null) { Modules.Remove(part); _partsBySlot[i] = null; changed = true; }
                continue;
            }
            if (part == null)
            {
                part = new ShipModule(); part.Initialize(this,placement); Modules.Add(part); changed = true;
                _partsBySlot[i] = part;
            }
            if (head >= 0 && state.Headings != null && head < state.Headings.Length)
            {
                part.ReplicaAngle = state.Headings[head] * (Mathf.Tau / 256);
                if (_game.ManualPause) part.AimAngle = part.ReplicaAngle;
            }
            part.SetScorch(scorch);
            if (placement.Kind == ModuleKind.Flak)
            {
                part.Cooldown = 0;
                if (state.Flak is { } timers && flak+1<timers.Length && timers[flak]==i)
                {
                    part.Cooldown = timers[flak+1]*.01f;
                    flak+=2;
                }
            }
            part.ApplyReplica(hp,marks,existing);
        }
        if (changed) Recalculate();
        if (state.Shield < Shield) _lastShieldHit = _game.Elapsed;
        Ammo = state.Ammo; Energy = state.Energy; Shield = state.Shield;
        QueueRedraw();
    }
    public void InterpolateReplica(float delta)
    {
        if (_replicaPosition == Vector2.Zero) return;
        float weight = 1 - Mathf.Exp(-delta * 13);
        foreach (var part in Interceptors)
            part.AimAngle = Mathf.LerpAngle(part.AimAngle,part.ReplicaAngle,weight);
        foreach (var part in Weapons)
            part.AimAngle = Mathf.LerpAngle(part.AimAngle,part.ReplicaAngle,weight);
        var next = Position.Lerp(_replicaPosition,weight);
        if (delta > 0) Velocity = (next - Position) / delta;
        Position = next;
        Rotation = Mathf.LerpAngle(Rotation,_replicaAngle,weight);
    }
    public void CompleteOrder()
    {
        Order = OrderKind.Idle; AttackTarget = null; AutoTarget = null;
        _playerAttack = _resupplying = false;
        if (_orders.Count > 0 && !_game.Strategy.Busy(this) && _orders.TryDequeue(out var next))
            StartOrder(next.Kind,next.Destination,next.Target,next.PlayerAttack,false);
    }
    public void SetRepairDestination(Vector2 destination)
    {
        if (Destination.DistanceTo(destination) < 20) return;
        Destination = World.NavigablePosition(destination,Mathf.Max(Radius,DesignRadius) + 5); _route.Clear(); _routeRetry = 0;
    }
    public float RepairStep(float budget)
    {
        if (!NeedsRepair || budget <= 0 || _game.Elapsed - LastDamaged < 4) return 0;
        var part = Modules.FirstOrDefault(m => m.Hp < m.Definition.HitPoints - .01f);
        ModulePlacement? missing = null;
        if (part == null)
        {
            if (!World.IsClear(Position,DesignRadius + 2) || World.Nearby(Position,DesignRadius + World.MaxShipRadius + 5).Any(s => s != this && s.Position.DistanceTo(Position) < DesignRadius + s.Radius + 3)) return 0;
            missing = Design.Modules.FirstOrDefault(p => !Modules.Any(m => m.Placement.Cell == p.Cell) && Modules.Any(m => m.Placement.Touches(p)));
            if (missing == null) return 0;
        }
        var definition = part?.Definition ?? ModuleCatalog.Get(missing!.Kind);
        float restore = Mathf.Min(budget,definition.HitPoints - (part?.Hp ?? 0));
        double price = restore * definition.Cost * .5 / definition.HitPoints;
        if (!_game.Economy.Spend(Team,price)) return 0;
        if (part == null)
        {
            part = new ShipModule(); part.Initialize(this,missing!,0); Modules.Add(part);
            _partsBySlot[Design.Modules.IndexOf(missing!)] = part;
        }
        part.Repair(restore);
        if (missing != null) Recalculate();
        if (!NeedsRepair) foreach (var m in Modules) m.SetScorch(0);
        QueueRedraw();
        return restore;
    }
    public bool TryConsume(ModuleKind weapon)
    {
        int energy = ModuleCatalog.EnergyCost(weapon);
        if (energy > 0)
        {
            if (EnergyCapacity <= 0 || Energy < energy) return false;
            Energy -= energy; return true;
        }
        if (!ModuleCatalog.NeedsAmmo(weapon)) return true;
        float cost = ModuleCatalog.AmmoCost(weapon);
        if (AmmoCapacity <= 0 || Ammo < cost) return false;
        Ammo -= cost; return true;
    }
    public bool NeedsAmmo => Ammo < AmmoCapacity;
    internal void RefillAmmo(float amount) => Ammo = Mathf.Min(AmmoCapacity,Ammo + amount);
    private void TickSupply(float dt)
    {
        Energy = Mathf.Min(EnergyCapacity,Energy + EnergyCapacity / 100 * 16 * dt);
        if (Ammo < AmmoCapacity)
        {
            var at = Position;
            bool resupply = false;
            foreach (var b in World.Bases)
                if (b.Team==Team && b.Alive && b.Position.DistanceSquaredTo(at)<390*390) { resupply=true; break; }
            if (!resupply)
                foreach (var y in World.Yards)
                    if (y.Team==Team && y.ReadyForProduction && y.Position.DistanceSquaredTo(at)<230*230) { resupply=true; break; }
            if (resupply) Ammo = Mathf.Min(AmmoCapacity,Ammo + 18 * dt);
        }
        if (_game.Elapsed - LastDamaged > 4 && Shield < ShieldCapacity)
        {
            float restore = Mathf.Min(ShieldCapacity - Shield,Mathf.Min(ShieldCapacity / 180 * 24 * dt,Energy * 3));
            Shield += restore; Energy -= restore / 3;
        }
    }
    public override void _PhysicsProcess(double delta)
    {
        if (!Alive || _game.Finished) return;
        float dt = (float)delta;
        _routeRetry -= dt; _detourTime -= dt;
        if (!World.IsClear(Position,Radius + 1)) { Position = World.ResolvePenetration(Position,Radius + 4); Velocity = Vector2.Zero; _route.Clear(); _routeRetry = 0; }
        foreach (var defense in Interceptors) defense.Cooldown -= dt;
        TickSupply(dt);
        if (Order == OrderKind.Attack && AttackTarget is not { Alive: true })
        {
            if (_orders.Count > 0) CompleteOrder();
            else
            {
                var next = _game.Combat.FindFollowUp(this);
                if (next != null) GiveOrder(OrderKind.Attack,next.GlobalPosition,next);
                else CompleteOrder();
            }
        }
        if (AutoTarget is { Alive: false }) AutoTarget = null;
        Vector2 desired = Destination;
        bool moving = Order is OrderKind.Move or OrderKind.AttackMove or OrderKind.Attack or OrderKind.Repair or OrderKind.Patrol;
        var target = AttackTarget ?? AutoTarget;
        if (Order == OrderKind.Attack && target == null) { CompleteOrder(); moving = false; }
        bool pursuing = target != null && Order is OrderKind.Attack or OrderKind.AttackMove;
        // A player attack-move still follows its waypoint when there is nothing usable to fire.
        if (_playerAttack && Order == OrderKind.AttackMove && pursuing && EngagementRange <= 0) pursuing = false;
        if (pursuing)
        {
            desired = target!.GlobalPosition;
            float range = EngagementRange;
            bool needsSupply = !_playerAttack && (_resupplying ? Ammo < AmmoCapacity * .35f : range <= 0 && OutOfAmmo && AmmoCapacity > 0);
            Vector2? supply = needsSupply
                ? _game.World.Bases.Where(b => b.Team == Team && b.Alive).Select(b => (Vector2?)b.Position)
                    .Concat(_game.World.YardsFor(Team).Where(y => y.ReadyForProduction).Select(y => (Vector2?)y.Position))
                    .Concat(_game.World.RepairDocks.Where(d => d.Team == Team).Select(d => (Vector2?)d.Position))
                    .MinBy(p => p!.Value.DistanceSquaredTo(Position))
                : null;
            _resupplying = supply.HasValue;
            if (supply is { } station)
            {
                desired = _supplyPoint = station + (Position - station).Normalized() * 155;
                moving = Position.DistanceTo(desired) > 40;
            }
            else
            {
                // Without ammo a direct order still closes to a safe distance from the target.
                float clearance = range <= 0 && _playerAttack ? 85 : 24;
                float separation = Mathf.Max(Radius + target.Radius + clearance,range * .78f);
                moving = (range > 0 || _playerAttack) && GlobalPosition.DistanceSquaredTo(desired) > separation * separation;
                if (moving) desired += (Position - desired).Normalized() * separation;
            }
        }
        else _resupplying = false;
        Vector2 offset = desired - GlobalPosition;
        if (!pursuing && moving && offset.Length() < Mathf.Max(20,Radius * .4f))
        {
            moving = false;
            ReachDestination();
        }
        if (moving)
        {
            _progressClock -= dt;
            if (_progressClock <= 0)
            {
                if (Position.DistanceTo(_progressAnchor) < 14 && offset.Length() > 110)
                {
                    _detour = World.NavigablePosition(Position + offset.Normalized().Rotated(Serial % 2 == 0 ? 1.2f : -1.2f) * (Radius * 3 + 140),Radius + 20);
                    _detourTime = 2.5f; _route.Clear(); _routeRetry = 0;
                }
                _progressClock = 2; _progressAnchor = Position;
            }
            if (_detourTime > 0) { desired = _detour; offset = desired - Position; if (offset.Length() < 35) _detourTime = 0; }
        }
        bool traffic = moving && !Navigation.ClearTraffic(World,Position,Position + offset.Normalized() * Mathf.Min(350,offset.Length()),Radius,this);
        if (moving && (!Navigation.Clear(_game.World,GlobalPosition,desired,Radius + 14) || traffic))
        {
            if ((_route.Count == 0 || _routeGoal.DistanceTo(desired) > 100) && _routeRetry <= 0 && World.TryScheduleRoute())
            {
                _routeRetry = .7f; _routeGoal = desired; _route.Clear();
                var endpoint = World.NavigablePosition(desired,Radius + 14);
                _adjustedArrival = false;
                if (!Navigation.ClearTraffic(World,endpoint,endpoint,Radius + 8,this))
                {
                    var occupied = World.Ships.Where(s => s != this && s.Order is OrderKind.Idle or OrderKind.Hold).Select(s => (s.Position,s.Radius)).ToList();
                    endpoint = World.FleetSlot(endpoint,Radius + 10,occupied); _adjustedArrival = true;
                }
                _route.AddRange(Navigation.Route(_game.World,GlobalPosition,endpoint,Radius + 8,this,Navigation.SearchBudget,out _tightRoute));
                _partialRoute = _route.Count > 0 && _route[^1] != endpoint;
            }
            while (_route.Count > 1 && (GlobalPosition.DistanceTo(_route[0]) < (_tightRoute ? 4 : 40) || Navigation.Clear(_game.World,GlobalPosition,_route[1],Radius + 10) && Navigation.ClearTraffic(World,Position,_route[1],Radius,this))) _route.RemoveAt(0);
            if (_route.Count > 0)
            {
                offset = _route[0] - GlobalPosition;
                if (_route.Count == 1 && offset.Length() < 35 &&
                    (_partialRoute || _adjustedArrival && Order is (OrderKind.Move or OrderKind.AttackMove or OrderKind.Patrol)))
                {
                    if (!_partialRoute) ReachDestination();
                    _route.Clear();
                    moving = false;
                }
            }
            else
            {
                moving = false;
                // A surrounded destination can become unreachable as other ships park.
                // Complete a blocked move near its destination only after a failed search,
                // never while waiting for the frame's search allowance.
                if (_routeRetry > .55f && traffic && !pursuing && _detourTime <= 0 &&
                    Order is (OrderKind.Move or OrderKind.AttackMove) && offset.Length() < Radius * 6 &&
                    Navigation.Clear(World,Position,desired,Radius + 3))
                    ReachDestination();
            }
        }
        else _route.Clear();
        Vector2 avoid = Vector2.Zero;
        if (moving && Stats.Speed > 0)
        {
            var currentPosition = GlobalPosition;
            foreach (var other in _game.World.Nearby(currentPosition, Radius + World.MaxShipRadius + 100))
            {
                if (other == this || !other.Alive) continue;
                var diff = currentPosition - other.GlobalPosition;
                float clearance = Radius + other.Radius + 55;
                if (diff.LengthSquared() < clearance * clearance)
                {
                    var normal = diff.LengthSquared() < 1 ? Vector2.Right.Rotated(Serial) : diff.Normalized();
                    avoid += normal * (1 - diff.Length() / clearance) * 2.2f;
                    var forward = offset.Normalized();
                    if (other.Velocity.Dot(forward) < 0 && diff.Dot(forward) < 0 && diff.Length() < Radius + other.Radius + 50)
                        avoid += forward.Orthogonal() * .45f;
                }
            }
            foreach (var station in _game.World.Bases)
            {
                if (!station.Alive) continue;
                var diff = currentPosition - station.GlobalPosition;
                float clearance = Radius + station.Radius + 65;
                if (diff.LengthSquared() < clearance * clearance)
                    avoid += diff.Normalized() * (1 - diff.Length() / clearance) * 2.5f;
            }
            foreach (var rock in _game.World.Asteroids)
            {
                var diff = currentPosition - rock.Center; float clearance = Radius + rock.Radius + 45;
                if (diff.LengthSquared() < clearance * clearance) avoid += diff.Normalized() * (1 - diff.Length() / clearance) * 2;
            }
        }
        var direction = (offset.Normalized() + avoid).Normalized();
        float distance = offset.Length();
        float topSpeed = Stats.Speed > 0 ? Stats.Speed : Order == OrderKind.Repair ? 40 : 0;
        float stopDistance = _tightRoute && _route.Count > 1 ? 1 : 12;
        float desiredSpeed = moving ? Mathf.Min(topSpeed, Mathf.Sqrt(2 * Math.Max(Stats.Acceleration, 25) * Mathf.Max(0,distance - stopDistance))) : 0;
        var wantedVelocity = direction * desiredSpeed;
        float acceleration = moving ? Mathf.Max(Stats.Acceleration,Order == OrderKind.Repair ? 25 : 0) : Mathf.Max(65, Stats.Acceleration * 1.6f);
        var velocity = Velocity.MoveToward(wantedVelocity, acceleration * dt);
        var start=Position;
        // Braking and a swept terrain check prevent corner cutting at high inertia/time scales.
        if (velocity != Vector2.Zero && !Navigation.Clear(World,start,start + velocity * dt,Radius + 3))
        {
            velocity = direction * Mathf.Min(desiredSpeed,45);
            if (!Navigation.Clear(World,start,start + velocity * dt,Radius + 3)) { velocity = Vector2.Zero; _route.Clear(); _routeRetry = 0; }
        }
        Velocity=velocity;
        var face = !moving && _arrivalFacing is { } facing ? Vector2.Right.Rotated(facing) * 10
            : target != null && Order != OrderKind.Move && !_resupplying ? target.GlobalPosition - GlobalPosition : velocity;
        if (face.LengthSquared() > 25)
        {
            float rotation=Rotation, limit=dt*TurnRate();
            float turn = Mathf.Clamp(Mathf.AngleDifference(rotation, face.Angle()), -limit,limit);
            if (turn!=0) Rotation=rotation+turn;
        }
        if (velocity != Vector2.Zero) MoveAndSlide();
        var current = Position;
        var resolved = World.ResolvePenetration(current,Radius);
        if (resolved != current) Position = resolved;
    }
    private void ReachDestination()
    {
        if (Order == OrderKind.Repair) return;
        if (Order == OrderKind.Patrol && _orders.Count == 0 && _patrol.Length > 1)
        {
            _patrolIndex = (_patrolIndex+1)%_patrol.Length;
            Destination = _patrol[_patrolIndex];
            _progressAnchor = Position; _progressClock = 2;
            _route.Clear(); _routeRetry = 0; _detourTime = 0;
            return;
        }
        CompleteOrder();
    }
    private float TurnRate() => Mathf.Clamp(3.6f - Stats.Mass / 330, .7f, 3.3f);
    public Vector2 AimPoint(Vector2 origin)
    {
        var local = ToLocal(origin);
        float nearest = float.MaxValue;
        var point = Vector2.Zero;
        foreach (var m in Modules)
        {
            float distance = m.Offset.DistanceSquaredTo(local);
            if (distance >= nearest) continue;
            nearest = distance;
            point = m.Offset;
        }
        return ToGlobal(point);
    }
    public Vector2 ReceiveHit(float damage,Vector2 origin,Vector2 aim) => ReceiveHit(damage,origin,aim,ModuleKind.Turret);
    internal Vector2 ReceiveHit(float damage,Vector2 origin,Vector2 aim,ModuleKind kind) =>
        ReceiveHit(damage,origin,aim,kind,out _);
    internal Vector2 ReceiveHit(float damage,Vector2 origin,Vector2 aim,ModuleKind kind,out ImpactType surfaceType)
    {
        surfaceType = ImpactType.Hull;
        bool pulse = kind is ModuleKind.Blaster or ModuleKind.TwinBlaster;
        if (!Alive || Modules.Count == 0) return aim;
        LastDamaged = _game.Elapsed;
        if (Shield > 0 && ModuleCatalog.Family(kind) == WeaponFamily.Energy)
        {
            _lastShieldHit = _game.Elapsed;
            float multiplier = pulse ? 1.6f : 1;
            float absorbed = Mathf.Min(Shield,damage * multiplier); Shield -= absorbed; damage -= absorbed / multiplier;
            var surface = GlobalPosition + (origin - GlobalPosition).Normalized() * ShieldRadius;
            _game.Combat.AddBurst(surface,VisualStyle.Cyan,18);
            if (damage <= 0) { surfaceType=ImpactType.Shield; return surface; }
        }
        int depth = kind switch { ModuleKind.Cannon => 2, ModuleKind.Artillery => 4, ModuleKind.Railgun => 6, _ => 1 };
        var start = ToLocal(origin); var end = ToLocal(aim);
        if (depth > 1) end += (end - start).Normalized() * (Radius * 2);
        // Keep only the nearest distinct modules. A large plate counts once.
        Span<int> indices = stackalloc int[6];
        Span<float> entries = stackalloc float[6];
        int count = 0;
        for (int i=0;i<Modules.Count;i++)
        {
            if (!SegmentRect(start,end,Modules[i].HitBox,out float t)) continue;
            int at = 0;
            while (at < count && entries[at] < t - .00001f) at++;
            if (at >= depth || at < count && Mathf.Abs(entries[at] - t) < .00001f) continue;
            count = Math.Min(depth,count+1);
            for (int j=count-1;j>at;j--) { indices[j]=indices[j-1]; entries[j]=entries[j-1]; }
            indices[at]=i; entries[at]=t;
        }
        if (count == 0)
        {
            indices[0] = Modules.IndexOf(Modules.MinBy(m => m.GlobalPosition.DistanceSquaredTo(aim))!);
            end = Modules[indices[0]].Offset;
            SegmentRect(start,end,Modules[indices[0]].HitBox,out entries[0]);
            count=1;
        }
        // Destruction can detach other modules synchronously.
        var first = Modules[indices[0]];
        if (ModuleCatalog.IsArmor(first.Definition.Kind)) surfaceType=ImpactType.Armor;
        if (count == 1)
        {
            var entry = start.Lerp(end,entries[0]);
            var hit = ToGlobal(entry);
            // Stain neighbours before a lethal hit can detach them or create a wreck.
            if (kind == ModuleKind.Missile && damage > 0)
            {
                foreach (var neighbour in Modules)
                {
                    if (neighbour == first || !neighbour.Placement.Touches(first.Placement)) continue;
                    neighbour.SetScorch((byte)(16 + Plating.Sector(entry-neighbour.Offset)));
                }
            }
            first.Damage(pulse && ModuleCatalog.IsArmor(first.Definition.Kind) ? damage * .55f : damage,entry-first.Offset);
            return hit;
        }
        var path = _pierced ??= new ShipModule[6];
        for (int i=0;i<count;i++) path[i] = Modules[indices[i]];
        var last = aim;
        for (int i=0;i<count && Alive;i++)
        {
            var part = path[i];
            if (!Modules.Contains(part)) continue;
            var entry = start.Lerp(end,entries[i]);
            last = ToGlobal(entry);
            part.Damage(damage,entry-part.Offset);
            damage *= kind == ModuleKind.Railgun ? .82f : .68f;
        }
        Array.Clear(path,0,count);
        return last;
    }
    private ShipModule[]? _pierced;
    public static bool SegmentRect(Vector2 from, Vector2 to, Rect2 rect, out float t)
    {
        float lo = 0, hi = 1; var d = to - from;
        for (int axis = 0; axis < 2; axis++)
        {
            float p = axis == 0 ? from.X : from.Y, v = axis == 0 ? d.X : d.Y;
            float min = axis == 0 ? rect.Position.X : rect.Position.Y;
            float max = axis == 0 ? rect.End.X : rect.End.Y;
            if (Mathf.Abs(v) < .0001f) { if (p < min || p > max) { t = 0; return false; } continue; }
            float a = (min - p) / v, b = (max - p) / v;
            if (a > b) (a,b) = (b,a);
            lo = Mathf.Max(lo, a); hi = Mathf.Min(hi, b);
            if (lo > hi) { t = 0; return false; }
        }
        t = lo; return true;
    }
    internal void OnModuleDestroyed(ShipModule module,Vector2 entry)
    {
        RemoveModule(module,entry);
        var hulls = Modules.Where(m => ModuleCatalog.IsHull(m.Placement.Kind)).Select(m => m.Placement.Cell).ToArray();
        if (hulls.Length == 0) { DestroyShip(); return; }
        if (_game.Rules.Strategic)
        {
            var cockpit = Modules.FirstOrDefault(m => m.Placement.Kind == ModuleKind.Cockpit);
            if (cockpit == null) { DestroyShip(); return; }
            var network = Blueprint.ConnectedTo(new[] { cockpit.Placement.Cell },Modules.SelectMany(m => m.Placement.Cells()));
            foreach (var part in Modules.Where(m => !network.Contains(m.Placement.Cell)).ToArray()) RemoveModule(part);
            if (!Modules.Any(m => m.Placement.Kind == ModuleKind.Battery) ||
                !Modules.Any(m => ModuleCatalog.IsHull(m.Placement.Kind) && m.Placement.Touches(cockpit.Placement)))
            { DestroyShip(); return; }
        }
        else
        {
            var connected = Blueprint.ConnectedTo(hulls,Modules.SelectMany(m => m.Placement.Cells()));
            foreach (var detached in Modules.Where(m => !connected.Contains(m.Placement.Cell)).ToArray()) RemoveModule(detached);
        }
        Recalculate();
    }
    private void RemoveModule(ShipModule module,Vector2? impact=null)
    {
        _game.Combat.AddDebris(module.GlobalPosition, ModuleCatalog.ColorFor(Team), 5);
        _game.Combat.AddBurst(module.GlobalPosition,ModuleCatalog.ColorFor(Team),24);
        int slot = Array.IndexOf(_partsBySlot,module);
        if (slot >= 0)
        {
            if (impact is Vector2 entry)
                Frames[slot]=(module.Skin.Marks,(byte)(Plating.FrameFlag|Plating.Sector(entry)));
            _partsBySlot[slot] = null;
        }
        Modules.Remove(module);
    }
    internal void EraseFromSandbox()
    {
        if (!Alive || _game.Sandbox == null) return;
        Alive = false;
        _game.World.RemoveShip(this,loss:false);
        Hide();
        QueueFree();
    }
    public void DestroyShip()
    {
        if (!Alive) return;
        Alive = false;
        if (_game.Rules.Strategic)
        {
            PruneFrames();
            Visual.RebuildMasks();
            _game.Strategy.AddWreck(this);
        }
        _game.Combat.AddDebris(GlobalPosition, ModuleCatalog.ColorFor(Team), 16);
        _game.Combat.AddBurst(GlobalPosition,ModuleCatalog.ColorFor(Team),Radius * 2);
        EmitSignal(SignalName.Destroyed, (int)Team); _game.World.RemoveShip(this); Hide(); QueueFree();
    }
    public override void _Draw()
    {
        if (ShieldCapacity > 0 && Shield > .1f)
        {
            float hit = _game.Elapsed - _lastShieldHit < .35f ? 1 : 0;
            bool far = _game.Camera.Zoom.X<.25f;
            if (!far || hit>0) DrawCircle(Vector2.Zero,ShieldRadius,new Color(VisualStyle.Cyan,.025f + hit * .06f));
            DrawArc(Vector2.Zero,ShieldRadius,0,Mathf.Tau,far ? 20 : 60,new Color(VisualStyle.Cyan,.16f + .25f * Shield / ShieldCapacity + hit * .3f),1.4f,true);
        }
        bool low = AmmoCapacity > 0 && Ammo <= AmmoCapacity * .2f || AmmoCapacity == 0 && OutOfAmmo;
        if (low && Team == _game.LocalTeam)
        {
            float scale = 1 / _game.Camera.Zoom.X;
            DrawSetTransform(Vector2.Zero,-Rotation);
            var marker = new Vector2(0, -Radius - 14 * scale);
            var warning = OutOfAmmo ? new Color("ff6953") : new Color("ffcd35");
            DrawCircle(marker,8 * scale,VisualStyle.Navy);
            for (int i = -1; i <= 1; i++)
            {
                var cartridge = marker + new Vector2(3.5f*i,-4)*scale;
                DrawRect(new Rect2(cartridge-Vector2.Right*scale,new Vector2(2,7)*scale),warning);
                DrawRect(new Rect2(cartridge+new Vector2(-1,8)*scale,new Vector2(2,1)*scale),warning);
            }
            DrawSetTransform(Vector2.Zero);
        }
        if (!Selected) return;
        var color = ModuleCatalog.ColorFor(Team);
        DrawArc(Vector2.Zero, Radius + 8, 0, Mathf.Tau, 44, new Color(color, .55f), 1.4f, true);
        // Counter-rotate the status bar so it remains horizontal.
        DrawSetTransform(Vector2.Zero, -Rotation);
        var p = new Vector2(-Radius, Radius + 16);
        DrawRect(new Rect2(p, new Vector2(Radius * 2, 4)), new Color("dbe3ef"));
        DrawRect(new Rect2(p, new Vector2(Radius * 2 * Hp / Math.Max(1, InitialHp), 4)), color);
        p.Y += 6;
        if (AmmoCapacity > 0)
        {
            float height = Mathf.Clamp(4 / _game.Camera.Zoom.X,5,11);
            DrawRect(new Rect2(p,new Vector2(Radius * 2,height)).Grow(1),VisualStyle.Navy);
            DrawRect(new Rect2(p,new Vector2(Radius * 2,height)),low ? new Color("ac382b") : new Color("594a26"));
            if (Ammo > 0)
                DrawRect(new Rect2(p, new Vector2(Radius * 2 * Ammo / AmmoCapacity,height)), new Color("ffda49"));
            p.Y += height + 2;
        }
        if (ShieldCapacity > 0) DrawRect(new Rect2(p,new Vector2(Radius * 2 * Shield / ShieldCapacity,2)),VisualStyle.Cyan);
        DrawSetTransform(Vector2.Zero);
    }
}
