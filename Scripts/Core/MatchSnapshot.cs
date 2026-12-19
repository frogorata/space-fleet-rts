using Godot;
using System.Linq;
using System.Text.Json.Serialization;

namespace SpaceFleet;

public sealed record MatchSnapshot(float Time,double Blue,double Red,float BlueScore,float RedScore,int Winner,
    MatchSnapshot.ShipState[] Ships,float[] Bases,MatchSnapshot.PointState[] Points,MatchSnapshot.StationState[] Stations,
    MatchSnapshot.WreckState[] Wrecks,MatchSnapshot.YardState[] Yards,MatchSnapshot.ShotState[] Shots,
    MatchSnapshot.ConstructionState[]? Construction = null,double ViewerResources = 0,float[]? Scores = null,float[]? BaseHeadings = null,
    ushort[]? BaseMarks = null,MatchSnapshot.Headquarters[]? HeadquartersStates=null)
{
    public sealed record Headquarters(int Tier,float Remaining,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float[]? FireOrders = null);
    public sealed record ShipState(int Id,Team Team,Blueprint Plan,float X,float Y,float Angle,float Ammo,float Energy,
        float Shield,OrderKind Order,float DX,float DY,float[] Health,float[] Route,MarkerState[]? Markers = null,byte[]? Headings = null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] byte[]? Scars = null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] byte[]? Flak = null);
    public sealed record MarkerState(float X,float Y,bool Attack,float TargetRadius);
    public sealed record ConstructionState(int BuilderId,float X,float Y,InstallationKind? Kind,int Number,float Progress,bool Waiting,
        int SiteId = 0,bool Working = false,bool Dismantling = false,bool Owned = false,bool Repairing = false,bool UnderFire = false,bool Assisting=false);
    public sealed record PointState(Team Team,float Control,bool Contested,Team Controller = Team.Neutral,bool Guarded = false);
    public sealed record StationState(int Id,InstallationKind Kind,Team Team,float X,float Y,float Health,
        InstallationUpgrade Upgrade,float Timer,int Yard,string DockStatus,int Waiting,float Shield = 0,float TurretAngle = 0,
        InstallationUpgrade Pending = InstallationUpgrade.None,float Remaining = 0,int RepairTarget = 0,int RepairBuilding = 0,bool RepairEnabled = true,float Charge = 0,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] ushort Marks = 0,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float[]? FireOrders = null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] float Reload = 0);
    public sealed record WreckState(int Id,float X,float Y,float Value,float Angle,Blueprint? Plan,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] StrategicEconomy.Ruin? Structure = null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] byte[]? Tiles = null);
    public sealed record YardState(int Id,float X,float Y,QueueState[] Queue,Blueprint? Repeat = null,float Rate=1);
    public sealed record QueueState(Blueprint Plan,float Duration,float Progress,int Paid,int Count = 1,int OrderId = 0);
    public sealed record ShotState(float X,float Y,float DX,float DY,Team Team,bool Missile,int Id = 0);

    public static MatchSnapshot Read(GameManager game,Team viewer)
    {
        var world = game.World;
        bool See(Vector2 position) => world.CanSee(viewer,position);
        return new(game.Elapsed,game.Economy.Resources(Team.Player),game.Economy.Resources(Team.Enemy),
            game.Strategy.Score[0],game.Strategy.Score[1],(int)game.Winner,
            world.Ships.Where(s => s.Team == viewer || See(s.Position)).Select(s =>
                new ShipState(s.Serial,s.Team,s.Design,s.Position.X,s.Position.Y,s.Rotation,s.Ammo,s.Energy,s.Shield,s.Order,s.Destination.X,s.Destination.Y,
                    s.ModuleHealth(),
                    s.Team == viewer ? s.QueuedDestinations.SelectMany(p => new[] { p.X,p.Y }).ToArray() : System.Array.Empty<float>(),
                    s.Team == viewer ? s.RouteMarkers().Select(m => new MarkerState(m.Position.X,m.Position.Y,m.Attack,m.TargetRadius)).ToArray() : null,s.Headings(),s.DamageMarks(),s.FlakTimers())).ToArray(),
            world.Bases.Select(b => b.Hp).ToArray(),
            world.Points.Select(p => new PointState(p.Owner,p.Control,p.Contested,p.Controller,p.Guarded)).ToArray(),
            game.Strategy.Installations.Where(s => s.Team == viewer || See(s.Position)).Select(s =>
                new StationState(s.Serial,s.Kind,s.Team,s.Position.X,s.Position.Y,s.Hp,s.Upgrade,s.Countdown,
                    s.Yard?.YardNumber ?? 0,s.Dock?.StatusKey ?? "",s.Dock?.Waiting ?? 0,s.Shield,s.TurretAngle,
                    s.Pending?.Id ?? InstallationUpgrade.None,s.UpgradeRemaining,s.Dock?.ActiveShip?.Serial ?? 0,s.Dock?.ActiveBuilding?.Serial ?? 0,s.Dock?.RepairEnabled ?? true,s.Charge,s.Skin.Marks,
                    s.Team==viewer ? s.FireOrders() : null,s.ReloadRemaining)).ToArray(),
            game.Strategy.Wrecks.Where(w => See(w.Position)).Select(w => new WreckState(w.Id,w.Position.X,w.Position.Y,w.Resources,w.Rotation,w.Design,w.Structure,w.Tiles)).ToArray(),
            world.ProductionFor(viewer).Select(y => new YardState(y.YardNumber,y.RallyPoint.X,y.RallyPoint.Y,
                y.Queue.Select(i => new QueueState(i.Blueprint,i.Duration,i.Progress,i.Paid,i.Count,i.OrderId)).ToArray(),y.RepeatPlan,y.ProductionRate)).ToArray(),
            game.Combat.ReplicaShots(viewer),game.Strategy.ConstructionPlan(viewer),
            game.Economy.Resources(viewer),game.Strategy.Score.Take(game.Rules.PositionCount).ToArray(),
            world.Bases.Select(b => b.Team == viewer || See(b.Position) ? b.Heading : 0f).ToArray(),
            world.Bases.Select(b => b.Team == viewer || See(b.Position) ? b.Skin.Marks : (ushort)0).ToArray(),
            world.Bases.Select(b=>new Headquarters(b.Tier,b.Team==viewer ? b.Remaining : 0,
                b.Team==viewer ? b.FireOrders() : null)).ToArray());
    }

    public void Write(GameManager game)
    {
        game.ApplyReplicaTime(Time);
        game.Economy.ApplyReplica(Blue,Red);
        game.Strategy.Score[0] = BlueScore; game.Strategy.Score[1] = RedScore;
        if (Scores != null)
        {
            System.Array.Copy(Scores,game.Strategy.Score,Scores.Length);
            game.Economy.ApplySideResources(game.LocalTeam,ViewerResources);
        }
        var world = game.World;
        var visible = Ships.Select(s => s.Id).ToHashSet();
        foreach (var ship in world.Ships.Where(s => !visible.Contains(s.Serial)).ToArray())
        {
            world.Ships.Remove(ship);
            world.TrafficCandidates.Remove(ship);
            ship.Hide(); ship.QueueFree();
        }
        var current = world.Ships.ToDictionary(s => s.Serial);
        foreach (var state in Ships)
        {
            bool known=current.TryGetValue(state.Id,out var ship);
            if (ship==null)
                ship = world.SpawnShip(state.Team,state.Plan,new Vector2(state.X,state.Y),state.Id);
            ship.ApplyReplica(state,known);
        }
        for (int i = 0; i < Bases.Length; i++) world.Bases[i].ApplyReplica(Bases[i],
            BaseHeadings != null && i < BaseHeadings.Length ? BaseHeadings[i] : 0,
            BaseMarks != null && i < BaseMarks.Length ? BaseMarks[i] : (ushort)0,
            HeadquartersStates?.ElementAtOrDefault(i)?.Tier ?? 1,HeadquartersStates?.ElementAtOrDefault(i)?.Remaining ?? 0,
            HeadquartersStates?.ElementAtOrDefault(i)?.FireOrders);
        for (int i = 0; i < Points.Length; i++) world.Points[i].ApplyReplica(Points[i].Team,Points[i].Control,Points[i].Contested,Points[i].Controller,Points[i].Guarded);
        var installations = Stations.Select(s => s.Id).ToHashSet();
        foreach (var station in game.Strategy.Installations.Where(s => !installations.Contains(s.Serial)).ToArray())
            game.Strategy.Remove(station);
        foreach (var state in Stations)
        {
            var station = game.Strategy.Installations.Find(s => s.Serial == state.Id);
            bool known=station!=null;
            station ??= game.Strategy.Spawn(state.Kind,state.Team,new Vector2(state.X,state.Y),state.Id,state.Yard);
            station.ApplyReplica(state,known);
        }
        foreach (var state in Stations)
            if (state.Upgrade is InstallationUpgrade.Repair or InstallationUpgrade.Repair2)
                game.Strategy.Installations.Find(s => s.Serial == state.Id)?.Dock?.ApplyReplica(state.DockStatus,state.Waiting,
                    world.Ships.Find(s => s.Serial == state.RepairTarget),
                    game.Strategy.Installations.Find(s => s.Serial == state.RepairBuilding),state.RepairEnabled);
        foreach (var state in Yards)
            world.ProductionFor(game.LocalTeam).FirstOrDefault(y => y.YardNumber == state.Id)?.ApplyReplica(state);
        game.Strategy.Wrecks.Clear();
        game.Strategy.Wrecks.AddRange(Wrecks.Select(w => new StrategicEconomy.Wreck(w.Id,new Vector2(w.X,w.Y),w.Value,w.Angle,w.Plan,w.Structure,w.Tiles)));
        game.Strategy.ApplyConstructionPlan(Construction ?? System.Array.Empty<ConstructionState>());
        game.Strategy.QueueRedraw();
        game.Combat.ApplyReplica(Shots,Time);
        world.RebuildSpatial();
        if (Winner >= 0) game.EndMatch((Team)Winner);
    }
}
