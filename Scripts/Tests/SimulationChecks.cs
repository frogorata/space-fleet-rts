using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SpaceFleet;

/// <summary>Integration checks run inside the actual Godot physics scene, without a separate test SDK.</summary>
public partial class SimulationChecks : Node
{
    private GameManager _game = null!;
    private int _passed;
    private void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + name);
        _passed++; GD.Print("PASS: " + name);
    }
    private async Task Advance(float seconds)
    {
        float until = _game.Elapsed + seconds;
        int frames = 0;
        while (_game.Elapsed < until)
        {
            if (_game.Finished) throw new InvalidOperationException($"Match ended during test at {_game.Elapsed:0.0}s");
            if (++frames > 60000) throw new InvalidOperationException("Simulation did not advance");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
    }
    public async void Run(GameManager game, bool full)
    {
        _game = game;
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Engine.MaxFps = 120; Engine.TimeScale = 8; game.AI.Enabled = false;
            Check(game.World.Ships.Count(s => s.Team == Team.Player) == 2 && game.World.Ships.Count(s => s.Team == Team.Enemy) == 2,"two standard starters per side");
            Check(game.World.Points.Count == 9 && game.World.MapSize == new Vector2(4000,2600),"map and nine capture points");
            foreach (var b in new[] { BlueprintLibrary.Scout(),BlueprintLibrary.Frigate(),BlueprintLibrary.Cruiser() }) Check(b.Validate() == "","valid stock blueprint " + b.Name);
            var bad = BlueprintLibrary.Scout(); bad.Modules.Add(bad.Modules[0].Copy()); Check(bad.Validate() != "","overlap rejected");
            bad = BlueprintLibrary.Scout(); bad.Modules[0].X = 5; Check(bad.Validate() != "","disconnected structure rejected");
            bad = BlueprintLibrary.Scout(); bad.Modules.RemoveAll(m => m.Kind == ModuleKind.Engine); Check(bad.Validate() != "","missing propulsion rejected");
            bad = BlueprintLibrary.Scout(); bad.Modules.First(m => m.Kind == ModuleKind.Turret).X = -2; Check(bad.Validate() != "","weapon without hull or armor mount rejected");
            var light = BlueprintLibrary.Scout().Stats(); var heavy = BlueprintLibrary.Cruiser().Stats();
            Check(light.Speed > heavy.Speed && heavy.Hp > light.Hp && heavy.Dps > light.Dps,"light/heavy tradeoffs");
            var saved = game.Library.Blueprints.FirstOrDefault(b => b.Name == "INTEGRATION TEST")?.Copy() ?? BlueprintLibrary.Frigate(); saved.Name = "INTEGRATION TEST";
            Check(game.Library.Save(saved),"persist blueprint");
            saved.Modules[0].X = 5; game.Library.LoadLibrary();
            Check(game.Library.Blueprints.Any(b => b.Name == "INTEGRATION TEST" && b.Validate() == ""),"reload isolated blueprint library");
            var yard = game.World.Yards[0]; double before = game.Economy.Resources(Team.Player);
            var plan = BlueprintLibrary.Scout(); Check(yard.Enqueue(plan),"enqueue production"); plan.Modules.Clear();
            Check(yard.Queue[0].Blueprint.Modules.Count == BlueprintLibrary.Scout().Modules.Count,"production retains immutable blueprint snapshot");
            yard.Cancel(0); Check(Math.Abs(game.Economy.Resources(Team.Player) - before) < .001,"full refund before production starts");
            var branch = new Blueprint { Name = "Bridge test",Modules = new()
            {
                new() { Kind = ModuleKind.Hull },new() { Kind = ModuleKind.Armor,X = 1 },new() { Kind = ModuleKind.Engine,X = 2 }
            }};
            var broken = game.World.SpawnShip(Team.Player,branch,new Vector2(450,400));
            var exposed = broken.Modules.First(m => m.Placement.Kind == ModuleKind.Engine);
            float exposedHp = exposed.Hp;
            broken.ReceiveHit(30,broken.Position + new Vector2(200,0),broken.Position);
            Check(exposed.Hp == exposedHp - 30 && broken.Modules[0].Hp == 180,"shot tracing hits the first exposed module");
            broken.Modules.First(m => m.Placement.Kind == ModuleKind.Armor).Damage(999);
            Check(broken.Alive && broken.Modules.Count == 1 && broken.Stats.Speed == 0,"severed modules detach and live stats update");
            broken.Modules[0].Damage(999); Check(!broken.Alive,"last hull loss destroys ship");
            var point = game.World.Points[0]; var capturer = game.World.SpawnShip(Team.Player,BlueprintLibrary.Scout(),point.Position);
            capturer.GiveOrder(OrderKind.Hold,point.Position);
            await Advance(9.5f);
            Check(point.Owner == Team.Player && game.Economy.Income(Team.Player) == 18,"capture grants income after occupation");
            var invader = game.World.SpawnShip(Team.Enemy,BlueprintLibrary.Scout(),point.Position + new Vector2(100,0));
            invader.GiveOrder(OrderKind.Hold,invader.Position);
            await Advance(1);
            Check(point.Contested && point.Control == 1 && point.Owner == Team.Player,"contested capture does not progress");
            capturer.DestroyShip(); await Advance(17);
            Check(point.Owner == Team.Enemy,"enemy neutralizes and recaptures a point"); invader.DestroyShip();
            int produced = yard.ProducedCount; Check(yard.Enqueue(BlueprintLibrary.Scout()),"production affordable after income");
            await Advance(light.BuildTime + 2);
            Check(yard.ProducedCount == produced + 1,"queue completes and launches a physical ship");
            var a = game.World.SpawnShip(Team.Player,BlueprintLibrary.Scout(),new Vector2(1600,150));
            var bship = game.World.SpawnShip(Team.Enemy,BlueprintLibrary.Frigate(),new Vector2(1840,150));
            a.GiveOrder(OrderKind.Hold,a.Position); bship.GiveOrder(OrderKind.Hold,bship.Position);
            int shots = game.Combat.ShotsFired; float hp = a.Hp + bship.Hp;
            await Advance(4);
            Check(game.Combat.ShotsFired > shots && a.Hp + bship.Hp < hp,"auto targeting, turret rotation and modular combat");
            a.DestroyShip(); bship.DestroyShip();
            var laserPlan = new Blueprint { Name = "Laser fixture",Modules = new()
            {
                new() { Kind = ModuleKind.Hull }, new() { Kind = ModuleKind.Engine,X = -1 },
                new() { Kind = ModuleKind.Laser,X = 1 }, new() { Kind = ModuleKind.Battery,Y = 1 }
            }};
            var unarmed = new Blueprint { Name = "Target fixture",Modules = new()
            {
                new() { Kind = ModuleKind.Hull },new() { Kind = ModuleKind.Engine,X = -1 }
            }};
            var laserShip = game.World.SpawnShip(Team.Player,laserPlan,new Vector2(3600,300)); laserShip.SetPhysicsProcess(false);
            var laserTarget = game.World.SpawnShip(Team.Enemy,unarmed,new Vector2(3350,300)); laserTarget.GiveOrder(OrderKind.Hold,laserTarget.Position);
            float targetHp = laserTarget.Hp; await Advance(1.2f);
            Check(laserTarget.Hp == targetHp,"laser cannot fire outside its sector");
            laserShip.Modules.First(m => m.Placement.Kind == ModuleKind.Laser).Placement.Rotation = 2;
            await Advance(2);
            Check(laserTarget.Hp < targetHp,"rotating a laser changes its firing sector");
            float poweredDps = laserShip.Stats.Dps;
            laserShip.Modules.First(m => m.Placement.Kind == ModuleKind.Battery).Damage(999);
            Check(poweredDps > laserShip.Stats.Dps && laserShip.Stats.ReloadBonus == 1,"battery loss removes reload bonus");
            laserShip.DestroyShip(); laserTarget.DestroyShip();
            var c1 = game.World.SpawnShip(Team.Player,BlueprintLibrary.Scout(),new Vector2(1350,700));
            var c2 = game.World.SpawnShip(Team.Player,BlueprintLibrary.Scout(),new Vector2(1500,700));
            c1.GiveOrder(OrderKind.Move,new Vector2(1650,700)); c2.GiveOrder(OrderKind.Move,new Vector2(1350,700));
            await Advance(5);
            Check(c1.Position.DistanceTo(c2.Position) >= c1.Radius + c2.Radius - 1,"size-aware colliders prevent overlap");
            Check(c1.Velocity.Length() <= c1.Stats.Speed + 1,"inertial movement respects design speed");
            game.Hud.OpenDesigner(); Check(GetTree().Paused && game.ModalOpen,"designer pauses simulation"); game.Hud.CloseModal();
            game.TogglePause(); Check(GetTree().Paused,"manual pause"); game.TogglePause();
            if (full)
            {
                // Keep the long AI production check independent of the already tested combat fixture.
                Vector2 basePosition = game.World.Bases[0].Position;
                game.World.Bases[0].Position = new Vector2(300,5600);
                game.AI.Enabled = true; await Advance(155);
                game.World.Bases[0].Position = basePosition;
                Check(game.World.Yards[1].ProducedCount >= 3,"AI builds its independent fleet");
                Check(game.World.Points.Any(p => p.Owner == Team.Enemy),"AI captures territory");
                Check(game.World.Ships.Any(s => s.Team == Team.Enemy && s.BlueprintName != "Стриж") || game.World.Yards[1].Queue.Any(q => q.Blueprint.Name != "Стриж"),"AI transitions to larger designs");
            }
            game.World.Bases[1].ReceiveHit(100000,Vector2.Zero,game.World.Bases[1].Position);
            Check(game.Finished && game.Victory && GetTree().Paused,"base destruction ends match with victory");
            GD.Print($"ALL {_passed} CHECKS PASSED ({(full ? "full" : "smoke")})");
            Engine.TimeScale = 1; game.QuitGame();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); Engine.TimeScale = 1; game.QuitGame(1); }
    }
}
