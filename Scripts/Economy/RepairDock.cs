using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class RepairDock : StaticBody2D
{
    public const float BodyRadius = Installation.CollisionRadius;
    public const float ServiceRadius = 350;
    public const float RepairRate = 80;
    internal Installation? Structure { get; set; }
    public Team Team { get; private set; }
    public bool Selected { get; set; }
    public ShipController? ActiveShip { get; private set; }
    public Installation? ActiveBuilding { get; private set; }
    public string Status => L.ReadMessage(StatusKey);
    internal string StatusKey { get; private set; } = "Свободна";
    public int Waiting { get; private set; }
    public int Tier { get; set; } = 1;
    public bool RepairEnabled { get; private set; } = true;
    public float AmmoRate => Tier == 2 ? 30 : 18;
    internal void SetRepair(bool enabled)
    {
        RepairEnabled = enabled;
        ActiveBuilding = _priorityBuilding = null;
        ActiveShip = _priority = null;
        StatusKey = enabled ? "Авторемонт" : "Ремонт выключен";
        QueueRedraw();
    }
    private GameManager _game = null!;
    private float _clock;
    private ShipController? _priority;
    private Installation? _priorityBuilding;

    private bool CanService(Installation target) => target.Team == Team && target.Dock != this &&
        target.NeedsRepair && Position.DistanceSquaredTo(target.Position) <= ServiceRadius*ServiceRadius &&
        !_game.Strategy.Dismantling(target);

    public string Prioritize(Installation target)
    {
        if (!RepairEnabled) return "Ремонт выключен";
        if (target.Dock == this) return "Для ремонта самой станции нужен сборщик или другая станция.";
        if (!target.NeedsRepair) return "Постройка исправна.";
        if (!CanService(target)) return L.Message("Нужна своя постройка в радиусе {0:0} без разбора.",ServiceRadius);
        _priority = null;
        _priorityBuilding = target;
        return L.Message("Приоритет ремонта · {0}",target.TitleKey);
    }

    public void Prioritize(ShipController ship)
    {
        if (ship.Team != Team || (!ship.NeedsAmmo && (!RepairEnabled || !ship.NeedsRepair))) return;
        _priority = ship;
        _priorityBuilding = null;
        if (ship.Position.DistanceTo(Position) > ServiceRadius)
        {
            _game.Strategy.Cancel(ship);
            ship.RepairStation = this;
            ship.GiveOrder(OrderKind.Repair,Staging);
        }
    }
    public void Initialize(GameManager game,Team team,Vector2 at)
    {
        _game = game; Team = team; Position = at; CollisionLayer = 1; CollisionMask = 1;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = BodyRadius } });
    }
    public Vector2 Staging => Position + new Vector2(Team == Team.Player ? 360 : -360,-80);
    public override void _PhysicsProcess(double delta)
    {
        if (_game.Finished || _game.Network.IsClient) return;
        _clock += (float)delta; if (_clock < .25f) return; float dt = _clock; _clock = 0;
        if (_game.Rules.Strategic)
        {
            ServiceNearby(dt);
            return;
        }
        foreach (var nearby in _game.World.Ships)
            if (nearby.Alive && nearby.Team == Team && nearby.NeedsAmmo && Position.DistanceSquaredTo(nearby.Position) <= ServiceRadius * ServiceRadius)
                nearby.RefillAmmo(AmmoRate * dt);
        var requested = _game.World.Ships.Where(s => s.Team == Team && s.Order == OrderKind.Repair && s.Alive &&
            (s.RepairStation == this || (!_game.Rules.Strategic && s.RepairStation == null))).OrderBy(s => s.Serial).ToArray();
        Waiting = requested.Length;
        if (ActiveShip == null || !GodotObject.IsInstanceValid(ActiveShip) || !requested.Contains(ActiveShip)) ActiveShip = requested.FirstOrDefault();
        var ship = ActiveShip;
        if (ship == null) { StatusKey = "Свободна"; QueueRedraw(); return; }
        Vector2 berth = _game.World.NavigablePosition(Position + new Vector2(Team == Team.Player ? 1 : -1,0) * (BodyRadius + ship.DesignRadius + 45),ship.DesignRadius + 10);
        ship.SetRepairDestination(berth);
        if (!ship.NeedsRepair && ship.NeedsAmmo) StatusKey = "Пополнение боезапаса";
        else if (!ship.NeedsRepair)
        {
            ship.CompleteOrder();
            if (ship.Order == OrderKind.Idle) ship.GiveOrder(OrderKind.Move,_game.World.NavigablePosition(Staging + new Vector2(0,ship.Serial % 3 * 110),ship.Radius));
            if (Team == _game.LocalTeam) _game.Hud?.Notify(L.F("{0} #{1:00}: ремонт завершён.",ship.BlueprintName,ship.Serial));
            ActiveShip = null; StatusKey = "Ремонт завершён";
        }
        else if (ship.Position.DistanceTo(berth) > 50 || ship.Velocity.Length() > 35) StatusKey = L.Message("Ожидает #{0:00}",ship.Serial);
        else if (_game.Elapsed - ship.LastDamaged < 4) StatusKey = "Под огнём: ремонт приостановлен";
        else StatusKey = ship.RepairStep((Tier == 2 ? 150 : RepairRate) * dt) > 0 ? L.Message("Ремонт #{0:00}",ship.Serial) : "Нужны ресурсы / свободное место";
        QueueRedraw();
    }
    private void ServiceNearby(float dt)
    {
        bool Assigned(ShipController ship) => ship.Order == OrderKind.Repair && ship.RepairStation == this;
        bool Nearby(ShipController ship) => Position.DistanceSquaredTo(ship.Position) <= ServiceRadius * ServiceRadius;
        if (!GodotObject.IsInstanceValid(_priority) || !_priority!.NeedsRepair || (!Nearby(_priority) && !Assigned(_priority)))
            _priority = null;
        ShipController? target = null;
        int best = 0;
        Waiting = 0;
        foreach (var ship in _game.World.Ships)
        {
            if (!ship.Alive || ship.Team != Team) continue;
            bool assigned = Assigned(ship);
            if (ship.NeedsAmmo && Nearby(ship)) ship.RefillAmmo(AmmoRate * dt);
            if ((!RepairEnabled || !ship.NeedsRepair) && !ship.NeedsAmmo)
            {
                if (assigned) { ship.RepairStation = null; ship.CompleteOrder(); }
                continue;
            }
            if (assigned)
            {
                Waiting++;
                if (!Nearby(ship))
                {
                    var direction = (ship.Position - Position).Normalized();
                    ship.SetRepairDestination(Position + direction * (ServiceRadius * .65f));
                    continue;
                }
                ship.SetRepairDestination(ship.Position);
            }
            if (!RepairEnabled || !ship.NeedsRepair || !Nearby(ship) || _game.Elapsed - ship.LastDamaged < 4) continue;
            int rank = ship == _priority ? 4 : assigned ? 3 : ship == ActiveShip ? 2 : 1;
            if (rank <= best) continue;
            best = rank;
            target = ship;
        }
        if (!RepairEnabled) return;
        if (!GodotObject.IsInstanceValid(_priorityBuilding) || !CanService(_priorityBuilding!) ||
            !_game.Strategy.Installations.Contains(_priorityBuilding!)) _priorityBuilding = null;
        Installation? building = null;
        foreach (var item in _game.Strategy.Installations)
        {
            if (!CanService(item) || item.UnderFire) continue;
            int rank = item == _priorityBuilding ? 4 : item == ActiveBuilding ? 2 : 1;
            if (rank <= best) continue;
            best = rank;
            building = item;
        }
        ActiveBuilding = building;
        ActiveShip = building == null ? target : null;
        if (building != null)
            StatusKey = building.RepairStep((Tier == 2 ? 150 : RepairRate)*dt) > 0
                ? L.Message("Ремонт · {0}",building.TitleKey) : "Нужен сплав";
        else if (target == null) StatusKey = Waiting > 0 ? "Ожидает корабль" : "Авторемонт";
        else StatusKey = target.RepairStep((Tier == 2 ? 150 : RepairRate) * dt) > 0
            ? L.Message("Ремонт #{0:00}",target.Serial) : "Нужны сплав или место";
        QueueRedraw();
    }

    public void ApplyReplica(string status,int waiting,ShipController? target,Installation? building = null,bool enabled = true)
    {
        RepairEnabled = enabled;
        StatusKey = status; Waiting = waiting; ActiveShip = target; ActiveBuilding = building; QueueRedraw();
    }
    public override void _Ready() => TextureFilter = TextureFilterEnum.Nearest;
    public override void _Draw()
    {
        var color = ModuleCatalog.ColorFor(Team);
        StationPainter.Repair(this,color,Tier);
        if (Selected && _game.Rules.Strategic)
            DrawArc(Vector2.Zero,ServiceRadius,0,Mathf.Tau,96,new Color(VisualStyle.Cyan,.52f),2,true);
        if (GodotObject.IsInstanceValid(ActiveBuilding) && ActiveBuilding is { Alive:true } target)
            DrawDashedLine(Vector2.Zero,target.Position-Position,new Color(VisualStyle.Cyan,.85f),2,8);
        if (Selected && !_game.Rules.Strategic) DrawArc(Vector2.Zero,70,0,Mathf.Tau,40,VisualStyle.Cyan,2,true);
        if (GodotObject.IsInstanceValid(ActiveShip) && ActiveShip is { Alive: true } ship && ship.Position.DistanceTo(Position) <= ServiceRadius)
            DrawDashedLine(Vector2.Zero,ship.Position - Position,new Color(VisualStyle.Cyan,.8f),2,8);
        DrawString(ThemeDB.FallbackFont,new Vector2(-105,-68),Tier == 2 ? L.T("РЕМОНТНАЯ СТАНЦИЯ T2") : L.T("РЕМОНТНАЯ СТАНЦИЯ"),HorizontalAlignment.Center,210,12,color);
    }
}
