using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SpaceFleet;

public partial class HudChecks : Node
{
    internal static async void VerifyTrial(GameManager game)
    {
        if (!game.IsDesignerTrial || game.Sandbox?.Target?.Meter is not {} meter ||
            game.Hud.FindChild("ReturnToDesigner",true,false) is not Button back ||
            game.World.Ships.Count!=1 || game.World.Ships[0].Design.Name!="Draft QA")
        {
            game.QuitGame(1); return;
        }
        for(int i=0;i<480 && meter.Hits==0;i++)
            await game.ToSignal(game.GetTree(),SceneTree.SignalName.PhysicsFrame);
        if (meter.Hits==0) { game.QuitGame(2); return; }
        GD.Print("PASS TRIAL: unsaved draft hit the target");
        back.EmitSignal(BaseButton.SignalName.Pressed);
    }

    private int _passed;
    private void Check(bool success,string name)
    {
        if (!success) throw new InvalidOperationException(name);
        _passed++;
        GD.Print("PASS HUD: " + name);
    }

    private async Task Wait(double seconds,Func<bool> until)
    {
        ulong deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (!until())
        {
            if (Time.GetTicksMsec() > deadline) throw new InvalidOperationException("HUD check timed out");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        }
    }

    public async void Run(GameManager game)
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Engine.TimeScale = 4;
            game.AI.Enabled = false;
            game.Combat.SetPhysicsProcess(false);
            var input = game.InputController;
            var cards = game.Hud.FindChildren("*","",true,false).OfType<YardCards>().Single();
            var baseProduction = game.Home.Production!;
            var startingBuilder = game.World.Ships.Single(s => s.Team == game.LocalTeam);
            Check(!game.World.Yards.Any() && startingBuilder.CanBuild,"strategic start has one builder and no shipyards");
            Check(!cards.Visible,"ship selection hides production");
            Check(input.TrySelectStructure(game.Home.Position),"main base is selectable");
            await Wait(2,() => cards.Visible);
            var hq = (Button)game.Hud.FindChild("UpgradeHQ",true,false);
            double startingAlloy = game.Economy.Resources(game.LocalTeam);
            game.Economy.ApplySideResources(game.LocalTeam,0);
            await Wait(2,() => hq.Disabled);
            game.Economy.ApplySideResources(game.LocalTeam,BaseStation.UpgradeCost);
            await Wait(2,() => !hq.Disabled);
            game.Economy.ApplySideResources(game.LocalTeam,startingAlloy);
            Check(ResultChart.Clock(3599.9f) == "59:59" && ResultChart.Clock(3600) == "1:00:00" &&
                ResultChart.Clock(3765) == "1:02:45" && ResultChart.Clock(90000) == "25:00:00","match clocks show full hours");
            var baseButtons = cards.FindChildren("*","Button",true,false).OfType<Button>().Where(b => b.Text.StartsWith(L.F("Заказать · {0}",""))).ToArray();
            Check(baseButtons.Length == 1 && !baseProduction.Enqueue(FleetCatalogue.Defaults()[1]),"base only offers the stock builder");
            game.Economy.Refund(game.LocalTeam,2500);
            var amount = cards.FindChildren("*","SpinBox",true,false).OfType<SpinBox>().Single();
            for (int i = 0; i < 5; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            var beforeOrder = baseButtons[0].GetGlobalRect();
            amount.GetLineEdit().Text = "4";
            baseButtons[0].EmitSignal(BaseButton.SignalName.Pressed);
            for (int i = 0; i < 5; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(baseButtons[0].GetGlobalRect().IsEqualApprox(beforeOrder),"first order leaves production buttons in place");
            Check(baseProduction.Queue.Single().Count == 4,"quantity control orders a batch of four builders");
            game.Network.Produce(baseProduction,FleetCatalogue.Builder(),1);
            Check(baseProduction.Queue.Single().Count == 5,"adjacent identical orders merge");
            var baseItem = baseProduction.Queue.Single();
            baseItem.Progress = baseItem.Duration - .05f;
            await Wait(3,() => baseProduction.ProducedCount == 1);
            Check(baseProduction.Queue.Single().Count == 4 && baseItem.Progress < 1 &&
                game.World.Ships.Count(ship => ship.Team == game.LocalTeam && ship.CanBuild) == 2,"spawn decrements count and resets progress");
            var snapshotQueue = MatchSnapshot.Read(game,game.LocalTeam).Yards.Single(y => y.Id == 0).Queue.Single();
            Check(snapshotQueue.Count == 4 && snapshotQueue.OrderId == baseItem.OrderId,"network state carries grouped base production");
            for (int i = 0; i < 4; i++) game.Network.CancelProduction(baseProduction,baseItem.OrderId);
            Check(baseProduction.Queue.Count == 0,"cancelling a group one ship at a time clears it");

            var yardSite = game.Home.Position + new Vector2(260,285);
            startingBuilder.Position = yardSite + Vector2.Right * 130;
            input.Select(new[] { startingBuilder });
            void ChooseBuilding(InstallationKind kind) =>
                ((Button)game.Hud.FindChild($"Build{kind}",true,false)).EmitSignal(Button.SignalName.Pressed);
            ChooseBuilding(InstallationKind.Interceptor);
            Check(input.Placement == InstallationKind.Interceptor,"icon starts placement directly");
            var builderPanel=(PanelContainer)game.Hud.FindChild("SelectionActions",true,false);
            var assistButton=(Button)builderPanel.FindChild("AssistBuilder",true,false);
            bool originalCompact=game.Settings.CompactHud;
            float originalScale=game.Settings.HudScale;
            foreach (var (compact,scale) in new[]{ (true,.85f),(true,1.15f),(false,1f) })
            {
                game.Settings.CompactHud=compact;
                game.Settings.HudScale=scale;
                game.Hud.ApplyHudLayout();
                for(int frame=0;frame<4;frame++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                var edge=builderPanel.GetParent<Control>().Size.X-16;
                Check(assistButton.IsVisibleInTree() && builderPanel.GetRect().End.X<=edge+1 &&
                    assistButton.GetGlobalRect().End.X<=builderPanel.GetGlobalRect().End.X+1,
                    $"interceptor and assist stay inside the right HUD margin (compact={compact}, scale={scale})");
            }
            game.Settings.CompactHud=originalCompact;
            game.Settings.HudScale=originalScale;
            game.Hud.ApplyHudLayout();
            input.CancelMode();
            using (var middle = new InputEventMouseButton { ButtonIndex = MouseButton.Middle,Pressed = true })
            {
                game.Camera._UnhandledInput(middle);
                middle.Pressed = false;
                game.Camera._UnhandledInput(middle);
                Check(input.Placement == InstallationKind.Interceptor,"middle click repeats the last placement");
                input.CancelMode();
                middle.Pressed = true;
                game.Camera._UnhandledInput(middle);
                using var drag = new InputEventMouseMotion { Position = Vector2.One * 8,ButtonMask = MouseButtonMask.Middle };
                game.Camera._UnhandledInput(drag);
                middle.Pressed = false;
                game.Camera._UnhandledInput(middle);
                Check(input.Placement == null,"dragging the camera does not build");
            }
            ChooseBuilding(InstallationKind.Mine);
            input.CancelMode();
            using (var mineKey = new InputEventKey { Keycode=Key.B, Pressed=true }) input._Input(mineKey);
            Check(input.Placement == InstallationKind.Mine,"start a mine preview");
            ChooseBuilding(InstallationKind.Yard1);
            Check(input.Placement == InstallationKind.Yard1,"switch the active mine preview directly to a yard");
            Click(game,yardSite,MouseButton.Left);
            await Wait(4,() => game.Strategy.ConstructionPlan(game.LocalTeam).Any(s => s.Progress > .1f));
            input.Stop();
            var paused = game.Strategy.ConstructionPlan(game.LocalTeam).Single();
            Check(paused.BuilderId == 0 && paused.Progress > .1f,"stop leaves the paid part of the shipyard on the map");
            Click(game,yardSite + new Vector2(47,30),MouseButton.Right);
            var resumed = game.Strategy.ConstructionPlan(game.LocalTeam).Single();
            Check(resumed.SiteId == paused.SiteId && resumed.Progress == paused.Progress && resumed.BuilderId == startingBuilder.Serial,
                "right-click near the blueprint edge resumes the shipyard with its progress");
            var helper = game.World.Ships.Single(s => s.Team == game.LocalTeam && s != startingBuilder);
            helper.Position = yardSite + Vector2.Left * 140;
            input.Select(new[] { helper });
            Click(game,yardSite + Vector2.Up * 36,MouseButton.Right);
            var assisted = game.Strategy.ConstructionPlan(game.LocalTeam);
            Check(assisted.Length == 2 && assisted.All(p => p.SiteId == paused.SiteId),"a second builder joins an active shipyard");
            input.Stop();
            using (var build = new InputEventKey { PhysicalKeycode = Key.B,Pressed = true }) input._Input(build);
            Check(input.Placement == InstallationKind.Yard1,"physical B repeats the last selection with a different builder");
            Click(game,yardSite + Vector2.Right * 42,MouseButton.Left);
            await Wait(2,() => game.Strategy.ConstructionPlan(game.LocalTeam).Count(p => p.Working && p.SiteId == paused.SiteId && p.Progress > paused.Progress) == 2);
            Check(game.Strategy.ConstructionPlan(game.LocalTeam).Length == 2,
                "replacing the same blueprint also joins the existing work");
            await Wait(9,() => game.World.YardsFor(game.LocalTeam).Any());
            var yard = game.World.YardsFor(game.LocalTeam).Single();
            Check(yard.Tier == 1 && yard.ReadyForProduction,"builder constructs the first usable T1 shipyard");
            startingBuilder.Position = game.Home.Position + new Vector2(250,-90);
            input.Select(Array.Empty<ShipController>());
            using (var shortcut = new InputEventKey { Keycode = Key.B,Pressed = true }) input._Input(shortcut);
            Check(input.YardFocused && cards.Visible,"B opens production without builders selected");
            var rally = yard.Position + new Vector2(280,-120);
            Click(game,rally,MouseButton.Right);
            Check(yard.RallyPoint.DistanceTo(rally) < .1f && input.YardFocused,"right click with yard selected sets rally point");
            var designer=game.Hud.Designer;
            designer.Open(new Blueprint { Tier=3, Name="Footprint" });
            var grid=designer.FindChildren("*","",true,false).OfType<DesignerGrid>().Single();
            void PickTool(string name) => ((Button)designer.FindChild(name,true,false)).EmitSignal(Button.SignalName.Pressed);
            PickTool("PartsTab3");
            Check(grid.Brush==ModuleKind.Turret && !designer.FindChild("PartHull",true,false).GetParent<Control>().Visible,
                "weapons filter selects a gun and hides hull parts");
            PickTool("PartRailgun");
            PickTool("PartsTab2");
            Check(grid.Brush==ModuleKind.Engine,"systems filter switches the current brush");
            PickTool("PartsTab3");
            Check(grid.Brush==ModuleKind.Railgun && grid.Blueprint.CellCount==0,"switching tabs restores the last brush without changing the draft");
            PickTool("PartsTab0");
            void ClickCell(int x,int y,MouseButton button)
            {
                var cursor=DesignerGrid.GridCenter+new Vector2(x,y)*DesignerGrid.BaseCell;
                using var motion=new InputEventMouseMotion { Position=cursor };
                using var click=new InputEventMouseButton { Position=cursor,ButtonIndex=button,Pressed=true };
                grid._GuiInput(motion);
                grid._GuiInput(click);
            }
            grid.Brush=ModuleKind.Railgun;
            ClickCell(0,0,MouseButton.Left);
            ClickCell(2,1,MouseButton.Left);
            Check(grid.Blueprint.Modules.Count==1 && grid.Blueprint.CellCount==6,"editor blocks overlaps across entire footprint");
            grid.RotatePart();
            Check(grid.Blueprint.Modules.Single().Size==new Vector2I(2,3),"rotate by a non-anchor cell");
            ClickCell(1,2,MouseButton.Right);
            Check(grid.Blueprint.CellCount==0,"remove by rotated far corner");
            grid.Brush=ModuleKind.HeavyHull;
            ClickCell(5,5,MouseButton.Left);
            Check(grid.Blueprint.CellCount==0,"cannot place a partial frame outside grid");
            var symmetry = (Button)designer.FindChild("Symmetry",true,false);
            symmetry.ButtonPressed = true;
            ClickCell(0,0,MouseButton.Left);
            Check(grid.Blueprint.CellCount==0,"overlapping mirrored halves are rejected together");
            ClickCell(0,1,MouseButton.Left);
            Check(grid.Blueprint.Modules.Count==2 && grid.Blueprint.Modules[1].Y==-2,"symmetry includes the full part height");
            ClickCell(1,-1,MouseButton.Right);
            Check(grid.Blueprint.CellCount==0,"remove a pair by its far corner");
            grid.Brush = ModuleKind.ArmorFin;
            using (var flip = new InputEventKey { PhysicalKeycode=Key.F, Pressed=true }) designer._UnhandledInput(flip);
            ClickCell(1,1,MouseButton.Left);
            var pair = grid.Blueprint.Copy().Modules;
            Check(pair.Count==2 && pair[0].Mirrored && pair[0].Rotation==2 && !pair[1].Mirrored && pair[1].Y==-1,
                "left-right flip and symmetric placement survive blueprint copy");
            grid.RotatePart();
            Check(grid.Blueprint.Modules[0].Rotation==3 && grid.Blueprint.Modules[1].Rotation==1,"paired rotations are opposite");
            var info = (Label)grid.FindChild("PartInfo",true,false);
            Check(!info.Visible,"no instant tooltip");
            await Wait(4,() => info.Visible && info.Text.Contains(L.T(ModuleCatalog.Get(ModuleKind.ArmorFin).DisplayName)));
            ClickCell(1,1,MouseButton.Right);
            Check(!info.Visible,"removing the part dismisses the info");
            grid.Brush=ModuleKind.Hull;
            ClickCell(0,0,MouseButton.Left);
            Check(grid.Blueprint.CellCount==1,"centerline parts are placed once");
            grid.Brush = ModuleKind.Cockpit;
            ClickCell(0,1,MouseButton.Left);
            Check(grid.Blueprint.Modules.Count(m => m.Kind == ModuleKind.Cockpit)==1,"symmetry never duplicates the cockpit");
            symmetry.ButtonPressed=false;
            grid.History(false);
            Check(grid.Blueprint.CellCount==1 && grid.CanRedo,"undo cockpit placement");
            grid.History(true);
            grid.GrabFocus();
            foreach (var (arrow,step) in new[] { (Key.Up,Vector2I.Up), (Key.Left,Vector2I.Left),
                (Key.Right,Vector2I.Right), (Key.Down,Vector2I.Down) })
            {
                var cells=grid.Blueprint.Modules.Select(p=>p.Cell+step).ToArray();
                using var arrowEvent=new InputEventKey { Keycode=arrow, PhysicalKeycode=arrow, Pressed=true };
                GetViewport().PushInput(arrowEvent,true);
                arrowEvent.Pressed=false;
                GetViewport().PushInput(arrowEvent,true);
                Check(grid.HasFocus() && grid.Blueprint.CellCount==2 &&
                    grid.Blueprint.Modules.Select(p=>p.Cell).SequenceEqual(cells),$"plain {arrow} shifts ship without leaving grid");
                grid.History(false);
            }
            ClickCell(0,1,MouseButton.Middle);
            Check(grid.Brush==ModuleKind.Cockpit,"sample existing part");
            grid.Brush=ModuleKind.Armor;
            ClickCell(1,0,MouseButton.Left);
            using (var drag=new InputEventMouseMotion { Position=DesignerGrid.GridCenter+Vector2.Right*(4*DesignerGrid.BaseCell),ButtonMask=MouseButtonMask.Left }) grid._GuiInput(drag);
            Check(grid.Blueprint.CellCount==6,"continuous brush stroke fills skipped cells");
            grid.History(false);
            Check(grid.Blueprint.CellCount==2,"undo restores an entire stroke");
            grid.Brush=ModuleKind.ArmorSlope;
            using (var replacement=new InputEventMouseButton { Position=DesignerGrid.GridCenter,ButtonIndex=MouseButton.Left,Pressed=true,ShiftPressed=true })
                grid._GuiInput(replacement);
            Check(grid.Blueprint.Modules.Any(m=>m.Kind==ModuleKind.ArmorSlope) && grid.Blueprint.CellCount==2,"replace a matching footprint without overlap");
            grid.History(false);
            using (var zoom=new InputEventMouseButton { Position=DesignerGrid.GridCenter,ButtonIndex=MouseButton.WheelUp,Pressed=true })
                grid._GuiInput(zoom);
            ClickCell(0,0,MouseButton.Middle);
            Check(grid.Brush==ModuleKind.Hull,"cursor keeps its cell on zoom");
            var plate=new ModulePlacement { Kind=ModuleKind.Armor };
            var slope=new ModulePlacement { Kind=ModuleKind.ArmorCorner,X=1 };
            var plates=new[]{ plate,slope };
            Check(ModulePainter.Join(plate,plates)==2 && ModulePainter.Join(slope,plates)==8,"armor joins along a full contact");
            slope.Flip(true);
            Check(ModulePainter.Join(plate,plates)==0 && ModulePainter.Join(slope,plates)==0,"mirrored tip does not bridge empty space");
            slope.Rotation=1; slope.Mirrored=false; slope.X=0; slope.Y=1;
            Check(ModulePainter.Join(plate,plates)==4 && ModulePainter.Join(slope,plates)==8,"rotated armor joins use texture coordinates");
            var root=new ModulePlacement { Kind=ModuleKind.ArmorRampBase };
            var tip=new ModulePlacement { Kind=ModuleKind.ArmorRampTip };
            var ramp=new[]{root,tip};
            Check(ramp.All(m=>ModuleCatalog.Get(m.Kind).Kind==m.Kind && ModuleCatalog.IsArmor(m.Kind)),
                "both ramp profiles have distinct saved IDs and armor definitions");
            for(int turn=0;turn<4;turn++)
            {
                var offset=new[]{Vector2I.Right,Vector2I.Down,Vector2I.Left,Vector2I.Up}[turn];
                tip.X=offset.X; tip.Y=offset.Y;
                root.Rotation=tip.Rotation=turn;
                foreach(bool mirrored in new[]{false,true})
                {
                    root.Mirrored=tip.Mirrored=mirrored;
                    Check(ModulePainter.Join(root,ramp)==2 && ModulePainter.Join(tip,ramp)==8,
                        $"ramp seam matches at turn {turn}, mirror {mirrored}");
                }
            }
            var heavy=new ModulePlacement { Kind=ModuleKind.HeavyArmor };
            plate.X=2; plate.Y=1;
            Check(ModulePainter.Join(heavy,new[]{heavy,plate})==32 && ModulePainter.Join(heavy,new[]{heavy})==0,
                "heavy plate only covers the touching half and reopens after detachment");
            if (OS.GetCmdlineUserArgs().Contains("--test-designer-launch"))
            {
                var draft=FleetCatalogue.Defaults()[1].Copy();
                draft.Name="Draft QA";
                designer.Open(draft);
                int pid=GameManager.LaunchDesignerTrial(grid.Blueprint,true);
                Check(pid>0,"launch isolated trial");
                await Wait(18,()=>!OS.IsProcessRunning(pid));
                Check(OS.GetProcessExitCode(pid)==0 && grid.Blueprint.Name==draft.Name && !game.Library.Blueprints.Any(b=>b.Name==draft.Name),
                    "test salvo and return with unsaved draft intact");
            }
            game.Hud.CloseModal();
            var stock = FleetCatalogue.Defaults().Where(b => b.Tier == 1).ElementAt(1);
            var saved = game.Library.ActiveDesign(1,1);
            if (saved != null) Check(game.Library.AssignSlot(stock,1,1),"restore stock test slot");
            game.Hud.EditYardSlot(stock,1,1);
            var save = (Button)game.Hud.Designer.FindChild("SaveBlueprint",true,false);
            Check(!save.Disabled && save.Text == L.T("Сохранить в верфь"),"editing a stock card has direct yard save");
            save.EmitSignal(BaseButton.SignalName.Pressed);
            var edited = game.Library.ActiveDesign(1,1);
            Check(edited != null && edited.Id != stock.Id && !game.Hud.Designer.Visible,"saving installs the edited design in the same slot");
            game.Library.LoadLibrary();
            Check(FleetCatalogue.ForTier(game.Library,1)[1].Id == edited!.Id,"slot assignment survives reload");
            Check(game.Library.AssignSlot(edited!,1,3) && FleetCatalogue.ForTier(game.Library,1)[3].Id == edited!.Id &&
                game.Library.DesignsForTier(1).Count(d => d.Id == edited.Id) == 1,"assigning another slot keeps one library design");
            game.Library.LoadLibrary();
            Check(new[] { 1,3 }.All(slot => game.Library.ActiveDesign(1,slot)?.Id == edited!.Id),"both slot assignments survive reload");
            Check(game.Library.AssignSlot(stock,1,1) && FleetCatalogue.ForTier(game.Library,1)[1].Id == stock.Id &&
                game.Library.ActiveDesign(1,3)?.Id == edited!.Id,"restoring stock only changes the selected slot");
            game.Library.Delete(edited!.Id);

            var lead = startingBuilder;
            var escort = game.World.SpawnShip(game.LocalTeam,stock,lead.Position + new Vector2(0,160));
            input.Select(new[] { lead,escort });
            using (var group = new InputEventKey { Keycode = Key.Key3,Pressed = true,ShiftPressed = true }) input._Input(group);
            Check(input.GroupSize(3) == 2,"Shift+3 stores selected ships");
            input.Select(Array.Empty<ShipController>());
            using (var recall = new InputEventKey { Keycode = Key.Key3,Pressed = true }) input._Input(recall);
            Check(input.Selected.Count == 2,"3 recalls the squad");
            var disband = (Button)game.Hud.FindChild("RemoveGroup3",true,false);
            await Wait(2,() => disband.IsVisibleInTree());
            disband.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(2,() => !disband.IsVisibleInTree());
            Check(input.GroupSize(3)==0 && input.Selected.Count==2 && lead.Alive && escort.Alive,"disband keeps the current ships selected");

            var center = lead.Position + new Vector2(450,-350);
            var transform = game.World.GetCanvasTransform();
            var press = transform * center;
            var end = transform * (center + Vector2.Down * 160);
            using (var click = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Pressed = true,Position = press }) input._UnhandledInput(click);
            using (var motion = new InputEventMouseMotion { Position = end }) input._Input(motion);
            Check(input.Dragging && !input.FormationDragging,"quick drag still draws the selection box");
            input.CancelMode();
            using (var click = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Pressed = true,Position = press }) input._UnhandledInput(click);
            await Wait(2,() => input.FormationDragging);
            Check(!input.Dragging,"holding left mouse on open space starts formation");
            using (var motion = new InputEventMouseMotion { Position = end }) input._Input(motion);
            Check(Mathf.Abs(Mathf.AngleDifference(input.FormationFacing,Mathf.Pi / 2)) < .01f,"mouse drag changes the formation heading");
            using (var release = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Position = end }) input._Input(release);
            Check(Mathf.Abs(lead.Destination.Y - escort.Destination.Y) < 1 && Mathf.Abs(lead.Destination.X - escort.Destination.X) > 60,
                "formation makes distinct slots across the chosen heading");
            await Wait(12,() => lead.Order == OrderKind.Idle && escort.Order == OrderKind.Idle &&
                Mathf.Abs(Mathf.AngleDifference(lead.Rotation,Mathf.Pi / 2)) < .1f &&
                Mathf.Abs(Mathf.AngleDifference(escort.Rotation,Mathf.Pi / 2)) < .1f);
            Check(Mathf.Abs(Mathf.AngleDifference(escort.Rotation,Mathf.Pi / 2)) < .2f,"both ships retain final facing");
            Vector2 start = lead.Position;
            input.Select(new[] { lead });
            using (var key = new InputEventKey { Keycode = Key.P,Pressed = true }) input._Input(key);
            Check(input.PatrolMode,"P activates patrol placement");
            void PatrolClick(float dx,bool shift=false,MouseButton button=MouseButton.Left)
            {
                var point = game.World.GetCanvasTransform() * (start + Vector2.Right * dx);
                using var click = new InputEventMouseButton { ButtonIndex=button,Pressed=true,Position=point,ShiftPressed=shift };
                input._UnhandledInput(click);
            }
            PatrolClick(90);
            Check(input.PatrolPoints.Count==1 && lead.Order==OrderKind.Idle,"first patrol click only sets the start");
            PatrolClick(100,false,MouseButton.Right);
            Check(!input.PatrolMode && input.PatrolPoints.Count==0 && lead.Order==OrderKind.Idle,"right-click cancels patrol planning");
            input.StartPatrol(); PatrolClick(90); PatrolClick(175,true); PatrolClick(280);
            Check(!input.PatrolMode && lead.Order==OrderKind.Patrol && lead.RouteMarkers().Count()==3 &&
                lead.Destination.DistanceTo(start+Vector2.Right*90)<20,"patrol starts at chosen waypoint and retains Shift points");
            await Wait(8,() => lead.Position.DistanceTo(start) > 220);
            Check(lead.Position.DistanceTo(start)>220,"patrol reaches last point");
            await Wait(8,() => lead.Position.DistanceTo(start) < 130);
            Check(lead.Order == OrderKind.Patrol && lead.Position.DistanceTo(start)<130,"patrol returns and continues");
            input.Stop();
            Check(lead.Order == OrderKind.Idle,"stop cancels patrol");

