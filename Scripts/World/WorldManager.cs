using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace SpaceFleet;

public partial class WorldManager : Node2D
{
    [Signal] public delegate void ShipyardsChangedEventHandler();
    public const int ExtraYardCost = 2000;
    public const float YardBuildRadius = 650;
    public Vector2 MapSize => _game.Level.MapSize;
    public List<ShipController> Ships { get; } = new();
    // Only idle, holding and repairing ships can block traffic. Still check their
    // live velocity and position at query time so new orders take effect immediately.
    internal readonly HashSet<ShipController> TrafficCandidates = new();
    public List<BaseStation> Bases { get; } = new();
    public List<CapturePoint> Points { get; } = new();
    public List<Shipyard> Yards { get; } = new();
    public List<Asteroid> Asteroids { get; } = new();
    public List<Installation> Installations => _game.Strategy.Installations;
    public List<RepairDock> RepairDocks { get; } = new();
    internal bool HasInterceptors { get; private set; }
    public float MaxShipRadius { get; private set; } = 50;
    private readonly Dictionary<Vector2I, List<ShipController>> _spatial = new();
    private readonly PackedScene _shipScene = GD.Load<PackedScene>("res://Scenes/Ship.tscn");
    private GameManager _game = null!;
    private int _serial;
    private ulong _routeFrame;
    private int _routeSearches;

    public bool TryScheduleRoute()
    {
        // Physics can run several steps before the next displayed frame.
        ulong frame = Engine.GetProcessFrames();
        if (_routeFrame != frame) { _routeFrame = frame; _routeSearches = 0; }
        if (_routeSearches >= 2) return false;
        _routeSearches++;
        return true;
    }
    public void Initialize(GameManager game)
    {
        _game = game; ProcessPhysicsPriority = 100;
        if (!game.Network.Dedicated && DisplayServer.GetName()!="headless")
        {
            var edge=new Node2D { ZIndex=13 };
            edge.Draw+=()=>DrawFrontier(edge);
            AddChild(edge);
            GetViewport().SizeChanged+=QueueRedraw;
        }
        if (game.Level.Id is 5 or 7 or 8 or 9 && !game.Network.Dedicated && DisplayServer.GetName() != "headless")
        {
            var planet = new PlanetBackdrop();
            AddChild(planet);
            MoveChild(planet,0);
            planet.Initialize(game);
        }
        if (!game.Network.Dedicated && DisplayServer.GetName() != "headless")
        {
            var grid = new Node2D
            {
                Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Visuals/SectorGrid.gdshader") }
            };
            grid.Draw += () => grid.DrawRect(new Rect2(Vector2.Zero,MapSize),
                VisualStyle.Dark ? new Color("1a273b") : new Color("dce5f0"));
            AddChild(grid);
            MoveChild(grid,0);
        }
        for (int side = 0; side < game.Rules.PositionCount; side++)
        {
            var team = (Team)side;
            var station = GD.Load<PackedScene>("res://Scenes/Base.tscn").Instantiate<BaseStation>();
            station.Initialize(game,team,game.Sandbox?.StartAt(side) ?? game.Rules.StartAt(game.Level,side));
            Bases.Add(station); AddChild(station);
            var yard = new Shipyard();
            if (game.Rules.Strategic)
            {
                yard.Initialize(game,team,station.Position,number:0,tier:0);
                station.Production = yard;
            }
            else
            {
                yard.Initialize(game, team, station.Position + new Vector2(side == 0 ? 150 : -150, 185),1);
                Yards.Add(yard);
            }
            AddChild(yard);
            if (game.Sandbox is { } sandbox && side >= sandbox.StartingSlots.Length) station.SetSandboxBase(null);
            if (!game.Rules.Strategic)
            {
                var dock = new RepairDock(); dock.Initialize(game,team,station.Position + new Vector2(side == 0 ? 180 : -180,-290)); RepairDocks.Add(dock); AddChild(dock);
            }
        }
        int asteroidId = 0;
        foreach (var layout in game.Level.AsteroidLayout())
        {
            if (Bases.Any(b => b.Position.DistanceTo(layout.Position) < layout.Radius + 680)) continue;
            var asteroid = new Asteroid(); asteroid.Initialize(layout.Position,layout.Radius,++asteroidId * 19);
            Asteroids.Add(asteroid); AddChild(asteroid);
        }
        if (!game.Network.Dedicated && DisplayServer.GetName()!="headless")
        {
            var dust = new SpaceDust();
            dust.Initialize(game);
            AddChild(dust);
            MoveChild(dust,0);
        }
        Vector2[] positions = game.Level.CapturePositions();
        for (int i = 0; i < positions.Length; i++)
        {
            int columns = game.Level.Id == 3 ? 5 : 3;
            var point = new CapturePoint(); point.Initialize(game, positions[i], $"{(char)('A' + i % columns)}{i / columns + 1}");
            Points.Add(point); AddChild(point);
            if (game.Rules.Strategic && game.Rules.Mode != MatchMode.Sandbox)
                DeployGuards(point,i);
        }
        if (game.Rules.Strategic && !game.Network.IsClient)
            foreach (var site in game.Level.Ruins())
            {
                if (!IsClear(site,260)) continue;
                game.Strategy.AddRuins(site,340);
                if (game.Level.Id == 5)
                {
                    var direction = Inward(site).Rotated(.7f);
                    game.Strategy.AddDerelict(site+direction*194,direction.Angle());
                }
            }
        foreach (var station in Bases.Where(b => b.Alive))
            for (int i = 0; i < (game.Rules.Strategic ? 1 : 2); i++)
                SpawnShip(station.Team,game.Rules.Strategic ? FleetCatalogue.Builder() : BlueprintLibrary.Scout(),
                    station.Position + Inward(station.Position) * 250 + new Vector2(0,-90 + i * 155));
        if (game.Rules.Fog)
        {
            var fog = new FogOverlay { Game = game, ZIndex = 12,ProcessMode = ProcessModeEnum.Always };
            AddChild(fog);
        }
        RebuildSpatial(); QueueRedraw();
    }
    private void DeployGuards(CapturePoint point,int index)
    {
        int count = _game.Level.Guards(index);
        if (count == 0 || Bases.Any(b => b.Position.DistanceTo(point.Position) < LevelDefinition.SafeSpawnRadius)) return;
        // Show the correct starting hint on guests before the first authoritative snapshot.
        if (_game.Network.IsClient) { point.ChangeGuards(count); return; }
        var axis = Inward(point.Position);
        if (axis.IsZeroApprox()) axis = Vector2.Up;
        for (int i = 0; i < count; i++)
        {
            var site = point.Position + axis.Rotated(Mathf.Tau*i/count)*240;
            var guard = _game.Strategy.Spawn(i == 2 ? InstallationKind.Station : InstallationKind.Defense,Team.Neutral,site);
            guard.SetGuard(point,i == 2 ? InstallationUpgrade.Shield : count == 1 ? InstallationUpgrade.None :
                i == 0 ? InstallationUpgrade.Laser : InstallationUpgrade.Cannon);
        }
    }

