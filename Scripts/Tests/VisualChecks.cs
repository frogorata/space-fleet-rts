using Godot;
using System.Linq;
using System.Threading.Tasks;

namespace SpaceFleet;

/// <summary>Render QA frames with the real Windows renderer. Activated only by --capture-qa.</summary>
public partial class VisualChecks : Node
{
    private async Task Frames(int count) { for (int i = 0; i < count; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
    private async Task Capture(string name)
    {
        for (int i = 0; i < 5; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        var error = image.SavePng("res://Artifacts/" + (L.Language == "en" ? "en-" : "") + name + ".png");
        GD.Print($"QA FRAME: {name} ({error})");
    }
    public async void Run(GameManager game)
    {
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
        game.AI.Enabled = false;
        game.Menus.ShowMain(); await Capture("00-main-menu");
        game.Menus.ShowLevels(); await Capture("00-levels");
        game.Menus.ShowMain(); game.Menus.ShowSettings(); await Capture("00-settings");
        game.Settings.DarkTheme = true; UiKit.ApplyTheme(GetTree().Root,true); await Capture("11-dark-settings");
        game.Menus.ShowLevels(); await Capture("12-dark-levels"); game.Menus.ShowSettings();
        game.Menus.CloseToMatch();
        Vector2 station = game.World.Bases[0].Position;
        var cruiser = game.World.SpawnShip(Team.Player,BlueprintLibrary.Cruiser(),station + new Vector2(620,150));
        game.World.SpawnShip(Team.Player,BlueprintLibrary.Frigate(),station + new Vector2(550,-180));
        await Capture("01-battlefield");
        await Capture("13-dark-battlefield");
        game.Camera.Focus(game.World.MapSize / 2); await Frames(40); await Capture("14-dark-asteroid-belt"); game.Camera.Focus(station + new Vector2(560,0)); await Frames(30);
        game.Settings.DarkTheme = false; UiKit.ApplyTheme(GetTree().Root,false);
        game.TogglePause(); await Capture("02-pause");
        using var zoomOut = new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown,Pressed = true };
        using var zoomIn = new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp,Pressed = true };
        for (int i = 0; i < 10; i++) game.Camera._UnhandledInput(zoomOut);
        game.Camera.Focus(station + new Vector2(850,0)); await Frames(30); await Capture("03-fleet-lod");
        for (int i = 0; i < 10; i++) game.Camera._UnhandledInput(zoomIn);
        game.Camera.Focus(station + new Vector2(560,0)); await Frames(30); game.TogglePause();
        game.Hud.Designer.Open(game.Library.Blueprints.FirstOrDefault(b => b.Name == "Бастион") ?? BlueprintLibrary.Cruiser()); await Capture("04-designer"); game.Hud.CloseModal();
        game.Economy.Refund(Team.Player,5000); game.World.TryBuildYard(Team.Player,station + new Vector2(30,-520),out _);
        Engine.TimeScale = 8; float until = game.Elapsed + 11;
        while (game.Elapsed < until) await Frames(1); Engine.TimeScale = 1;
        foreach (var yard in game.World.YardsFor(Team.Player)) yard.Enqueue(BlueprintLibrary.Scout());
        game.InputController.SelectYard(System.Linq.Enumerable.Last(game.World.YardsFor(Team.Player)));
        await Frames(15); await Capture("05-shipyards");
        DisplayServer.WindowSetSize(new Vector2I(1280,720)); await Frames(15); await Capture("06-window-1280");
        game.Hud.Designer.Open(game.Library.Blueprints.FirstOrDefault(b => b.Name == "Вектор") ?? BlueprintLibrary.Frigate()); await Capture("15-designer-1280"); game.Hud.CloseModal();
        game.TogglePause(); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen); await Frames(20); await Capture("07-fullscreen-pause");
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1440,900)); await Frames(15); game.TogglePause();
        game.InputController.Select(new[] { cruiser }); game.InputController.StoreGroup(1); game.InputController.Command(cruiser.Position + new Vector2(350,-200),false); game.InputController.Command(cruiser.Position + new Vector2(500,150),false,true); game.TogglePause(); await Capture("16-fleet-groups-route"); game.TogglePause();
        cruiser.Modules.First(m => m.Definition.Damage > 0).Damage(999);
        game.InputController.RepairSelected(); game.InputController.SelectRepairDock(game.World.RepairDocks.First(d => d.Team == Team.Player)); await Capture("17-repair-dock");
        game.Hud.ShowHelp(); await Capture("08-help"); game.Hud.CloseModal();
        var enemy = game.World.SpawnShip(Team.Enemy,BlueprintLibrary.Cruiser(),cruiser.Position + new Vector2(350,0));
        game.Camera.Focus((cruiser.Position + enemy.Position) / 2); await Frames(30);
        game.Combat.Fire(cruiser.Position,enemy,enemy.AimPoint(cruiser.Position),48,Team.Player,true); await Capture("09-combat");
        game.World.Bases[1].ReceiveHit(100000,Vector2.Zero,game.World.Bases[1].Position); await Capture("10-victory");
        game.QuitGame();
    }
    public async void RunStrategy(GameManager game)
    {
        game.AI.Enabled = false;
        if (OS.GetCmdlineUserArgs().Contains("--report-preview"))
        {
            await Frames(3);
            UiKit.ApplyTheme(GetTree().Root,true);
            game.Report.History.Clear();
            for (int i=0;i<172;i++)
            {
                var totals = new MatchReport.Totals[game.Rules.PositionCount];
                for (int j=0;j<totals.Length;j++)
                {
                    int mines = Mathf.Max(0,i / (21 + j*2) - (i > 120 ? 2 : 0));
                    totals[j] = new(5 + mines*9,232 + i*(38+j*2) - (i>90 ? 1700 : 0),
                        320*(i/19)+150*mines,640+i*(16+j*7),i*i*1.1f,0);
                }
                game.Report.History.Add(new(i*5,totals));
            }
            game.EndMatch(game.LocalTeam,game.Report);
            await Capture("report-income");
            ((Button)game.Hud.FindChild("ResultMetric3",true,false)).EmitSignal(Button.SignalName.Pressed);
            await Capture("report-assets");
            game.QuitGame();
            return;
        }
        game.Menus.ShowMain(); await Capture("main");
        game.Menus.ShowPlayModes();
        await Capture("play-modes");
        game.Menus.ShowMultiplayer();
        await Capture("multiplayer-menu");
        game.Menus.FindChildren("*","Button",true,false).OfType<Button>().Single(b => b.Text == L.T("Создать через Playit"))
            .EmitSignal(Button.SignalName.Pressed);
        await Capture("playit-host");
        game.Menus.HandleEscape();
        await Frames(2);
        game.Menus.FindChildren("*","Button",true,false).OfType<Button>().Single(b => b.Text == L.T("Войти по коду"))
            .EmitSignal(Button.SignalName.Pressed);
        await Capture("join-code-popup");
        game.Menus.HandleEscape();
        game.Menus.ShowSetup();
        await Capture("strategy-setup");
        game.Menus.ShowSettings();
        await Capture("settings-display");
        ((Button)game.Menus.FindChild("ControlsTab",true,false)).EmitSignal(BaseButton.SignalName.Pressed);
        await Capture("settings-controls");
        game.Menus.CloseToMatch();
        await Capture("hud-builder");
        UiKit.ApplyTheme(GetTree().Root,true);
        await Capture("hud-builder-dark");
        UiKit.ApplyTheme(GetTree().Root,false);
        game.InputController.TrySelectStructure(game.Home.Position);
        await Capture("hq-production");
        var firstYard = game.Strategy.Spawn(InstallationKind.Yard1,game.LocalTeam,game.Home.Position + new Vector2(175,200)).Yard!;
        game.Economy.Refund(game.LocalTeam,1800);
        firstYard.Enqueue(FleetCatalogue.Defaults()[1],4);
        firstYard.SetRepeat(FleetCatalogue.Defaults()[1]);
        game.Hud.ShowYard(); await Capture("hud-yard");
        game.Hud.ChooseYardSlot(1,1); await Capture("hud-library"); game.Hud.CloseModal();
        game.Hud.EditYardSlot(FleetCatalogue.Defaults()[1],1,1); await Capture("strategy-designer"); game.Hud.CloseModal();
        game.Hud.Designer.Open(FleetCatalogue.Defaults()[9]);
        var palette=(ScrollContainer)game.Hud.Designer.FindChild("ModulePalette",true,false);
        await Frames(3);
        palette.ScrollVertical = (int)palette.GetVScrollBar().MaxValue - (int)palette.Size.Y - 155;
        await Capture("pixel-t3");
        var designer = game.Hud.Designer;
        var grid = designer.FindChildren("*","",true,false).OfType<DesignerGrid>().Single();
        ((Button)designer.FindChild("Symmetry",true,false)).ButtonPressed = true;
        grid.Brush = ModuleKind.ArmorFin;
        using var hover = new InputEventMouseMotion { Position = new Vector2(198,198) };
        grid._GuiInput(hover);
        await ToSignal(GetTree().CreateTimer(1.65,true,false,true),SceneTreeTimer.SignalName.Timeout);
        await Capture("designer-info");
        hover.Position = new Vector2(198+4*36,198-3*36);
        grid._GuiInput(hover);
        await Capture("designer-symmetry");
        palette.ScrollVertical = 0;
        game.Hud.CloseModal();
        var point = game.World.Points[0];
        var builder = game.World.Ships.First(s => s.Team == Team.Player);
        builder.Position = point.Position + new Vector2(-190,0);
        game.InputController.Select(new[] { builder }); game.InputController.StoreGroup(1);
        game.Camera.Focus(point.Position);
        game.Camera.Position = point.Position;
        var enemyMine = game.Strategy.Spawn(InstallationKind.Mine,Team.Enemy,point.Position);
        var fighters = Enumerable.Range(0,2).Select(i =>
            game.World.SpawnShip(Team.Player,FleetCatalogue.Defaults()[1],point.Position + new Vector2(280,-90 + i * 165))).ToArray();
        // Compare the normal magazine bar and low-ammo signal in the same selection.
        while (fighters[1].Ammo > fighters[1].AmmoCapacity / 7 && fighters[1].TryConsume(ModuleKind.Turret)) { }
        game.World.RebuildSpatial();
        game.InputController.Select(fighters);
        game.InputController.Command(point.Position,false);
        await Frames(45); await Capture("orders-attack");
        game.InputController.Stop();
        game.Strategy.Remove(enemyMine);
        game.Economy.ApplyReplica(0,0);
        game.Strategy.Build(builder,InstallationKind.Mine,point.Position,true);
        var site = point.Position + new Vector2(-380,-180);
        game.Strategy.Build(builder,InstallationKind.Defense,site,true);
        game.InputController.Select(new[] { builder });
        await Frames(35); await Capture("orders-construction");
        game.Strategy.Cancel(builder);
        var helper = game.World.SpawnShip(Team.Player,FleetCatalogue.Builder(),site + Vector2.Down * 140);
        builder.Position = site + Vector2.Up * 140;
        game.Economy.Refund(Team.Player,220);
        game.InputController.Select(new[] { builder,helper });
        game.Strategy.BuildGroup(new[] { builder,helper },InstallationKind.Defense,
            StrategicEconomy.Row(site,site + Vector2.Left * 250).ToArray(),false);
        game.Camera.Focus(site);
        await Frames(50); await Capture("build-cooperation");
        game.Strategy.Cancel(builder); game.Strategy.Cancel(helper);
        game.Camera.Focus(point.Position);
        game.Economy.Refund(Team.Player,640);
        var mine = game.Strategy.Spawn(InstallationKind.Mine,Team.Player,point.Position);
        mine.Improve(InstallationUpgrade.MineOutput);
        mine.AdvanceUpgrade(mine.UpgradeRemaining);
        game.InputController.TrySelectStructure(mine.Position);
        game.Network.Alert(Team.Player,TacticalEvent.Battle,point.Position,"Стычка с противником");
        game.Network.Alert(Team.Player,TacticalEvent.Capture,point.Position + new Vector2(100,300),"Точка захватывается");
        await Frames(45); await Capture("strategy-mine");
        mine.ReceiveHit(1000,mine.Position,mine.Position); game.TogglePause();
        await Capture("strategy-blast");
        game.TogglePause();
        var support = game.Strategy.Spawn(InstallationKind.Station,Team.Player,site + Vector2.Up * 550);
        game.Economy.Refund(Team.Player,1500);
        game.InputController.TrySelectStructure(support.Position);
        game.Camera.Focus(support.Position);
        await Frames(45); await Capture("station-upgrades");
        support.Improve(InstallationUpgrade.Repair);
        support.AdvanceUpgrade(support.UpgradeRemaining);
        game.InputController.TrySelectStructure(support.Position);
        await Frames(25); await Capture("repair-supply");
        game.Network.SetRepair(new[] { support },false);
        await Frames(25); await Capture("repair-paused");
        support.Rollback();
        game.InputController.TrySelectStructure(support.Position);
        support.Improve(InstallationUpgrade.Shield);
        await Frames(45); await Capture("station-upgrading");
        support.AdvanceUpgrade(support.UpgradeRemaining);
        support.Improve(InstallationUpgrade.Shield2);
        support.AdvanceUpgrade(support.UpgradeRemaining);
        await Frames(15);
        await Capture("station-shield");
        var line = support.Position + Vector2.Right * 360;
        game.Camera.Focus(line);
        for (int i = -1; i <= 1; i++)
            game.Strategy.Spawn(InstallationKind.Defense,game.LocalTeam,line + Vector2.Down * (i * StrategicEconomy.RowSpacing));
        await Frames(25);
        var canvas = game.World.GetCanvasTransform();
        var half = new Vector2(90,310);
        using (var down = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Pressed = true,Position = canvas * (line - half) })
            game.InputController._UnhandledInput(down);
        using (var up = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Position = canvas * (line + half) })
            game.InputController._Input(up);
        await Frames(15);
        await Capture("group-upgrades");
        game.InputController.SelectStructures(game.InputController.Structures.Append(support));
        await Frames(25); await Capture("stacked-structures");
        game.InputController.Select(System.Array.Empty<ShipController>());
        UiKit.ApplyTheme(GetTree().Root,true);
        var center = game.Home.Position + new Vector2(2600,1700);
        game.Camera.Focus(center);
        game.Economy.Refund(Team.Player,50000);
        var models = new[] {
            new[] { InstallationUpgrade.None,InstallationUpgrade.MineOutput,InstallationUpgrade.MineArmor },
            new[] { InstallationUpgrade.None,InstallationUpgrade.Yard2,InstallationUpgrade.Yard3 },
            new[] { InstallationUpgrade.None,InstallationUpgrade.Repair,InstallationUpgrade.Repair2,InstallationUpgrade.Shield,InstallationUpgrade.Shield2 },
            new[] { InstallationUpgrade.None,InstallationUpgrade.Cannon,InstallationUpgrade.Missile,InstallationUpgrade.Laser,InstallationUpgrade.Artillery },
            new[] { InstallationUpgrade.Cannon2,InstallationUpgrade.Missile2,InstallationUpgrade.Laser2,InstallationUpgrade.Artillery2 }
        };
        var kinds = new[] { InstallationKind.Mine,InstallationKind.Yard1,InstallationKind.Station,InstallationKind.Defense,InstallationKind.Defense };
        for (int y = 0; y < models.Length; y++)
        for (int x = 0; x < models[y].Length; x++)
        {
            var at = center + new Vector2((x - (models[y].Length - 1) / 2f) * 275,(y - 2) * 182);
            var model = game.Strategy.Spawn(kinds[y],Team.Player,at);
            var stage = models[y][x];
            if (stage == InstallationUpgrade.None) continue;
            var parent = InstallationUpgrades.For(model.Kind).Single(o => o.Id == stage).Parent;
            if (parent != InstallationUpgrade.None) { model.Improve(parent); model.AdvanceUpgrade(model.UpgradeRemaining); }
            model.Improve(stage); model.AdvanceUpgrade(model.UpgradeRemaining);
        }
        game.Strategy.Spawn(InstallationKind.Interceptor,Team.Player,center + new Vector2(550,-364));
        // Keep all five rows in view even with an uncapped frame rate.
        game.Camera.Position = center;
        await Frames(5); await Capture("graphics-stations");
        center = game.Home.Position + new Vector2(2400,-1600);
        using var zoom = new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp,Pressed = true };
        for (int i = 0; i < 2; i++) game.Camera._UnhandledInput(zoom);
        game.Camera.Focus(center);
        var designs = FleetCatalogue.Defaults();
        for (int i = 0; i < 5; i++)
        {
            for (int row = 0; row < 2; row++)
            {
                var a = game.World.SpawnShip(Team.Player,designs[9-i-row],center + new Vector2(-275 + i % 2 * 68 - row * 172,(i - 2) * 129 + row * 22));
                var b = game.World.SpawnShip(Team.Enemy,designs[i+4+row],center + new Vector2(285 - i % 2 * 68 + row * 172,(i - 2) * 129 - row * 22));
                a.GiveOrder(OrderKind.Attack,b.Position,b);
                b.GiveOrder(OrderKind.Attack,a.Position,a);
            }
        }
        await Frames(52); await Capture("graphics-battle");
        await Frames(36); await Capture("graphics-battle-late");
        using var away = new InputEventMouseButton { ButtonIndex=MouseButton.WheelDown,Pressed=true };
        game.Camera._UnhandledInput(away); game.Camera._UnhandledInput(away);
        game.Camera.Focus(center);
        await Frames(110); await Capture("pixel-combat");
        UiKit.ApplyTheme(GetTree().Root,game.Settings.DarkTheme);
        game.QuitGame();
    }
}
