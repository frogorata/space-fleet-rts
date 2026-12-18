using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SpaceFleet;

public sealed class ModulePlacement
{
    public ModuleKind Kind { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Rotation { get; set; }
    // Reflect the local Y axis before applying the quarter turns.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Mirrored { get; set; }
    public void Flip(bool leftRight)
    {
        Rotation = ((leftRight ? 6 : 4) - Rotation) % 4;
        Mirrored = !Mirrored;
    }
    [JsonIgnore] public Vector2I Cell => new(X, Y);
    [JsonIgnore] public Vector2I Size => ModuleCatalog.Size(Kind,Rotation);
    [JsonIgnore] public Vector2 Center => (Vector2)Cell + (Vector2)(Size - Vector2I.One) * .5f;
    public float RadiusFrom(Vector2 origin) => ((Center-origin).Abs() + (Vector2)Size * .5f).Length() * ModuleCatalog.CellSize;
    [JsonIgnore] public Rect2I Bounds => new(Cell,Size);
    [JsonIgnore] public bool Inside => X >= -5 && Y >= -5 && X <= 6 - Size.X && Y <= 6 - Size.Y;
    public bool Touches(ModulePlacement other)
    {
        var a = Bounds; var b = other.Bounds;
        int dx = Math.Max(a.Position.X,b.Position.X) - Math.Min(a.End.X,b.End.X);
        int dy = Math.Max(a.Position.Y,b.Position.Y) - Math.Min(a.End.Y,b.End.Y);
        return dx == 0 && dy < 0 || dy == 0 && dx < 0;
    }
    public IEnumerable<Vector2I> Cells()
    {
        var size = Size;
        for (int y=0;y<size.Y;y++)
        for (int x=0;x<size.X;x++) yield return Cell + new Vector2I(x,y);
    }
    public ModulePlacement Copy() => new() { Kind = Kind, X = X, Y = Y, Rotation = Rotation, Mirrored = Mirrored };
}

public readonly record struct ShipStats(float Hp, float Mass, float Thrust, float Speed, float Acceleration, float Dps, int Cost, float BuildTime, float ReloadBonus);

public sealed class Blueprint
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = L.T("Новый корабль");
    [JsonIgnore] public string DisplayName => BlueprintLibrary.IsStock(this) ? L.T(Name) : Name;
    public int Tier { get; set; }
    public int Slot { get; set; } = -1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? AdditionalSlots { get; set; }
    public List<ModulePlacement> Modules { get; set; } = new();
    // Keep the pivot fixed as parts detach or get repaired. Editor cells are unchanged.
    [JsonIgnore] public Vector2 Pivot
    {
        get
        {
            if (Modules.Count==0) return Vector2.Zero;
            var bounds=Modules[0].Bounds;
            foreach (var m in Modules) bounds=bounds.Merge(m.Bounds);
            return (Vector2)bounds.Position+(Vector2)(bounds.Size-Vector2I.One)*.5f;
        }
    }
    [JsonIgnore] public float Radius
    {
        get
        {
            var center=Pivot;
            float radius=12;
            foreach (var part in Modules) radius=Mathf.Max(radius,part.RadiusFrom(center));
            return radius;
        }
    }
    public Blueprint Copy() => new()
    {
        Id = Id, Name = Name, Tier = Tier, Slot = Slot,
        AdditionalSlots = AdditionalSlots?.ToList(),
        Modules = Modules.Select(x => x.Copy()).ToList()
    };
    public IEnumerable<int> ProductionSlots()
    {
        if (Slot >= 0) yield return Slot;
        if (AdditionalSlots == null) yield break;
        foreach (int slot in AdditionalSlots) yield return slot;
    }