    public ShipController SpawnShip(Team team, Blueprint blueprint, Vector2 at, int serial = 0)
    {
        var ship = _shipScene.Instantiate<ShipController>();
        float radius = blueprint.Radius + 1;
        ship.Initialize(_game, team, blueprint, serial == 0 ? NavigablePosition(at,radius) : at, serial == 0 ? ++_serial : serial);
        Ships.Add(ship); TrafficCandidates.Add(ship); AddChild(ship); return ship;
    }
    public void RemoveShip(ShipController ship,bool loss = true)
    {
        _game.Strategy.Cancel(ship);
        TrafficCandidates.Remove(ship);
        Ships.Remove(ship);
        if (loss) _game.OnShipLost(ship.Team);
    }
    private readonly int[] _yardSerial = Enumerable.Repeat(1,MatchRules.MaxPositions).ToArray();
    public Vector2 Inward(Vector2 position) => (MapSize / 2 - position).Normalized();
    public bool Allied(Team a,Team b) => _game.Rules.Allied(a,b);
    public Shipyard AddYard(Team team,Vector2 at,int tier,int number = 0)
    {
        if (number == 0) number = _game.Rules.Strategic ? _yardSerial[(int)team]++ : ++_yardSerial[(int)team];
        var yard = new Shipyard();
        yard.Initialize(_game,team,at,number,tier:tier);
        Yards.Add(yard); AddChild(yard); EmitSignal(SignalName.ShipyardsChanged); return yard;
    }
    public void RemoveYard(Shipyard yard)
    {
        Yards.Remove(yard); EmitSignal(SignalName.ShipyardsChanged); yard.Hide(); yard.QueueFree();
    }
    public bool CanSee(Team team,Vector2 at) => !_game.Rules.Fog ||
        Bases.Any(b => Allied(b.Team,team) && b.Alive && b.Position.DistanceSquaredTo(at) < 1400 * 1400) ||
        Nearby(at,1000).Any(s => Allied(s.Team,team)) ||
        _game.Strategy.Installations.Any(s => Allied(s.Team,team) && s.Alive && s.Position.DistanceSquaredTo(at) < 850 * 850);
    public ICombatTarget? TargetAt(Team team,Vector2 at)
    {
        if (!CanSee(team,at)) return null;
        return Ships.Cast<ICombatTarget>().Concat(Bases).Concat(_game.Strategy.Installations)
            .Where(s => !Allied(s.Team,team) && s.Alive && (s.GlobalPosition.DistanceTo(at) < s.Radius + 24 ||
                s is Installation { Yard: { } yard } && yard.ContainsPoint(at)))
            .MinBy(s => s.GlobalPosition.DistanceSquaredTo(at));
    }

