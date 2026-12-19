using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SpaceFleet;

internal enum ImpactType { Hull, Armor, Shield, Intercept }

public partial class CombatSystem : Node2D
{
    private struct Beam
    {
        public Vector2 A, B;
        public Color Color;
        public float Life, Duration;
        public ModuleKind Kind;
        public ImpactType Impact;
        public readonly bool Instant => Kind is ModuleKind.Railgun or ModuleKind.Laser or ModuleKind.Interceptor;
    }
    private struct Debris { public Vector2 Position, Velocity; public Color Color; public float Life, Angle, PlateSize; }
    private struct Burst { public Vector2 At; public Color Color; public float Size,Life,Duration,Phase; }
    private sealed class Trail
    {
        private readonly Vector2[] _samples = new Vector2[12];
        private int _head, _count;
        public void Sample(Vector2 at)
        {
            if (_count > 0 && _samples[_head].DistanceSquaredTo(at) < 49) return;
            _head = (_head + 1) % _samples.Length;
            _samples[_head] = at;
            _count = Math.Min(_samples.Length,_count + 1);
        }
        public void Draw(CanvasItem canvas,Vector2 at,Color color)
        {
            for (int i = 0; i < _count; i++)
            {
                var previous = _samples[(_head - i + _samples.Length) % _samples.Length];
                float fade = 1 - i / (float)_samples.Length;
                canvas.DrawLine(at,previous,new Color(color,.46f * fade),1 + fade * 3,true);
                at = previous;
            }
        }
    }
    private readonly Dictionary<int,Trail> _trails = new();
    private readonly List<Beam> _beams = new();
    private const int BeamLimit=512;
    private int _replacement;
    private readonly List<Debris> _debris = new();
    private readonly List<Burst> _bursts = new();
    private readonly RandomNumberGenerator _rng = new() { Seed = 404 };
    private GameManager _game = null!;
    private float _targetClock;
    private readonly List<ShipController> _actors = new();
    private int _missileId;
    private float _shotTime = -1;
    private sealed class ReplicaMissile
    {
        public Vector2 Position, Latest, Velocity;
        public Team Team;
        public float SampleAge;
    }
    private readonly Dictionary<int,ReplicaMissile> _replicaMissiles = new();
    public MatchSnapshot.ShotState[] ReplicaShots(Team viewer) => Missiles.Where(m => _game.World.CanSee(viewer,m.Position))
        .Select(m => new MatchSnapshot.ShotState(m.Position.X,m.Position.Y,m.Velocity.X,m.Velocity.Y,m.Team,true,m.Id)).ToArray();

