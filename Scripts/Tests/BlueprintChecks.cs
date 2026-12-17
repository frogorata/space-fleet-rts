using Godot;
using System;
using System.Linq;
using System.Text.Json;

namespace SpaceFleet;

/// <summary>Persistence and actual designer actions, using an isolated blueprint library.</summary>
public partial class BlueprintChecks : Node
{
    private int _passed;
    private void Check(bool condition,string name)
    {
        if (!condition) throw new InvalidOperationException("FAIL BLUEPRINT: " + name);
        GD.Print("PASS BLUEPRINT: " + name); _passed++;
    }
    public async void Run(GameManager game)
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            game.AI.Enabled = false; game.SetModal(true);
            var library = game.Library;
            var legacy = BlueprintLibrary.Scout(); legacy.Name = "Старый пользовательский";
            using (var file = FileAccess.Open(library.StoragePath,FileAccess.ModeFlags.Write))
            {
                if (file == null) throw new InvalidOperationException(FileAccess.GetOpenError().ToString());
                file.StoreString(JsonSerializer.Serialize(new[] { new { legacy.Name,legacy.Modules } }));
            }
            library.LoadLibrary();
            Check(library.Blueprints.Count == 1 && Guid.TryParse(library.Blueprints[0].Id,out _),"legacy JSON without IDs still loads");
            var original = library.Blueprints[0].Copy(); string id = original.Id;
            var yard = game.World.YardsFor(Team.Player).First();
            Check(yard.Enqueue(original),"queue captures the original blueprint");
            var ship = game.World.SpawnShip(Team.Player,original,new Vector2(600,400));
            original.Modules[0].Flip(true);
            original.Name = "Переименованный корабль";
            Check(library.Save(original) && library.Blueprints.Count == 1,"rename updates the same entry without duplication");
            library.LoadLibrary();
            Check(library.Blueprints.Single().Modules[0].Mirrored && !yard.Queue[0].Blueprint.Modules[0].Mirrored,"mirror flag round-trips independently of old saves");
            Check(library.Blueprints.Single().Id == id && library.Blueprints.Single().Name == original.Name,"rename and ID persist after reload");
            Check(yard.Queue[0].Blueprint.Name == "Старый пользовательский" && ship.BlueprintName == "Старый пользовательский","existing ships and orders retain their construction snapshot");
            var collision = BlueprintLibrary.Frigate(); collision.Name = original.Name.ToUpperInvariant();
            Check(!library.Save(collision) && library.Blueprints.Count == 1,"new design cannot silently overwrite an existing name");
            var invalid = original.Copy(); invalid.Name = "   ";
            Check(!library.Save(invalid),"empty names are rejected");
            var duplicate = library.Duplicate(original);
            Check(duplicate != null && duplicate.Id != id && library.Blueprints.Count == 2,"explicit copy creates a separate identity");
            if (duplicate == null) throw new InvalidOperationException(library.LastError);
            Check(duplicate.Name != original.Name && duplicate.Name.Length <= 28,"copy has a distinct valid name");
            duplicate.Modules[0].X = 5;
            Check(library.Blueprints.All(b => b.Modules[0].X == 0),"copied module edits do not mutate stored blueprints");
            var conflict = original.Copy(); conflict.Name = library.Blueprints.First(b => b.Id != id).Name;
            Check(!library.Save(conflict) && library.Blueprints.First(b => b.Id == id).Name == original.Name,"rename collision preserves both originals");
            original.Name = "  Новый позывной  ";
            Check(library.Save(original) && library.Blueprints.First(b => b.Id == id).Name == "Новый позывной","saved names are trimmed");
            Check(library.Delete(id) && library.Blueprints.All(b => b.Id != id),"delete removes only the chosen identity");
            library.LoadLibrary();
            Check(library.Blueprints.Count == 1 && library.Blueprints.All(b => b.Id != id),"deleted blueprint stays deleted after reload");
            Check(yard.Queue.Count == 1 && ship.Alive,"deleting a design preserves existing ships and production");
            Check(!library.Delete(id),"deleting a missing blueprint reports an error");
            var designer = game.Hud.Designer; designer.Open(library.Blueprints[0]);
            var name = (LineEdit)designer.FindChild("BlueprintName",true,false);
            var saved = (OptionButton)designer.FindChild("SavedBlueprints",true,false);
            var save = (Button)designer.FindChild("SaveBlueprint",true,false);
            var copy = (Button)designer.FindChild("CopyBlueprint",true,false);
            var delete = (Button)designer.FindChild("DeleteBlueprint",true,false);
            var dialog = (ConfirmationDialog)designer.FindChild("DeleteBlueprintDialog",true,false);
            string selectedId = library.Blueprints[0].Id;
            name.Text = "Изменён в конструкторе"; name.EmitSignal(LineEdit.SignalName.TextChanged,name.Text);
            save.EmitSignal(BaseButton.SignalName.Pressed);
            Check(library.Blueprints.Count == 1 && library.Blueprints[0].Id == selectedId && library.Blueprints[0].Name == name.Text,"designer save renames the selected blueprint");
            Check(saved.Selected == 0 && saved.Text == name.Text,"designer dropdown follows the renamed selection");
            copy.EmitSignal(BaseButton.SignalName.Pressed);
            Check(library.Blueprints.Count == 2 && saved.Selected == 1 && saved.Text == name.Text,"copy button saves and selects the new copy");
            delete.EmitSignal(BaseButton.SignalName.Pressed);
            Check(dialog.Visible && library.Blueprints.Count == 2,"deletion asks for in-game confirmation");
            dialog.EmitSignal(AcceptDialog.SignalName.Canceled); dialog.Hide();
            Check(library.Blueprints.Count == 2,"cancelling deletion preserves the blueprint");
            delete.EmitSignal(BaseButton.SignalName.Pressed); dialog.EmitSignal(AcceptDialog.SignalName.Confirmed); dialog.Hide();
            Check(library.Blueprints.Count == 1 && saved.Selected == 0,"confirming deletion selects the remaining blueprint");
            delete.EmitSignal(BaseButton.SignalName.Pressed); dialog.EmitSignal(AcceptDialog.SignalName.Confirmed); dialog.Hide();
            Check(library.Blueprints.Count == 0 && saved.ItemCount == 0 && delete.Disabled,"last blueprint can be deleted safely");
            library.LoadLibrary(); Check(library.Blueprints.Count == 0,"an intentionally empty library does not restore stock designs");
            var panel = game.Hud.FindChildren("*","",true,false).OfType<ShipyardPanel>().First();
            var plans = (OptionButton)panel.FindChild("ShipyardBlueprints",true,false);
            var build = (Button)panel.FindChild("BuildShip",true,false);
            Check(plans.ItemCount == 0 && build.Disabled,"shipyard handles an empty library");
            var added = BlueprintLibrary.Scout(); added.Name = "После удаления"; Check(library.Save(added),"new blueprint can be saved into an empty library");
            Check(plans.ItemCount == 1 && plans.Text == added.Name,"shipyard refreshes when a new blueprint is created");
            designer.Open(added); name.Text = "Проверка после загрузки"; name.EmitSignal(LineEdit.SignalName.TextChanged,name.Text); save.EmitSignal(BaseButton.SignalName.Pressed);
            library.LoadLibrary(); Check(library.Blueprints.Single().Name == "Проверка после загрузки","reopened designer still renames instead of copying");
            // A failed disk write must leave the visible library intact.
            string path = library.StoragePath; library.StoragePath = "res://Scenes/Main.tscn/blueprints.json";
            string preserved = library.Blueprints[0].Name; var failed = library.Blueprints[0].Copy(); failed.Name = "Не должно сохраниться";
            Check(!library.Save(failed) && library.Blueprints[0].Name == preserved,"failed writes preserve the current library"); library.StoragePath = path;
            yard.Cancel(0); ship.DestroyShip(); game.Hud.CloseModal();
            GD.Print($"ALL {_passed} BLUEPRINT CHECKS PASSED"); game.QuitGame();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); game.QuitGame(1); }
    }
}
