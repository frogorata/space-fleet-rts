using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SpaceFleet;

public partial class StrategicChecks : Node
{
    private GameManager _game = null!;
    private int _passed;
    private void Check(bool success,string name)
    {
        if (!success) throw new InvalidOperationException(name);
        _passed++;
        GD.Print("PASS STRATEGY: " + name);
    }
    private async Task Wait(double seconds,Func<bool> until)
    {
        ulong deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (!until())
        {
            if (Time.GetTicksMsec() > deadline) throw new InvalidOperationException("Timed out");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        }
    }
    private Task Advance(float seconds)
    {
        float target = _game.Elapsed + seconds;
        return Wait(25,() => _game.Elapsed >= target || _game.Finished);
    }
    private static bool Finish(Installation station,InstallationUpgrade next)
    {
        if (!station.Improve(next)) return false;
        station.AdvanceUpgrade(station.UpgradeRemaining);
        return station.Upgrade == next;
    }

    private static bool Revert(Installation station)
    {
        if (!station.Rollback()) return false;
        station.AdvanceUpgrade(station.UpgradeRemaining);
        return station.Pending==null;
    }

    public async void Run(GameManager game)
    {
        _game = game;
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Engine.TimeScale = 6; game.AI.Enabled = false; game.Combat.SetPhysicsProcess(false);
            var builder = game.World.Ships.Single(s => s.Team == Team.Player);
            if (game.Rules.Mode == MatchMode.Control)
            {
                var mineIcon = (Button)game.Hud.FindChild("BuildMine",true,false);
                Check(mineIcon.Disabled && mineIcon.TooltipText.Contains("Истощение") &&
                    ((Button)game.Hud.FindChild("BuildYard1",true,false)).ButtonPressed,"control explains the mine restriction and selects an available building");
                var point = game.World.Points[0];
                builder.Position = point.Position;
                game.World.RebuildSpatial();
                await Wait(5,() => game.Network.Contacts.Any(c => c.Kind == TacticalEvent.Capture && c.Message.Contains(point.Code)));
                Check(game.Network.Contacts.Any(c => c.Kind == TacticalEvent.Capture),"starting a capture shows a tactical alert");
                point.ApplyReplica(Team.Player,1,false);
                Check(game.Economy.Income(Team.Player) == 12 && game.Strategy.Build(builder,InstallationKind.Mine,point.Position) != "","control gives no income and prohibits mines");
                var otherHome = game.World.Bases[1];
                var abandoned = game.Strategy.Spawn(InstallationKind.Yard1,Team.Enemy,otherHome.Position+Vector2.Down*250);
                abandoned.ChangeUpgrade(InstallationUpgrade.Yard3);
                otherHome.ReceiveHit(otherHome.Hp,point.Position,otherHome.Position);
                Check(!game.Finished && !game.World.YardsFor(Team.Enemy).Any() &&
                    MatchSnapshot.Read(game,Team.Enemy).Wrecks.Any(w => w.Structure is { Abandoned:true,Upgrade:InstallationUpgrade.Yard3 }),
                    "destroying an HQ in control abandons the yard without ending the match");
                game.Strategy.Score[0] = 499;
                await Advance(3);
                Check(game.Finished && game.Victory,"holding a point wins at 500 score");
                GD.Print($"ALL {_passed} CONTROL CHECKS PASSED");
                game.QuitGame(); return;
            }
            Check(builder.CanBuild && game.World.MapSize.X == LevelCatalog.Get(game.Level.Id).MapSize.X * 2.5f,"large map starts with one builder");
            var plans = FleetCatalogue.Defaults();
            var armor = new[] { ModuleKind.ArmorCorner,ModuleKind.ArmorSlope,ModuleKind.ArmorWedge,ModuleKind.ArmorBevel,ModuleKind.ArmorFin,
                ModuleKind.ArmorRampBase,ModuleKind.ArmorRampTip };
            Check(plans.All(b => b.CellCount <= MatchRules.Parts(b.Tier)) &&
                plans.Where(b => b.Tier >= 2).All(b => b.CellCount > MatchRules.Parts(b.Tier-1)), "stock designs scale by occupied area");
            var heavy = plans[9].Copy();
            var rail = heavy.Modules.Single(m => m.Kind == ModuleKind.Railgun);
            Check(rail.Size == new Vector2I(3,2) && rail.Cells().Count() == 6,"3x2 footprint");
            var clash = rail.Copy(); clash.Kind=ModuleKind.Hull; clash.X+=2; clash.Y++;
            heavy.Modules.Add(clash);
            Check(heavy.Validate() == L.T("Детали не могут накладываться."),"far corner overlap rejected");
            heavy.Modules.Remove(clash);
            rail.Rotation=1;
            Check(rail.Size == new Vector2I(2,3) && heavy.Validate() != "","rotated overlap rejected");
            rail.Y=4;
            Check(!rail.Inside && heavy.Validate() != "","large pieces cannot cross grid boundary");
            var frame = new ModulePlacement { Kind=ModuleKind.HeavyHull };
            Check(frame.Touches(new ModulePlacement { X=2,Y=1 }) && !frame.Touches(new ModulePlacement { X=2,Y=2 }),
                "edge contact works on entire frame but excludes diagonals");
            Check(armor.All(k => ModuleCatalog.Get(k).Kind == k && plans.Any(p => p.Modules.Any(m => m.Kind == k))),
                "all shaped armor resources appear on stock designs");
            var copy = System.Text.Json.JsonSerializer.Deserialize<Blueprint>(System.Text.Json.JsonSerializer.Serialize(plans[4]));
            Check(copy != null && copy.Modules.Select(m => (m.Kind,m.Rotation)).SequenceEqual(plans[4].Modules.Select(m => (m.Kind,m.Rotation))),
                "armor shape and rotation survive serialization");
            foreach (var plan in plans)
            {
                Check(plan.ValidateStrategic() == "" && plan.SupplyWarning() == "",$"{plan.Name}: {plan.ValidateStrategic()} {plan.SupplyWarning()}");
                var parts = YardAssembly.BuildOrder(plan);
                Check(parts.Length == plan.Modules.Count && ModuleCatalog.IsHull(parts[0].Kind) &&
                    parts.Distinct().Count() == parts.Length && parts.Select((p,i) => i == 0 || parts.Take(i).Any(p.Touches)).All(ok => ok),
                    $"{plan.Name}: each assembly step adds one attached module");
            }
            Check(Enumerable.Range(1,3).All(t => FleetCatalogue.ForTier(game.Library,t).Length == MatchRules.Slots(t)),"production has 4 / 4 / 2 slots");
            var bad = plans.First(p => p.Tier == 2).Copy(); bad.Tier = 1;
            Check(bad.ValidateStrategic() != "" && !game.Home.Production!.Enqueue(plans.First(p => p.Tier == 2)),"tier limits and restricted base production are enforced");
            Check(!game.World.CanSee(Team.Player,game.World.Bases[1].Position),"fog hides the opposing start");
            Check(Mathf.IsEqualApprox(game.Economy.Income(Team.Enemy),8.25f) && game.Economy.Income(Team.Player) == 5,"only impossible AI gets +65% income");
            var deposit = game.World.Points.OrderBy(p => p.Position.DistanceSquaredTo(builder.Position)).First();
            builder.Position = deposit.Position + Vector2.Left * 140;
            var competitor = game.World.Ships.Single(s => s.Team == Team.Enemy);
            competitor.Position = deposit.Position + Vector2.Right * 650;
            double enemyFunds = game.Economy.Resources(Team.Enemy), playerFunds = game.Economy.Resources(Team.Player);
            game.TogglePause();
            Check(game.Strategy.Build(competitor,InstallationKind.Mine,deposit.Position) == "" &&
                game.Economy.Resources(Team.Enemy) == enemyFunds,"enemy plan costs nothing");
            Check(game.Strategy.Build(builder,InstallationKind.Mine,deposit.Position) == "","builder accepts a mine on a deposit");
            for (int i=0;i<8;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(game.Strategy.ConstructionPlan(Team.Player).Single().Progress == 0,"paused construction orders wait for resume");
            game.TogglePause();
            Engine.TimeScale = 6;
            Check(game.Economy.Resources(Team.Player) == playerFunds && game.Strategy.ConstructionPlan(Team.Enemy).Length == 1,
                "both plans can coexist without reserving the deposit or charging resources");
            await Advance(StrategicEconomy.Price(InstallationKind.Mine)/(float)builder.BuildPower+1);
            var mine = game.Strategy.Installations.Single();
            Check(mine.Team == Team.Player && !game.Strategy.Busy(competitor) && game.Economy.Resources(Team.Enemy) > enemyFunds,
                "first builder to start displaces the other plan without charging the losing side");
            Check(game.Strategy.Build(competitor,InstallationKind.Mine,deposit.Position) != "","built mine blocks another placement");
            Check(mine.Kind == InstallationKind.Mine && game.Economy.Income(Team.Player) == 13 && deposit.Owner == Team.Neutral,"built mines give income without capture");
            Check(mine.Improve(InstallationUpgrade.MineOutput) && mine.Pending != null && mine.Income == 8 &&
                !mine.Improve(InstallationUpgrade.MineArmor),"upgrade takes time and locks other choices");
            await Advance(1);
            Check(mine.UpgradeProgress is > 0 and < 1 && mine.Income == 8,"mine keeps the old output during the upgrade");
            await Wait(8,() => mine.Pending == null);
            Check(game.Economy.Income(Team.Player) == 23 && !mine.Improve(InstallationUpgrade.MineArmor),"mine upgrade paths are exclusive");
            game.Economy.Refund(Team.Player,1450);
            Check(Finish(mine,InstallationUpgrade.MineOutput3) && mine.Income==28 && !mine.HasGun &&
                Revert(mine) && mine.Income==18,"industrial mine upgrades and rolls back to the output branch");
            var enemy = game.World.SpawnShip(Team.Enemy,plans[1],mine.Position + Vector2.Right * 150);
            float hp = enemy.Hp;
            mine.ReceiveHit(1000,mine.Position,mine.Position);
            Check(Mathf.IsEqualApprox(mine.Countdown,5),"blast warning starts at five seconds");
            await Advance(4);
            Check(mine.Countdown > 0 && enemy.Hp == hp,"no blast damage after four seconds");
            await Advance(2);
            Check(!game.Strategy.Installations.Contains(mine) && (!enemy.Alive || enemy.Hp < hp),"blast damages ships after the warning");
            Check(game.Strategy.Wrecks.Count(w => w.Structure is { Kind:InstallationKind.Mine,Upgrade:InstallationUpgrade.MineOutput,Marks:>0 }) == 1,
                "the delayed explosion leaves exactly one refinery wreck");
            Check(!builder.Alive,"blast damages friendly ships too");
            if (enemy.Alive) enemy.Modules.First(m => m.Placement.Kind == ModuleKind.Cockpit).Damage(5000);
            Check(!enemy.Alive && game.Strategy.Wrecks.Count > 0,"cockpit loss yields reclaimable wreckage");
            var wreck = game.Strategy.Wrecks.Last();
            builder = game.World.SpawnShip(Team.Player,FleetCatalogue.Builder(),wreck.Position + Vector2.Left * 150);
            game.Strategy.Salvage(builder,wreck);
            await Advance(21);
            Check(!game.Strategy.Wrecks.Contains(wreck),"builder reclaims an enemy wreck");
            var mineRuins = game.Strategy.MineRuins(deposit.Position)!;
            builder.Position = deposit.Position + Vector2.Right * 130;
            Check(mineRuins != null && game.Strategy.Build(builder,InstallationKind.Mine,deposit.Position) != "",
                "destroyed mine blocks a new mine on its deposit");
            game.Strategy.Salvage(builder,mineRuins!);
            game.Strategy.AdvanceConstruction(20);
            Check(game.Strategy.MineRuins(deposit.Position) == null &&
                game.Strategy.Build(builder,InstallationKind.Mine,deposit.Position) == "","salvaging reopens the deposit");
            game.Strategy.Cancel(builder);
            game.Economy.Refund(Team.Player,8000);
            var yardStation = game.Strategy.Spawn(InstallationKind.Yard1,Team.Player,game.Home.Position + new Vector2(245,210));
            var yard = yardStation.Yard!;
            float firstScale = yard.DockScale;
            var savedResources = game.Economy.Resources(Team.Player);
            game.Economy.ApplySideResources(Team.Player,0);
            game.Network.RepeatProduction(new[] { yard },plans[1]);
            yard._PhysicsProcess(.01);
            Check(yard.Queue.Count == 0 && yard.Repeats(plans[1]),"repeat waits for alloy without borrowing");
            int price = plans[1].Stats().Cost;
            game.Economy.Refund(Team.Player,2 * price);
            yard._PhysicsProcess(.01);
            Check(yard.QueuedShips == 1 && game.Economy.Resources(Team.Player) == price,"repeat pays for one ship at a time");
            Check(yard.IsProcessing(),"paid order starts assembly");
            yard._PhysicsProcess(yard.Queue[0].Duration);
            yard._PhysicsProcess(.01);
            Check(yard.ProducedCount == 1 && yard.QueuedShips == 1 && game.Economy.Resources(Team.Player) == 0,
                "repeat replaces a completed order exactly once");
            game.Network.RepeatProduction(new[] { yard },null);
            Check(yard.RepeatPlan == null && yard.QueuedShips == 1,"disabling repeat preserves the paid order");
            yard.CancelProduction();
            Check(!yard.IsProcessing(),"cancelling the last order stops assembly");
            game.Economy.ApplySideResources(Team.Player,savedResources);
            var rally = yard.RallyPoint;
            Check(yard.Enqueue(plans[1],2) && !yardStation.Improve(InstallationUpgrade.Yard3) &&
                Finish(yardStation,InstallationUpgrade.Yard2) && yard.Tier == 2 && yard.Queue.Single().Count == 2,
                "selecting a yard upgrades it in place and preserves existing production");
            float secondScale = yard.DockScale;
            Check(Finish(yardStation,InstallationUpgrade.Yard3) && yard.Tier == 3 && yard.RallyPoint == rally,
                "yard progresses to T3 and keeps its rally point");
            Check(firstScale < secondScale && secondScale < yard.DockScale && yard.ContainsPoint(yard.Position + Vector2.Right*85),
                "larger docks can be selected at the outer rail");
            Check(game.World.FindSpawn(yard,plans[9],out var launch) &&
                launch.DistanceTo(yard.Position) >= yard.Clearance + plans[9].Radius,
                "a heavy ship launches outside the T3 dock");
            var beforeRollback = game.Economy.Resources(Team.Player);
            Check(yardStation.Rollback() && yardStation.RollingBack && yard.Tier==3 &&
                game.Economy.Resources(Team.Player)==beforeRollback,"no early refund or tier loss");
            yardStation.AdvanceUpgrade(.5f);
            Check(yardStation.CancelUpgrade(InstallationUpgrade.Yard3) && game.Economy.Resources(Team.Player)==beforeRollback,
                "rollback cancellation keeps the tier and cannot create alloy");
            Check(Revert(yardStation) && yard.Tier == 2 && game.Economy.Resources(Team.Player) == beforeRollback + 575,
                "yard rollback goes back one tier and refunds half of its cost");
            builder.Position=yard.Position+Vector2.Right*140;
            game.InputController.Select(new[]{builder});
            game.InputController.Command(yard.Position,false);
            game.Strategy.AdvanceConstruction(.1f);
            float previous=yard.Queue[0].Progress;
            yard._PhysicsProcess(.05);
            Check(yard.ProductionRate==1.25f && Mathf.IsEqualApprox(yard.Queue[0].Progress-previous,.0625f),
                "a builder accelerates the working yard");
            game.Strategy.Cancel(builder);
            var scorched = game.World.SpawnShip(Team.Player,FleetCatalogue.Builder(),game.Home.Position + Vector2.Down*310);
            scorched.ReceiveHit(10,scorched.Position+Vector2.Left*200,scorched.Position,ModuleKind.Missile);
            Check(Mathf.IsEqualApprox(scorched.InitialHp-scorched.Hp,10) && scorched.Modules.Any(m => m.Scorch!=0 && m.Hp==m.Definition.HitPoints),
                "missiles scorch adjacent modules without extra HP damage");
            var lost = scorched.Modules.Single(m=>m.Definition.Kind==ModuleKind.Fabricator);
            lost.Damage(5000,Vector2.Down);
            Check(scorched.BrokenFrames().Single().Side==36 && !scorched.CanBuild && !scorched.Modules.Contains(lost) &&
                scorched.DamageMarks()!.Last()==36,"destroyed tool retains only a directional frame");
            scorched.DestroyShip();
            var debris = game.Strategy.Wrecks.Last();
            Check(debris.Tiles is { } tiles && tiles.Last()==36 && tiles.Where((_,i)=>i%4==3).Any(b=>b>0 && b<32) &&
                tiles.Where((_,i)=>i%4<2).Any(b=>b!=0) && MatchSnapshot.Read(game,Team.Player).Wrecks
                    .Single(w=>w.Id==debris.Id).Tiles!.SequenceEqual(tiles),"wrecks replicate actual breaches and scorch marks");
            var batteryTest = game.World.SpawnShip(Team.Player,plans[1],game.Home.Position + new Vector2(700,0));
            var intact = MatchSnapshot.Read(game,Team.Player).Ships.Single(s=>s.Id==batteryTest.Serial);
            batteryTest.Modules.First(m=>m.Placement.Kind==ModuleKind.Engine).Damage(5000,Vector2.Left);
            batteryTest.Modules.Last().Damage(15,Vector2.Right);
            var pierced = MatchSnapshot.Read(game,Team.Player).Ships.Single(s=>s.Id==batteryTest.Serial);
            batteryTest.ApplyReplica(intact);
            Check(!batteryTest.HasFrames && batteryTest.DamageMarks()==null,"intact snapshot clears torn frames");
            batteryTest.ApplyReplica(pierced);
            Check(pierced.Scars is { Length:8 } && batteryTest.DamageMarks()!.SequenceEqual(pierced.Scars),
                "replica reads a destroyed slot and a later live breach in one snapshot");
            batteryTest.RepairStep(5000);
            Check(batteryTest.BrokenFrames().Single().Side==40 && batteryTest.RepairStep(5000)>0 &&
                !batteryTest.HasFrames && batteryTest.DamageMarks()==null,"repair replaces a torn engine frame with one live module");
            batteryTest.Modules.First(m => m.Placement.Kind == ModuleKind.Battery).Damage(5000);
            Check(!batteryTest.Alive,"loss of the last battery leaves a wreck");
            var armorSite = game.World.Points.Last().Position;
            var armoredMine = game.Strategy.Spawn(InstallationKind.Mine,Team.Player,armorSite);
            Check(Finish(armoredMine,InstallationUpgrade.MineArmor) && armoredMine.Hp == 1100 && armoredMine.Income == 10,"armor path trades mining income for durability");
            game.Economy.Refund(Team.Player,1050);
            Check(Finish(armoredMine,InstallationUpgrade.MineFortress) && armoredMine.Hp==1800 && armoredMine.Income==13 &&
                armoredMine.FireRange==360,"defense mine adds a gun at T3");
            var dummy = game.Strategy.Spawn(InstallationKind.Station,Team.Enemy,armorSite+Vector2.Right*150);
            Check(armoredMine.AssignTarget(dummy,false),"T3 mine accepts a fire order");
            armoredMine._PhysicsProcess(.1);
            Check(dummy.Hp==dummy.MaxHp-12 && armoredMine.ReloadProgress==0,"T3 mine fires and reloads");
            game.Strategy.Remove(dummy);
            Check(Revert(armoredMine) && !armoredMine.HasGun,"rolling back removes the mine gun");
            armoredMine.ReceiveHit(800,armorSite+Vector2.Up*200,armorSite);
            int breach = armoredMine.Skin.Marks & 255;
            armoredMine.ReceiveHit(3000,armorSite+Vector2.Right*200,armorSite);
            var mineWreck = game.Strategy.Wrecks.Last();
            Check(mineWreck.Structure?.Marks == armoredMine.Skin.Marks && (armoredMine.Skin.Marks&255) == breach &&
                armoredMine.Skin.Marks>>8 != 0,"a lethal hit on the opposite side preserves the first breach");
            Check(armoredMine.Countdown < 0 && !game.Strategy.Installations.Contains(armoredMine),"armored mine does not explode");
            var site = game.Home.Position + new Vector2(280,490);
            builder.Position = site + Vector2.Right * 130;
            Check(game.Strategy.Build(builder,InstallationKind.Station,site) == "","builder places the base support station");
            await Wait(20,() => game.Strategy.Installations.Any(s => s.Kind == InstallationKind.Station));
            var station = game.Strategy.Installations.Single(s => s.Kind == InstallationKind.Station);
            Check(Finish(station,InstallationUpgrade.Repair) && station.Dock != null &&
                !station.Improve(InstallationUpgrade.Shield) && Finish(station,InstallationUpgrade.Repair2) && station.Dock.Tier == 2,
                "repair station is exclusive and reaches T2");
            var patient = game.World.SpawnShip(Team.Player,plans[1],site + Vector2.Down * 180);
            builder.Modules.First(m => m.Hp > 55).Damage(50);
            patient.Modules.First(m => m.Hp > 55).Damage(50);
            float damaged = builder.Hp;
            station.Dock!._PhysicsProcess(.25);
            Check(station.Dock.ActiveShip == builder && builder.Hp > damaged,"automatic repair selects a damaged ship in range");
            game.InputController.TrySelectStructure(site);
            using (var order = new InputEventMouseButton { ButtonIndex = MouseButton.Right,Pressed = true,
                Position = game.World.GetCanvasTransform() * patient.Position }) game.InputController._UnhandledInput(order);
            damaged = patient.Hp;
            station.Dock._PhysicsProcess(.25);
            Check(station.Dock.ActiveShip == patient && patient.Hp > damaged,"right-click changes repair priority");
            var turretRepair = game.Strategy.Spawn(InstallationKind.Defense,Team.Player,site + Vector2.Up * 200);
            turretRepair.Hp -= 130;
            using (var order = new InputEventMouseButton { ButtonIndex = MouseButton.Right,Pressed = true,
                Position = game.World.GetCanvasTransform() * turretRepair.Position }) game.InputController._UnhandledInput(order);
            game.Network.SetRepair(new[] { station },false);
            var supplyFunds = game.Economy.Resources(Team.Player);
            patient.TryConsume(ModuleKind.Turret);
            var rounds = patient.Ammo;
            station.Dock._PhysicsProcess(.25);
            Check(!station.Dock.RepairEnabled && patient.Ammo > rounds && turretRepair.Hp == turretRepair.MaxHp-130 &&
                game.Economy.Resources(Team.Player) == supplyFunds,"disabled repair still provides free ammunition");
            game.Network.SetRepair(new[] { station },true);
            station.Dock.Prioritize(turretRepair);
            var repairFunds = game.Economy.Resources(Team.Player);
            station.Dock._PhysicsProcess(.25);
            Check(station.Dock.ActiveBuilding == turretRepair && station.Dock.ActiveShip == null &&
                turretRepair.Hp == turretRepair.MaxHp-92.5f && game.Economy.Resources(Team.Player) < repairFunds,
                "dock priority switches to the right-clicked turret and spends alloy");
            var neighbor = game.Strategy.Spawn(InstallationKind.Station,Team.Player,site + Vector2.Left * 240);
            neighbor.Hp -= 80;
            neighbor.Skin.Strike(Vector2.Right,1,neighbor.Hp/neighbor.MaxHp);
            for (int i=0;i<10;i++) station.Dock._PhysicsProcess(.25);
            Check(!turretRepair.NeedsRepair && !neighbor.NeedsRepair,"station automatically repairs nearby structures");
            Check(neighbor.Skin.Marks==0,"a fully repaired station has intact plating");
            station.Hp -= 150;
            station.Dock._PhysicsProcess(.25);
            Check(station.Hp == station.MaxHp-150,"repair station cannot heal itself");
            game.InputController.Select(new[] {builder});
            game.InputController.Command(site,false);
            game.Strategy.AdvanceConstruction(.5f);
            Check(station.Hp == station.MaxHp-150+builder.BuildPower,"builder repairs a repair station");
            turretRepair.Hp -= 10;
            game.InputController.Command(turretRepair.Position,false,true);
            Check(game.Strategy.ConstructionPlan(Team.Player).Count(p => p.Repairing) == 2,"Shift queues a second repair");
            game.Strategy.AdvanceConstruction(5);
            builder.Position = turretRepair.Position + Vector2.Right * 120;
            game.Strategy.AdvanceConstruction(.5f);
            Check(!turretRepair.NeedsRepair && !game.Strategy.Busy(builder),"repair finishes and advances the queue");
            turretRepair.ReceiveHit(100,site,site);
            Check((turretRepair.Skin.Marks&15)==4 && MatchSnapshot.Read(game,Team.Player).Stations
                .Single(x=>x.Id==turretRepair.Serial).Marks==turretRepair.Skin.Marks,
                "structure impact side is included in the guest snapshot");
            Check(turretRepair.RepairStep(30) == 0,"recent hits pause building repairs");
            game.Strategy.Remove(turretRepair);
            game.Strategy.Remove(neighbor);
            game.InputController.TrySelectStructure(site);
            Check(Revert(station) && station.Dock!.Tier == 1 && Revert(station) && station.Dock == null &&
                Finish(station,InstallationUpgrade.Shield) && Finish(station,InstallationUpgrade.Shield2),
                "rollback releases the branch and allows the shield path up to T2");
            var inside = station.Position + Vector2.Left * 250;
            var protectedShip = game.World.SpawnShip(Team.Player,plans[1],inside);
            var from = station.Position + Vector2.Left * 950;
            float protectedHp = protectedShip.Hp;
            game.Combat.Fire(from,protectedShip,inside,50,Team.Enemy,true);
            Check(station.Shield == 850 && protectedShip.Hp == protectedHp,"station shield absorbs hostile fire before it reaches a protected ship");
            var rocket = game.Combat.LaunchMissile(station.Position + Vector2.Left * (station.ShieldRadius + 1),protectedShip,70,Team.Enemy);
            game.Combat._PhysicsProcess(1d / 60);
            Check(game.Combat.Missiles.Contains(rocket) && station.Shield == 850 && protectedShip.Hp == protectedHp,
                "missiles bypass the field boundary");
            game.Combat.Missiles.Remove(rocket);
            game.Combat.Fire(from,protectedShip,inside,10,Team.Enemy,false);
            Check(station.Shield == 850 && protectedShip.Hp < protectedHp,"kinetic fire bypasses station shields");
            protectedHp = protectedShip.Hp;
            game.Combat.Fire(station.Position,protectedShip,inside,40,Team.Enemy,true);
            Check(station.Shield == 850 && protectedShip.Hp < protectedHp,"enemy fire from inside bypasses the field");
            var defense = game.Strategy.Spawn(InstallationKind.Interceptor,Team.Player,inside + Vector2.Up * 140);
            protectedHp = protectedShip.Hp;
            game.Combat.Fire(from,protectedShip,inside,10,Team.Enemy,false);
            Check(defense.Charge == 80 && protectedShip.Hp == protectedHp,"laser station intercepts kinetic shot using charge");
            defense._PhysicsProcess(.4);
            var incoming = game.Combat.LaunchMissile(inside+Vector2.Left*150,protectedShip,40,Team.Enemy);
            game.Combat._PhysicsProcess(1d/60);
            Check(incoming.Hp == 2 && defense.Charge == 64,"one defensive pulse only weakens a missile");
            game.Combat.Missiles.Remove(incoming);
            var turret = game.Strategy.Spawn(InstallationKind.Defense,Team.Player,game.Home.Position + new Vector2(700,-270));
            foreach (var (first,second) in new[] {
                (InstallationUpgrade.Cannon,InstallationUpgrade.Cannon2),(InstallationUpgrade.Missile,InstallationUpgrade.Missile2),
                (InstallationUpgrade.Laser,InstallationUpgrade.Laser2),(InstallationUpgrade.Artillery,InstallationUpgrade.Artillery2) })
            {
                game.Economy.Refund(Team.Player,1500);
                Check(!turret.Improve(second) && Finish(turret,first) && Finish(turret,second) &&
                    Revert(turret) && turret.Upgrade == first && Revert(turret),"turret branch validates parent tiers and rolls back step by step");
            }
            var gun = game.Strategy.Spawn(InstallationKind.Defense,Team.Player,game.Home.Position + Vector2.Up * 700);
            var distant = game.Strategy.Spawn(InstallationKind.Station,Team.Enemy,gun.Position + Vector2.Down * 1400);
            game.Economy.Refund(Team.Player,1300);
            Check(Finish(gun,InstallationUpgrade.Artillery),"artillery can be researched");
            gun._PhysicsProcess(.1);
            Check(distant.Hp == distant.MaxHp,"T1 artillery cannot reach 1400");
            Check(Finish(gun,InstallationUpgrade.Artillery2),"artillery reaches T2");
            gun._PhysicsProcess(.1);
            Check(gun.TurretAngle > 0 && distant.Hp == distant.MaxHp,"the barrel turns before the first shot");
            gun._PhysicsProcess(.3);
            Check(distant.Hp == distant.MaxHp - 145,"T2 artillery hits beyond missile turret range");
            Check(gun.ReloadProgress == 0 && Mathf.IsEqualApprox(MatchSnapshot.Read(game,Team.Player).Stations
                .Single(s => s.Id == gun.Serial).Reload,3.6f),"artillery begins a replicated 3.6 second reload");
            gun._PhysicsProcess(1.8);
            Check(Mathf.IsEqualApprox(gun.ReloadProgress,.5f),"artillery shows half reload before the next shot");
            game.Strategy.Remove(distant);
            var closer=game.Strategy.Spawn(InstallationKind.Station,Team.Enemy,gun.Position+Vector2.Right*180);
            var further=game.Strategy.Spawn(InstallationKind.Station,Team.Enemy,gun.Position+Vector2.Down*260);
            game.InputController.SelectStructures(new[]{gun});
            foreach (var target in new[]{further,closer})
            {
                using var order = new InputEventMouseButton { ButtonIndex=MouseButton.Right,Pressed=true,
                    ShiftPressed=target==closer,Position=game.World.GetCanvasTransform()*target.Position };
                game.InputController._UnhandledInput(order);
            }
            gun._PhysicsProcess(4);
            Check(gun.FireRange==1550 && gun.FireOrders()?.Length==4 && further.Hp<further.MaxHp && closer.Hp==closer.MaxHp,
                "artillery prioritizes ordered targets over the nearest enemy");
            further.ReceiveHit(1000,gun.Position,further.Position);
            gun._PhysicsProcess(.2);
            Check(gun.TurretAngle < Mathf.Pi/2 && gun.ReloadRemaining > 0 && closer.Hp == closer.MaxHp,
                "artillery tracks the next target during reload");
            gun._PhysicsProcess(4);
            Check(closer.Hp<closer.MaxHp && gun.FireOrders()?.Length==2,"turret advances to the next live target");
            game.Strategy.Remove(closer);
            game.Strategy.Remove(gun);
            builder.Position = station.Position + Vector2.Right * 130;
            var input = game.InputController;
            input.Select(new[] { builder }); input.StartDismantle();
            using (var click = new InputEventMouseButton { ButtonIndex = MouseButton.Left,Pressed = true,
                Position = game.World.GetCanvasTransform() * station.Position }) input._UnhandledInput(click);
            Check(game.Strategy.ConstructionPlan(Team.Player).Any(p => p.Dismantling),"builder can order dismantling on a friendly structure");
            await Wait(25,() => !game.Strategy.Installations.Contains(station));
            Check(!game.Strategy.Installations.Contains(station),"dismantling removes the building and its shield");
            var fields = Enumerable.Range(0,4).Select(i => game.Strategy.Spawn(InstallationKind.Station,Team.Player,
                site + Vector2.Right * (i * 200))).ToArray();
            var beforeFields = game.Economy.Resources(Team.Player);
            game.Network.Upgrade(fields,InstallationUpgrade.Shield);
            Check(beforeFields >= 1800 && fields.All(s => s.Pending == null) && game.Economy.Resources(Team.Player) == beforeFields,
                "four overlapping fields in one order are rejected without spending");
            Check(fields.Take(3).All(s => s.Improve(InstallationUpgrade.Shield)) && !fields[3].Improve(InstallationUpgrade.Shield),
                "pending shields reserve the limit of three overlapping fields");
            fields[0].AdvanceUpgrade(fields[0].UpgradeRemaining / 2);
            var balance = game.Economy.Resources(Team.Player);
            Check(fields[0].CancelUpgrade(InstallationUpgrade.Shield) && game.Economy.Resources(Team.Player) == balance + 225 &&
                fields[3].Improve(InstallationUpgrade.Shield),"cancel refunds unused work and frees field coverage");
            game.Economy.Refund(Team.Player,5000);
            patient = game.World.SpawnShip(Team.Player,plans[1],game.Home.Position + new Vector2(400,700));
            patient.Modules.First().Damage(10);
            builder.Position = patient.Position + Vector2.Right * 145;
            input.Select(new[] { builder });
            input.Command(patient.Position,false);
            var funds = game.Economy.Resources(Team.Player);
            game.Strategy.AdvanceConstruction(.5f);
            Check(!patient.NeedsRepair && !game.Strategy.Busy(builder) && game.Economy.Resources(Team.Player)<funds,
                "right-click a damaged ship to repair it for alloy");
            var home = game.Home;
            hp = home.MaxHp;
            game.Economy.ApplySideResources(Team.Player,9999);
            game.Network.Headquarters(home);
            Check(home.Remaining==0 && game.Economy.Resources(Team.Player)==9999,"HQ requires the full 10000 alloy");
            game.Economy.Refund(Team.Player,1);
            game.Network.Headquarters(home);
            Check(game.Economy.Resources(Team.Player)==0,"T2 HQ costs exactly 10000 alloy");
            home.TickDefense(17);
            Check(home.Tier==1 && home.Remaining==1,"HQ defenses wait for upgrade completion");
            home.TickDefense(1);
            Check(home.Tier==2 && home.MaxHp==hp*1.5f && home.Radius==100,"T2 HQ is larger and stronger");
            var attacker = game.Strategy.Spawn(InstallationKind.Station,Team.Enemy,home.Position+Vector2.Right*310);
            home.TickDefense(1);
            Check(attacker.Hp==attacker.MaxHp-38-2*14,"upgraded HQ fires its main gun and both auxiliary weapons");
            var priority = game.Strategy.Spawn(InstallationKind.Station,Team.Enemy,home.Position+Vector2.Down*360);
            game.InputController.TrySelectStructure(home.Position);
            void AimHQ(Vector2 at,bool shift=false)
            {
                using var click = new InputEventMouseButton { Pressed=true,ButtonIndex=MouseButton.Right,ShiftPressed=shift,
                    Position=game.World.GetCanvasTransform()*at };
                game.InputController._UnhandledInput(click);
            }
            AimHQ(priority.Position);
            AimHQ(attacker.Position,true);
            home.TickDefense(1);
            Check(priority.Hp==priority.MaxHp-66 && MatchSnapshot.Read(game,Team.Player).HeadquartersStates![0].FireOrders?.Length==4,
                "HQ prioritizes the selected target and replicates its queue");
            AimHQ(home.Position);
            Check(home.FireOrders()==null,"empty right click restores automatic HQ fire");
            game.Strategy.Remove(priority);
            game.Strategy.Remove(attacker);
            game.Network.Headquarters(home);
            funds = game.Economy.Resources(Team.Player);
            home.TickDefense(9);
            Check(home.Tier==1 && home.MaxHp==hp && game.Economy.Resources(Team.Player)==funds+5000,"HQ timed refund");
            GD.Print($"ALL {_passed} ATTRITION CHECKS PASSED");
            game.StartMatch(game.Rules with { Mode = MatchMode.Control });
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); game.QuitGame(1); }
    }

    public async void RunMap(GameManager game)
    {
        _game = game;
        try
        {
            foreach (var ai in game.GetChildren().OfType<EnemyAI>()) ai.Enabled = false;
            Engine.TimeScale = 6;
            var world = game.World;
            var strategy = game.Strategy;
            var builder = world.Ships.First(s => s.Team == game.LocalTeam);
            await Advance(.5f);
            Check(world.Bases.Count == game.Rules.PositionCount && world.Ships.Count == world.Bases.Count,"all seats spawn");
            Check(world.Points.Count == game.Level.PointCount && world.Points.Select(p => p.Position).Distinct().Count() == world.Points.Count,"distinct objectives");
            Check(strategy.Wrecks.Count(w => w.Design == null) == game.Level.Ruins().Length,"station wrecks clear of obstacles");
            if (game.Level.Id == 5) Check(strategy.Wrecks.Count(w => w.Design != null) == 6,"drifting ship hulls");
            Check(world.Installations.Count == Enumerable.Range(0,world.Points.Count).Sum(game.Level.Guards),"map defenders");
            Check(world.Installations.All(s => s.GuardPost != null && !s.NeedsRepair && !s.Rollback()),"guards cannot rebuild");
            var snapshot = MatchSnapshot.Read(game,game.LocalTeam);
            Check(snapshot.Points.Count(p => p.Guarded) == world.Points.Count(p => p.Guarded) &&
                snapshot.Wrecks.Count(w => w.Plan == null) == game.Level.Ruins().Length,"replicated guard and ruin states");
            if (world.Points.FirstOrDefault(p => p.Guarded) is { } node)
            {
                var guards = world.Installations.Where(g => g.GuardPost == node).ToArray();
                builder.Position = node.Position;
                if (game.Rules.Mining) Check(strategy.Build(builder,InstallationKind.Mine,node.Position) != "","guards block construction");
                // Stop at first contact, before a second salvo can destroy the builder.
                float deadline = game.Elapsed + 2;
                await Wait(3,() => builder.Hp < builder.InitialHp || game.Elapsed >= deadline);
                Check(node.Control == 0 && builder.Alive && builder.Hp < builder.InitialHp,"guards attack and prevent capture");
                foreach (var guard in guards)
                {
                    Check(node.Guarded,"last guard still locks node");
                    guard.ReceiveHit(10000,builder.Position,guard.Position);
                    Check(strategy.Wrecks.Last().Structure is { } source && source.Kind == guard.Kind && source.Upgrade == guard.Upgrade &&
                        source.Marks == guard.Skin.Marks && source.Marks != 0 && strategy.Wrecks.Last().Rotation == guard.TurretAngle,
                        "guard ruins retain the destroyed station type and tier");
                }
                Check(!node.Guarded && strategy.Wrecks.Count == snapshot.Wrecks.Length+guards.Length,"guards leave salvage");
                Check(MatchSnapshot.Read(game,game.LocalTeam).Wrecks.Count(w => w.Structure is { Marks:>0 }) == guards.Length,
                    "the network snapshot retains guard wreck variants");
                if (game.Rules.Mining)
                    Check(strategy.Build(builder,InstallationKind.Mine,node.Position) == "","cleared deposit can be mined");
                await Advance(14);
                Check(game.Rules.Mining ? world.Installations.Any(s => s.Position == node.Position && s.Kind == InstallationKind.Mine)
                    : node.Owner == game.LocalTeam,"cleared node secured");
            }
            if (strategy.Wrecks.FirstOrDefault() is { } ruin)
            {
                builder.Position = ruin.Position;
                double before = game.Economy.Resources(builder.Team);
                strategy.Salvage(builder,ruin);
                await Advance(25);
                Check(!strategy.Wrecks.Contains(ruin) && game.Economy.Resources(builder.Team) >= before + ruin.Resources,"builders recover alloy");
            }
            GD.Print($"ALL {_passed} MAP {game.Level.Id} CHECKS PASSED");
            game.QuitGame();
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); game.QuitGame(1); }
    }

    public async void RunOpening(GameManager game)
    {
        _game = game;
        try
        {
            Engine.TimeScale = 8;
            var home = game.World.Bases[(int)Team.Enemy];
            var sites = game.Strategy.Installations;
            var seen = new System.Collections.Generic.HashSet<int>();
            bool mining = game.Rules.Mining;
            bool blocked = OS.GetCmdlineUserArgs().Contains("--occupied");
            if (blocked)
                foreach (var point in game.World.Points)
                    game.Strategy.Spawn(InstallationKind.Mine,Team.Player,point.Position);
            bool mineFirst = mining && !blocked && game.World.Points.Any(p => !p.Guarded);
            GD.Print($"AI map={game.Level.Id} difficulty={game.Difficulty} mode={game.Rules.Mode}");
            await Wait(12,() => game.Strategy.ConstructionPlan(Team.Enemy).Any(p => p.Owned));
            Check(game.Strategy.ConstructionPlan(Team.Enemy).First(p => p.Owned).Kind ==
                (mineFirst ? InstallationKind.Mine : InstallationKind.Yard1),"AI opening matches resource rules");
            bool testRebuild = mineFirst && game.Level.Id == 1;
            // Allow time to build the last defense with a 15 alloy/s fabricator.
            while (game.Elapsed < (testRebuild ? 185 : 255) && !game.Finished)
            {
                foreach (var s in sites.Where(s => s.Team==Team.Enemy && seen.Add(s.Serial)))
                    GD.Print($"AI t={game.Elapsed:0} {s.Kind} at {s.Position} income={game.Economy.Income(Team.Enemy):0.0}");
                await Advance(1);
            }
            var built = sites.Where(s=>s.Team==Team.Enemy && s.Alive).ToArray();
            var mines = built.Where(s=>s.Kind==InstallationKind.Mine).ToArray();
            var guns = built.Where(s=>s.Kind==InstallationKind.Defense).ToArray();
            Check(built.Length>=2 && built[0].Kind==(mineFirst ? InstallationKind.Mine : InstallationKind.Yard1) &&
                (!mineFirst || built[1].Yard!=null),"AI completes the mine before the yard where mining is possible");
            Check(guns.Any(g => g.Position.DistanceTo(home.Position) <= 540),"AI protects HQ");
            Check(game.World.Ships.Any(s=>s.Team==Team.Enemy && s.HasWeapons),"AI produces armed ships");
            if (mineFirst)
            {
                Check(mines.Length>=2 && mines.Any(m=>m.Income>9),"AI expands and upgrades income");
                Check(mines.All(m=>guns.Any(g=>g.Position.DistanceTo(m.Position)<=g.FireRange && Navigation.Clear(game.World,g.Position,m.Position,0) &&
                    (m.Upgrade is not (InstallationUpgrade.MineOutput or InstallationUpgrade.MineOutput3) || g.Position.DistanceTo(m.Position)>Installation.BlastRadius))),
                    "AI defends every deposit and keeps turrets outside the blast");
                if (testRebuild)
                {
                    var lost = guns.MinBy(g => g.Position.DistanceSquaredTo(mines[0].Position))!;
                    var at = lost.Position;
                    game.Strategy.Remove(lost);
                    float deadline = game.Elapsed + 85;
                    while (game.Elapsed < deadline && !game.Finished && !sites.Any(g => g.Team==Team.Enemy &&
                        g.Kind==InstallationKind.Defense && g.Position.DistanceTo(at)<50))
                        await Advance(1);
                    GD.Print($"AI after turret loss t={game.Elapsed:0} finished={game.Finished}, builders={game.World.Ships.Count(s=>s.Team==Team.Enemy && s.CanBuild)}");
                    Check(sites.Any(g => g.Team==Team.Enemy && g.Kind==InstallationKind.Defense &&
                        g.Position.DistanceTo(at)<50),"AI replaces a destroyed mine defense");
                }
            }
            else if (mining && !blocked) Check(mines.Length > 0,"AI clears a defended node and builds its first mine");
            else Check(mines.Length==0,"AI skips unavailable mines");
            GD.Print($"ALL {_passed} AI OPENING CHECKS PASSED");
            game.QuitGame();
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); game.QuitGame(1); }
    }

    public async void NetworkTest(GameManager game,string[] args)
    {
        _game = game;
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            bool host = args.Contains("--network-test-host");
            bool teams = args.Contains("--teams");
            bool coop = args.Contains("--coop");
            var expected = new MatchRules(1,MatchMode.Attrition,true,0,teams ? MatchSeats.Teams : coop ? MatchSeats.Coop : MatchSeats.Duel);
            var network = game.Network;
            if (!network.InMatch)
            {
                if (host)
                {
                    network.Host(expected,34707);
                    await Wait(12,() => network.CanStart);
                    network.Launch();
                }
                else
                {
                    network.Join("127.0.0.1:34707");
                    await Wait(12,() => network.InMatch);
                }
                return;
            }
            Check(game.Rules.Seats == expected.Seats,"all peers agree on match format");
            var ship = game.World.Ships.First(s => s.Team == game.LocalTeam);
            if (args.Contains("--tempo-test"))
            {
                await Wait(8,() => game.Elapsed > 1);
                if (!host) game.ChangeSpeed(1);
                await Wait(5,() => network.TempoVoteId != 0);
                Check(game.SpeedIndex == 2 && network.ProposedSpeed == 3 && network.Voters == 2,"speed waits for both players");
                // Allow the guest to observe the pending vote before the host rejects it.
                if (host) { await Advance(.5f); network.VoteTempo(false); }
                await Wait(5,() => network.TempoVoteId == 0);
                Check(game.SpeedIndex == 2,"declining preserves normal speed");
                if (!host) game.TogglePause();
                else { await Wait(5,() => network.TempoVoteId != 0); network.VoteTempo(true); }
                await Wait(5,() => game.ManualPause);
                Check(GetTree().Paused && !game.Menus.PauseMenuVisible,"shared tactical pause");
                var location = ship.Position;
                if (args.Contains("--timeout-test"))
                {
                    if (!host) game.ChangeSpeed(-1);
                    await Wait(5,() => network.TempoVoteId != 0);
                    double start = Time.GetTicksMsec();
                    await Wait(25,() => network.TempoVoteId == 0);
                    Check(Time.GetTicksMsec()-start >= 18500 && !network.Reconnecting && game.ManualPause &&
                        game.SpeedIndex == 2 && network.SnapshotAge < 1000,"vote expires during a long pause with the link still alive");
                }
                if (!host) network.Order(new[]{ship},OrderKind.Move,location + Vector2.Down*400);
                await Wait(5,() => game.World.Ships.Any(s => s.Team == Team.Enemy && s.Order == OrderKind.Move));
                Check(ship.Position == location && network.SnapshotAge < 1000,"orders arrive and simulation stays still");
                if (host) game.ChangeSpeed(1);
                else { await Wait(5,() => network.TempoVoteId != 0); network.VoteTempo(true); }
                await Wait(5,() => game.SpeedIndex == 3);
                Check(GetTree().Paused,"changing speed preserves shared pause");
                if (!host) game.TogglePause();
                else { await Wait(5,() => network.TempoVoteId != 0); network.VoteTempo(true); }
                await Wait(5,() => !game.ManualPause);
                game.Menus.OpenMatchMenu();
                Check(!GetTree().Paused && Engine.TimeScale == 2,"menu does not pause online play");
                game.Menus.CloseToMatch();
                await Wait(6,() => game.Elapsed > 4);
                if (!host) Check(ship.Position.DistanceTo(location)>40,"paused order runs after resume");
                if (host) { game.EndMatch(true); await Wait(8,() => network.Connected == 1); }
                else await Wait(8,() => game.Finished);
                GD.Print($"ALL {_passed} NETWORK TEMPO CHECKS PASSED");
                game.QuitGame(); return;
            }
            if (!host)
            {
                await Wait(8,() => game.Elapsed > 1);
                network.Order(new[] { ship },OrderKind.Move,ship.Position + Vector2.Down * 530);
                await Wait(10,() => ship.Order == OrderKind.Move);
                Check(game.Elapsed > 1 && network.IsClient,"client receives authoritative clock and order");
                await Wait(12,() => ship.Position.DistanceTo(ship.Destination) < 70);
                Check(ship.Position.DistanceTo(ship.Destination) < 70,"client sees movement executed on host");
                if (!teams && !coop)
                {
                    var target = ship.Position + Vector2.Right * -260;
                    network.Formation(new[] { ship },target,-Mathf.Pi / 2);
                    await Wait(8,() => ship.Order == OrderKind.Move && ship.Destination.DistanceTo(target) < 90);
                    Check(ship.Destination.DistanceTo(target) < 90,"client formation command reaches the host");
                    network.Patrol(new[] { ship },new[] { ship.Position+Vector2.Up*180,
                        ship.Position+new Vector2(-190,-300),ship.Position+Vector2.Left*210 });
                    await Wait(8,() => ship.Order == OrderKind.Patrol);
                    Check(ship.Order == OrderKind.Patrol && ship.RouteMarkers().Count()==3,"client patrol loop is synchronized");
                    await Wait(8,() => network.Contacts.Any(c => c.Kind == TacticalEvent.Battle && c.Message == "Сетевой тест"));
                    Check(network.Contacts.Any(c => c.Message == "Сетевой тест"),"client receives team tactical alert");
                }
                if (!teams)
                {
                    var yard = game.World.YardsFor(game.LocalTeam).First();
                    if (!coop)
                    {
                        var heavy = game.World.Ships.Single(s=>s.Team==game.LocalTeam && s.Design.Tier==3);
                        var cannon = heavy.Weapons.Single(m=>m.Definition.Kind==ModuleKind.Artillery);
                        Check(heavy.Design.ValidateStrategic()=="" && cannon.HitBox.Size==Vector2.One*36 &&
                            Mathf.Abs(Mathf.AngleDifference(cannon.ReplicaAngle,1.3f))<.015f,"guest receives heavy ship, footprint and heading");
                        Check((cannon.Skin.Marks&255)==(6<<4|8) &&
                            game.Strategy.Installations.Any(i=>i.Team==game.LocalTeam && i.Yard!=null && (i.Skin.Marks&15)==12),
                            "guest sees the same left impact on the gun and top impact on the yard");
                    }
                    network.Produce(yard,FleetCatalogue.Defaults()[1],3);
                    await Wait(8,() => yard.Queue.Count > 0);
                    Check(yard.Queue[0].Blueprint.Name == "Перехватчик" && yard.Queue[0].Count == 3,"client sees its grouped production order");
                    Check(yard.IsProcessing() && !yard.IsPhysicsProcessing(),"guest animates assembly without simulating production");
                    if (!coop)
                    {
                        var stations = game.Strategy.Installations.Where(s => s.Team == game.LocalTeam && s.Yard != null).ToArray();
                        Check(stations.Length == 2,"client has two production yards");
                        var support = game.Strategy.Installations.Single(s => s.Team == game.LocalTeam && s.Dock != null);
                        network.SetRepair(new[] { support },false);
                        await Wait(4,() => support.Dock?.RepairEnabled == false);
                        Check(!support.Dock!.RepairEnabled,"guest can disable paid repair on host");
                        Check(game.Strategy.Installations.Any(s => s.Kind == InstallationKind.Interceptor &&
                            s.Team == game.LocalTeam && s.Charge > 0 && s.Charge < 100),"guest receives interceptor charge");
                        network.RepeatProduction(new[] { yard },FleetCatalogue.Defaults()[1]);
                        await Wait(4,() => yard.RepeatPlan != null);
                        Check(yard.Repeats(FleetCatalogue.Defaults()[1]) && yard.QueuedShips == 3,"guest sees repeat without disturbing paid queue");
                        network.RepeatProduction(new[] { yard },null);
                        await Wait(4,() => yard.RepeatPlan == null);
                        network.Upgrade(stations,InstallationUpgrade.Yard2);
                        network.Headquarters(game.Home);
                        var patient = game.World.Ships.Single(s=>s.Team==game.LocalTeam && s.Design.Tier==3);
                        network.RepairShip(new[] {ship},patient,false);
                        network.AssistProduction(new[] {ship},stations.Single(s=>s.Yard==yard),true);
                        await Wait(4,() => stations.All(s => s.Pending != null));
                        Check(stations.All(s => s.UpgradeRemaining > 0 && s.Yard!.Tier == 1),"client sees both upgrade timers before tier changes");
                        await Wait(13,() => yard.ProductionRate>1);
                        Check(!patient.NeedsRepair && yard.ProductionRate==1.25f,"guest sees the ship repaired before the queued yard assist");
                        await Wait(18,() => stations.All(s => s.Yard!.Tier == 2));
                        Check(yard.Queue.Count > 0 && stations.All(s => s.Upgrade == InstallationUpgrade.Yard2),"client receives both upgraded yards and keeps production");
                        network.Rollback(stations,InstallationUpgrade.Yard2);
                        await Wait(12,() => stations.All(s => s.Yard!.Tier == 1));
                        Check(stations.All(s => s.Upgrade == InstallationUpgrade.None),"client receives a group rollback");
                        await Wait(5,() => game.Home.Tier==2);
                        Check(game.Home.Tier==2 && game.Home.MaxHp==game.Level.BaseHp*1.5f,"client sees its upgraded HQ");
                    }
                }
                if (!teams && !coop)
                {
                    var yard = game.World.YardsFor(game.LocalTeam).First();
                    var rally = yard.Position + new Vector2(-175,160);
                    network.Rally(yard,rally);
                    await Wait(4,() => yard.RallyPoint.DistanceTo(rally) < .1f);
                    Check(yard.RallyPoint.DistanceTo(rally) < .1f,"client rally point is synchronized");
                    await Wait(5,() => game.Strategy.Installations.Any(s => s.Team != game.LocalTeam && s.Kind == InstallationKind.Mine));
                    var mine = game.Strategy.Installations.First(s => s.Team != game.LocalTeam && s.Kind == InstallationKind.Mine);
                    var turret = game.Strategy.Installations.Single(s=>s.Team==game.LocalTeam && s.Kind==InstallationKind.Defense);
                    network.TurretOrder(new[]{turret},mine,false,includeHome:true);
                    await Wait(3,() => turret.FireOrders()?.Length==2 && game.Home.FireOrders()?.Length==2);
                    Check(game.Home.FireOrders()![0]==mine.Position.X,"guest receives the HQ target marker");
                    Check(turret.FireOrders()![0]==mine.Position.X,"guest receives the turret target marker");
                    network.Order(new[] { ship },OrderKind.Move,mine.Position);
                    await Wait(4,() => ship.RouteMarkers().Any(m => m.Attack && m.Position == mine.Position));
                    Check(ship.Order == OrderKind.Attack,"client sees the authoritative attack marker");
                    float bearing = (mine.Position - game.Home.Position).Angle();
                    await Wait(3,() => Mathf.Abs(Mathf.AngleDifference(game.Home.Heading,bearing)) < .01f);
                    Check(Mathf.Abs(Mathf.AngleDifference(game.Home.Heading,bearing)) < .01f,"guest sees the command gun aimed at the mine");
                    await Wait(3,()=>game.Combat.ReplicaBeamsReceived>0);
                    Check(game.Combat.ReplicaBeamsReceived>0,"guest receives typed weapon effects from the host");

                    var site = game.Home.Position + new Vector2(-280,340);
                    network.Build(ship,InstallationKind.Defense,site,true);
                    network.Build(ship,InstallationKind.Station,site + Vector2.Left * 240,true);
                    await Wait(4,() => game.Strategy.ConstructionPlan(game.LocalTeam).Length == 2);
                    Check(game.Strategy.ConstructionPlan(game.LocalTeam).Select(p => p.Kind)
                        .SequenceEqual(new InstallationKind?[] { InstallationKind.Defense,InstallationKind.Station }),"client receives the ordered construction plan");
                    var input = game.InputController;
                    input.Select(new[] { ship });
                    await Wait(8,() => game.Strategy.ConstructionPlan(game.LocalTeam).Any(p => p.Progress > 0));
                    input.Stop();
                    await Wait(4,() => game.Strategy.ConstructionPlan(game.LocalTeam).Any(p => p.Owned && p.BuilderId == 0));
                    var paused = game.Strategy.ConstructionPlan(game.LocalTeam).Single(p => p.Owned);
                    input.Command(site + Vector2.Right * 42,false);
                    await Wait(4,() => game.Strategy.ConstructionPlan(game.LocalTeam).Any(p =>
                        p.SiteId == paused.SiteId && p.BuilderId == ship.Serial && p.Progress > paused.Progress));
                    Check(paused.Progress > 0,"guest resumes a paused blueprint with a right-click");
                    input.Stop();
                    await Wait(4,() => game.Strategy.ConstructionPlan(game.LocalTeam).Any(p => p.SiteId == paused.SiteId && p.BuilderId == 0));
                    network.DismantleSite(new[] { ship },paused.SiteId,false);
                    await Wait(6,() => game.Strategy.ConstructionPlan(game.LocalTeam).All(p => p.SiteId != paused.SiteId));
                    Check(!game.Strategy.Installations.Any(s => s.Position.DistanceTo(site)<60),"guest removes paused site without spawning a structure");
                }
                await Wait(12,() => game.Finished);
                Check(game.Victory == (game.LocalTeam == Team.Player),"winner is synchronized by team");
            }
            else
            {
                if (!teams)
                {
                    var side = coop ? Team.Player : Team.Enemy;
                    var basePosition = game.World.Bases[(int)side].Position;
                    game.Strategy.Spawn(InstallationKind.Yard1,side,basePosition + new Vector2(side == Team.Enemy ? -220 : 220,-320));
                    if (!coop)
                    {
                        var second=game.Strategy.Spawn(InstallationKind.Yard1,side,basePosition + new Vector2(-600,-320));
                        second.ReceiveHit(80,second.Position+Vector2.Up*180,second.Position);
                        var support = game.Strategy.Spawn(InstallationKind.Station,side,basePosition + new Vector2(-950,710));
                        Finish(support,InstallationUpgrade.Repair);
                        var laser = game.Strategy.Spawn(InstallationKind.Interceptor,side,basePosition + new Vector2(-1190,710));
                        laser.TryIntercept(laser.Position + Vector2.Right * 40);
                        laser.SetPhysicsProcess(false);
                        var heavy=game.World.SpawnShip(side,FleetCatalogue.Defaults()[8],basePosition+Vector2.Down*800);
                        var gun=heavy.Weapons.Single(m=>m.Definition.Kind==ModuleKind.Artillery);
                        gun.AimAngle=1.3f;
                        gun.Damage(gun.Hp*.4f,Vector2.Left);
                    }
                    game.Economy.Refund(side,3300+BaseStation.UpgradeCost);
                }
                await Wait(15,() => game.World.Ships.Any(s => s.Order == OrderKind.Move && (coop || teams || s.Team == Team.Enemy)));
                Check(network.Connected == (teams ? 4 : 2),"all required seats are connected");
                if (!teams && !coop)
                {
                    await Wait(15,() => game.World.Ships.Any(s => s.Team == Team.Enemy && s.Order == OrderKind.Patrol));
                    var home = game.World.Bases[(int)Team.Enemy].Position;
                    network.Alert(Team.Enemy,TacticalEvent.Battle,home,"Сетевой тест");
                    var yard = game.World.YardsFor(Team.Enemy).First();
                    await Wait(20,() => yard.Tier == 2);
                    await Wait(12,() => yard.Tier == 1);
                    // Spawn the target after the timed upgrade so base fire cannot destroy it during the wait.
                    game.Strategy.Spawn(InstallationKind.Defense,Team.Enemy,home + new Vector2(-520,-60));
                    game.Strategy.Spawn(InstallationKind.Mine,Team.Player,home + new Vector2(-380,-250));
                    await Wait(15,() => game.Strategy.ConstructionPlan(Team.Enemy).Length == 2);
                    Check(game.Strategy.ConstructionPlan(Team.Enemy).Last().Kind == InstallationKind.Station,"host accepts both Shift build orders");
                    await Wait(12,() => game.Strategy.ConstructionPlan(Team.Enemy).Any(p => p.Owned && p.BuilderId == 0));
                    await Wait(6,() => game.Strategy.ConstructionPlan(Team.Enemy).Any(p => p.Owned && p.BuilderId != 0 && p.Working));
                    await Wait(8,() => !game.Strategy.ConstructionPlan(Team.Enemy).Any(p => p.Owned));
                    Check(game.Strategy.Installations.Count(s => s.Team == Team.Enemy && s.Kind == InstallationKind.Defense)==1,
                        "host processed guest dismantle without completing the site");
                    await Advance(.8f);
                }
                await Wait(14,() => game.Elapsed > 12);
                game.EndMatch(true);
                await Wait(8,() => network.Connected == 1);
            }
            GD.Print($"ALL {_passed} NETWORK CHECKS PASSED");
            game.QuitGame();
        }
        catch (Exception ex)
        {
            GD.PushError($"{game.Network.Status} ({game.Network.Connected}/{game.Network.RequiredPlayers}) {ex}");
            game.QuitGame(1);
        }
    }
}
