using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace SpaceFleet;

public partial class BlueprintLibrary : Node
{
    [Signal] public delegate void LibraryChangedEventHandler();
    public List<Blueprint> Blueprints { get; } = new();
    public string LastError { get; private set; } = "";
    public string StoragePath { get; set; } = "user://blueprints-v04.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public void LoadLibrary()
    {
        Blueprints.Clear(); LastError = ""; bool loadedFromDisk = false;
        if (FileAccess.FileExists(StoragePath))
        {
            try
            {
                var stock = FleetCatalogue.Defaults().ToDictionary(b => b.Id);
                using var file = FileAccess.Open(StoragePath, FileAccess.ModeFlags.Read);
                var loaded = JsonSerializer.Deserialize<List<Blueprint>>(file.GetAsText());
                if (loaded != null)
                {
                    loadedFromDisk = true;
                    foreach (var blueprint in loaded.Where(b => b != null && b.Modules != null && b.Validate() == ""))
                    {
                        if (stock.TryGetValue(blueprint.Id,out var standard) && blueprint.Tier == standard.Tier)
                        {
                            standard.SetProductionSlots(blueprint.ProductionSlots().Where(s => s >= 0 && s < MatchRules.Slots(standard.Tier)));
                            if (standard.Slot >= 0 && !Blueprints.Any(b => b.Id == standard.Id)) Blueprints.Add(standard);
                            continue;
                        }
                        blueprint.Id = Guid.TryParse(blueprint.Id,out var id) ? id.ToString("N") : Guid.NewGuid().ToString("N");
                        if (Blueprints.Any(b => b.Id == blueprint.Id)) blueprint.Id = Guid.NewGuid().ToString("N");
                        Blueprints.Add(UpgradeLegacyTemplate(blueprint));
                    }
                }
            }
            catch (Exception ex) { LastError = L.T("Не удалось прочитать чертежи: ") + ex.Message; GD.PushWarning(LastError); }
        }
        if (!loadedFromDisk) Blueprints.AddRange(new[] { Scout(), Frigate(), Cruiser() });
        EmitSignal(SignalName.LibraryChanged);
    }
    public bool Save(Blueprint blueprint)
    {
        var copy = blueprint.Copy(); copy.Name = copy.Name.Trim();
        LastError = ValidateSave(copy);
        if (LastError != "") return false;
        var index = Blueprints.FindIndex(b => b.Id == copy.Id);
        var next = Blueprints.Select(b => b.Copy()).ToList();
        if (copy.Tier is >= 1 and <= 3 && copy.Slot >= 0)
        {
            var slots = copy.ProductionSlots().ToHashSet();
            foreach (var other in next.Where(b => b.Id != copy.Id && b.Tier == copy.Tier))
                other.SetProductionSlots(other.ProductionSlots().Where(s => !slots.Contains(s)));
        }
        if (index >= 0) next[index] = copy; else next.Add(copy);
        next.RemoveAll(b => IsStock(b) && b.Slot < 0);
        return Persist(next);
    }
    public string ValidateSave(Blueprint blueprint)
    {
        string error = blueprint.Tier == 0 ? blueprint.Validate() : blueprint.ValidateStrategic(); if (error != "") return error;
        if (blueprint.Tier > 0 && (blueprint.Slot < -1 || blueprint.ProductionSlots().Any(s => s < 0 || s >= MatchRules.Slots(blueprint.Tier)))) return L.T("Недопустимый слот верфи.");
        return !IsStock(blueprint) && Blueprints.Any(b => !IsStock(b) && b.Id != blueprint.Id && b.Name.Equals(blueprint.Name.Trim(),StringComparison.OrdinalIgnoreCase))
            ? L.T("Такое имя уже занято другим чертежом. Выберите другое имя.") : "";
    }
    public string UniqueName(string proposed)
    {
        string stem = string.IsNullOrWhiteSpace(proposed) ? L.T("Мой корабль") : proposed.Trim();
        stem = stem[..Math.Min(28,stem.Length)];
        string name = stem;
        for (int number = 2; Blueprints.Any(b => !IsStock(b) && b.Name.Equals(name,StringComparison.OrdinalIgnoreCase)); number++)
        {
            string suffix = $" ({number})"; name = stem[..Math.Min(stem.Length,28 - suffix.Length)].TrimEnd() + suffix;
        }
        return name;
    }
    public Blueprint? Duplicate(Blueprint source)
    {
        var copy = source.Copy(); copy.Id = Guid.NewGuid().ToString("N"); copy.SetProductionSlots(Array.Empty<int>());
        string stem = source.DisplayName.Trim(); string suffix = L.T(" (копия)");
        copy.Name = UniqueName(stem[..Math.Min(stem.Length,28 - suffix.Length)].TrimEnd() + suffix);
        return Save(copy) ? copy : null;
    }
    public Blueprint? ActiveDesign(int tier,int slot) =>
        Blueprints.FirstOrDefault(b => b.Tier == tier && b.ProductionSlots().Contains(slot) && b.ValidateStrategic() == "");

