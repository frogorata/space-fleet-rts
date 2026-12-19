using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class EnemyAI : Node
{
    public string Strategy { get; private set; } = L.T("Экспансия");
    public bool Enabled { get; set; } = true;
    private GameManager _game = null!;
    private Team _side;
    private float _decision = 1.5f;
    private float _production = 2;
    private int _wave;
    private int _built;
    private readonly System.Collections.Generic.HashSet<int> _resupplying = new();
    public void Initialize(GameManager game,Team side = Team.Enemy) { _game = game; _side = side; }
    public override void _PhysicsProcess(double delta)
    {
        if (_game == null || _game.Finished || !Enabled) return;
        if (_game.Rules.Strategic) { TickStrategy((float)delta); return; }
        _production -= (float)delta; _decision -= (float)delta;
        float pace = _game.Difficulty == 0 ? 1.8f : _game.Difficulty == 2 ? .7f : 1;
        if (_production <= 0) { _production = _game.Level.AiProductionSeconds * pace; Produce(); }
        if (_decision <= 0) { _decision = _game.Level.AiDecisionSeconds * pace; Decide(); }
    }
    private void TickStrategy(float dt)
    {
        int difficulty = _game.Network.BotDifficulty(_side);
        if (difficulty < 0) return;
        _decision -= dt;
        if (_decision > 0) return;
        _decision = difficulty switch { 0 => 10, 1 => 7, _ => 5 };
        var world = _game.World;
        var home = world.Bases[(int)_side];
        var ships = world.Ships.Where(s => s.Team == _side && s.Alive).ToArray();
        if (!home.Alive) return;
        var structures = _game.Strategy.Installations.Where(s => s.Team == _side && s.Alive).ToArray();
        Develop(home,ships,structures,difficulty);
        var repairDock = world.RepairDocks.FirstOrDefault(d => d.Team == _side);
        if (repairDock != null)
            foreach (var ship in ships.Where(s => !s.CanBuild && s.Order != OrderKind.Repair && s.Hp < s.InitialHp * .55f &&
                (_game.Sandbox == null || (!s.Selected && s.Order == OrderKind.Idle))))
            {
                ship.RepairStation = repairDock;
                ship.GiveOrder(OrderKind.Repair,repairDock.Staging);
            }
        var fleet = ships.Where(s => !s.CanBuild && s.HasWeapons && s.Order == OrderKind.Idle &&
            (_game.Sandbox == null || !s.Selected)).ToList();
        var threat = world.Nearby(home.Position,1400).FirstOrDefault(s => !world.Allied(s.Team,_side));
        if (threat != null) { FleetOrders.Issue(fleet,OrderKind.Attack,threat.Position,threat); return; }
        foreach (var mine in structures.Where(s => s.Kind == InstallationKind.Mine).OrderByDescending(s => s.UnderFire))
        {
            if (fleet.Count == 0) break;
            var raider = world.Nearby(mine.Position,820).Where(s => s.Alive && !world.Allied(s.Team,_side))
                .MinBy(s => s.Position.DistanceSquaredTo(mine.Position));
            if (raider == null) continue;
            var escorts = fleet.OrderBy(s => s.Position.DistanceSquaredTo(mine.Position)).Take(2).ToArray();
            FleetOrders.Issue(escorts,OrderKind.Attack,raider.Position,raider);
            foreach (var escort in escorts) fleet.Remove(escort);
        }
        // Prefer nearby open nodes. A guarded home deposit needs an escort before the first mine.
        if (fleet.Count > 0 && world.Points.Any(p => p.Guarded))
        {
            var objective = world.Points.Where(p => _game.Rules.Mining
                    ? !world.Installations.Any(m => m.Kind == InstallationKind.Mine && m.Position == p.Position)
                    : !world.Allied(p.Owner,_side))
                .MinBy(p => p.Position.DistanceSquaredTo(home.Position) * (p.Guarded ? 1.5f : 1));
            if (objective is { Guarded:true })
            {
                var guard = world.Installations.Where(g => g.GuardPost == objective)
                    .MinBy(g => g.Position.DistanceSquaredTo(home.Position));
                if (guard != null)
                {
                    var squad = fleet.Take(3).ToArray();
                    if (world.CanSee(_side,guard.Position)) FleetOrders.Issue(squad,OrderKind.Attack,guard.Position,guard);
                    else FleetOrders.Issue(squad,OrderKind.AttackMove,objective.Position);
                    fleet.RemoveRange(0,squad.Length);
                }
            }
        }
        if (_game.Rules.Mode == MatchMode.Control && fleet.Count > 0)
        {
            foreach (var point in world.Points.Where(p => !p.Guarded && !world.Allied(p.Owner,_side))
                .Where(p => !ships.Any(s => s.Position.DistanceTo(p.Position) < CapturePoint.CaptureRadius))
                .Where(p => !ships.Any(s => s.Order != OrderKind.Idle && s.Destination.DistanceTo(p.Position) < 150))
                .OrderBy(p => p.Position.DistanceSquaredTo(home.Position)).Take(Math.Min(fleet.Count,2)))
            {
                fleet[0].GiveOrder(OrderKind.AttackMove,point.Position);
                fleet.RemoveAt(0);
            }
        }
        float attackAt = difficulty switch { 0 => 290,1 => 240,_ => 185 };
        if (_game.Elapsed > attackAt && fleet.Count >= (difficulty == 0 ? 6 : 4))
        {
            var target = _game.Strategy.Installations.Where(s => s.Team != Team.Neutral && !world.Allied(s.Team,_side) && s.Alive)
                .OrderBy(s => s.Position.DistanceSquaredTo(fleet[0].Position)).FirstOrDefault();
            var enemy = world.Bases.Where(b => b.Alive && !world.Allied(b.Team,_side)).MinBy(b => b.Position.DistanceSquaredTo(home.Position));
            Vector2 at = target?.Position ?? enemy?.Position ?? world.Points[world.Points.Count / 2].Position;
            FleetOrders.Issue(fleet,OrderKind.AttackMove,at);
        }
    }
    private readonly Blueprint[] _plans = FleetCatalogue.Defaults();

    // Pick sites before paying for ships or research. Builders spend gradually, so keep
    // the unfinished part of the construction budget available until the work is done.
    private void Develop(BaseStation home,ShipController[] ships,Installation[] structures,int difficulty)
    {
        var world = _game.World;
        var strategy = _game.Strategy;
        var builders = ships.Where(s => s.CanBuild).ToArray();
        var idle = builders.Where(b => !strategy.Busy(b) &&
            (_game.Sandbox == null || (!b.Selected && b.Order == OrderKind.Idle))).ToList();
        var sites = strategy.AlliedSites(_side).ToArray();
        var ours = sites.Where(p => p.Owner == _side).ToArray();
        var mines = structures.Where(s => s.Kind == InstallationKind.Mine).ToArray();
        var yard = structures.FirstOrDefault(s => s.Yard != null);
        var guns = structures.Where(s => s.Kind == InstallationKind.Defense).ToArray();
        var inward = world.Inward(home.Position);
        bool mining = _game.Rules.Mining;
        double reserved = ours.Where(p => p.Active).Sum(p => p.Remaining);
        double Available() => _game.Economy.Resources(_side) - reserved;

        var production = home.Production!;
        if (builders.Length == 0)
        {
            if (production.Queue.Count == 0) production.Enqueue(_plans[0]);
            return;
        }

        // Resume abandoned work after losing a builder. Never duplicate a teammate's plan.
        foreach (var site in ours.Where(p => !p.Active).OrderByDescending(p => p.Kind == InstallationKind.Mine))
        {
            var helper = idle.MinBy(b => b.Position.DistanceSquaredTo(site.At));
            if (helper == null) break;
            if (strategy.Assist(_side,new[]{helper},site.Id,false) == "")
            {
                reserved += site.Remaining;
                idle.Remove(helper);
            }
        }
        var planned = sites.Select(p => p.At).ToList();
        bool Place(InstallationKind kind,Vector2 at)
        {
            if (idle.Count == 0 || planned.Any(p => p.DistanceSquaredTo(at) < 150*150)) return false;
            var builder = idle.MinBy(b => b.Position.DistanceSquaredTo(at))!;
            if (strategy.Build(builder,kind,at) != "") return false;
            planned.Add(at);
            idle.Remove(builder);
            reserved += StrategicEconomy.Price(kind);
            return true;
        }
        bool PlaceAround(InstallationKind kind,Vector2 origin,Vector2 direction,float distance)
        {
            if (idle.Count == 0) return false;
            for (int i=0;i<16;i++)
            {
                int turn = (i+1)/2 * (i%2 == 0 ? -1 : 1);
                var at = origin + direction.Rotated(turn*Mathf.Tau/16)*distance;
                if (kind == InstallationKind.Defense && !Navigation.Clear(world,at,origin,0)) continue;
                if (Place(kind,at)) return true;
            }
            return false;
        }
        bool Expand()
        {
            if (idle.Count == 0) return false;
            foreach (var point in world.Points.Where(p => !p.Guarded).OrderBy(p => p.Position.DistanceSquaredTo(home.Position)))
            {
                if (world.Installations.Any(s => s.Kind == InstallationKind.Mine && s.Position.DistanceTo(point.Position)<80)) continue;
                if (world.CanSee(_side,point.Position) && world.Nearby(point.Position,600)
                    .Any(s => s.Alive && !world.Allied(_side,s.Team) && s.HasWeapons)) continue;
                if (strategy.MineRuins(point.Position) is { } ruins && world.CanSee(_side,point.Position))
                {
                    if (builders.Any(b => strategy.SalvageTargets(b.Serial).Any(t => t.At == point.Position))) continue;
                    var collector = idle.MinBy(b => b.Position.DistanceSquaredTo(point.Position))!;
                    strategy.Salvage(collector,ruins);
                    idle.Remove(collector);
                    return true;
                }
                if (Place(InstallationKind.Mine,point.Position)) return true;
            }
            return false;
        }

        bool opening = mining && mines.Length == 0;
        bool claiming = ours.Any(p => p.Kind == InstallationKind.Mine);
        if (opening && !claiming) claiming = Expand();
        // Keep a second builder at home while the first one travels to the deposit.
        // On maps with fewer deposits than players, a blocked opening must not freeze production.
        if (mining && builders.Length == 1 && production.Queue.Count == 0 &&
            (claiming || mines.Length > 0) && Available() >= _plans[0].Stats().Cost)
            production.Enqueue(_plans[0]);
        // The first extractor pays back its output upgrade quickly, even while the yard is building.
        if (yard == null && mines.Length == 1 && difficulty >= 2 && Basic(mines[0]) && !mines[0].UnderFire)
            Upgrade(mines[0],InstallationUpgrade.MineOutput,0);
        if (yard == null)
        {
            if (opening && claiming && _game.Elapsed < 80) return;
            if (!ours.Any(p => p.Kind == InstallationKind.Yard1))
                PlaceAround(InstallationKind.Yard1,home.Position,inward.Rotated(.8f),320);
            return;
        }

        bool Guarded(Vector2 at,float radius) =>
            guns.Any(g => g.Position.DistanceTo(at) <= Mathf.Min(radius,g.FireRange) && Navigation.Clear(world,g.Position,at,0)) ||
            ours.Any(p => p.Kind == InstallationKind.Defense && p.At.DistanceTo(at) <= radius);
        bool baseCovered = Guarded(home.Position,540);
        bool needFleet = !ships.Any(s => !s.CanBuild && s.HasWeapons);
        // Control has no mines. Get a capture ship out before committing to static defenses.
        if ((mining || !needFleet) && !baseCovered)
            PlaceAround(InstallationKind.Defense,home.Position,inward.Rotated(-.46f),375);
        foreach (var mine in mines.OrderByDescending(m => m.UnderFire))
        {
            if (idle.Count == 0 || Guarded(mine.Position,450)) continue;
            var forward = world.Inward(mine.Position);
            if (forward.IsZeroApprox()) forward = inward;
            // Keep the gun outside the blast of an output mine but within firing range.
            float distance = difficulty >= 2 ? Installation.BlastRadius + 25 : 245;
            PlaceAround(InstallationKind.Defense,mine.Position,forward,distance);
        }
        int limit = difficulty switch { 0 => 2, 1 => 3, _ => 4 };
        if (mining && !opening && !claiming && mines.Length < limit &&
            Available() >= StrategicEconomy.Price(InstallationKind.Mine)) Expand();

        if (difficulty >= 2 && baseCovered && _built >= 1 && Available() > 400 &&
            guns.Count(g => g.Position.DistanceTo(home.Position)<=540) < 2 &&
            !ours.Any(p => p.Kind == InstallationKind.Defense && p.At.DistanceTo(home.Position)<=540))
            PlaceAround(InstallationKind.Defense,home.Position,inward.Rotated(.46f),375);
        if (_game.Elapsed > 125 && Available() > 550 && !structures.Any(s => s.Kind == InstallationKind.Station) &&
            !ours.Any(p => p.Kind == InstallationKind.Station))
            PlaceAround(InstallationKind.Station,home.Position,inward.Orthogonal(),300);

        foreach (var builder in idle)
        {
            var damaged = structures.Where(s => s.NeedsRepair && !s.UnderFire && s.Position.DistanceTo(builder.Position)<1000)
                .MinBy(s => s.Position.DistanceSquaredTo(builder.Position));
            if (damaged != null && Available()>100)
            {
                strategy.Repair(new[]{builder},damaged,false);
                continue;
            }
            var wreck = strategy.Wrecks.Where(w => w.Position.DistanceTo(builder.Position)<1200 && world.CanSee(_side,w.Position))
                .MinBy(w => w.Position.DistanceSquaredTo(builder.Position));
            if (wreck != null) strategy.Salvage(builder,wreck);
            else if (!mining && ships.Length == 1 && builder.Order == OrderKind.Idle &&
                world.Points.Where(p => !p.Guarded && !world.Allied(p.Owner,_side)).MinBy(p => p.Position.DistanceSquaredTo(home.Position)) is { } point)
                builder.GiveOrder(OrderKind.Move,point.Position);
        }

        void Upgrade(Installation? building,InstallationUpgrade next,int reserve)
        {
            if (building == null || building.Pending != null) return;
            var option = InstallationUpgrades.For(building.Kind).First(o => o.Id == next);
            if (Available() >= option.Cost + reserve) building.Improve(next);
        }
        bool Basic(Installation s) => s.Pending == null && s.Upgrade == InstallationUpgrade.None;
        var fresh = mines.FirstOrDefault(Basic);
        if (fresh != null && (!needFleet || difficulty >= 2))
            Upgrade(fresh,difficulty >= 2 && !fresh.UnderFire ? InstallationUpgrade.MineOutput : InstallationUpgrade.MineArmor,0);
        var factory = yard.Yard!;
        if (!needFleet)
        {
            Upgrade(structures.FirstOrDefault(s => s.Kind == InstallationKind.Station && Basic(s)),InstallationUpgrade.Repair,180);
            Upgrade(guns.Where(Basic).OrderByDescending(g => g.UnderFire).FirstOrDefault(),
                difficulty >= 2 ? InstallationUpgrade.Missile : InstallationUpgrade.Cannon,180);
            if (_built >= 2 && factory.Queue.Count == 0 && factory.Tier < 3)
                Upgrade(yard,factory.Tier == 1 ? InstallationUpgrade.Yard2 : InstallationUpgrade.Yard3,400);
            if (factory.Tier >= 2 && mines.Length >= 2)
            {
                var mature = mines.FirstOrDefault(m => m.Pending == null && !m.UnderFire &&
                    m.Upgrade is InstallationUpgrade.MineOutput or InstallationUpgrade.MineArmor);
                if (mature != null) Upgrade(mature,mature.Upgrade == InstallationUpgrade.MineArmor
                    ? InstallationUpgrade.MineFortress : InstallationUpgrade.MineOutput3,650);
            }
        }
        int fleetTarget = _game.Elapsed < 110 ? 2 : 5 + difficulty * 3 + (int)(_game.Elapsed / 160);
        if (factory.Queue.Count != 0 || ships.Length-builders.Length >= fleetTarget) return;
        var pool = _plans.Where(p => p.Tier == factory.Tier && p.Modules.Any(m => ModuleCatalog.IsWeapon(m.Kind))).ToArray();
        if (pool.Length == 0) return;
        var design = pool[_built % pool.Length];
        if (Available() >= design.Stats().Cost && factory.Enqueue(design)) _built++;
    }

    private void Produce()
    {
        var own = _game.World.Ships.Where(s => s.Team == Team.Enemy).ToArray();
        int points = _game.Economy.PointCount(Team.Enemy);
        bool expand = _game.Level.Id > 1 && _game.Elapsed > _game.Level.AiExpansionAfter && own.Length >= 6
            && _game.Economy.Income(Team.Enemy) >= 40 && _game.World.YardsFor(Team.Enemy).Count() < 2;
        if (expand && _game.Elapsed - _game.World.Bases[1].LastDamaged > 12)
        {
            Strategy = L.T("Расширение производства");
            if (_game.Economy.Resources(Team.Enemy) >= WorldManager.ExtraYardCost + 300) TryExpandProduction();
            else return; // Reserve the same 2000 resources that the player pays.
        }
        foreach (var yard in _game.World.YardsFor(Team.Enemy))
        {
        if (!yard.ReadyForProduction || yard.Queue.Count >= 2) continue;
        // Use independent templates. Light hulls remain in the mix throughout the match.
        float unlock = _game.Level.AiHeavyAfter * (_game.Difficulty == 0 ? 1.5f : _game.Difficulty == 2 ? .65f : 1);
        Blueprint plan = _game.Elapsed < unlock * .25f ? BlueprintLibrary.Scout() : (_built % 5) switch
        {
            0 => BlueprintLibrary.Scout(),1 => EnemyDesigns.LaserEscort(),2 => EnemyDesigns.MissileCorvette(),
            3 => BlueprintLibrary.Frigate(),_ => _game.Elapsed > unlock ? BlueprintLibrary.Cruiser() : EnemyDesigns.MissileCorvette()
        };
        if (own.Length < 3 && _game.Economy.Resources(Team.Enemy) < plan.Stats().Cost) plan = BlueprintLibrary.Scout();
        if (yard.Enqueue(plan)) _built++;
        }
    }
    public bool TryExpandProduction()
    {
        Vector2 station = _game.World.Bases[1].Position;
        for (int i = 0; i < 18; i++)
        {
            Vector2 at = station + Vector2.Right.Rotated(i * Mathf.Tau / 9) * (i < 9 ? 350 : 470);
            if (_game.World.TryBuildYard(Team.Enemy,at,out _)) return true;
        }
        return false;
    }
    private void Decide()
    {
        var own = _game.World.Ships.Where(s => s.Team == Team.Enemy && s.Alive).OrderBy(s => s.Serial).ToArray();
        if (own.Length == 0) return;
        _resupplying.RemoveWhere(id => !own.Any(s => s.Serial == id));
        foreach (var ship in own)
        {
            if (ship.Order == OrderKind.Repair) continue;
            if (!ship.HasWeapons || ship.Hp < ship.InitialHp * .45f)
            {
                var dock = _game.World.RepairDocks.First(d => d.Team == Team.Enemy); ship.GiveOrder(OrderKind.Repair,dock.Staging); continue;
            }
            if (ship.AmmoCapacity <= 0) continue;
            if (ship.Ammo < ship.AmmoCapacity * .08f) _resupplying.Add(ship.Serial);
            if (ship.Ammo >= ship.AmmoCapacity * .85f) _resupplying.Remove(ship.Serial);
            if (_resupplying.Contains(ship.Serial)) ship.GiveOrder(OrderKind.Move,_game.World.Bases[1].Position + new Vector2(-265,0));
        }
        own = own.Where(s => !_resupplying.Contains(s.Serial) && s.Order != OrderKind.Repair).ToArray();
        if (own.Length == 0) { Strategy = L.T("Пополнение боезапаса"); return; }
        var station = _game.World.Bases[1];
        var threat = _game.World.Nearby(station.Position,850).Where(s => s.Team == Team.Player).OrderBy(s => s.Position.DistanceSquaredTo(station.Position)).FirstOrDefault();
        if (threat != null || _game.Elapsed - station.LastDamaged < 15)
        {
            Strategy = L.T("Оборона базы");
            if (threat != null) FleetOrders.Issue(own, OrderKind.Attack, threat.Position, threat);
            else FleetOrders.Issue(own, OrderKind.AttackMove, station.Position + new Vector2(-330,0));
            return;
        }
        var invaded = _game.World.Points.Where(p => p.Owner == Team.Enemy)
            .Select(p => new { Point = p, Threat = _game.World.Nearby(p.Position,340).FirstOrDefault(s => s.Team == Team.Player) })
            .FirstOrDefault(x => x.Threat != null);
        var available = own.ToList();
        if (invaded != null)
        {
            Strategy = L.T("Защита территории");
            var defense = available.OrderBy(s => s.Position.DistanceSquaredTo(invaded.Point.Position)).Take(Math.Max(2,own.Length / 3)).ToArray();
            FleetOrders.Issue(defense,OrderKind.Attack,invaded.Threat!.Position,invaded.Threat);
            foreach (var ship in defense) available.Remove(ship);
        }
        var uncaptured = _game.World.Points.Where(p => p.Owner != Team.Enemy).ToArray();
        // Fast ships spread along the three lanes, while larger hulls form an assault group.
        int scouts = Math.Min(uncaptured.Length, Math.Max(1, available.Count / 3));
        for (int i = 0; i < scouts && available.Count > 0; i++)
        {
            var ship = available.OrderByDescending(s => s.Stats.Speed).First();
            var target = uncaptured.OrderBy(p => p.Position.DistanceSquaredTo(ship.Position) + own.Count(s => s != ship && s.Destination.DistanceTo(p.Position) < 160) * 300000).FirstOrDefault();
            if (target == null) break;
            ship.GiveOrder(OrderKind.AttackMove,target.Position); available.Remove(ship);
        }
        float ownPower = own.Sum(s => s.Stats.Dps);
        float enemyPower = _game.World.Ships.Where(s => s.Team == Team.Player).Sum(s => s.Stats.Dps);
        int groupSize = _game.Difficulty == 0 ? 5 : _game.Difficulty == 2 ? 3 : 4;
        float attackAfter = _game.Level.AiAttackAfter * (_game.Difficulty == 0 ? 1.8f : _game.Difficulty == 2 ? .7f : 1);
        bool attack = available.Count >= groupSize && (_game.Elapsed > attackAfter || ownPower > enemyPower * (_game.Difficulty == 0 ? 1.8f : _game.Difficulty == 2 ? .95f : 1.4f))
            || _game.Elapsed > _game.Level.AiAttackAfter * 2.7f && available.Count >= 2;
        if (attack)
        {
            Strategy = L.T("Ударная группа");
            if (_game.Level.Id >= 3)
            {
                Strategy = L.T("Два направления наступления");
                foreach (var flank in available.GroupBy(s => s.Serial % 2))
                {
                    var ships = flank.ToArray();
                    var flankWaypoint = new Vector2(_game.World.MapSize.X * .38f,_game.World.MapSize.Y * (flank.Key == 0 ? .22f : .78f));
                    FleetOrders.Issue(ships,OrderKind.AttackMove,ships.Average(s => s.Position.X) < _game.World.MapSize.X * .43f ? _game.World.Bases[0].Position : flankWaypoint);
                }
                return;
            }
            _wave++;
            float lane = _game.World.MapSize.Y * ((_wave / 3 % 3) switch { 0 => .2f, 1 => .8f, _ => .5f });
            var group = available.ToArray();
            var waypoint = new Vector2(_game.World.MapSize.X * .31f,lane);
            bool reached = group.Average(s => s.Position.X) < _game.World.MapSize.X * .38f;
            FleetOrders.Issue(group,OrderKind.AttackMove,reached ? _game.World.Bases[0].Position : waypoint);
        }
        else if (available.Count > 0)
        {
            Strategy = L.T("Экспансия и сбор флота");
            var point = uncaptured.OrderBy(p => p.Position.DistanceSquaredTo(available[0].Position)).FirstOrDefault()
                ?? _game.World.Points.OrderBy(p => p.Position.X).ElementAt(_game.World.Points.Count / 2);
            FleetOrders.Issue(available,OrderKind.AttackMove,point.Position);
        }
    }
}
