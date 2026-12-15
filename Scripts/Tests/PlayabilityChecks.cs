using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SpaceFleet;

public partial class PlayabilityChecks : Node
{
    private GameManager _game = null!;
    private int _passed;
    private void Check(bool condition,string name) { if (!condition) throw new Exception("FAIL PLAYABILITY: " + name); GD.Print("PASS PLAYABILITY: " + name); _passed++; }
    private async Task Advance(float seconds,bool checkTerrain = false)
    {
        float until = _game.Elapsed + seconds; int frames = 0;
        while (_game.Elapsed < until)
        {
            if (++frames > 25000 || _game.Finished) throw new Exception("Simulation stopped");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if (checkTerrain && _game.World.Ships.Any(s => _game.World.Asteroids.Any(a => s.Position.DistanceTo(a.Position) < s.Radius + a.Radius - 1))) throw new Exception("Ship penetrated asteroid during fleet test");
        }
    }
    public async void Run(GameManager game)
    {
        _game = game;
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            game.AI.Enabled = false; game.Combat.SetPhysicsProcess(false); Engine.MaxFps = 120; Engine.TimeScale = 4;
            Check(LevelCatalog.Get(3).PointCount == 7 && LevelCatalog.Get(3).CapturePositions().Length == 7,"third sector has seven actual capture points");
            Check(EnemyDesigns.MissileCorvette().Validate() == "" && EnemyDesigns.MissileCorvette().SupplyWarning() == "","enemy missile design is valid and supplied");
            Check(EnemyDesigns.LaserEscort().Validate() == "" && EnemyDesigns.LaserEscort().SupplyWarning() == "","enemy energy escort is valid and powered");
            var settings = new SettingsStore { StoragePath = "user://test-playability-settings.cfg",TacticalIcons = false };
            for (int i = 1; i <= 4; i++) settings.SetDifficulty(i,i % 3);
            Check(settings.Save(),"new preferences save");
            var copy = new SettingsStore { StoragePath = settings.StoragePath }; copy.LoadSettings();
            Check(!copy.TacticalIcons && Enumerable.Range(1,4).All(i => copy.GetDifficulty(i) == i % 3),"LOD preference and independent map difficulties persist"); settings.Free(); copy.Free();
            foreach (var rock in game.World.Asteroids) { game.World.RemoveChild(rock); rock.QueueFree(); } game.World.Asteroids.Clear();
            // Two narrow passages reject large hulls; the outer passages remain traversable.
            foreach (float y in new[] { 750f,950f,1150f,1350f,1550f })
            {
                var rock = new Asteroid(); rock.Initialize(new Vector2(2200,y),62,(int)y); game.World.Asteroids.Add(rock); game.World.AddChild(rock);
            }
            var embedded = game.World.SpawnShip(Team.Player,BlueprintLibrary.Cruiser(),new Vector2(1800,130));
            embedded.Position = game.World.Asteroids[2].Position; await Advance(.5f);
            Check(game.World.IsClear(embedded.Position,embedded.Radius),"a large hull forced inside an asteroid recovers safely"); embedded.DestroyShip();
            var fleet = new List<ShipController>();
            for (int i = 0; i < 24; i++) fleet.Add(game.World.SpawnShip(Team.Player,BlueprintLibrary.Cruiser(),new Vector2(1000 + i % 4 * 185,350 + i / 4 * 220)));
            FleetOrders.Issue(fleet,OrderKind.Move,new Vector2(3000,1200));
            Check(fleet.All(s => game.World.IsClear(s.Destination,s.Radius)),"large fleet receives clear destination slots");
            Check(fleet.All(a => fleet.All(b => a == b || a.Destination.DistanceTo(b.Destination) > a.Radius + b.Radius)),"formation destinations do not overlap");
            await Advance(55,true);
            int arrived = fleet.Count(s => s.Position.X > 2400 && (s.Order == OrderKind.Idle || s.Position.DistanceTo(s.Destination) < 130));
            GD.Print($"FLEET RESULT: {arrived}/{fleet.Count} arrived");
            foreach (var ship in fleet.Where(s => s.Order != OrderKind.Idle && s.Position.DistanceTo(s.Destination) >= 130)) GD.Print($"UNFINISHED #{ship.Serial} at {ship.Position} goal {ship.Destination} distance {ship.Position.DistanceTo(ship.Destination):0}");
            Check(arrived == fleet.Count,"24 large ships clear the asteroid barrier and complete their orders");
            Check(fleet.All(s => game.World.IsClear(s.Position,s.Radius)),"no ship remains inside terrain after crowd traversal");
            foreach (var ship in fleet) ship.DestroyShip();
            var mover = game.World.SpawnShip(Team.Player,BlueprintLibrary.Scout(),new Vector2(1100,130)); game.InputController.Select(new[] { mover });
            game.InputController.Command(new Vector2(1500,130),false);
            game.InputController.Command(new Vector2(1500,650),false,true); game.InputController.Command(new Vector2(1100,650),false,true);
            Check(mover.PendingOrderCount == 2 && mover.Destination.DistanceTo(new Vector2(1500,130)) < 1,"Shift appends waypoints without replacing the first order");
            await Advance(16,true);
            Check(mover.PendingOrderCount == 0 && mover.Position.DistanceTo(new Vector2(1100,650)) < 60,"queued route executes in order");
            mover.GiveOrder(OrderKind.Move,new Vector2(1500,650)); mover.GiveOrder(OrderKind.Move,new Vector2(1700,650),null,true); game.InputController.Stop();
            Check(mover.PendingOrderCount == 0 && mover.Order == OrderKind.Idle,"stop clears queued waypoints");
            game.InputController.StoreGroup(1);
            var other = game.World.SpawnShip(Team.Player,BlueprintLibrary.Scout(),new Vector2(900,130)); game.InputController.Select(new[] { other }); game.InputController.StoreGroup(1,true);
            game.InputController.Select(Array.Empty<ShipController>()); game.InputController.RecallGroup(1);
            Check(game.InputController.Selected.Count == 2 && game.InputController.GroupSize(1) == 2,"control group can be created extended and recalled");
            other.DestroyShip(); Check(game.InputController.GroupSize(1) == 1,"control groups discard destroyed ships");
            game.Camera.SetProcess(false); game.Camera.Focus(mover.Position); game.Camera.Position = mover.Position; game.Camera.Zoom = Vector2.One * .3f;
            game.Settings.TacticalIcons = true; mover.Visual._Process(1); Check(mover.Visual.Detail > 0,"ships remain visible as hulls at moderate zoom");
            game.Camera.Zoom = Vector2.One * .2f; mover.Visual._Process(1); Check(mover.Visual.Detail == 0,"tactical icons appear only at the farthest zoom");
            game.Settings.TacticalIcons = false; mover.Visual._Process(1); Check(mover.Visual.Detail > 0,"tactical icon substitution can be disabled");
            game.Settings.TacticalIcons = true; game.Camera.Zoom = Vector2.One * .85f; game.Camera.SetProcess(true);
            var gun = mover.Modules.First(m => m.Definition.Damage > 0); gun.Damage(999);
            int gunSlot = mover.Design.Modules.FindIndex(m => m.Cell == gun.Placement.Cell);
            Check(mover.ModuleHealth()[gunSlot] == 0,"network snapshot marks destroyed module slot");
            Check(!mover.HasWeapons && mover.NeedsRepair,"loss of all weapons marks the ship for repair");
            double cash = game.Economy.Resources(Team.Player); game.Economy.Spend(Team.Player,cash);
            Check(mover.RepairStep(20) == 0 && !mover.HasWeapons,"repair cannot restore modules without payment");
            game.Economy.Refund(Team.Player,3000);
            Check(mover.RepairStep(20) > 0 && game.Economy.Resources(Team.Player) < 3000,"repair consumes resources and restores a missing module incrementally");
            Check(mover.ModuleHealth()[gunSlot] > 0,"network snapshot restores the original module slot after repair");
            Check(mover.Hp < mover.InitialHp,"repair takes simulation time instead of completing instantly");
            var dock = game.World.RepairDocks.First(d => d.Team == Team.Player);
            Check(game.InputController.TrySelectStructure(game.World.Yards[0].Position) && game.InputController.SelectedYard == game.World.Yards[0],"production shipyard is selectable directly on the map");
            Check(game.InputController.TrySelectStructure(dock.Position) && game.InputController.SelectedRepairDock == dock,"repair shipyard is selectable directly on the map");
            game.InputController.Select(new[] { mover }); game.InputController.Command(dock.Position,false);
            Check(mover.Order == OrderKind.Repair,"right clicking the repair shipyard assigns a repair order");
            await Advance(3); game.TogglePause();
            cash = game.Economy.Resources(Team.Player); float hp = mover.Hp;
            for (int i = 0; i < 12; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(mover.Hp == hp && game.Economy.Resources(Team.Player) == cash,"pause freezes repair and its payments"); game.TogglePause();
            await Advance(24);
            Check(!mover.NeedsRepair && mover.HasWeapons && mover.Modules.Count == mover.Design.Modules.Count,"repair dock restores the original ship and lost weapons");
            cash = game.Economy.Resources(Team.Player); Check(mover.RepairStep(100) == 0 && game.Economy.Resources(Team.Player) == cash,"healthy ships incur no repair cost");
            game.Hud.OpenDesigner(); Check(GetTree().Paused,"designer remains functional after fleet controls"); game.Hud.CloseModal();
            GD.Print($"ALL {_passed} PLAYABILITY CHECKS PASSED"); Engine.TimeScale = 1; game.QuitGame();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); Engine.TimeScale = 1; game.QuitGame(1); }
    }
}
