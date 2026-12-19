using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

// Exists only in a local sandbox. Ordinary orders still go through MatchNetwork.
internal sealed class SandboxSession
{
    internal const int Teams = 8;
    private readonly MatchRules _initial;
    internal MatchSlot[] StartingSlots => _initial.Positions!;
    internal Vector2 StartAt(int side) => side < StartingSlots.Length
        ? _initial.StartAt(_game.Level,side) : _game.Level.BasePosition(Team.Enemy);
    internal Vector2? ShipOrigin { get; private set; }
    private Vector2 _press;
    internal enum Action { Ship, Building, Headquarters, Bot, Erase, Target }
    internal Installation? Target { get; private set; }
    internal void CloseRange()
    {
        Cancel();
        if (Target != null) RemoveBuilding(Target);
    }
    internal sealed record Tool(Action Mode,Team Side,Blueprint? Design = null,int Count = 1,
        InstallationKind Kind = InstallationKind.Station,InstallationUpgrade Upgrade = InstallationUpgrade.None,
        int Tier = 1,int Difficulty = 1);
    internal Tool? Active { get; private set; }
    private readonly GameManager _game;
    internal SandboxSession(GameManager game)
    {
        _game = game;
        _initial = game.Rules with { Positions=game.Rules.Positions ?? new[] { new MatchSlot(0,-1) } };
    }

    internal void SetBot(Team side,int difficulty)
    {
        var slots = _game.Rules.Positions!;
        slots[(int)side] = slots[(int)side] with { Difficulty = difficulty };
    }

    internal void Control(Team side)
    {
        _game.ControlSandboxSide(side);
        _game.Hud.Notify(L.F("Управление · {0}",_game.Rules.PositionName((int)side)));
    }

    internal void Begin(Tool tool)
    {
        _game.InputController.CancelMode();
        Active = tool;
    }
    internal void Cancel() { Active = null; ShipOrigin = null; }
    internal void StartShip(Vector2 at,Vector2 screen)
    {
        ShipOrigin = at;
        _press = screen;
    }
    internal void FinishShip(Vector2 screen,bool repeat)
    {
        if (ShipOrigin is not { } at) return;
        ShipOrigin = null;
        Vector2 direction = screen-_press;
        Apply(at,repeat,direction.Length()>=7 ? direction.Angle() : null);
    }

    internal string CheckSite(Tool tool,ref Vector2 at)
    {
        var world = _game.World;
        if (at != world.ClampPosition(at,0)) return "За пределами карты.";
        if (tool.Mode == Action.Erase) return "";
        if (tool.Mode == Action.Target)
        {
            if (_game.Strategy.PlannedAt(at)) return "На площадке уже началось строительство.";
            foreach (var ship in world.Ships)
                if (ship.Position.DistanceTo(at)<ship.Radius+60) return "Площадка занята.";
            return _game.Strategy.ValidateSite(InstallationKind.Station,at);
        }
        if (tool.Mode == Action.Ship)
        {
            float radius = tool.Design!.Radius + 16;
            return world.IsClear(at,radius) ? "" : "Площадка занята.";
        }
        bool headquarters = tool.Mode is Action.Headquarters or Action.Bot;
        if (headquarters && world.Bases[(int)tool.Side].Alive) return "У этой команды уже есть штаб.";
        if (!headquarters && tool.Kind == InstallationKind.Mine)
        {
            var requested = at;
            var point = world.Points.MinBy(p => p.Position.DistanceSquaredTo(requested));
            if (point == null || point.Position.DistanceTo(at)>CapturePoint.CaptureRadius) return "Укажите месторождение.";
            at = point.Position;
        }
        if (_game.Strategy.PlannedAt(at)) return "На площадке уже началось строительство.";
        return _game.Strategy.ValidateSite(headquarters ? InstallationKind.Station : tool.Kind,at);
    }