    public void SetProductionSlots(IEnumerable<int> slots)
    {
        int[] assigned = slots.Distinct().Order().ToArray();
        Slot = assigned.Length == 0 ? -1 : assigned[0];
        AdditionalSlots = assigned.Length > 1 ? assigned.Skip(1).ToList() : null;
    }
    [JsonIgnore] public int CellCount => Modules.Sum(m => m.Size.X * m.Size.Y);
    public ShipStats Stats() => Calculate(Modules.Select(m => ModuleCatalog.Get(m.Kind)));
    public static ShipStats Calculate(IEnumerable<ModuleDefinition> modules)
    {
        var list = modules.ToList();
        float mass = list.Sum(m => m.Mass), thrust = list.Sum(m => m.Thrust);
        float bonus = 1 + Math.Min(6, list.Count(m => m.Kind == ModuleKind.Battery)) * .12f;
        int cost = list.Sum(m => m.Cost);
        float acceleration = mass > 0 ? thrust / mass * 4 : 0;
        float speed = thrust > 0 ? Math.Clamp(60 + thrust / Math.Max(mass, 1) * 4, 75, 340) : 0;
        bool ammo = list.Any(m => m.Kind == ModuleKind.Ammo), energy = list.Any(m => m.Kind == ModuleKind.Battery);
        return new(list.Sum(m => m.HitPoints), mass, thrust, speed, acceleration,
            list.Where(m => ModuleCatalog.EnergyCost(m.Kind) > 0 ? energy : !ModuleCatalog.NeedsAmmo(m.Kind) || ammo).Sum(m => m.Damage / m.Reload) * bonus,
            cost, 3 + cost / 42f, bonus);
    }
    public string Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 28) return L.T("Имя должно содержать от 1 до 28 символов.");
        if (Modules == null || Modules.Count == 0 || Modules.Count > ModuleCatalog.MaxModules) return L.T("Разместите от 1 до 56 клеток.");
        if (Modules.Any(m => m == null || !Enum.IsDefined(m.Kind) || m.Rotation < 0 || m.Rotation > 3 || !m.Inside)) return L.T("Детали должны быть внутри сетки 11×11.");
        int count = CellCount;
        if (count > ModuleCatalog.MaxModules) return L.T("Разместите от 1 до 56 клеток.");
        var cells = Modules.SelectMany(m => m.Cells()).ToHashSet();
        if (cells.Count != count) return L.T("Детали не могут накладываться.");
        var hull = Modules.FirstOrDefault(m => ModuleCatalog.IsHull(m.Kind));
        if (hull == null) return L.T("Нужен хотя бы один корпус.");
        var connected = ConnectedTo(new[] { hull.Cell }, cells);
        if (connected.Count != count) return L.T("Все детали должны соединяться с корпусом по сторонам.");
        foreach (var weapon in Modules.Where(m => ModuleCatalog.IsWeapon(m.Kind)))
            if (!Modules.Any(m => (ModuleCatalog.IsHull(m.Kind) || ModuleCatalog.IsArmor(m.Kind)) && m.Touches(weapon)))
                return L.T("Оружие должно касаться корпуса или брони по стороне.");
        if (!Modules.Any(m => m.Kind == ModuleKind.Engine)) return L.T("Добавьте двигатель.");
        return "";
    }
    public string ValidateStrategic()
    {
        string error = Validate();
        if (error != "") return error;
        if (!MatchRules.ValidTier(Tier)) return L.T("Выберите класс T1–T3.");
        if (Modules.Count(m => m.Kind == ModuleKind.Cockpit) != 1) return L.T("Установите одну кабину пилота.");
        if (!Modules.Any(m => m.Kind == ModuleKind.Battery)) return L.T("Для работы корабля нужна батарея.");
        foreach (var part in Modules.Where(p => ModuleCatalog.IsWeapon(p.Kind) || p.Kind is ModuleKind.Cockpit or ModuleKind.Fabricator))
            if (!Modules.Any(m => ModuleCatalog.IsHull(m.Kind) && m.Touches(part)))
                return L.T("Оружие, кабину и строительный модуль крепите непосредственно к каркасу.");
        int required = Modules.Max(m => ModuleCatalog.Tier(m.Kind));
        if (Tier < required) return L.F("Для этого модуля нужен класс T{0}.",required);
        if (CellCount > MatchRules.Parts(Tier)) return L.F("T{0}: максимум {1} клеток.",Tier,MatchRules.Parts(Tier));
        if (Modules.Count(m => m.Kind == ModuleKind.Shield) > MatchRules.Shields(Tier)) return L.F("T{0}: максимум {1} щитов.",Tier,MatchRules.Shields(Tier));
        if (Stats().Cost > MatchRules.Budget(Tier)) return L.F("T{0}: бюджет {1}.",Tier,MatchRules.Budget(Tier));
        return "";
    }
    public string SupplyWarning()
    {
        var warnings = new List<string>();
        if (Modules.Any(m => ModuleCatalog.NeedsAmmo(m.Kind)) && !Modules.Any(m => m.Kind == ModuleKind.Ammo)) warnings.Add(L.T("Пушки, ракеты и зенитки отключены: нужен блок боезапаса."));
        if (Modules.Any(m => ModuleCatalog.EnergyCost(m.Kind) > 0 || m.Kind == ModuleKind.Shield) && !Modules.Any(m => m.Kind == ModuleKind.Battery)) warnings.Add(L.T("Энергетическое оружие и щиты отключены. Нужна батарея."));
        return string.Join("\n",warnings);
    }
    public static int Manhattan(Vector2I a, Vector2I b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    private static readonly Vector2I[] Neighbors = { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };
    public static HashSet<Vector2I> ConnectedTo(IEnumerable<Vector2I> roots, IEnumerable<Vector2I> cells)
    {
        var available = cells.ToHashSet();
        var visited = new HashSet<Vector2I>();
        var queue = new Queue<Vector2I>(roots.Where(available.Contains));
        while (queue.TryDequeue(out var cell))
        {
            if (!visited.Add(cell)) continue;
            foreach (var delta in Neighbors)
                if (available.Contains(cell + delta) && !visited.Contains(cell + delta)) queue.Enqueue(cell + delta);
        }
        return visited;
    }
}