    public IEnumerable<(Vector2 Center,float Radius)> Vision(Team team)
    {
        foreach (var b in Bases) if (Allied(b.Team,team) && b.Alive) yield return (b.Position,1400);
        foreach (var s in Ships) if (Allied(s.Team,team) && s.Alive) yield return (s.Position,1000);
        foreach (var i in _game.Strategy.Installations) if (Allied(i.Team,team) && i.Alive) yield return (i.Position,850);
    }
    public IEnumerable<Shipyard> YardsFor(Team team) => Yards.Where(y => y.Team == team);
    public IEnumerable<Shipyard> ProductionFor(Team team)
    {
        if (Bases[(int)team].Production is { } production) yield return production;
        foreach (var yard in YardsFor(team)) yield return yard;
    }
    public string ValidateYardSite(Team team,Vector2 at)
    {
        if (YardsFor(team).Count() >= 2) return L.T("У стороны уже есть две верфи.");
        var station = Bases.First(b => b.Team == team);
        if (station.Position.DistanceTo(at) > YardBuildRadius) return L.T("Стройте не дальше 650 м от своей базы.");
        if (ClampPosition(at,80).DistanceSquaredTo(at) > 1) return L.T("Площадка за границей карты.");
        if (Bases.Any(b => b.Position.DistanceTo(at) < b.Radius + 110) || Yards.Any(y => y.Position.DistanceTo(at) < 165)) return L.T("Слишком близко к другому строению.");
        if (Nearby(at,230).Any(s => s.Position.DistanceTo(at) < s.Radius + 75)) return L.T("Освободите площадку от кораблей.");
        if (Points.Any(p => p.Position.DistanceTo(at) < CapturePoint.CaptureRadius + 70)) return L.T("Точка захвата мешает строительству.");
        if (Asteroids.Any(a => a.Position.DistanceTo(at) < a.Radius + 100)) return L.T("Астероид мешает строительству.");
        if (RepairDocks.Any(d => d.Position.DistanceTo(at) < RepairDock.BodyRadius + 100)) return L.T("Слишком близко к ремонтной верфи.");
        return "";
    }
    public bool TryBuildYard(Team team,Vector2 at,out string message)
    {
        message = ValidateYardSite(team,at);
        if (message != "" || _game.Finished || _game.MainMenuOpen) return false;
        if (!_game.Economy.Spend(team,ExtraYardCost)) { message = L.T("Для второй верфи нужно 2000 ресурсов."); return false; }
        var yard = new Shipyard(); yard.Initialize(_game,team,at,2,10); Yards.Add(yard); AddChild(yard);
        EmitSignal(SignalName.ShipyardsChanged);
        AudioService.Instance?.Play(SoundCue.Build,at);
        message = L.T("Вторая верфь заложена. Строительство: 10 с."); return true;
    }
    // Iterate in managed memory. Crossing the engine boundary for every pair
    // and rescanning the entire asteroid field six times per contact is costly.
    private readonly List<(int A,int B,float Gap)> _contacts = new();
    private Vector2[] _centers = Array.Empty<Vector2>();
    public override void _PhysicsProcess(double delta)
    {
        _contacts.Clear();
        if (_centers.Length < Ships.Count) Array.Resize(ref _centers,Ships.Count*2);
        RebuildSpatial(_centers);
        bool touching=false;
        for (int i=0;i<Ships.Count;i++)
        {
            var ship=Ships[i];
            foreach (var other in Nearby(_centers[i],ship.Radius+MaxShipRadius+24,ship.Serial,_centers))
            {
                float gap=ship.Radius+other.Radius+1;
                float squared=_centers[i].DistanceSquaredTo(_centers[other.SpatialIndex]);
                if (squared > (gap+23)*(gap+23)) continue;
                _contacts.Add((i,other.SpatialIndex,gap));
                if (squared < gap*gap) touching=true;
            }
        }
        if (!touching) return;
        for (int pass=0;pass<6;pass++)
        {
            bool moved=false;
            foreach (var (a,b,gap) in _contacts)
            {
                var offset=_centers[a]-_centers[b];
                if (offset.LengthSquared() >= gap*gap) continue;
                float distance=offset.Length();
                var normal=distance<.01f ? Vector2.Right.Rotated(Ships[a].Serial) : offset/distance;
                var push=normal*((gap-distance)*.5f);
                _centers[a]+=push;
                _centers[b]-=push;
                moved=true;
            }
            if (!moved) break;
        }
        for (int i=0;i<Ships.Count;i++)
        {
            var ship=Ships[i];
            if (ship.Position!=_centers[i]) ship.Position=ResolvePenetration(_centers[i],ship.Radius);
        }
        RebuildSpatial();
    }