    internal bool Apply(Vector2 at,bool repeat,float? facing=null)
    {
        if (Active is not { } tool) return false;
        string error = CheckSite(tool,ref at);
        if (error.Length>0) { _game.Hud.Notify(L.T(error)); return false; }
        var world = _game.World;
        var side = tool.Side;
        switch (tool.Mode)
        {
            case Action.Ship:
                var design = tool.Design!;
                var reserved = world.Ships.Select(s => (s.Position,s.Radius)).ToList();
                for (int i=0;i<tool.Count;i++)
                {
                    var position = world.FleetSlot(at,design.Radius,reserved);
                    var ship = world.SpawnShip(side,design,position);
                    if (facing.HasValue) ship.Rotation = facing.Value;
                    reserved.Add((ship.Position,ship.Radius));
                }
                break;
            case Action.Target:
                if (Target != null) RemoveBuilding(Target);
                Target = _game.Strategy.Spawn(InstallationKind.Station,Team.Neutral,at);
                Target.Meter = new DamageMeter();
                Target.QueueRedraw();
                _game.Hud.Notify(L.T("Мишень установлена. Выберите корабль или турель и нажмите ПКМ по мишени."));
                repeat = false;
                break;
            case Action.Building:
                var building = _game.Strategy.Spawn(tool.Kind,side,at);
                building.ChangeUpgrade(tool.Upgrade);
                break;
            case Action.Headquarters:
            case Action.Bot:
                world.Bases[(int)side].SetSandboxBase(at,tool.Tier);
                if (tool.Mode == Action.Bot)
                {
                    if (!world.Ships.Any(s => s.Team==side && s.CanBuild))
                        world.SpawnShip(side,FleetCatalogue.Builder(),at + world.Inward(at)*240);
                    SetBot(side,tool.Difficulty);
                }
                repeat = false;
                break;
            case Action.Erase:
                if (!EraseAt(at)) { _game.Hud.Notify(L.T("Выберите объект для удаления.")); return false; }
                break;
        }
        world.RebuildSpatial();
        world.QueueRedraw();
        if (!repeat) Cancel();
        return true;
    }

    internal ShipController? ShipAt(Vector2 at) => _game.World.Ships
        .Where(s => s.Alive && s.Position.DistanceTo(at) < Mathf.Max(s.Radius+15,14/_game.Camera.Zoom.X))
        .MinBy(s => s.Position.DistanceSquaredTo(at));

    internal Installation? BuildingAt(Vector2 at) => _game.Strategy.Installations
        .Where(s => s.Position.DistanceTo(at)<75 || s.Yard?.ContainsPoint(at)==true)
        .MinBy(s => s.Position.DistanceSquaredTo(at));

    internal BaseStation? BaseAt(Vector2 at) => _game.World.Bases.FirstOrDefault(b => b.Alive && b.Position.DistanceTo(at)<b.Radius);

    private bool EraseAt(Vector2 at)
    {
        var input = _game.InputController;
        if (ShipAt(at) is { } ship)
        {
            if (input.Selected.Contains(ship)) input.Select(Array.Empty<ShipController>());
            ship.EraseFromSandbox();
        }
        else if (BuildingAt(at) is { } building)
        {
            if (input.Structures.Contains(building) || (building.Yard != null && input.SelectedYards.Contains(building.Yard)))
                input.Select(Array.Empty<ShipController>());
            RemoveBuilding(building);
        }
        else if (BaseAt(at) is { } home)
        {
            if (input.SelectedBase == home) input.Select(Array.Empty<ShipController>());
            home.SetSandboxBase(null);
        }
        else return _game.Strategy.EraseSandboxPlan(at);
        return true;
    }

    private void RemoveBuilding(Installation building)
    {
        if (building == Target) Target = null;
        building.Hp = 0;
        building.Countdown = -1;
        _game.Strategy.Remove(building);
    }

    internal bool DestroyingAll { get; private set; }
    internal void KillAll()
    {
        DestroyingAll = true;
        try { DestroyFleetsAndBuildings(); }
        finally { DestroyingAll = false; }
    }

    private void DestroyFleetsAndBuildings()
    {
        CloseRange();
        _game.InputController.ResetSandboxSelection(clearGroups:true);
        _game.Strategy.ClearSandboxPlans(keepWrecks:true);
        var world = _game.World;
        foreach (var ship in world.Ships.ToArray()) ship.DestroyShip();
        foreach (var station in _game.Strategy.Installations.ToArray())
        {
            if (station.Alive) station.ReceiveHit(station.MaxHp+1,station.Position+Vector2.Up,station.Position);
            if (station.Countdown>=0) _game.Strategy.DestroyBuilding(station);
        }
        foreach (var home in world.Bases.Where(b=>b.Alive))
            home.ReceiveHit(home.MaxHp+1,home.Position+Vector2.Up,home.Position);
        _game.Combat.Missiles.Clear();
        world.RebuildSpatial();
        world.QueueRedraw();
    }

    internal void ClearMap()
    {
        _game.InputController.ResetSandboxSelection(clearGroups:true);
        _game.Strategy.ClearSandboxPlans();
        foreach (var ship in _game.World.Ships.ToArray()) ship.EraseFromSandbox();
        foreach (var station in _game.Strategy.Installations.ToArray()) RemoveBuilding(station);
        foreach (var home in _game.World.Bases)
        {
            SetBot(home.Team,-1);
            home.SetSandboxBase(null);
            _game.Economy.ApplySideResources(home.Team,640);
        }
        _game.Combat.ClearSandboxEffects();
        _game.Network.ClearSandboxAlerts();
        _game.World.RebuildSpatial();
        _game.World.QueueRedraw();
    }
}
