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
        var ships = world.Ships.Where(s => s.Team == _side).ToArray();
        var builders = ships.Where(s => s.CanBuild).ToArray();
        var yards = world.YardsFor(_side).ToArray();
        var structures = _game.Strategy.Installations.Where(s => s.Team == _side && s.Alive).ToArray();
        double money = _game.Economy.Resources(_side);
        var plans = FleetCatalogue.Defaults();
        if (!home.Alive) return;
        var baseProduction = home.Production!;
        var inward = world.Inward(home.Position);
        var lateral = inward.Orthogonal();
        if (builders.Length == 0 && baseProduction.Queue.Count == 0) baseProduction.Enqueue(plans[0]);
        var builder = builders.FirstOrDefault(b => !_game.Strategy.Busy(b));
        if (builder != null)
        {
            int mines = structures.Count(s => s.Kind == InstallationKind.Mine);
            var deposit = world.Points.Where(p => !_game.Strategy.Installations.Any(s => s.Kind == InstallationKind.Mine && s.Position.DistanceTo(p.Position) < 80))
                .OrderBy(p => p.Position.DistanceSquaredTo(home.Position)).FirstOrDefault();
            int bestTier = yards.Select(y => y.Tier).DefaultIfEmpty(0).Max();
            if (bestTier == 0)
            {
                var kind = InstallationKind.Yard1;
                var sites = new[] { new Vector2(-210,225),new Vector2(-230,-235),new Vector2(150,270) };
                foreach (var offset in sites)
                    if (_game.Strategy.Build(builder,kind,home.Position + inward * -offset.X + lateral * offset.Y) == "") break;
            }
            else if (_game.Rules.Mode == MatchMode.Attrition && deposit != null && money > 150 && mines < 3)
                _game.Strategy.Build(builder,InstallationKind.Mine,deposit.Position);
            else
            {
                var defense = home.Position + inward * 560 + lateral * 230;
                var dock = home.Position - inward * 30 - lateral * 300;
                var wreck = _game.Strategy.Wrecks.OrderBy(w => w.Position.DistanceSquaredTo(builder.Position)).FirstOrDefault();
                if (money > 550 && _game.Elapsed > 125 && !structures.Any(s => s.Kind == InstallationKind.Station))
                    _game.Strategy.Build(builder,InstallationKind.Station,dock);
                else if (money > 450 && _game.Elapsed > 90 && !structures.Any(s => s.Kind == InstallationKind.Defense))
                    _game.Strategy.Build(builder,InstallationKind.Defense,defense);
                else if (wreck != null && wreck.Position.DistanceTo(builder.Position) < 1200 && world.CanSee(_side,wreck.Position)) _game.Strategy.Salvage(builder,wreck);
                else if (_game.Rules.Mode == MatchMode.Control && deposit != null && ships.Length == 1) builder.GiveOrder(OrderKind.Move,deposit.Position);
            }
        }
        var upgradeYard = structures.Where(s => s.Yard is { Tier: < 3 } && s.Yard.Queue.Count == 0).MaxBy(s => s.Yard!.Tier);
        if (upgradeYard?.Yard is { } yardToUpgrade && _built >= 2 && money > (yardToUpgrade.Tier == 1 ? 1050 : 1550))
            upgradeYard.Improve(yardToUpgrade.Tier == 1 ? InstallationUpgrade.Yard2 : InstallationUpgrade.Yard3);
        else if (money > 650)
        {
            var support = structures.FirstOrDefault(s => s.Kind == InstallationKind.Station && s.Upgrade == InstallationUpgrade.None);
            var turret = structures.FirstOrDefault(s => s.Kind == InstallationKind.Defense && s.Upgrade == InstallationUpgrade.None);
            if (support != null) support.Improve(InstallationUpgrade.Repair);
            else turret?.Improve(difficulty >= 2 ? InstallationUpgrade.Missile : InstallationUpgrade.Cannon);
        }
        if (money > 480)
            structures.FirstOrDefault(s => s.Kind == InstallationKind.Mine && s.Upgrade == InstallationUpgrade.None)
                ?.Improve(difficulty >= 2 ? InstallationUpgrade.MineOutput : InstallationUpgrade.MineArmor);
        int fleetTarget = _game.Elapsed < 110 ? 2 : 5 + difficulty * 3 + (int)(_game.Elapsed / 160);
        var yard = yards.LastOrDefault(y => y.Queue.Count == 0);
        if (yard != null && ships.Length < fleetTarget + builders.Length && money > (_game.Rules.Mode == MatchMode.Attrition ? 360 : 245))
        {
            var pool = plans.Where(p => p.Tier == yard.Tier && p.Modules.Any(m => ModuleCatalog.IsWeapon(m.Kind))).ToArray();
            if (pool.Length > 0 && yard.Enqueue(pool[_built % pool.Length])) _built++;
        }
        var repairDock = world.RepairDocks.FirstOrDefault(d => d.Team == _side);
        if (repairDock != null)
            foreach (var ship in ships.Where(s => !s.CanBuild && s.Order != OrderKind.Repair && s.Hp < s.InitialHp * .55f))
            {
                ship.RepairStation = repairDock;
                ship.GiveOrder(OrderKind.Repair,repairDock.Staging);
            }
        var fleet = ships.Where(s => !s.CanBuild && s.HasWeapons && s.Order == OrderKind.Idle).ToList();
        var threat = world.Nearby(home.Position,1400).FirstOrDefault(s => !world.Allied(s.Team,_side));
        if (threat != null) { FleetOrders.Issue(fleet,OrderKind.Attack,threat.Position,threat); return; }
        if (_game.Rules.Mode == MatchMode.Control && fleet.Count > 0)
        {
            foreach (var point in world.Points.Where(p => !world.Allied(p.Owner,_side))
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
            var target = _game.Strategy.Installations.Where(s => !world.Allied(s.Team,_side) && s.Alive)
                .OrderBy(s => s.Position.DistanceSquaredTo(fleet[0].Position)).FirstOrDefault();
            var enemy = world.Bases.Where(b => b.Alive && !world.Allied(b.Team,_side)).MinBy(b => b.Position.DistanceSquaredTo(home.Position));
            Vector2 at = target?.Position ?? enemy?.Position ?? world.Points[world.Points.Count / 2].Position;
            FleetOrders.Issue(fleet,OrderKind.AttackMove,at);
        }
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