    public void RebuildSpatial() => RebuildSpatial(null);
    private void RebuildSpatial(Vector2[]? centers)
    {
        MaxShipRadius = Ships.Count == 0 ? 50 : 0;
        HasInterceptors = false;
        foreach (var bucket in _spatial.Values) bucket.Clear();
        for (int i=0;i<Ships.Count;i++)
        {
            var ship=Ships[i];
            var position=ship.Position;
            if (centers!=null)
            {
                ship.SpatialIndex=i;
                centers[i]=position;
            }
            if (!ship.Alive) continue;
            MaxShipRadius = Mathf.Max(MaxShipRadius,ship.Radius);
            HasInterceptors |= ship.Interceptors.Count > 0;
            var key = new Vector2I(Mathf.FloorToInt(position.X / 240), Mathf.FloorToInt(position.Y / 240));
            if (!_spatial.TryGetValue(key, out var bucket)) _spatial[key] = bucket = new();
            bucket.Add(ship);
        }
    }
    public IEnumerable<ShipController> Nearby(Vector2 at, float radius,int afterSerial = -1) =>
        Nearby(at,radius,afterSerial,null);
    private IEnumerable<ShipController> Nearby(Vector2 at,float radius,int afterSerial,Vector2[]? centers)
    {
        int x0 = Mathf.FloorToInt((at.X - radius) / 240), x1 = Mathf.FloorToInt((at.X + radius) / 240);
        int y0 = Mathf.FloorToInt((at.Y - radius) / 240), y1 = Mathf.FloorToInt((at.Y + radius) / 240);
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            if (_spatial.TryGetValue(new Vector2I(x,y), out var bucket))
                foreach (var ship in bucket)
                    if (ship.Serial > afterSerial && ship.Alive &&
                        at.DistanceSquaredTo(centers!=null ? centers[ship.SpatialIndex] : ship.Position) <= radius * radius)
                        yield return ship;
    }
    public Vector2 ClampPosition(Vector2 at, float margin = 20) => at.Clamp(Vector2.One * margin, MapSize - Vector2.One * margin);
    public Vector2 NavigablePosition(Vector2 at,float radius)
    {
        at = ClampPosition(at,radius + 5);
        if (IsClear(at,radius + 12)) return at;
        for (int ring = 1; ring <= 32; ring++) for (int i = 0; i < 32; i++)
        {
            var candidate = ClampPosition(at + Vector2.Right.Rotated(i * Mathf.Tau / 32) * (ring * 28),radius + 5);
            if (IsClear(candidate,radius + 12)) return candidate;
        }
        return at;
    }
    public bool IsClear(Vector2 at,float radius)
    {
        if (ClampPosition(at,radius) != at) return false;
        bool Inside(Vector2 center,float size) => center.DistanceSquaredTo(at) < (size+radius)*(size+radius);
        foreach (var a in Asteroids) if (Inside(a.Center,a.Radius)) return false;
        foreach (var b in Bases) if (b.Alive && Inside(b.Position,b.Radius)) return false;
        foreach (var d in RepairDocks) if (Inside(d.Position,RepairDock.BodyRadius)) return false;
        foreach (var s in Installations) if (s.BlocksMovement && Inside(s.Site,Installation.CollisionRadius)) return false;
        return true;
    }
    public Vector2 ResolvePenetration(Vector2 at,float radius)
    {
        for (int pass = 0; pass < 12; pass++)
        {
            var before = at;
            void Push(Vector2 center,float size)
            {
                var offset = at - center; float limit = size + radius + 8;
                if (offset.LengthSquared() < limit * limit) at = center + (offset.LengthSquared() < .01f ? Vector2.Right : offset.Normalized()) * limit;
            }
            foreach (var rock in Asteroids) Push(rock.Center,rock.Radius);
            foreach (var station in Bases) if (station.Alive) Push(station.Position,station.Radius);
            foreach (var dock in RepairDocks) Push(dock.Position,RepairDock.BodyRadius);
            foreach (var station in Installations) if (station.BlocksMovement) Push(station.Site,Installation.CollisionRadius);
            at = ClampPosition(at,radius + 2);
            if (before == at) return at;
            if (before.DistanceSquaredTo(at) < .001f) break;
        }
        return IsClear(at,radius) ? at : NavigablePosition(at,radius);
    }
    public Vector2 FleetSlot(Vector2 desired,float radius,List<(Vector2 Position,float Radius)> reserved)
    {
        for (int ring = 0; ring < 24; ring++) for (int i = 0; i < (ring == 0 ? 1 : 24); i++)
        {
            var candidate = ClampPosition(desired + Vector2.Right.Rotated(i * Mathf.Tau / 24) * ring * (radius + 25),radius + 15);
            if (IsClear(candidate,radius + 18) && reserved.All(p => p.Position.DistanceTo(candidate) > p.Radius + radius + 18)) return candidate;
        }
        return NavigablePosition(desired,radius + 18);
    }
    public bool FindSpawn(Shipyard yard, Blueprint blueprint, out Vector2 position)
    {
        float radius = blueprint.Radius;
        for (int ring = 0; ring < 7; ring++)
        {
            int count = 10 + ring * 6;
            for (int i = 0; i < count; i++)
            {
                var at = yard.GlobalPosition + Vector2.Right.Rotated(i * Mathf.Tau / count) * (90 + ring * 95);
                if (ClampPosition(at, radius + 10).DistanceSquaredTo(at) > 1) continue;
                if (!IsClear(at,radius + 12)) continue;
                if (Ships.Any(s => s.Alive && s.Position.DistanceTo(at) < s.Radius + radius + 12)) continue;
                if (Yards.Any(y => y.Position.DistanceTo(at) < y.Clearance + radius)) continue;
                position = at; return true;
            }
        }
        position = yard.GlobalPosition; return false;
    }
    private void DrawFrontier(Node2D edge)
    {
        var color = VisualStyle.Dark ? new Color("81c7ec",.82f) : new Color("305c88",.88f);
        // Negative widths stay one screen pixel across the entire zoom range.
        edge.DrawRect(new Rect2(Vector2.Zero,MapSize),color,false,-1);
        for (int i=0;i<4;i++)
        {
            var axis=i switch { 0=>Vector2.Right,1=>Vector2.Down,2=>Vector2.Left,_=>Vector2.Up };
            var inward=new Vector2(-axis.Y,axis.X);
            var start=i switch { 0=>Vector2.Zero,1=>new Vector2(MapSize.X,0),2=>MapSize,_=>new Vector2(0,MapSize.Y) };
            float length=i%2==0 ? MapSize.X : MapSize.Y;
            for (float d=0;d<length;d+=500)
            {
                var at=start+axis*d;
                edge.DrawLine(at,at+inward*(d%1000==0 ? 23 : 11),color,-1);
                edge.DrawLine(at,at+axis*45,color,2);
            }
        }
    }