            input.Select(new[] { lead,escort });
            input.StartPatrol(); PatrolClick(90); PatrolClick(280);
            Check(input.Selected.All(s=>s.Order==OrderKind.Patrol && s.RouteMarkers().Count()==2) &&
                lead.Destination.DistanceTo(escort.Destination)>lead.Radius+escort.Radius,
                "two clicks assign separate patrol slots to a fleet");
            input.Stop();
            var point = game.World.Points.First();
            var hostile = game.Strategy.Spawn(InstallationKind.Mine,Team.Enemy,point.Position);
            escort.Position = point.Position + new Vector2(260,0);
            game.World.RebuildSpatial();
            input.Select(new[] { lead,escort });
            Click(game,point.Position + new Vector2(13,0),MouseButton.Right);
            Check(input.Selected.All(s => s.Order == OrderKind.Attack && s.AttackTarget == hostile),"right click targets the enemy mine for all selected ships");
            Check(input.Selected.All(s => s.RouteMarkers().Single() is { Attack: true } marker &&
                marker.Position == hostile.Position && marker.TargetRadius == hostile.Radius),"attack paths share a marker at the mine's center");
            var snapshot = MatchSnapshot.Read(game,game.LocalTeam);
            Check(snapshot.Ships.First(s => s.Id == escort.Serial).Markers?.Single() is { Attack: true } attack &&
                new Vector2(attack.X,attack.Y) == hostile.Position,"snapshot retains the targeted attack marker");
            input.Stop();
            game.Strategy.Remove(hostile);

