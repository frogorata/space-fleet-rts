using Godot;
using System;
using System.Linq;
using System.Text;

namespace SpaceFleet;

// Run in an isolated user data directory. Exercise the real settings menu and scene reload.
public partial class LanguageChecks : Node
{
    private static int _step;
    private static void Check(bool success,string label)
    {
        if (!success) throw new InvalidOperationException(label);
        GD.Print("LANGUAGE PASS · " + label);
    }

    public async void Run(GameManager game)
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            bool startRussian = OS.GetCmdlineUserArgs().Contains("--legacy-profile");
            bool russian = startRussian ^ (_step == 1);
            Check(L.Language == (russian ? "ru" : "en"),$"Profile language {L.Language} · step {_step}");
            Check(game.Menus.FindChildren("*","Button",true,false).OfType<Button>()
                .Any(b => b.Text == (russian ? "Играть" : "Play")),"Main menu");
            var interceptor = ModuleCatalog.Get(ModuleKind.Interceptor);
            Check(L.T(interceptor.DisplayName) == (russian ? "Защитный лазер" : "Point-defense laser") &&
                L.T("Выключить ремонт") == (russian ? "Выключить ремонт" : "Disable repairs") &&
                L.T(StrategicEconomy.NameOf(InstallationKind.Interceptor)) == (russian ? "Лазерный перехватчик" : "Laser interceptor"),
                "Localized defense and repair controls");
            var builder = FleetCatalogue.Builder();
            Check(builder.DisplayName == (russian ? "Сборщик" : "Builder") && builder.Id == "stock-t1-Сборщик","Stable stock ID");
            var custom = new Blueprint { Name = "Сборщик" };
            Check(custom.DisplayName == custom.Name && L.ReadMessage(L.Message("Приоритет ремонта · {0} #{1:00}",custom,7))
                .EndsWith("Сборщик #07"),"User name preserved in notification");
            foreach (var (key,text) in English.Text)
                if (CompositeFormat.Parse(text).MinimumArgumentCount != CompositeFormat.Parse(key).MinimumArgumentCount)
                    throw new InvalidOperationException(key);
            Check(L.ReadMessage(L.Message("Ремонт · {0}","Турель")) ==
                (russian ? "Ремонт · Турель" : "Repairing · Turret"),"Localized notification");
            if (++_step == 3) { game.QuitGame(); return; }
            game.Menus.ShowSettings();
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            var menu = (OptionButton)game.Menus.FindChild("Language",true,false);
            Check(!menu.Disabled && menu.Selected == (russian ? 1 : 0),"Language selector");
            menu.Select(russian ? 0 : 1);
            menu.EmitSignal(OptionButton.SignalName.ItemSelected,menu.Selected);
            game.Menus.FindChildren("*","Button",true,false).OfType<Button>()
                .Single(b => b.Text == (russian ? "Сохранить и назад" : "Save and back")).EmitSignal(Button.SignalName.Pressed);
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); game.QuitGame(1); }
    }
}