    public override void _Draw()
    {
        // Cover half a viewport beyond every edge at the widest strategic zoom.
        var margin=GetViewportRect().Size/(2*.065f);
        var bounds = new Rect2(-margin,MapSize+margin*2);
        if (VisualStyle.Dark)
        {
            DrawRect(bounds,new Color("040811"));
            DrawRect(new Rect2(Vector2.Zero,MapSize),Colors.Black);
        }
        else
        {
            DrawTextureRect(VisualStyle.Background,bounds,false);
            VisualStyle.Glow(this,MapSize * new Vector2(.25f,.3f),MapSize.Y * .5f,new Color("b2d7fc"),.12f);
            VisualStyle.Glow(this,MapSize * new Vector2(.8f,.75f),MapSize.Y * .4f,VisualStyle.Violet,.07f);
        }
        var font = ThemeDB.FallbackFont;
        for (int x = 0; x < Mathf.CeilToInt(MapSize.X / 1000); x++)
        {
            DrawString(font, new Vector2(x * 1000 + 35,65), $"SECTOR 0{x + 1}", HorizontalAlignment.Left, -1, 22, new Color("c0cada"));
            DrawString(font, new Vector2(x * 1000 + 35,MapSize.Y - 40), $"{x * 1000:D4} / FRONTIER", HorizontalAlignment.Left, -1, 16, new Color("b1c0d3"));
        }
        DrawDashedLine(new Vector2(MapSize.X / 2,60),new Vector2(MapSize.X / 2,MapSize.Y - 60),new Color("cad8ed"),2,16);
    }
}