    public void ApplyReplica(MatchSnapshot.ShotState[] shots,float time)
    {
        if (time <= _shotTime) return;
        _shotTime = time;
        var seen = new HashSet<int>();
        foreach (var shot in shots)
        {
            if (!shot.Missile) continue;
            seen.Add(shot.Id);
            var at = new Vector2(shot.X,shot.Y);
            if (!_replicaMissiles.TryGetValue(shot.Id,out var missile))
            {
                _replicaMissiles[shot.Id] = missile = new ReplicaMissile { Position = at,Team = shot.Team };
                _game.Audio.Play(SoundCue.Missile,at);
            }
            missile.Latest = at;
            if (_game.ManualPause) missile.Position = at;
            missile.Velocity = new Vector2(shot.DX,shot.DY);
            missile.SampleAge = 0;
        }
        foreach (int id in _replicaMissiles.Keys.Where(id => !seen.Contains(id)).ToArray())
        {
            _replicaMissiles.Remove(id);
            _trails.Remove(id);
        }
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_game.Network.IsClient) return;
        float dt = (float)delta;
        float horizon = .25f * (float)Engine.TimeScale;
        float smoothing = 1 - Mathf.Exp(-GameManager.RealDelta(delta) * 16);
        foreach (var missile in _replicaMissiles.Values)
        {
            float previous = missile.SampleAge;
            missile.SampleAge += dt;
            missile.Position += missile.Velocity * (Mathf.Min(horizon,missile.SampleAge) - Mathf.Min(horizon,previous));
            var predicted = missile.Latest + missile.Velocity * Mathf.Min(horizon,missile.SampleAge);
            missile.Position = missile.Position.Lerp(predicted,smoothing);
        }
        TickEffects(dt);
    }

    private void TickEffects(float dt)
    {
        foreach (ref var beam in CollectionsMarshal.AsSpan(_beams))
        {
            beam.Life -= dt;
            if (beam.Life <= 0 && !beam.Instant) ShowImpact(beam);
        }
        _beams.RemoveAll(b => b.Life <= 0);
        float drag = Mathf.Exp(-dt * 2.2f);
        foreach (ref var piece in CollectionsMarshal.AsSpan(_debris))
        {
            piece.Life -= dt; piece.Position += piece.Velocity * dt;
            piece.Velocity *= drag; piece.Angle += dt * 5;
        }
        _debris.RemoveAll(d => d.Life <= 0);
        foreach (ref var burst in CollectionsMarshal.AsSpan(_bursts)) burst.Life -= dt;
        _bursts.RemoveAll(b => b.Life <= 0);
        QueueRedraw();
    }
    public int ShotsFired { get; private set; }
    public int ReplicaBeamsReceived { get; private set; }
    public Vector2? FirstReplicaMissilePosition => _replicaMissiles.Count == 0 ? null : _replicaMissiles.Values.First().Position;
    public List<MissileProjectile> Missiles { get; } = new();
    internal void ClearSandboxEffects()
    {
        Missiles.Clear();
        _trails.Clear();
        _debris.Clear();
        _beams.Clear();
        _bursts.Clear();
        QueueRedraw();
    }
    public int MissilesLaunched { get; private set; }
    public int MissilesIntercepted { get; private set; }
    public void Initialize(GameManager game)
    {
        _game = game; ZIndex = 10; ProcessPhysicsPriority = 10;
        TextureFilter=TextureFilterEnum.Nearest;
        BattleArt.Prepare();
    }

    private float _lastCooling;
    internal void RefreshDamage(float time)
    {
        if (_game.Network.Dedicated || time-_lastCooling<.2f) return;
        // Include the last cold frame, even when a snapshot skips over the deadline.
        foreach (var s in _game.World.Bases)
            if (s.Skin.WasHot(_lastCooling)) s.QueueRedraw();
        foreach (var s in _game.Strategy.Installations)
            if (s.Skin.WasHot(_lastCooling))
            {
                s.QueueRedraw();
                s.Yard?.QueueRedraw();
                s.Dock?.QueueRedraw();
            }
        _lastCooling=time;
    }

    private void DrawVents(Rect2 visible)
    {
        foreach (var s in _game.World.Bases)
            if (s.Skin.Hot && s.Alive && s.Visible && visible.HasPoint(s.Position))
                BattleArt.Vent(this,s.Skin,s.Position,Vector2.One*s.Radius*.74f,2.1f);
        foreach (var s in _game.Strategy.Installations)
            if (s.Skin.Hot && s.Alive && s.Visible && visible.HasPoint(s.Position))
                BattleArt.Vent(this,s.Skin,s.Position,Vector2.One*s.ImpactRadius*.93f,1.55f,s.Yard!=null);
    }
    public ICombatTarget? FindTarget(Team team, Vector2 position, float range)
    {
        ICombatTarget? result = null; float best = range * range;
        foreach (var ship in _game.World.Nearby(position, range + 130))
        {
            if (!ship.Alive || _game.Rules.Allied(ship.Team,team)) continue;
            float dist = position.DistanceSquaredTo(ship.GlobalPosition);
            if (dist < best) { best = dist; result = ship; }
        }
        foreach (var station in _game.World.Bases)
        {
            if (_game.Rules.Allied(station.Team,team) || !station.Alive) continue;
            float dist = position.DistanceSquaredTo(station.GlobalPosition);
            if (dist < best) { best = dist; result = station; }
        }
        foreach (var station in _game.Strategy.Installations)
        {
            if (!station.Alive || _game.Rules.Allied(station.Team,team)) continue;
            float distance = position.DistanceSquaredTo(station.Position);
            if (distance < best) { best = distance; result = station; }
        }
        return result;
    }
    public ICombatTarget? FindFollowUp(ShipController ship)
    {
        float range = Mathf.Max(800,ship.WeaponRange * 1.5f);
        var world = _game.World;
        return world.Nearby(ship.Position,range).Cast<ICombatTarget>().Concat(world.Bases).Concat(_game.Strategy.Installations)
            .Where(target => target.Alive && !_game.Rules.Allied(target.Team,ship.Team) &&
                target.GlobalPosition.DistanceSquaredTo(ship.Position) <= range * range && world.CanSee(ship.Team,target.GlobalPosition))
            .MinBy(target =>
            {
                int focused = world.Nearby(target.GlobalPosition,range).Count(other => other.Team == ship.Team && other.AttackTarget == target);
                return target.GlobalPosition.DistanceTo(ship.Position) + focused * 155;
            });
    }
    public override void _PhysicsProcess(double delta)
    {
        if (_game == null || _game.Finished) return;
        float dt = (float)delta; _targetClock -= dt;
        bool retarget = _targetClock <= 0;
        if (retarget) _targetClock = .23f;
        _actors.Clear();
        _actors.AddRange(_game.World.Ships);
        foreach (var ship in _actors)
        {
            if (!ship.Alive) continue;
            if (retarget) ship.AutoTarget = FindTarget(ship.Team, ship.GlobalPosition, ship.Order == OrderKind.AttackMove ? 610 : ship.WeaponRange + 80);
            var target = ship.AttackTarget is { Alive: true } ? ship.AttackTarget : ship.AutoTarget;
            var position = target is { Alive:true } ? target.GlobalPosition : Vector2.Zero;
            var transform = ship.GlobalTransform;
            foreach (var module in ship.Weapons)
            {
                var def = module.Definition; module.Cooldown -= dt;
                if (ship.Resupplying && ModuleCatalog.NeedsAmmo(def.Kind)) continue;
                if (def.Kind == ModuleKind.Flak && module.Cooldown <= 0 && Intercept(ship,module)) continue;
                if (def.Damage <= 0 || target is not { Alive: true }) continue;
                bool rotates = ModuleCatalog.Rotating(def.Kind);
                if (!rotates && module.Cooldown > 0) continue;
                var origin = transform * module.Offset;
                if (origin.DistanceSquaredTo(position) > (def.Range + target.Radius) * (def.Range + target.Radius)) continue;
                // During reload a turret only needs the bearing, not a full search over the target hull.
                var aim = module.Cooldown > 0 ? position : target.AimPoint(origin);
                var offset = aim - origin;
                if (offset.LengthSquared() > def.Range * def.Range) continue;
                float desired = offset.Angle() - ship.Rotation;
                if (rotates)
                {
                    module.AimAngle += Mathf.Clamp(Mathf.AngleDifference(module.AimAngle, desired), -dt * 6, dt * 6);
                    if (Mathf.Abs(Mathf.AngleDifference(module.AimAngle, desired)) > .12f) continue;
                }
                else if (Mathf.Abs(Mathf.AngleDifference(module.Placement.Rotation * Mathf.Pi / 2, desired)) > Mathf.DegToRad(def.ArcDegrees / 2)) continue;
                if (module.Cooldown > 0) continue;
                if (!Navigation.Clear(_game.World,origin,aim,0) || !ship.TryConsume(def.Kind)) continue;
                module.Cooldown = def.Reload / ship.Stats.ReloadBonus;
                module.LastFired = _game.Elapsed;
                if (def.Kind == ModuleKind.Missile) LaunchMissile(origin,target,def.Damage,ship.Team);
                else Fire(origin,target,aim,def.Damage,ship.Team,def.Kind,MuzzleLength(def.Kind));
            }
        }
        foreach (var station in _game.World.Bases) station.TickDefense(dt);
        TickMissiles(dt);
        TickEffects(dt);
    }
    private static float MuzzleLength(ModuleKind kind) => kind switch
    {
        ModuleKind.Artillery or ModuleKind.Railgun => 23,
        ModuleKind.Cannon or ModuleKind.TwinBlaster => 16,
        _ => 10
    };
    public void Fire(Vector2 from, ICombatTarget target, Vector2 aim, float damage, Team team, bool laser) =>
        Fire(from,target,aim,damage,team,laser ? ModuleKind.Laser : ModuleKind.Turret);
    internal void Fire(Vector2 from,ICombatTarget target,Vector2 aim,float damage,Team team,ModuleKind kind,float muzzle=0)
    {
        if (!target.Alive) return;
        Vector2 hit = aim;
        bool hitRock = TryAsteroidHit(from,aim,out hit);
        var impact = hitRock ? ImpactType.Intercept : ImpactType.Hull;
        bool pulse = kind is ModuleKind.Blaster or ModuleKind.TwinBlaster;
        float multiplier = pulse ? 1.6f : 1;
        if (!hitRock && ModuleCatalog.Family(kind) == WeaponFamily.Energy)
        {
            damage = InterceptShield(team,target,from,ref hit,damage * multiplier) / multiplier;
            if (damage<=0) impact=ImpactType.Shield;
        }
        if (!hitRock && ModuleCatalog.Family(kind) == WeaponFamily.Kinetic)
        {
            var contact = aim.MoveToward(from,Mathf.Min(65,aim.DistanceTo(from) * .4f));
            if (PointDefense(target.Team,contact)) { hit = contact; damage = 0; impact=ImpactType.Intercept; }
        }
        if (!hitRock && damage > 0)
        {
            ReportContact(target,team);
            hit = target is ShipController ship ? ship.ReceiveHit(damage,from,aim,kind,out impact) : target.ReceiveHit(damage,from,aim);
        }
        ShotsFired++;
        // The muzzle offset is visual only. Keep the original trace and damage timing.
        var start=from.MoveToward(hit,Mathf.Min(muzzle,from.DistanceTo(hit)*.5f));
        if (kind==ModuleKind.TwinBlaster)
        {
            var side = (hit - from).Normalized().Orthogonal()*5;
            AddBeam(start+side,hit+side,team,kind,impact);
            AddBeam(start-side,hit-side,team,kind,impact);
        }
        else AddBeam(start,hit,team,kind,impact);
    }
    private void AddBeam(Vector2 from,Vector2 to,Team team,ModuleKind kind,ImpactType impact)
    {
        ShowBeam(from,to,team,kind,impact);
        _game.Network.Shot(from,to,team,kind,impact);
    }

    internal void ShowBeam(Vector2 from,Vector2 to,Team team,ModuleKind kind,ImpactType impact=ImpactType.Hull)
    {
        if (_game.Network.IsClient)
        {
            ReplicaBeamsReceived++;
            if (ModuleCatalog.Rotating(kind) && _game.Camera.Zoom.X>=.7f && _game.Settings.EffectsQuality>0)
                RecoilReplica(from,to,team,kind);
        }
        float life=kind switch
        {
            ModuleKind.Cannon=>.19f, ModuleKind.Artillery or ModuleKind.Railgun=>.32f,
            ModuleKind.Laser=>.22f, ModuleKind.Blaster or ModuleKind.TwinBlaster=>.15f,
            ModuleKind.Flak=>.08f, _=>.12f
        };
        var color = kind==ModuleKind.Interceptor ? new Color("58f7ae") : ModuleCatalog.ColorFor(team);
        var beam = new Beam { A=from, B=to, Color=color, Kind=kind, Impact=impact, Life=life, Duration=life };
        _game.Audio.Play(beam.Instant ? SoundCue.Laser : SoundCue.Turret,from);
        if (_game.Network.Dedicated) return;
        if (_beams.Count<BeamLimit) _beams.Add(beam);
        else
        {
            _beams[_replacement]=beam;
            _replacement=(_replacement+1)%BeamLimit;
        }
        if (beam.Instant) ShowImpact(beam);
        QueueRedraw();
    }
    // Shot events carry world coordinates. Recoil is cosmetic, never set the replica's weapon timer.
    private void RecoilReplica(Vector2 from,Vector2 to,Team team,ModuleKind kind)
    {
        var mount=from+(from-to).Normalized()*MuzzleLength(kind);
        float best=24*24;
        ShipModule? nearest=null;
        foreach (var ship in _game.World.Nearby(mount,_game.World.MaxShipRadius+24))
        {
            if (ship.Team!=team || !ship.Visible) continue;
            foreach (var part in ship.Weapons)
            {
                if (part.Definition.Kind!=kind) continue;
                float d=part.GlobalPosition.DistanceSquaredTo(mount);
                if (d>=best) continue;
                nearest=part; best=d;
            }
        }
        if (nearest!=null) nearest.LastFired=_game.Elapsed;
    }
    private static readonly Color ArmorSpark=new("b5ddff");
    private void ShowImpact(in Beam beam)
    {
        // Shield interception already emits its ripple at the actual contact point.
        if (beam.Impact==ImpactType.Shield) return;
        bool armor=beam.Impact==ImpactType.Armor;
        var color=armor ? ArmorSpark : VisualStyle.Amber;
        ShowBurst(beam.B,color,beam.Impact==ImpactType.Intercept ? 9 : beam.Kind==ModuleKind.Artillery ? 28 : beam.Instant ? 20 : 14);
        AddDebris(beam.B,armor ? ArmorSpark : beam.Instant ? color : beam.Color,beam.Instant ? 3 : 2);
    }
    private void ReportContact(ICombatTarget target,Team attacker)
    {
        if (target is Installation { Meter:not null } || _game.Rules.Allied(target.Team,attacker)) return;
        var at = target.GlobalPosition;
        _game.Network.Alert(target.Team,TacticalEvent.Battle,at,"Стычка с противником");
        _game.Network.Alert(attacker,TacticalEvent.Battle,at,"Стычка с противником");
    }
    public MissileProjectile LaunchMissile(Vector2 from,ICombatTarget target,float damage,Team team)
    {
        var missile = new MissileProjectile { Id = ++_missileId,Position = from,Velocity = (target.GlobalPosition - from).Normalized() * 300,Target = target,Damage = damage,Team = team };
        Missiles.Add(missile); MissilesLaunched++; ShotsFired++;
        _game.Audio.Play(SoundCue.Missile,from); return missile;
    }
    private bool Intercept(ShipController ship,ShipModule module)
    {
        if (Missiles.Count == 0) return false;
        MissileProjectile? missile = null;
        var origin = module.GlobalPosition;
        float nearest = module.Definition.Range * module.Definition.Range;
        foreach (var candidate in Missiles)
        {
            if (candidate.Hp <= 0 || _game.Rules.Allied(candidate.Team,ship.Team)) continue;
            float dist = candidate.Position.DistanceSquaredTo(origin);
            if (dist > nearest || !Navigation.Clear(_game.World,origin,candidate.Position,0)) continue;
            nearest = dist;
            missile = candidate;
        }
        if (missile == null || !ship.TryConsume(ModuleKind.Flak)) return false;
        missile.Hp -= 1.5f;
        module.AimAngle = (missile.Position - module.GlobalPosition).Angle() - ship.Rotation;
        module.Cooldown = module.Definition.Reload / ship.Stats.ReloadBonus;
        module.LastFired = _game.Elapsed;
        AddBeam(module.GlobalPosition,missile.Position,ship.Team,ModuleKind.Flak,ImpactType.Intercept);
        if (missile.Hp <= 0) { MissilesIntercepted++; AddBurst(missile.Position,VisualStyle.Amber,14); }
        return true;
    }
    private bool PointDefense(Team protectedTeam,Vector2 contact)
    {
        foreach (var station in _game.Strategy.Interceptors)
        {
            if (!_game.Rules.Allied(station.Team,protectedTeam) ||
                !station.TryIntercept(contact)) continue;
            AddBeam(station.Position,contact,station.Team,ModuleKind.Interceptor,ImpactType.Intercept);
            return true;
        }
        var world = _game.World;
        if (!world.HasInterceptors) return false;
        float range = ModuleCatalog.Get(ModuleKind.Interceptor).Range;
        foreach (var ship in world.Nearby(contact,range + world.MaxShipRadius))
        {
            if (!ship.Alive || ship.Interceptors.Count == 0 || !_game.Rules.Allied(ship.Team,protectedTeam)) continue;
            foreach (var part in ship.Interceptors)
            {
                if (part.Cooldown > 0) continue;
                var origin = ship.GlobalTransform * part.Offset;
                if (origin.DistanceSquaredTo(contact) > range * range ||
                    !Navigation.Clear(world,origin,contact,0) || !ship.TryConsume(ModuleKind.Interceptor)) continue;
                part.AimAngle = (contact-origin).Angle() - ship.Rotation;
                part.Cooldown = part.Definition.Reload;
                part.LastFired = _game.Elapsed;
                AddBeam(origin,contact,ship.Team,ModuleKind.Interceptor,ImpactType.Intercept);
                return true;
            }
        }
        return false;
    }

    private void TickMissiles(float dt)
    {
        foreach (var missile in Missiles)
        {
            if (missile.Hp <= 0) continue;
            missile.Life -= dt;
            if (!missile.Target.Alive) { missile.Hp = 0; continue; }
            Vector2 from = missile.Position;
            var direction = (missile.Target.GlobalPosition - from).Normalized();
            missile.Velocity = missile.Velocity.MoveToward(direction * 300,900 * dt);
            var next = from + missile.Velocity * dt;
            bool hitRock = TryAsteroidHit(from,next,out var blockedAt);
            if (hitRock)
            {
                AddBurst(blockedAt,VisualStyle.Amber,24);
                missile.Hp = 0;
                continue;
            }
            missile.DefenseDelay -= dt;
            if (missile.DefenseDelay <= 0)
            {
                missile.DefenseDelay = .10f;
                if (PointDefense(missile.Target.Team,next) && --missile.Hp <= 0)
                {
                    MissilesIntercepted++;
                    AddBurst(next,VisualStyle.Amber,14);
                    continue;
                }
            }
            float hitRadius = missile.Target.Radius;
            if (Geometry2D.GetClosestPointToSegment(missile.Target.GlobalPosition,from,next).DistanceTo(missile.Target.GlobalPosition) <= hitRadius + 4)
            {
                ReportContact(missile.Target,missile.Team);
                var aim = missile.Target.AimPoint(from);
                var impact=ImpactType.Hull;
                var hit = missile.Target is ShipController ship
                    ? ship.ReceiveHit(missile.Damage,from,aim,ModuleKind.Missile,out impact)
                    : missile.Target.ReceiveHit(missile.Damage,from,aim);
                AddBurst(hit,impact==ImpactType.Armor ? ArmorSpark : VisualStyle.Amber,35);
                AddDebris(hit,ModuleCatalog.ColorFor(missile.Team),6); missile.Hp = 0;
            }
            missile.Position = next;
        }
        Missiles.RemoveAll(m =>
        {
            if (m.Hp > 0 && m.Life > 0) return false;
            _trails.Remove(m.Id);
            return true;
        });
    }
    private bool TryAsteroidHit(Vector2 from,Vector2 to,out Vector2 hit)
    {
        hit = to; float best = float.MaxValue; bool found = false;
        foreach (var rock in _game.World.Asteroids)
        {
            if (!TryCircleEntry(from,to,rock.Center,rock.Radius,out float t) || t >= best) continue;
            best = t; found = true; hit = from.Lerp(to,t);
        }
        return found;
    }

    private float InterceptShield(Team attacker,ICombatTarget target,Vector2 origin,ref Vector2 end,float damage)
    {
        if (_game.Rules.Allied(attacker,target.Team) || damage <= 0) return damage;
        var aim = end;
        List<(Installation Field,float Entry)>? impacts = null;
        foreach (var field in _game.Strategy.Installations)
        {
            if (!field.Alive || field.Shield <= 0 || !_game.Rules.Allied(field.Team,target.Team)) continue;
            float radius = field.ShieldRadius, squared = radius * radius;
            if (origin.DistanceSquaredTo(field.Position) <= squared || target.GlobalPosition.DistanceSquaredTo(field.Position) > squared) continue;
            if (TryCircleEntry(origin,aim,field.Position,radius,out float entry))
                (impacts ??= new()).Add((field,entry));
        }
        if (impacts == null) return damage;
        foreach (var (field,entry) in impacts.OrderBy(x => x.Entry))
        {
            var contact = origin.Lerp(aim,entry);
            damage = field.Absorb(damage);
            AddBurst(contact,VisualStyle.Cyan,25);
            if (damage > 0) continue;
            end = contact;
            break;
        }
        return damage;
    }

    private static bool TryCircleEntry(Vector2 from,Vector2 to,Vector2 center,float radius,out float entry)
    {
        var segment = to - from;
        float length = segment.LengthSquared();
        var offset = from - center;
        float c = offset.LengthSquared() - radius * radius;
        float b = offset.Dot(segment);
        float discriminant = b * b - length * c;
        entry = 0;
        if (length < .0001f || discriminant < 0) return false;
        if (c > 0) entry = (-b - Mathf.Sqrt(discriminant)) / length;
        return entry is >= 0 and <= 1;
    }
    // Both peers derive these fragments from the same damage transition.
    internal void ShedPlates(Vector2 at,Vector2 normal,Color color,bool large)
    {
        if (_game.Network.Dedicated || _game.Settings.EffectsQuality==0 || _game.Camera==null ||
            _game.Camera.Zoom.X<.5f || _debris.Count>=320 ||
            !new Rect2(_game.Camera.Position-GetViewportRect().Size/_game.Camera.Zoom/2,
                GetViewportRect().Size/_game.Camera.Zoom).Grow(80).HasPoint(at) ||
            !_game.World.CanSee(_game.LocalTeam,at)) return;
        int count=large ? 6 : 2;
        float offset=Mathf.Sin(at.X*.7f+at.Y*.57f+_game.Elapsed);
        for(int i=0;i<count;i++)
        {
            float spin=(i+.5f)/count*2-1+.28f*offset;
            _debris.Add(new Debris {
                Position=at+normal.Orthogonal()*spin*(large ? 15 : 3),
                Velocity=normal.Rotated(spin*1.35f)*(65+24*(i%3)+22*offset),
                Angle=spin*4, Life=.7f+.11f*i,
                PlateSize=(large ? 5 : 3)+i%3, Color=i%2==0 ? color : new Color("8ba3b7")
            });
        }
    }

    public void AddDebris(Vector2 at, Color color, int count)
    {
        if (_game.Network.Dedicated || _game.Camera==null || _game.Camera.Zoom.X<.25f) return;
        int budget = _game.Settings.EffectsQuality == 0 ? 350 : _game.Settings.EffectsQuality == 1 ? 1000 : 1800;
        count = Math.Min(count,Math.Max(0,budget - _debris.Count));
        for (int i = 0; i < count; i++) _debris.Add(new Debris { Position = at, Velocity = Vector2.Right.Rotated(_rng.RandfRange(0, Mathf.Tau)) * _rng.RandfRange(38, 158), Color = i % 2 == 0 ? VisualStyle.Amber : color, Life = _rng.RandfRange(.35f, 1.2f), Angle = _rng.RandfRange(0, 6) });
    }
    public void AddBurst(Vector2 at,Color color,float size)
    {
        if (_game.Network.IsHosting) _game.Network.Burst(at,color,size);
        ShowBurst(at,color,size);
    }
    public void ShowBurst(Vector2 at,Color color,float size)
    {
        // Coalesce overlapping hit flashes during volleys, keeping full explosions.
        if (size < 23)
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var previous = _bursts[i];
                if (previous.Duration - previous.Life > .09f) break;
                if (previous.At.DistanceSquaredTo(at) < 22 * 22) return;
            }
        _game.Audio.Play(color == VisualStyle.Cyan ? SoundCue.Shield :
            size >= 55 ? SoundCue.ShipBreak : size >= 24 ? SoundCue.ModuleBreak : SoundCue.Hit,at);
        if (_game.Network.Dedicated || _bursts.Count >= (_game.Settings.EffectsQuality == 0 ? 40 : 150)) return;
        float duration = size >= 55 ? 1.24f : size >= 23 ? .44f : .23f;
        if (size>=55 && color!=VisualStyle.Cyan)
            ShedPlates(at,Vector2.Right.Rotated(_rng.RandfRange(0,Mathf.Tau)),color,true);
        _bursts.Add(new Burst { At = at,Color = color,Size = size,Life = duration,Duration = duration,Phase = _rng.RandfRange(0,Mathf.Tau) });
        if (_game.Network.IsClient && size >= 24 && color != VisualStyle.Cyan) AddDebris(at,color,size >= 55 ? 14 : 4);
    }
    public override void _Draw()
    {
        int quality = _game.Settings.EffectsQuality;
        var zoom = _game.Camera.Zoom;
        var viewport = GetViewportRect().Size / zoom;
        var visible = new Rect2(_game.Camera.Position - viewport / 2,viewport).Grow(145);
        bool distant = zoom.X<.25f;
        bool detailed = quality > 0 && !distant;
        bool closeEffects = detailed && zoom.X>=.48f;
        if (closeEffects) DrawVents(visible);
        foreach (var (id,missile) in _replicaMissiles)
            if (visible.HasPoint(missile.Position)) DrawMissile(id,missile.Position,missile.Velocity,missile.Team,closeEffects,distant);
        foreach (var missile in Missiles)
            if (visible.HasPoint(missile.Position)) DrawMissile(missile.Id,missile.Position,missile.Velocity,missile.Team,closeEffects,distant);
        foreach (var beam in _beams)
        {
            if (!visible.HasPoint(beam.A) && !visible.HasPoint(beam.B) && !visible.Intersects(new Rect2(beam.A,beam.B - beam.A).Abs())) continue;
            DrawShot(beam,closeEffects,distant);
        }
        if (!distant) foreach (var d in _debris)
        {
            if (!visible.HasPoint(d.Position)) continue;
            if (d.PlateSize>0)
            {
                float fade=Mathf.Min(1,d.Life*2);
                float w=d.PlateSize;
                DrawSetTransform(d.Position,d.Angle);
                DrawRect(new Rect2(-w/2,-w*.35f,w,w*.7f),new Color(d.Color.Darkened(.35f),fade));
                DrawRect(new Rect2(-w/2,-w*.35f,w*.75f,1.4f),new Color(d.Color.Lerp(VisualStyle.Amber,fade*fade),fade));
                DrawRect(new Rect2(-w/2,w*.22f,w*.48f,1.5f),new Color(VisualStyle.Navy,fade));
                if (w>5) DrawRect(new Rect2(w*.13f,0,1.4f,1.4f),new Color(Colors.White,fade*.8f));
                DrawSetTransform(Vector2.Zero);
                continue;
            }
            var tail = d.Velocity * .075f + Vector2.Right.Rotated(d.Angle) * 2;
            DrawLine(d.Position,d.Position - tail,new Color(d.Color,Mathf.Min(1,d.Life * 1.7f)),1.6f,true);
        }
        foreach (var b in _bursts)
        {
            if (b.Size < 145 && !visible.HasPoint(b.At)) continue;
            float fade = b.Life / b.Duration, progress = 1 - fade;
            float size = Mathf.Min(b.Size,118);
            bool shield = b.Color == VisualStyle.Cyan;
            bool armor = b.Color == ArmorSpark;
            var hot = shield || armor ? b.Color : VisualStyle.Amber;
            float wave = b.Size * (1 - .92f * fade * fade);
            if (distant && b.Size<16) continue;
            if (detailed) VisualStyle.Glow(this,b.At,size * (1 + progress),hot,fade * .76f);
            if (shield && detailed)
            {
                DrawArc(b.At,wave*.68f,0,Mathf.Tau,6,new Color(Colors.White,fade*.8f),1.6f,true);
                DrawArc(b.At,wave,0,Mathf.Tau,24,new Color(hot,fade),2,true);
                continue;
            }
            if (armor && detailed)
            {
                for(int i=0;i<7;i++)
                {
                    var ray=Vector2.Right.Rotated(b.Phase+i*2.4f);
                    var tip=b.At+ray*wave*(i%2==0 ? 1.8f : 1);
                    DrawLine(tip-ray*(3+7*fade),tip,new Color(i%2==0 ? ArmorSpark : Colors.White,fade),1.5f);
                }
                DrawCircle(b.At,4*fade,Colors.White);
                continue;
            }
            if (shield || b.Size >= 22)
                DrawArc(b.At,wave,0,Mathf.Tau,distant ? 16 : 44,new Color(shield ? hot : b.Color,fade * .9f),2 * fade + .6f,true);
            if (!shield && b.Size>=55)
            {
                int satellites = !detailed ? 0 : quality==2 && b.Size>=90 ? 4 : 2;
                BattleArt.Blast(this,b.At,size,progress,b.Phase,satellites);
            }
            if (detailed)
            {
                int rays = b.Size < 23 ? 4 : quality == 2 ? 13 : 8;
                for (int i = 0; i < rays; i++)
                {
                    var d = Vector2.Right.Rotated(b.Phase + i * 2.39996f);
                    var offset = d * size * (.14f + progress) * (.54f + .18f * (i % 4));
                    DrawLine(b.At + offset * (.52f + .45f * progress),b.At + offset,new Color(hot,fade),1.6f,true);
                    if (b.Size is >=35 and <55 && !shield && i % 2 == 0)
                    {
                        var center = b.At + offset * .42f;
                        DrawCircle(center,size * (.07f + .12f * progress),new Color(.19f,.2f,.26f,.55f * fade));
                        VisualStyle.Glow(this,center,size * .34f,new Color("ff7533"),fade * fade);
                    }
                }
            }
            if (!shield && b.Size>=55 && progress>.13f) continue;
            DrawCircle(b.At,size * .21f * fade,new Color(hot,fade));
            DrawCircle(b.At,size * .15f * fade,new Color(Colors.White,fade));
        }
    }
    private void DrawShot(in Beam beam,bool detailed,bool distant)
    {
        float fade=beam.Life/beam.Duration;
        var a=beam.A;
        var b=beam.B;
        var dir=(b-a).Normalized();
        var kind=beam.Kind;
        bool plasma=kind is ModuleKind.Blaster or ModuleKind.TwinBlaster;
        bool rail=kind==ModuleKind.Railgun;
        var color=plasma ? beam.Color.Lerp(VisualStyle.Cyan,.4f) : rail ? beam.Color.Lerp(new Color("bccaff"),.65f) : beam.Color;
        bool heavy=kind is ModuleKind.Artillery or ModuleKind.Cannon;
        if (detailed && beam.Duration-beam.Life<.068f)
        {
            float power=1-(beam.Duration-beam.Life)/.068f;
            var flash=beam.Instant || plasma ? color : VisualStyle.Amber;
            VisualStyle.Glow(this,a,heavy ? 34 : 21,flash,power*.9f);
            ProjectileArt.Draw(this,ProjectileArt.Sprite.Flash,a+dir*6,dir.Angle(),new Color(flash,power),heavy ? 1.45f : .85f);
            DrawCircle(a,3*power,Colors.White);
        }
        if (beam.Instant)
        {
            float width=rail ? 5 : kind==ModuleKind.Interceptor ? 2.4f : 3;
            float heat=rail ? fade*fade*fade : fade;
            if (detailed)
            {
                DrawLine(a,b,new Color(color,.18f*fade),width*(rail ? 6 : 4),true);
                if (rail)
                {
                    var offset=dir.Orthogonal()*(2+6*(1-fade));
                    DrawLine(a-offset,b-offset,new Color(color,.65f*fade),1.3f,true);
                    DrawLine(a+offset,b+offset,new Color(color,.65f*fade),1.3f,true);
                }
                VisualStyle.Glow(this,b,rail ? 38 : 24,color,fade);
            }
            DrawLine(a,b,new Color(color,fade),width*(.4f+.9f*heat),true);
            if (distant) return;
            DrawLine(a,b,new Color(Colors.White,heat),width*.48f,true);
            DrawCircle(b,4*fade,Colors.White);
            return;
        }
        var head=a.Lerp(b,1-fade);
        bool siege=kind==ModuleKind.Artillery;
        var tail=head.MoveToward(a,siege ? 94 : heavy ? 49 : plasma ? 26 : 17);
        if (distant)
        {
            DrawLine(tail,head,color,heavy ? 5 : 3);
            return;
        }
        if (detailed)
        {
            DrawLine(tail,head,new Color(color,.35f),siege ? 8 : 4,true);
            if (siege)
            {
                var span=head-tail;
                for(int i=1;i<=4;i++)
                {
                    var at=head-span*(.2f*i);
                    DrawRect(new Rect2(at-Vector2.One*i,Vector2.One*i*2),new Color(.66f,.74f,.85f,.37f-.07f*i));
                }
            }
            VisualStyle.Glow(this,head,heavy ? 19 : plasma ? 14 : 8,plasma ? color : VisualStyle.Amber,.68f);
        }
        DrawLine(tail.Lerp(head,.22f),head,color,heavy ? 3 : 1.8f);
        var sprite=kind switch
        {
            ModuleKind.Artillery=>ProjectileArt.Sprite.Siege,
            ModuleKind.Cannon=>ProjectileArt.Sprite.Shell,
            ModuleKind.Blaster or ModuleKind.TwinBlaster=>ProjectileArt.Sprite.Plasma,
            _=>ProjectileArt.Sprite.Tracer
        };
        ProjectileArt.Draw(this,sprite,head,dir.Angle(),Colors.White,kind==ModuleKind.Flak ? .7f : 1);
    }

    private void DrawMissile(int id,Vector2 at,Vector2 velocity,Team team,bool closeEffects,bool distant)
    {
        var direction = velocity.Normalized();
        var color = ModuleCatalog.ColorFor(team);
        if (distant)
        {
            DrawLine(at-direction*24,at,VisualStyle.Amber,4);
            DrawLine(at,at+direction*9,color,6);
            return;
        }
        var exhaust = at - direction * 11;
        if (closeEffects)
        {
            if (!_trails.TryGetValue(id,out var trail)) _trails[id] = trail = new Trail();
            trail.Sample(exhaust);
            trail.Draw(this,exhaust,new Color("d56336"));
            VisualStyle.Glow(this,exhaust,16,VisualStyle.Amber,.68f);
            float t=_game.Elapsed*4.5f+id*.718f;
            int sparks=_game.Settings.EffectsQuality==2 ? 5 : 3;
            for (int i=0;i<sparks;i++)
            {
                float age=Mathf.PosMod(t+i*.382f,1);
                var p=exhaust-direction*(12+age*32)+direction.Orthogonal()*(age*8*Mathf.Sin(i*2.7f+id));
                DrawLine(p,p-direction*(5-age*3),new Color(1,.77f-.5f*age,.12f,1-age),2-age);
            }
        }
        float length=17+3*Mathf.Sin(_game.Elapsed*33+id);
        DrawLine(exhaust-direction*length,exhaust,new Color("fa6327"),3.4f);
        DrawLine(exhaust-direction*(length*.68f),exhaust,VisualStyle.Amber,2.4f);
        DrawLine(exhaust-direction*6,exhaust,Colors.White,1.3f);
        ProjectileArt.Draw(this,ProjectileArt.Sprite.Rocket,at,direction.Angle(),Colors.White);
        DrawSetTransform(at,direction.Angle());
        DrawRect(new Rect2(2,-3,3,6),color);
        DrawRect(new Rect2(2,-3,3,1),Colors.White);
        DrawSetTransform(Vector2.Zero);
    }
}