            var mine = game.Strategy.Spawn(InstallationKind.Mine,game.LocalTeam,point.Position);
            mine.ReceiveHit(10,point.Position,point.Position);
            game.Network.Alert(game.LocalTeam,TacticalEvent.Battle,point.Position,"Стычка с противником");
            game.Network.Alert(game.LocalTeam,TacticalEvent.Battle,point.Position + Vector2.Right * 20,"Стычка с противником");
            Check(game.Network.Contacts.Count(a => a.Kind == TacticalEvent.MineAttack) == 1 &&
                game.Network.Contacts.Count(a => a.Kind == TacticalEvent.Battle) == 1,"mine warning and clustered battle marker recorded");
            var alarms = game.Hud.FindChildren("*","",true,false).OfType<TacticalAlerts>().Single();
            await Wait(3,() => alarms.GetChildCount() >= 2);
            var alert = alarms.GetChildren().OfType<Button>().First(b => b.TooltipText == L.T("Шахта под атакой"));
            using (var click = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Pressed = true,DoubleClick = true })
                alert.EmitSignal(Control.SignalName.GuiInput,click);
            Check(game.Camera.TargetPosition.DistanceTo(point.Position) < 1,"double-click on alert focuses the event");

            game.Settings.HudScale = .7f; game.Settings.CompactHud = false; game.Hud.ApplyHudLayout();
            var panel = (PanelContainer)game.Hud.FindChild("SelectionActions",true,false);
            Check(Mathf.IsEqualApprox(panel.GetGlobalTransform().Scale.X,.7f),"HUD scale applies independently of the map");
            var fps = (Label)game.Hud.FindChild("FrameRate",true,false);
            Check(fps.Visible && int.TryParse(fps.Text.Split(' ')[0],out _),"match HUD shows a numeric FPS counter");
            game.Settings.HudScale = .85f; game.Settings.CompactHud = true;
            game.Strategy.Remove(mine);
            await CheckBuildQueue(game,lead,point);
            await CheckCooperativeBuild(game,lead);
            await CheckCombatOrders(game);
            await CheckBuilderExit(game);
            GD.Print($"ALL {_passed} HUD CHECKS PASSED");
            game.QuitGame();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); game.QuitGame(1); }
    }

    private async Task CheckBuilderExit(GameManager game)
    {
        var world = game.World;
        var origin = new Vector2(1512,1008);
        for (int i=0;i<30 && !world.IsClear(origin,420);i++) origin.X += 144;
        Check(world.IsClear(origin,420),"open site for builder exit");
        var builder = world.SpawnShip(game.LocalTeam,FleetCatalogue.Builder(),origin);
        game.Strategy.Spawn(InstallationKind.Mine,game.LocalTeam,origin+new Vector2(-82,-45));
        game.Strategy.Spawn(InstallationKind.Station,game.LocalTeam,origin+new Vector2(-77,114));
        game.Strategy.Spawn(InstallationKind.Station,game.LocalTeam,origin+new Vector2(83,-95));
        game.Strategy.Spawn(InstallationKind.Defense,game.LocalTeam,origin+new Vector2(75,47));
        var exit = origin+new Vector2(-374,42);
        var route = Navigation.Route(world,origin,exit,builder.Radius+8,builder,Navigation.SearchBudget);
        Check(route.Count>0 && route[^1]==exit,"builder finds the narrow gap between mine and station");
        builder.GiveOrder(OrderKind.Move,exit);
        await Wait(6,() => builder.Position.DistanceTo(exit)<30);
        Check(builder.Position.DistanceTo(exit)<30,"builder actually flies out of the installation cluster");
    }

    private async Task CheckCombatOrders(GameManager game)
    {
        var designs = FleetCatalogue.Defaults();
        var cruiser = designs.First(b => b.Modules.Any(m => m.Kind == ModuleKind.Missile) && b.Modules.Any(m => m.Kind == ModuleKind.Turret));
        var origin = game.Home.Position + new Vector2(730,-60);
        var ship = game.World.SpawnShip(game.LocalTeam,cruiser,origin);
        var first = game.World.SpawnShip(Team.Enemy,designs[1],origin + Vector2.Right * 375);
        var second = game.World.SpawnShip(Team.Enemy,designs[1],origin + new Vector2(420,210));
        game.World.RebuildSpatial();
        Check(ship.EngagementRange < ship.WeaponRange,"mixed armament closes to the shortest usable weapon range");
        ship.GiveOrder(OrderKind.Attack,first.Position,first);
        first.DestroyShip();
        ship._PhysicsProcess(1d / 60);
        Check(ship.Order == OrderKind.Attack && ship.AttackTarget == second,"destroying a target continues the attack against nearby enemies");
        var missileBoat = game.World.SpawnShip(game.LocalTeam,designs.First(b => b.Name == "Ракетный катер"),origin + Vector2.Down * 280);
        while (missileBoat.TryConsume(ModuleKind.Missile)) { }
        Check(missileBoat.OutOfAmmo && !missileBoat.TryConsume(ModuleKind.Missile),"empty rocket magazines are detectable");
        missileBoat.GiveOrder(OrderKind.Attack,second.Position,second);
        missileBoat._PhysicsProcess(1d / 60);
        Check(missileBoat.Resupplying && missileBoat.AttackTarget == second,"empty rocket boat retreats while keeping its attack target");
        Check(!missileBoat.RouteMarkers().First().Attack,"automatic resupply shows the actual return leg");
        missileBoat.Position = game.Home.Position + Vector2.Up * 155;
        for (int i = 0; i < 160; i++) missileBoat._PhysicsProcess(1d / 60);
        Check(!missileBoat.Resupplying && missileBoat.Ammo >= .35f * missileBoat.AmmoCapacity && missileBoat.AttackTarget == second,
            "rocket boat reloads at base and resumes its attack");

        var enemyBase = game.World.Bases.Single(b => b.Team == Team.Enemy);
        var approach = enemyBase.Position + Vector2.Left * 630;
        missileBoat.Position = approach;
        missileBoat.Velocity = Vector2.Zero;
        while (missileBoat.TryConsume(ModuleKind.Turret)) { }
        game.World.RebuildSpatial();
        missileBoat.GiveOrder(OrderKind.Attack,enemyBase.Position,enemyBase);
        missileBoat._PhysicsProcess(1d / 60);
        Check(missileBoat.Resupplying,"empty ship starts an autonomous return near the enemy base");
        var input = game.InputController;
        input.Select(new[] { missileBoat });
        input.Command(enemyBase.Position,false);
        Check(!missileBoat.Resupplying && missileBoat.AttackTarget == enemyBase &&
            missileBoat.RouteMarkers().Single().Attack,"repeat player click on the same enemy base overrides resupply");
        // MoveAndSlide uses the engine's frame delta. Let real physics ticks drive the approach.
        await Wait(3, () => missileBoat.Position.DistanceTo(enemyBase.Position) < approach.DistanceTo(enemyBase.Position)-40);
        Check(!missileBoat.Resupplying && missileBoat.AttackTarget == enemyBase,"ship advances towards the base without going back for ammo");
        input.Command(enemyBase.Position,true);
        missileBoat._PhysicsProcess(1d / 60);
        Check(!missileBoat.Resupplying && missileBoat.AttackTarget == enemyBase,"Q attack on a target keeps manual priority");
        missileBoat.GiveOrder(OrderKind.Move,approach);
        input.Command(enemyBase.Position,false,true);
        missileBoat.CompleteOrder();
        missileBoat._PhysicsProcess(1d / 60);
        Check(!missileBoat.Resupplying && missileBoat.AttackTarget == enemyBase,"queued player attack retains manual priority");
        input.Command(approach + Vector2.Up * 230,true);
        missileBoat.AutoTarget = enemyBase;
        missileBoat._PhysicsProcess(1d / 60);
        Check(!missileBoat.Resupplying && missileBoat.Order == OrderKind.AttackMove,"attack-move continues to the waypoint when out of ammo");
    }

    private async Task CheckCooperativeBuild(GameManager game,ShipController builder)
    {
        var input = game.InputController;
        var world = game.World;
        var start = game.Home.Position + new Vector2(560,320);
        var end = start + Vector2.Right * (StrategicEconomy.RowSpacing + 5);
        var helper = world.SpawnShip(game.LocalTeam,FleetCatalogue.Builder(),start + Vector2.Up * 140);
        builder.Position = start + Vector2.Down * 140;
        game.Economy.Refund(game.LocalTeam, StrategicEconomy.Price(InstallationKind.Defense) * 2);
        input.Select(new[] { builder,helper });
        ((Button)game.Hud.FindChild("BuildDefense",true,false)).EmitSignal(Button.SignalName.Pressed);
        input.CancelMode();
        using (var build = new InputEventKey { Keycode = Key.B,Pressed = true }) input._Input(build);
        Check(input.Placement == InstallationKind.Defense && input.Selected.Count == 2,"B follows the changed structure choice for multiple builders");
        var transform = world.GetCanvasTransform();
        using (var down = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Pressed = true,Position = transform * start })
            input._UnhandledInput(down);
        using (var up = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Position = transform * end })
            input._Input(up);
        var plans = game.Strategy.ConstructionPlan(game.LocalTeam);
        Check(plans.Select(p => p.SiteId).Distinct().Count() == 2 && plans.Count(p => p.Number == 1) == 2,
            "drag places a row shared by both builders");
        game.Strategy.Cancel(helper);
        input.Select(new[] { helper });
        ((Button)game.Hud.FindChild("AssistBuilder",true,false)).EmitSignal(Button.SignalName.Pressed);
        Check(input.AssistMode,"assist waits for the lead builder");
        Click(game,builder.Position,MouseButton.Left);
        var shared = game.Strategy.ConstructionPlan(game.LocalTeam);
        Check(!input.AssistMode && shared.Length == 4 && shared.Where(p => p.BuilderId == helper.Serial).Select(p => p.SiteId)
            .SequenceEqual(shared.Where(p => p.BuilderId == builder.Serial).Select(p => p.SiteId)),
            "helper joins the full row in order without duplicating sites");
        input.Select(new[] { builder,helper });
        game.Strategy.SetPhysicsProcess(false);
        game.Strategy.AdvanceConstruction(1);
        var work = game.Strategy.ConstructionPlan(game.LocalTeam).Where(p => p.Number == 1).ToArray();
        Check(work.All(p => p.Working && Mathf.IsEqualApprox(p.Progress,30f / StrategicEconomy.Price(InstallationKind.Defense))),
            "two fabricators combine their build power on the same blueprint");
        game.Strategy.AdvanceConstruction(1);
        Check(game.Strategy.ConstructionPlan(game.LocalTeam).Where(p => p.Number == 1)
            .All(p => p.Working && Mathf.IsEqualApprox(p.Progress,60f / StrategicEconomy.Price(InstallationKind.Defense))),
            "working builders contribute on consecutive ticks");
        game.Strategy.Cancel(builder); game.Strategy.Cancel(helper);
        double beforeReclaim = game.Economy.Resources(game.LocalTeam);
        using (var dismantle = new InputEventKey { Keycode = Key.R,Pressed = true }) input._Input(dismantle);
        Check(input.DismantleMode,"R enters dismantle mode");
        Click(game,start,MouseButton.Left);
        game.Strategy.AdvanceConstruction(.25f);
        Check(game.Strategy.ConstructionPlan(game.LocalTeam).Count(p => p.Dismantling && p.Working) == 2,
            "both builders dismantle a paused blueprint");
        input.Stop();
        Check(game.Strategy.ConstructionPlan(game.LocalTeam).Single() is { Dismantling:false,BuilderId:0 } &&
            game.Economy.Resources(game.LocalTeam) == beforeReclaim,"stopping dismantle keeps the original paid blueprint without a refund");
        Click(game,start,MouseButton.Right);
        game.Strategy.AdvanceConstruction(.5f);
        var resumedSite = game.Strategy.ConstructionPlan(game.LocalTeam).First();
        Check(game.Strategy.DismantleSite(Team.Enemy,new[] { builder },resumedSite.SiteId,false).Length > 0,
            "opponent cannot reclaim the site");
        beforeReclaim = game.Economy.Resources(game.LocalTeam);
        input.StartDismantle();
        Click(game,start,MouseButton.Left);
        game.Strategy.AdvanceConstruction(3);
        game.Strategy.AdvanceConstruction(3);
        Check(game.Strategy.ConstructionPlan(game.LocalTeam).Length == 0 &&
            game.Economy.Resources(game.LocalTeam) == beforeReclaim + 33,"active site refunds 45 percent of the 75 alloy invested once");
        input.StartDismantle();
        using (var cancel = new InputEventKey { Keycode = Key.C,Pressed = true }) input._Input(cancel);
        Check(!input.DismantleMode,"C cancels the mode");
        game.Settings.Keys.Bind(ShortcutId.Dismantle,Key.J);
        using (var rebound = new InputEventKey { PhysicalKeycode = Key.J,Pressed = true }) input._Input(rebound);
        Check(input.DismantleMode && game.Hud.FindChildren("*","Button",true,false).OfType<Button>()
            .Any(b => b.Text == L.T("Разобрать")+" [J]"),"rebound key updates the HUD and real command together");
        input.CancelMode();
        game.Settings.Keys.Reset();
        beforeReclaim = game.Economy.Resources(game.LocalTeam);
        game.Strategy.BuildGroup(new[] { builder,helper },InstallationKind.Defense,new[] { start,end },false);
        input.StartDismantle();
        Click(game,end,MouseButton.Left);
        Check(game.Strategy.ConstructionPlan(game.LocalTeam).All(p => p.Number == 1 && p.X == start.X) &&
            game.Strategy.ConstructionPlan(game.LocalTeam).Length == 2 && game.Economy.Resources(game.LocalTeam) == beforeReclaim,
            "removing an unpaid blueprint preserves the other orders and grants no alloy");
        input.Stop();
        game.Strategy.SetPhysicsProcess(true);
        var secondYard = game.Strategy.Spawn(InstallationKind.Yard1,game.LocalTeam,game.Home.Position + new Vector2(260,540)).Yard!;
        var firstYard = game.World.YardsFor(game.LocalTeam).First();
        input.SelectYard(firstYard);
        input.SelectYard(secondYard,true);
        Check(input.SelectedYards.Count == 2 && firstYard.Selected && secondYard.Selected,"Shift adds a second yard");
        var rally = game.Home.Position + new Vector2(730,400);
        Click(game,rally,MouseButton.Right);
        Check(input.SelectedYards.All(y => y.RallyPoint.DistanceTo(rally) < .1f),"selected yards share a rally order");
        Button? RepeatButton() => game.Hud.FindChildren("*","Button",true,false).OfType<Button>()
            .FirstOrDefault(b => b.Text == "∞" && b.IsVisibleInTree());
        await Wait(2,() => RepeatButton() != null);
        var loop = RepeatButton()!;
        loop.EmitSignal(BaseButton.SignalName.Pressed);
        Check(input.SelectedYards.All(y => y.RepeatPlan != null),"repeat button applies to all selected yards of matching tier");
        loop.EmitSignal(BaseButton.SignalName.Pressed);
        Check(input.SelectedYards.All(y => y.RepeatPlan == null),"second click stops production repeat");
        game.Economy.Refund(game.LocalTeam,2500);
        var upgrading = firstYard.Structure!;
        Check(upgrading.Improve(InstallationUpgrade.Yard2),"first yard starts upgrading");
        string toT2 = L.T("Верфь T2")+" ×1 · 650";
        await Wait(2,() => ActionButton(toT2) is { Disabled:false });
        upgrading.AdvanceUpgrade(upgrading.UpgradeRemaining);
        await Wait(2,() => ActionButton(toT2) is { Disabled:false } &&
            ActionButton(L.T("Верфь T3")+" ×1 · 1150") != null);
        ActionButton(toT2)!.EmitSignal(BaseButton.SignalName.Pressed);
        Check(secondYard.Structure!.Pending?.Id == InstallationUpgrade.Yard2 && upgrading.Pending == null &&
            upgrading.Upgrade == InstallationUpgrade.Yard2,"mixed yard selection upgrades only eligible T1 yards");
        secondYard.Structure.CancelUpgrade(InstallationUpgrade.Yard2);

        var wrecks = new[] { helper.Position + Vector2.Left * 110,helper.Position + Vector2.Right * 110 }
            .Select(at =>
            {
                var scrap = world.SpawnShip(Team.Enemy,FleetCatalogue.Builder(),at);
                scrap.DestroyShip();
                return game.Strategy.Wrecks.Last();
            }).ToArray();
        input.Select(new[] { helper });
        input.Command(wrecks[0].Position,false);
        input.Command(wrecks[1].Position,false,true);
        Check(game.Strategy.ConstructionPlan(game.LocalTeam).Count(p => p.Kind == null) == 2,"Shift right-click queues salvage orders");
        Check(game.Strategy.SalvageTargets(helper.Serial).Select(t => t.Number).SequenceEqual(new[] { 1,2 }),
            "salvage markers follow the order of the clicks");
        var afterSalvage = helper.Position + Vector2.Up * 420;
        game.Network.Order(new[] { helper },OrderKind.Move,afterSalvage,true);
        Check(helper.PendingOrderCount == 1,"waypoint waits until salvage ends");
        await Wait(26,() => wrecks.All(w => !game.Strategy.Wrecks.Contains(w)));
        Check(!game.Strategy.Busy(helper),"builder collects both wrecks and finishes its queue");
        Check(helper.Order == OrderKind.Move && helper.PendingOrderCount == 0 &&
            !game.Strategy.SalvageTargets(helper.Serial).Any(),"final salvage releases the queued flight");
        input.Stop();

        void Drag(Vector2 from,Vector2 to)
        {
            var canvas = world.GetCanvasTransform();
            using var down = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Pressed = true,Position = canvas * from };
            input._UnhandledInput(down);
            using var up = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Position = canvas * to };
            input._Input(up);
        }
        var center = helper.Position;
        var scrapShips = new[] { -120,120,350 }.Select(x =>
        {
            world.SpawnShip(Team.Enemy,FleetCatalogue.Builder(),center + Vector2.Right * x).DestroyShip();
            return game.Strategy.Wrecks.Last();
        }).ToArray();
        input.StartSalvage();
        Drag(center,center + Vector2.Up * 190);
        Check(!input.SalvageMode && game.Strategy.ConstructionPlan(game.LocalTeam).Count(p => p.Kind == null) == 2,
            "circle drag queues only the two wrecks inside");
        await Wait(26,() => !game.Strategy.Busy(helper));
        Check(scrapShips.Count(w => game.Strategy.Wrecks.Contains(w)) == 1 && game.Strategy.Wrecks.Contains(scrapShips[2]),
            "area salvage finishes without collecting outside the circle");
        // Start with a clear corridor so other fixtures cannot obstruct the turret gap.
        var gap = Enumerable.Range(0,6).Select(i => game.Home.Position + new Vector2(510,-430-i*185))
            .First(p => Navigation.Clear(world,p+Vector2.Left*230,p+Vector2.Right*230,70));
        var top = game.Strategy.Spawn(InstallationKind.Defense,game.LocalTeam,gap + Vector2.Up * 95);
        var bottom = game.Strategy.Spawn(InstallationKind.Defense,game.LocalTeam,gap + Vector2.Down * 95);
        Drag(top.Position - Vector2.One * 50,top.Position + Vector2.One * 50);
        Check(input.SelectedInstallation == top && input.Structures.Count == 1,"box selects a single building");
        Click(game,bottom.Position,MouseButton.Left,true);
        Check(input.Structures.SequenceEqual(new[] { top,bottom }),"Shift click adds a second turret");
        Click(game,bottom.Position,MouseButton.Left,true,true);
        Check(input.Structures.SequenceEqual(new[] { top }),"Shift click removes an already selected target");
        game.Camera.Focus(gap);
        await Wait(2,() => game.GetViewport().GetVisibleRect().HasPoint(world.GetCanvasTransform()*bottom.Position));
        Click(game,top.Position,MouseButton.Left,doubleClick:true);
        Check(input.Structures.Contains(top) && input.Structures.Contains(bottom) &&
            input.Structures.All(s => s.Kind==top.Kind && s.Upgrade==top.Upgrade),"double-click selects matching visible turrets");
        Drag(top.Position - Vector2.One * 50,bottom.Position + Vector2.One * 50);
        Check(input.Structures.Count == 2 && input.Structures.Contains(bottom),"box selects multiple installations");
        Button? ActionButton(string text) => game.Hud.FindChildren("*","Button",true,false).OfType<Button>()
            .FirstOrDefault(b => b.IsVisibleInTree() && b.Text == text);
        var support = game.Strategy.Spawn(InstallationKind.Station,game.LocalTeam,gap + Vector2.Right * 250);
        input.SelectStructures(new[] { top,support,bottom });
        await Wait(2,() => ActionButton(L.T("Станция")+" · 580 HP") != null);
        Check(game.Hud.FindChildren("*","Button",true,false).OfType<Button>()
            .Count(b => b.IsVisibleInTree() && b.Text.StartsWith(L.T("Турель")+" ×2 ·")) == 1,"matching turrets share a single stack");
        ActionButton(L.T("Турель")+" ×2 · 900 HP")!.EmitSignal(Button.SignalName.Pressed);
        Check(input.Structures.SequenceEqual(new[] { top,bottom }),"clicking a stack in a mixed selection selects only matching turrets");
        game.Economy.Refund(game.LocalTeam,330);
        support.Improve(InstallationUpgrade.Repair);
        support.AdvanceUpgrade(support.UpgradeRemaining);
        input.TrySelectStructure(support.Position);
        await Wait(2,() => ActionButton(L.T("Выключить ремонт")) != null);
        ActionButton(L.T("Выключить ремонт"))!.EmitSignal(Button.SignalName.Pressed);
        await Wait(2,() => ActionButton(L.T("Включить ремонт")) != null);
        Check(support.Dock?.RepairEnabled == false,"dock panel toggles paid repairs");
        input.SelectStructures(new[] { top,bottom });
        game.Strategy.Remove(support);
        string cannon = L.T("Пулемётная турель")+" ×2 · 440";
        game.Economy.ApplySideResources(game.LocalTeam,250);
        await Wait(2,() => ActionButton(cannon)?.Disabled == true);
        var funds = game.Economy.Resources(game.LocalTeam);
        game.Network.Upgrade(new[] { top,bottom },InstallationUpgrade.Cannon);
        Check(top.Pending == null && bottom.Pending == null && game.Economy.Resources(game.LocalTeam) == funds,
            "insufficient funds block the entire group without partial charges");
        game.Economy.Refund(game.LocalTeam,2000);
        await Wait(2,() => ActionButton(cannon)?.Disabled == false);
        funds = game.Economy.Resources(game.LocalTeam);
        ActionButton(cannon)!.EmitSignal(BaseButton.SignalName.Pressed);
        Check(top.Pending?.Id == InstallationUpgrade.Cannon && top.Pending == bottom.Pending &&
            game.Economy.Resources(game.LocalTeam) == funds - 440,"one click upgrades both turrets for the displayed total");
        await Wait(2,() => ActionButton(L.F("Отменить улучшение{0}"," ×2")) != null);
        ActionButton(L.F("Отменить улучшение{0}"," ×2"))!.EmitSignal(BaseButton.SignalName.Pressed);
        Check(top.Pending == null && bottom.Pending == null,"group cancel stops both timers");
        await Wait(2,() => ActionButton(cannon) != null);
        ActionButton(cannon)!.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(Math.Max(top.UpgradeRemaining,bottom.UpgradeRemaining)+2,
            () => ActionButton(L.T("Пулемётная турель T2")+" ×2 · 760") != null);
        Check(top.Upgrade == InstallationUpgrade.Cannon && bottom.Upgrade == top.Upgrade,"completed group offers the next common tier");
        top.Rollback();
        await Wait(2,() => ActionButton(L.T("Пулемётная турель T2")+" ×2 · 760") == null);
        Check(ActionButton(cannon) == null,"mixed upgrade stages keep individual controls");
        var from = gap + Vector2.Left * 230;
        var to = gap + Vector2.Right * 230;
        Check(Navigation.Clear(world,from,to,56 + 14),"medium ship has a straight route through adjacent turrets");
        helper.Position = from;
        helper.GiveOrder(OrderKind.Move,to);
        await Wait(7,() => helper.Position.X >= gap.X);
        Check(Mathf.Abs(helper.Position.Y - gap.Y) < 60,"ship passes between the turrets");
        Drag(top.Position - Vector2.One * 120,bottom.Position + new Vector2(320,120));
        Check(input.Selected.Contains(helper) && input.Structures.Count == 0,"ships take precedence in a mixed selection box");
    }

    private static void Click(GameManager game,Vector2 at,MouseButton button,bool shift = false,bool doubleClick = false)
    {
        var transform = game.World.GetCanvasTransform();
        using var e = new InputEventMouseButton { ButtonIndex = button,Pressed = true,Position = transform * at,ShiftPressed = shift,DoubleClick = doubleClick };
        game.InputController._UnhandledInput(e);
        if (button == MouseButton.Left && (game.InputController.PlacementDragging || game.InputController.Dragging))
        {
            using var up = new InputEventMouseButton { ButtonIndex = button,Pressed = false,Position = transform * at,ShiftPressed = shift };
            game.InputController._Input(up);
        }
    }

    private async Task CheckBuildQueue(GameManager game,ShipController builder,CapturePoint point)
    {
        var input = game.InputController;
        game.Economy.SetPhysicsProcess(false);
        game.Economy.ApplyReplica(0,0);
        builder.Position = point.Position + Vector2.Left * 140;
        input.Select(new[] { builder });
        var defense = game.Home.Position + new Vector2(280,-340);
        input.Place(InstallationKind.Mine);
        Click(game,point.Position,MouseButton.Left);
        Check(game.Strategy.ConstructionPlan(game.LocalTeam).Single().Kind == InstallationKind.Mine,
            "an unaffordable single build warns the player and stays in the queue");
        await Wait(4,() => game.Strategy.ConstructionPlan(game.LocalTeam).Single().Waiting);
        Check(game.Strategy.Installations.All(s => s.Kind != InstallationKind.Mine),"an ordinary build waits at the site without funds");
        int mineCost=StrategicEconomy.Price(InstallationKind.Mine);
        int part=mineCost*3/10;
        game.Economy.Refund(game.LocalTeam,part);
        await Wait(4,() => game.Strategy.ConstructionPlan(game.LocalTeam).Single().Progress > .25f && game.Economy.Resources(game.LocalTeam) < 1);
        Check(game.Strategy.ConstructionPlan(game.LocalTeam).Single().Progress < .35f &&
            game.Economy.Resources(game.LocalTeam) < 1,"partial funding advances the blueprint and drains only the available alloy");
        input.Place(InstallationKind.Defense);
        Click(game,defense,MouseButton.Left,true);
        Check(input.Placement == InstallationKind.Defense,"Shift keeps placement active for another site");
        var queue = game.Strategy.ConstructionPlan(game.LocalTeam);
        Check(queue.Select(p => p.Kind).SequenceEqual(new InstallationKind?[] { InstallationKind.Mine,InstallationKind.Defense }),
            "Shift queues differing structures for one builder in order");
        Check(MatchSnapshot.Read(game,game.LocalTeam).Construction?.Length == 2,"snapshot keeps the construction queue");
        input.CancelMode();
        game.Economy.Refund(game.LocalTeam,mineCost-part);
        await Wait(22,() => game.Strategy.ConstructionPlan(game.LocalTeam).Any(p => p.Waiting && p.Kind == InstallationKind.Defense));
        Check(game.Strategy.Installations.Count(s => s.Kind == InstallationKind.Mine) == 1 &&
            game.Strategy.Installations.All(s => s.Kind != InstallationKind.Defense),"first structure completes while the second waits");
        Check(game.Economy.Resources(game.LocalTeam) < .001,"planned work does not charge resources before it can start");
        game.Economy.Refund(game.LocalTeam,StrategicEconomy.Price(InstallationKind.Defense));
        await Wait(26,() => game.Strategy.Installations.Any(s => s.Kind == InstallationKind.Defense));
        Check(!game.Strategy.Busy(builder) && game.Economy.Resources(game.LocalTeam) < .001,"builder resumes automatically and spends once");
    }
}