    public IEnumerable<Blueprint> DesignsForTier(int tier) =>
        Blueprints.Where(b => !IsStock(b) && b.Tier == tier && b.ValidateStrategic() == "")
            .Concat(FleetCatalogue.Defaults().Where(b => b.Tier == tier));

    public static bool IsStock(Blueprint design) => design.Id.StartsWith("stock-",StringComparison.Ordinal);

    public bool AssignSlot(Blueprint design,int tier,int slot)
    {
        var original = ActiveDesign(tier,slot);
        if (IsStock(design) &&
            FleetCatalogue.Defaults().Where(b => b.Tier == tier).ElementAt(slot).Id == design.Id)
        {
            if (original == null) return true;
            var archived = original.Copy();
            archived.SetProductionSlots(archived.ProductionSlots().Where(s => s != slot));
            return Save(archived);
        }
        var chosen = design.Copy();
        var current = Blueprints.FirstOrDefault(b => b.Id == design.Id && b.Tier == tier);
        chosen.SetProductionSlots((current?.ProductionSlots() ?? Array.Empty<int>()).Append(slot));
        chosen.Tier = tier;
        return Save(chosen);
    }
    public bool Delete(string id)
    {
        if (!Blueprints.Any(b => b.Id == id)) { LastError = L.T("Этот чертёж уже удалён."); return false; }
        return Persist(Blueprints.Where(b => b.Id != id).Select(b => b.Copy()).ToList());
    }
    private bool Persist(List<Blueprint> next)
    {
        try
        {
            using (var file = FileAccess.Open(StoragePath + ".tmp", FileAccess.ModeFlags.Write))
            {
                if (file == null) throw new InvalidOperationException(FileAccess.GetOpenError().ToString());
                file.StoreString(JsonSerializer.Serialize(next, JsonOptions));
            }
            var error = DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(StoragePath + ".tmp"), ProjectSettings.GlobalizePath(StoragePath));
            if (error != Error.Ok) throw new InvalidOperationException(error.ToString());
            Blueprints.Clear(); Blueprints.AddRange(next); LastError = ""; EmitSignal(SignalName.LibraryChanged); return true;
        }
        catch (Exception ex) { LastError = L.T("Ошибка сохранения: ") + ex.Message; return false; }
    }
    private static ModulePlacement M(ModuleKind kind, int x, int y, int rotation = 0) => new() { Kind = kind, X = x, Y = y, Rotation = rotation };
    // Only exact bundled designs are upgraded; user edits and user names are preserved.
    internal static Blueprint UpgradeLegacyTemplate(Blueprint source)
    {
        foreach (var current in new[] { Scout(),Frigate(),Cruiser() })
        {
            if (source.Name != current.Name) continue;
            var legacy = current.Copy();
            legacy.Modules.RemoveAll(m => m.Kind is ModuleKind.Ammo or ModuleKind.Missile or ModuleKind.Flak or ModuleKind.Shield);
            if (current.Name == L.T("Вектор")) legacy.Modules.RemoveAll(m => m.Kind == ModuleKind.Armor && m.X == 2 && m.Y == 1);
            if (current.Name == L.T("Бастион"))
            {
                legacy.Modules.RemoveAll(m => m.Kind == ModuleKind.Battery && m.X == -3);
                foreach (var module in legacy.Modules)
                {
                    if (module.Kind == ModuleKind.Armor && module.X == 1 && Math.Abs(module.Y) == 2) module.Kind = ModuleKind.Turret;
                    if (module.Kind == ModuleKind.Armor && module.X == 3 && module.Y == 0) module.Kind = ModuleKind.Laser;
                }
            }
            if (source.Modules.Count == legacy.Modules.Count && source.Modules.All(m => legacy.Modules.Any(n => m.Kind == n.Kind && m.Cell == n.Cell && m.Rotation == n.Rotation && m.Mirrored == n.Mirrored))) { current.Id = source.Id; return current; }
        }
        return source.Copy();
    }
    public static Blueprint Scout() => new() { Name = L.T("Стриж"), Modules = new()
    {
        M(ModuleKind.Hull,0,0), M(ModuleKind.Engine,-1,0), M(ModuleKind.Engine,-1,1),
        M(ModuleKind.Armor,0,-1), M(ModuleKind.Armor,0,1), M(ModuleKind.Turret,1,0), M(ModuleKind.Ammo,-1,-1)
    }};
    public static Blueprint Frigate() => new() { Name = L.T("Вектор"), Modules = new()
    {
        M(ModuleKind.Hull,0,0), M(ModuleKind.Hull,-1,0), M(ModuleKind.Armor,1,0),
        M(ModuleKind.Armor,0,-1), M(ModuleKind.Armor,0,1), M(ModuleKind.Engine,-2,0),
        M(ModuleKind.Engine,-1,-1), M(ModuleKind.Engine,-1,1), M(ModuleKind.Turret,1,-1),
        M(ModuleKind.Turret,1,1), M(ModuleKind.Laser,2,0), M(ModuleKind.Battery,0,2),
        M(ModuleKind.Ammo,-2,1), M(ModuleKind.Missile,0,-2), M(ModuleKind.Armor,2,1), M(ModuleKind.Flak,3,1), M(ModuleKind.Shield,-2,-1)
    }};
    public static Blueprint Cruiser() => new() { Name = L.T("Бастион"), Modules = new()
    {
        M(ModuleKind.Hull,0,0), M(ModuleKind.Hull,-1,0), M(ModuleKind.Hull,1,0),
        M(ModuleKind.Armor,0,-1), M(ModuleKind.Armor,0,1), M(ModuleKind.Armor,1,-1), M(ModuleKind.Armor,1,1),
        M(ModuleKind.Armor,-1,-1), M(ModuleKind.Armor,-1,1), M(ModuleKind.Armor,2,0),
        M(ModuleKind.Engine,-2,-1), M(ModuleKind.Engine,-2,0), M(ModuleKind.Engine,-2,1),
        M(ModuleKind.Engine,-1,2), M(ModuleKind.Engine,-1,-2),
        M(ModuleKind.Turret,0,-2), M(ModuleKind.Turret,0,2), M(ModuleKind.Armor,1,-2), M(ModuleKind.Armor,1,2),
        M(ModuleKind.Laser,2,-1), M(ModuleKind.Laser,2,1), M(ModuleKind.Armor,3,0),
        M(ModuleKind.Battery,-2,-2), M(ModuleKind.Battery,-2,2), M(ModuleKind.Battery,-3,0),
        M(ModuleKind.Ammo,-3,-1), M(ModuleKind.Ammo,-3,1), M(ModuleKind.Missile,2,-2),
        M(ModuleKind.Missile,2,2), M(ModuleKind.Flak,3,-1), M(ModuleKind.Flak,3,1), M(ModuleKind.Shield,-1,3)
    }};
}
