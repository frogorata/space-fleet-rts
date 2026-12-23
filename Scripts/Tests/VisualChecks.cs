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
        game.Menus.ShowMain();
        if (OS.GetCmdlineUserArgs().Contains("--menu-preview"))
        {
            game.Audio.Shutdown();
            game.Settings.Language=L.Language;
            await Frames(20);
            if (OS.GetCmdlineUserArgs().Contains("--model-preview"))
            {
                if (game.Settings.ModelPackName=="")
                {
                    game.Menus.ShowSettings(); await Frames(8);
                    void Press(string name) => ((Button)game.Menus.FindChild(name,true,false)).EmitSignal(Button.SignalName.Pressed);
                    Press("ModelsTab"); Press("CreatePack");
                    await Capture("model-workshop");
                    var group=(OptionButton)game.Menus.FindChild("ModelGroup",true,false);
                    group.Select(2); group.EmitSignal(OptionButton.SignalName.ItemSelected,2);
                    await Capture("model-station");
                    Press("SaveSettings");
                    return;
                }
                if (ModelPack.Active.Count!=SpriteCatalog.Main.Count())
                {
                    GD.PushError("Incomplete model pack after reload"); game.QuitGame(1); return;
                }
                GD.Print($"ART restored {ModelPack.Active.Count} sprites");
                ((Button)game.Menus.FindChild("NavDesigner",true,false)).EmitSignal(Button.SignalName.Pressed);
                await Frames(15);
                await Capture("model-designer");
                game.QuitGame();
                return;
            }
            await Capture("orbit-home");
            game.Menus.ShowPlayModes(); await Frames(15); await Capture("orbit-play");
            game.Menus.ShowHistory(System.Array.Empty<MatchArchive>()); await Frames(15); await Capture("orbit-history");
            game.Menus.ShowSettings(); await Frames(15); await Capture("orbit-settings");
            ((Button)game.Menus.FindChild("NavDesigner",true,false)).EmitSignal(Button.SignalName.Pressed);
            var workshop=game.Hud.Designer;
            await Frames(10); await Capture("hangar-builder");
            workshop.Open(FleetCatalogue.Defaults()[9]);
            ((Button)workshop.FindChild("PartsTab3",true,false)).EmitSignal(Button.SignalName.Pressed);
            ((Button)workshop.FindChild("PartCannon",true,false)).EmitSignal(Button.SignalName.Pressed);
            await Frames(10); await Capture("hangar-weapons");
            game.Hud.CloseModal();
            game.Menus.ShowSetup(); await Frames(10); await Capture("orbit-setup");
            game.QuitGame();
            return;
        }
        await Capture("00-main-menu");
        game.Menus.ShowLevels(); await Capture("00-levels");
        game.Menus.ShowMain(); game.Menus.ShowSettings(); await Capture("00-settings");
        game.Menus.ShowLevels(); await Capture("12-dark-levels"); game.Menus.ShowSettings();
        game.Menus.CloseToMatch();
        Vector2 station = game.World.Bases[0].Position;
        var cruiser = game.World.SpawnShip(Team.Player,BlueprintLibrary.Cruiser(),station + new Vector2(620,150));
        game.World.SpawnShip(Team.Player,BlueprintLibrary.Frigate(),station + new Vector2(550,-180));
        await Capture("01-battlefield");
        await Capture("13-dark-battlefield");
        game.Camera.Focus(game.World.MapSize / 2); await Frames(40); await Capture("14-dark-asteroid-belt"); game.Camera.Focus(station + new Vector2(560,0)); await Frames(30);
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
        if (OS.GetCmdlineUserArgs().Contains("--station-preview"))
        {
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
            game.Hud.Hide();
            game.Audio.Shutdown();
            var displayCenter=game.Home.Position+Vector2.Right*360;
            game.Camera.Focus(displayCenter);
            game.Camera.SetProcess(false);
            game.Camera.Position=displayCenter;
            game.Camera.Zoom=Vector2.One*1.30f;
            foreach (var unit in game.World.Ships) unit.Position=displayCenter+Vector2.Right*1200;
            game.Economy.Refund(game.LocalTeam,50000);
            var variants=new[] { InstallationUpgrade.None,InstallationUpgrade.MineOutput,InstallationUpgrade.MineOutput3,
                InstallationUpgrade.Missile2,InstallationUpgrade.Artillery2,InstallationUpgrade.Laser2,
                InstallationUpgrade.MineFortress,InstallationUpgrade.Cannon2,InstallationUpgrade.Missile };
            for (int i=0;i<variants.Length;i++)
            {
                var stage=variants[i];
                var kind=i<3 || i==6 ? InstallationKind.Mine : InstallationKind.Defense;
                var model=game.Strategy.Spawn(kind,game.LocalTeam,game.Home.Position+new Vector2(230+265*(i%3),220*(i/3-1)));
                if (stage==InstallationUpgrade.None) continue;
                var parent=InstallationUpgrades.For(kind).Single(o=>o.Id==stage).Parent;
                if (parent!=InstallationUpgrade.None) { model.Improve(parent); model.AdvanceUpgrade(model.UpgradeRemaining); }
                model.Improve(stage); model.AdvanceUpgrade(model.UpgradeRemaining);
            }
            await Frames(15);
            await Capture("stations-t1");
            game.Home.ApplyReplica(game.Home.MaxHp*1.5f,-.35f,tier:2);
            await Frames(9);
            await Capture("stations-t2");
            game.QuitGame();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--fleet-preview"))
        {
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
            game.Hud.Hide();
            // The paused gallery forces destruction outside simulation ticks.
            game.Audio.Shutdown();
            var galleryCenter=game.Home.Position+Vector2.Right*850;
            game.Camera.Focus(galleryCenter);
            game.Camera.Position=galleryCenter;
            game.Camera.SetProcess(false);
            game.Camera.Zoom=Vector2.One*1.8f;
            game.TogglePause();
            var fleet=FleetCatalogue.Defaults().Select((plan,i)=>
            {
                float x=i<8 ? (i%4-1.5f)*186 : (i-8.5f)*310;
                var point=galleryCenter+new Vector2(x,i<4 ? -165 : i<8 ? -28 : 135);
                var ship=game.World.SpawnShip(game.LocalTeam,plan,point,serial:900+i);
                ship.Rotation=0;
                return ship;
            }).ToArray();
            await Frames(15);
            await Capture("orbit-fleet");
            foreach (var ship in fleet.Take(8)) { ship.Visual.SetProcess(false); ship.Hide(); }
            game.Camera.Zoom=Vector2.One*3;
            game.Camera.Position=galleryCenter+Vector2.Down*135;
            await Capture("orbit-intact");
            fleet[8].Modules.Single(p=>p.Definition.Kind==ModuleKind.HeavyArmor).Damage(5000,Vector2.Right.Rotated(-.7f));
            fleet[9].Modules.Single(p=>p.Definition.Kind==ModuleKind.Railgun).Damage(5000,Vector2.Right);
            await Capture("orbit-frames");
            game.Camera.Zoom=Vector2.One*.55f;
            await Capture("orbit-frames-distant");
            game.Camera.Zoom=Vector2.One*3;
            fleet[8].DestroyShip();
            fleet[9].DestroyShip();
            await Capture("orbit-wrecks");
            game.QuitGame();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--designer-preview"))
        {
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
            game.Menus.ShowMain();
            game.Menus.ShowSettings();
            var toggle=(CheckButton)game.Menus.FindChild("TacticalIcons",true,false);
            toggle.ButtonPressed=true;
            await Frames(5);
            var settingsScroll=game.Menus.FindChildren("*","ScrollContainer",true,false)
                .OfType<ScrollContainer>().Single(s=>s.IsAncestorOf(toggle));
            settingsScroll.ScrollVertical=(int)settingsScroll.GetVScrollBar().MaxValue;
            await Frames(3);
            using (var hoverSwitch=new InputEventMouseMotion { Position=toggle.GetGlobalRect().GetCenter() })
            {
                GetViewport().PushInput(hoverSwitch,true);
                if (!toggle.IsHovered())
                {
                    GetViewport().NotifyMouseEntered();
                    GetViewport().PushInput(hoverSwitch,true);
                }
            }
            await Capture("settings-hover");
            GD.Print($"QA switch {toggle.GetDrawMode()} · {toggle.Text} · {GetWindow().Size}");
            game.Menus.CloseToMatch();
            game.InputController.Select(new[]{game.World.Ships.First(s=>s.Team==game.LocalTeam && s.CanBuild)});
            var sidebar=(PanelContainer)game.Hud.FindChild("SelectionActions",true,false);
            var assist=(Button)sidebar.FindChild("AssistBuilder",true,false);
            var laser=(Button)sidebar.FindChild("BuildInterceptor",true,false);
            foreach (var (compact,scale) in new[]{ (true,.85f),(true,1.15f),(false,1f) })
            {
                game.Settings.CompactHud=compact;
                game.Settings.HudScale=scale;
                game.Hud.ApplyHudLayout();
                await Frames(5);
                laser.EmitSignal(Button.SignalName.Pressed);
                await Capture($"builder-laser-{(compact ? "compact" : "full")}-{Mathf.RoundToInt(scale*100)}");
                var list=sidebar.FindChildren("*","ScrollContainer",true,false).OfType<ScrollContainer>().Single(s=>s.IsAncestorOf(assist));
                GD.Print($"QA scroll overflow {list.GetVScrollBar().MaxValue-list.GetVScrollBar().Page}");
                GD.Print($"QA laser {game.InputController.Placement} · panel {sidebar.GetGlobalRect()} · assist {assist.GetGlobalRect()} · viewport {GetViewport().GetVisibleRect()}");
                game.InputController.CancelMode();
            }
            var editor=game.Hud.Designer;
            editor.Open(FleetCatalogue.Defaults()[8]);
            await Capture("designer-0914");
            var layers=(OptionButton)editor.FindChild("DesignLayer",true,false);
            foreach (var layer in new[]{1,2,3,4})
            {
                layers.Select(layer);
                layers.EmitSignal(OptionButton.SignalName.ItemSelected,layer);
                await Capture($"designer-0914-{layer}");
            }
            var sample=FleetCatalogue.Design("QA",2,"  HH"," EBHHH","EHHAHT>"," ECHHH","  HH");
            sample.Id="qa-ramp";
            foreach(bool lower in new[]{false,true})
            {
                int y=lower ? 2 : -2;
                sample.Modules.Add(new ModulePlacement { Kind=ModuleKind.ArmorRampBase,X=1,Y=y,Mirrored=lower });
                sample.Modules.Add(new ModulePlacement { Kind=ModuleKind.ArmorRampTip,X=2,Y=y,Mirrored=lower });
                sample.Modules.Add(new ModulePlacement { Kind=ModuleKind.ArmorCorner,X=3,Y=y/2,Mirrored=lower });
            }
            editor.Open(sample);
            layers.Select(4);
            layers.EmitSignal(OptionButton.SignalName.ItemSelected,4);
            await Capture("designer-ramp");
            game.QuitGame();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--weapons-preview"))
        {
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
            game.Hud.Hide();
            var origin=game.Home.Position+Vector2.Right*850;
            game.Camera.Focus(origin);
            game.Camera.Position=origin;
            using var closer=new InputEventMouseButton { ButtonIndex=MouseButton.WheelUp,Pressed=true };
            for(int i=0;i<7;i++) game.Camera._UnhandledInput(closer);
            game.Camera.Focus(origin);
            await Frames(45);
            game.TogglePause();
            var weaponKinds=new[]{ModuleKind.Turret,ModuleKind.Cannon,ModuleKind.Artillery,ModuleKind.Blaster,
                ModuleKind.TwinBlaster,ModuleKind.Railgun,ModuleKind.Laser,ModuleKind.Missile};
            var legend=new CanvasLayer { Layer=20 };
            AddChild(legend);
            var layout=game.World.GetCanvasTransform();
            for(int i=0;i<weaponKinds.Length;i++)
            {
                var at=origin+new Vector2(262,(i-3.5f)*48);
                var target=game.Strategy.Spawn(InstallationKind.Station,Team.Enemy,at);
                target.Meter=new DamageMeter();
                target.Scale=Vector2.One*.45f;
                var start=at-Vector2.Right*450;
                var label=UiKit.Label(L.T(ModuleCatalog.Get(weaponKinds[i]).DisplayName),21,Colors.White);
                label.Position=layout*start-new Vector2(275,16);
                legend.AddChild(label);
                if (weaponKinds[i]==ModuleKind.Missile) game.Combat.LaunchMissile(start+Vector2.Right*160,target,20,Team.Player);
                else game.Combat.Fire(start,target,at,15,Team.Player,weaponKinds[i]);
            }
            game.Combat._PhysicsProcess(.055);
            await Capture("weapons-flight");
            game.Combat._PhysicsProcess(.11);
            await Capture("weapons-impact");
            game.QuitGame();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--map-preview"))
        {
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
            await Frames(15);
            await Capture($"planet-{game.Level.Id}");
            if (OS.GetCmdlineUserArgs().Contains("--frontier-preview"))
            {
                using var outwards=new InputEventMouseButton { ButtonIndex=MouseButton.WheelDown,Pressed=true };
                var anchor=game.Camera.Position;
                for (int i=0;i<7;i++) game.Camera._UnhandledInput(outwards);
                game.Camera.Focus(anchor);
                await Frames(60);
                await Capture($"edge-{game.Level.Id}");
                for (int i=0;i<15;i++) game.Camera._UnhandledInput(outwards);
                game.Camera.Focus(game.World.MapSize/2);
                await Frames(70);
                await Capture($"orbit-{game.Level.Id}");
                await Frames(10);
                game.QuitGame();
                return;
            }
            var landmark = game.Level.Id == 6 ? game.World.Points.Last().Position : game.Level.Ruins().FirstOrDefault();
            if (landmark != Vector2.Zero)
            {
                game.World.Ships[0].Position = landmark + new Vector2(-270,90);
                game.Camera.Focus(landmark);
                await Frames(80);
                await Capture($"site-{game.Level.Id}");
            }
            game.Menus.ShowSetup();
            await Frames(10);
            await Capture($"sectors-{game.Level.Id}");
            game.QuitGame();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--tempo-preview"))
        {
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
            game.ChangeSpeed(-1); game.ChangeSpeed(-1);
            game.TogglePause();
            await Frames(18);
            await Capture("tactical-pause");
            game.Menus.OpenMatchMenu();
            await Capture("match-menu");
            game.Menus.CloseToMatch();
            game.TogglePause();
            await Capture("slow-motion");
            game.QuitGame();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--damage-preview"))
        {
            await DamagePreview(game);
            game.QuitGame();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--yard-preview"))
        {
            await YardPreview(game);
            game.QuitGame();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--report-preview"))
        {
            await Frames(3);
            game.Economy.Refund(game.LocalTeam,3000);
            game.Network.Headquarters(game.Home);
            game.Home.TickDefense(18);
            game.Camera.Focus(game.Home.Position);
            game.Camera.Position=game.Home.Position;
            game.InputController.TrySelectStructure(game.Home.Position);
            await Frames(20);
            await Capture("headquarters-t2");
            var gun=game.Strategy.Spawn(InstallationKind.Defense,game.LocalTeam,game.Home.Position+Vector2.Right*310);
            var enemy=game.Strategy.Spawn(InstallationKind.Station,Team.Enemy,gun.Position+Vector2.Up*220);
            var second=game.Strategy.Spawn(InstallationKind.Station,Team.Enemy,gun.Position+Vector2.Down*240);
            game.Camera.Focus(gun.Position);
            game.Camera.Position=gun.Position;
            game.InputController.TrySelectStructure(gun.Position);
            game.Network.TurretOrder(new[]{gun},enemy,false);
            game.Network.TurretOrder(new[]{gun},second,true);
            await Frames(20);
            for(int i=-1;i<=1;i++)
                game.Combat.LaunchMissile(gun.Position+new Vector2(-190,i*28),enemy,25,game.LocalTeam);
            await Capture("turret-targets");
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
            const string historyPath = "user://qa-match-history.json";
            MatchArchive.Capture(game).Save(historyPath);
            var saved = MatchArchive.Load(historyPath).First();
            if (saved.Report.Final.Time != game.Report.Final.Time || saved.Report.Final.Sides[saved.Local]!=game.Report.Final.Sides[saved.Local])
                throw new System.InvalidOperationException("Match history round trip");
            // The test stays in the finished scene. Normally the game reloads before showing history.
            game.Menus.SetProcess(false);
            game.Menus.ShowMain();
            await Capture("history-main");
            game.Menus.ShowHistory(new[] {saved,saved with { Victory=false, Online=true,Mode=MatchMode.Control }});
            await Frames(14); await Capture("history-list");
            game.Menus.ShowHistoryEntry(saved);
            await Frames(14); await Capture("history-detail");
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
        await Capture("hud-builder-dark");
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
        using var hover = new InputEventMouseMotion { Position = DesignerGrid.GridCenter };
        grid._GuiInput(hover);
        await ToSignal(GetTree().CreateTimer(1.65,true,false,true),SceneTreeTimer.SignalName.Timeout);
        await Capture("designer-info");
        hover.Position = DesignerGrid.GridCenter+new Vector2(4,-3)*DesignerGrid.BaseCell;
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
        support.AdvanceUpgrade(support.UpgradeRemaining);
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
        game.QuitGame();
    }

    private async Task DamagePreview(GameManager game)
    {
        await Frames(3);
        game.Hud.Hide();
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
        game.InputController.Select(System.Array.Empty<ShipController>());
        game.Economy.Refund(game.LocalTeam,30000);
        var center = game.Home.Position + Vector2.Right*1400;
        using var zoom = new InputEventMouseButton { ButtonIndex=MouseButton.WheelUp,Pressed=true };
        for (int i=0;i<7;i++) game.Camera._UnhandledInput(zoom);
        game.Camera.Focus(center);
        game.Camera.Position=center;
        var yards=new Installation[3];
        var stations=new Installation[3];
        var ships=new ShipController[3];
        for(int i=0;i<3;i++)
        {
            var at=center+Vector2.Right*(i-1)*188;
            var yard=yards[i]=game.Strategy.Spawn(InstallationKind.Yard1,game.LocalTeam,at+Vector2.Up*96);
            for(int j=0;j<i;j++)
            {
                yard.Improve(j==0 ? InstallationUpgrade.Yard2 : InstallationUpgrade.Yard3);
                yard.AdvanceUpgrade(yard.UpgradeRemaining);
            }
            stations[i]=game.Strategy.Spawn(InstallationKind.Station,game.LocalTeam,at+Vector2.Down*104);
            ships[i]=game.World.SpawnShip(game.LocalTeam,FleetCatalogue.Defaults()[5],at+Vector2.Down*104);
        }
        await ToSignal(GetTree().CreateTimer(.65),SceneTreeTimer.SignalName.Timeout);
        for (int i=0;i<3;i++) ships[i].Visible=false;
        foreach(var ship in ships) ship.Visual.SetProcess(false);
        await Capture("plating-intact");
        if (OS.GetCmdlineUserArgs().Contains("--damage-motion"))
        {
            await DamageMotion(game,yards,stations,ships);
            return;
        }
        for (int i=0;i<3;i++)
        {
            float loss=new[]{.2f,.56f,.86f}[i];
            foreach(var station in new[]{yards[i],stations[i]})
                station.ReceiveHit(station.MaxHp*loss,station.Position+new Vector2(280,-90),station.Position);
        }
        await Capture("plating-stations");
        for (int i=0;i<3;i++)
        {
            var ship=ships[i];
            stations[i].Hide();
            ship.Position=stations[i].Position+Vector2.Up*7;
            ship.Visible=true;
            ship.Visual.SetProcess(true);
            ship.SetPhysicsProcess(false);
            game.Strategy.Remove(stations[i]);
            float loss=new[]{.2f,.56f,.86f}[i];
            foreach(var part in ship.Modules.Where(m=>m.Offset.X>=0))
                part.Damage(part.Hp*loss,new Vector2(1,part.Offset.Y*.016f));
        }
        await Frames(15);
        await Capture("plating-ships");
        await Frames(255);
        await Capture("plating-cooled");
        ships[2].DestroyShip();
        yards[2].ReceiveHit(yards[2].MaxHp,center,yards[2].Position);
        await Frames(11);
        await Capture("plating-burst");
        await Frames(18);
        await Capture("plating-aftershock");
    }

    private async Task DamageMotion(GameManager game,Installation[] yards,Installation[] stations,ShipController[] ships)
    {
        const string folder = "res://Artifacts/plating-frames";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(folder));
        for (int i=0;i<ships.Length;i++)
        {
            var ship=ships[i];
            ship.Position=stations[i].Position+Vector2.Up*7;
            game.Strategy.Remove(stations[i]);
            ship.Visible=true;
            ship.Visual.SetProcess(true);
            ship.SetPhysicsProcess(false);
        }
        for (int frame=0;frame<180;frame++)
        {
            for (int i=0;i<ships.Length;i++)
            {
                int step=frame-12-i*5;
                if (step<0 || step>=120 || step%10!=0) continue;
                float fraction=(.28f+i*.30f)/12;
                var yard=yards[i];
                var ship=ships[i];
                var side=Vector2.Right.Rotated(-.39f+.1f*Mathf.Sin(step));
                var origin=yard.Position+side*185;
                var contact=yard.ReceiveHit(yard.MaxHp*fraction,origin,yard.Position);
                game.Combat.ShowBeam(origin,contact,Team.Enemy,ModuleKind.Laser);
                int row=step/10%3-1;
                foreach (var m in ship.Modules.Where(m=>m.Offset.X>=0 && Mathf.Clamp(m.Placement.Y,-1,1)==row))
                    m.Damage(m.Definition.HitPoints*fraction*3,new Vector2(1,m.Offset.Y*.016f));
                var hit=ship.Position+new Vector2(48,row*30);
                game.Combat.ShowBeam(hit+new Vector2(144,58),hit,Team.Enemy,ModuleKind.Laser);
            }
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            image.SavePng($"{folder}/{frame:000}.png");
        }
    }

    private async Task YardPreview(GameManager game)
    {
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
        await Frames(3);
        game.InputController.Select(System.Array.Empty<ShipController>());
        game.Economy.Refund(game.LocalTeam,30000);
        var center = game.Home.Position+Vector2.Right*1400;
        game.Camera.Focus(center);
        game.Camera.Position = center;
        using var zoom = new InputEventMouseButton { ButtonIndex=MouseButton.WheelUp,Pressed=true };
        for (int i=0;i<6;i++) game.Camera._UnhandledInput(zoom);
        game.Camera.Focus(center);
        var plans = FleetCatalogue.Defaults();
        var yards = new Shipyard[3];
        for (int i=0;i<3;i++)
        {
            var station = game.Strategy.Spawn(InstallationKind.Yard1,game.LocalTeam,center + new Vector2((i-1)*188,-28));
            for (int tier=1;tier<=i;tier++)
            {
                station.Improve(tier==1 ? InstallationUpgrade.Yard2 : InstallationUpgrade.Yard3);
                station.AdvanceUpgrade(station.UpgradeRemaining);
            }
            var yard = yards[i] = station.Yard!;
            yard.SetPhysicsProcess(false);
            yard.Enqueue(plans[new[] { 1,5,9 }[i]],2);
        }
        await ToSignal(GetTree().CreateTimer(.6),SceneTreeTimer.SignalName.Timeout);
        if (OS.GetCmdlineUserArgs().Contains("--yard-motion"))
        {
            const string folder = "res://Artifacts/yard-frames";
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(folder));
            for (int frame = 0; frame < 180; frame++)
            {
                foreach (var yard in yards)
                {
                    var item = yard.Queue[0];
                    item.Progress = item.Duration * Mathf.Min(frame/162f,1);
                }
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                using var dock = image.GetRegion(new Rect2I(160,168,1120,520));
                dock.SavePng($"{folder}/{frame:000}.png");
            }
        }
        foreach (var progress in new[] { .12f,.58f,.91f,1f })
        {
            foreach (var yard in yards) yard.Queue[0].Progress = yard.Queue[0].Duration*progress;
            await ToSignal(GetTree().CreateTimer(.12),SceneTreeTimer.SignalName.Timeout);
            await Capture($"yard-{Mathf.RoundToInt(progress*100)}");
        }
        foreach (var yard in yards) yard.CancelProduction();
        await Capture("yard-idle");
    }
}
