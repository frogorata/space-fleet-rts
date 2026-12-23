using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SpaceFleet;

/// <summary>Scene checks for terrain, navigation, supply, missiles, interception and theme changes.</summary>
public partial class SystemsChecks : Node
{
    private GameManager _game = null!;
    private int _passed;
    private void Check(bool condition,string name)
    {
        if (!condition) throw new InvalidOperationException("FAIL SYSTEM: " + name);
        GD.Print("PASS SYSTEM: " + name); _passed++;
    }
    private async Task Advance(float seconds)
    {
        float until = _game.Elapsed + seconds; int frames = 0;
        while (_game.Elapsed < until)
        {
            if (++frames > 20000 || _game.Finished) throw new InvalidOperationException("Simulation stopped");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        }
    }
    private static Blueprint Fixture(params ModulePlacement[] modules) => new() { Name = "Systems fixture",Modules = modules.ToList() };
    private static ModulePlacement M(ModuleKind kind,int x = 0,int y = 0) => new() { Kind = kind,X = x,Y = y };
    private void CheckLargeModules(GameManager game)
    {
        var line = Fixture(M(ModuleKind.Armor),M(ModuleKind.Hull,1),M(ModuleKind.Hull,2),
            M(ModuleKind.Hull,3),M(ModuleKind.Hull,4),M(ModuleKind.Hull,5),M(ModuleKind.Engine,5,1));
        var s=game.World.SpawnShip(Team.Player,line,new Vector2(700,300));
        bool IsClear() => Navigation.ClearTraffic(game.World,s.Position-Vector2.Right*70,s.Position+Vector2.Right*70,8,null);
        Check(!IsClear(),"new stationary ship blocks a route");
        s.GiveOrder(OrderKind.Move,s.Position+Vector2.Down*250);
        Check(IsClear(),"movement order immediately clears the traffic obstacle");
        s.GiveOrder(OrderKind.Hold,s.Position);
        Check(!IsClear(),"holding position restores the traffic obstacle");
        s.GiveOrder(OrderKind.Idle,s.Position);
        var from=s.Modules[0].GlobalPosition-Vector2.Right*300;
        Check(StationPainter.Pixel*16==ModuleCatalog.CellSize,"station and ship pixels have the same world pitch");
        var shifted=line.Copy();
        foreach (var m in shifted.Modules) { m.X-=5; m.Y-=4; }
        Check(shifted.Radius==line.Radius && shifted.Modules[0].Center-shifted.Pivot==s.Modules[0].Offset/ModuleCatalog.CellSize,
            "moving a blueprint on the editor grid preserves the physical footprint");
        var marksTest=new Plating();
        for(int i=1;i<=100;i++)
            marksTest.Strike(Vector2.Right.Rotated(i%2==0?.4f:0),1-(i-1)/100f,1-i/100f);
        Check((marksTest.Marks&15)==0,"adjacent hits cannot make a breach flicker between sectors");
        float clock=Plating.Clock;
        var hot=new Plating();
        hot.Strike(Vector2.Right,1,.75f);
        hot.UpdateHeat(default,true);
        var both=hot;
        Plating.SetTime(clock+2);
        both.Strike(Vector2.Left,.75f,.2f);
        both.UpdateHeat(hot,true);
        Check(both.Heat()==1 && Mathf.IsEqualApprox(both.Heat(true),.5f),"heat follows each scar when depth order flips");
        Plating.SetTime(clock+7);
        Check(!both.Hot && both.Marks!=0,"cold breaches retain their structure");
        var healed=both;
        healed.Restore(1);
        healed.UpdateHeat(both,false);
        Check(!healed.Hot && healed.Marks==0,"repair clears both breaches");
        Plating.SetTime(clock);
        foreach (var (kind,depth) in new[] { (ModuleKind.Cannon,2),(ModuleKind.Artillery,4),(ModuleKind.Railgun,6) })
        {
            var hp=s.ModuleHealth();
            s.ReceiveHit(30,from,s.Modules[0].GlobalPosition,kind);
            Check(s.Modules.Where((m,i)=>m.Hp<hp[i]).Count()==depth && s.Modules.Count==7,$"{kind} depth without destruction");
            Check(s.Modules.Take(depth).All(m=>(m.Skin.Marks&15)==8),$"{kind} records the entry side on each penetrated plate");
        }
        float armor=s.Modules[0].Hp;
        s.ReceiveHit(10,from,s.Modules[0].GlobalPosition,ModuleKind.Blaster,out var material);
        Check(material==ImpactType.Armor,"armor impact uses the actual first plate");
        Check(Mathf.IsEqualApprox(s.Modules[0].Hp,armor-5.5f),"pulse reduction on armor");
        var damaged=s.Modules[0];
        s.Rotation=Mathf.Pi/2;
        s.ReceiveHit(12,damaged.GlobalPosition+Vector2.Right*90,damaged.GlobalPosition);
        ushort marks=damaged.Skin.Marks;
        Check((marks&15)==8 && ((marks>>8)&15)==12,"a second hit stays in local hull space after turning");
        var encoded=System.Text.Json.JsonSerializer.Serialize(MatchSnapshot.Read(game,Team.Player));
        damaged.Repair(999);
        Check(damaged.Skin.Marks==0,"repair restores the module skin");
        s.ApplyReplica(System.Text.Json.JsonSerializer.Deserialize<MatchSnapshot>(encoded)!.Ships.Single(p=>p.Id==s.Serial));
        Check(damaged.Skin.Marks==marks,"both impact directions survive the network round trip");
        damaged.Repair(999);
        s.ApplyReplica(System.Text.Json.JsonSerializer.Deserialize<MatchSnapshot>(encoded)!.Ships.Single(p=>p.Id==s.Serial),false);
        Check(damaged.Skin.Marks==marks && !damaged.Skin.Hot,"first sight of a damaged ship does not replay old hits");
        s.DestroyShip();
        Check(!game.World.TrafficCandidates.Contains(s),"destroyed ship no longer blocks traffic");
        var ship=game.World.SpawnShip(Team.Player,FleetCatalogue.Defaults()[9],new Vector2(770,380));
        float shield=ship.Shield;
        ship.ReceiveHit(10,from,ship.Position,ModuleKind.TwinBlaster);
        Check(ship.Shield==shield-16,"pulse bonus to shields");
        Check(ship.DamageMarks()==null,"shield hits do not mark the hull or add a scar payload");
        float charge=ship.Energy;
        Check(ship.TryConsume(ModuleKind.Railgun) && ship.Energy==charge-90,"railgun energy cost");
        var mount=ship.Weapons.First(m=>ModuleCatalog.Rotating(m.Placement.Kind));
        mount.AimAngle=-1.25f;
        var state=MatchSnapshot.Read(game,Team.Player).Ships.Single(s=>s.Id==ship.Serial);
        mount.AimAngle=0; ship.ApplyReplica(state); ship.InterpolateReplica(1);
        Check(Mathf.Abs(Mathf.AngleDifference(mount.AimAngle,-1.25f))<.015f,"quantized heading round trip");
        ship.DestroyShip();
    }
    public async void Run(GameManager game)
    {
        _game = game;
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            game.AI.Enabled = false; game.Combat.SetPhysicsProcess(false); Engine.MaxFps = 120; Engine.TimeScale = 4;
            CheckLargeModules(game);
            foreach (int id in Enumerable.Range(1,LevelCatalog.Count))
            {
                var level = LevelCatalog.Get(id); var rocks = level.AsteroidLayout(); var points = level.CapturePositions();
                Check(rocks.Length > 0 && rocks.Length % 2 == 0,"asteroids on map " + id);
                Check(rocks.SequenceEqual(level.AsteroidLayout()),"reproducible asteroid layout " + id);
                Check(points.All(p => points.Any(q => q.DistanceTo(level.MapSize - p) < 1)),"fair rotational point layout " + id);
                Check(rocks.All(a => points.All(p => p.DistanceTo(a.Position) > a.Radius + CapturePoint.CaptureRadius + 100)),"capture zones remain open " + id);
                Check(rocks.All(a => new[] { Team.Player,Team.Enemy }.All(t => a.Position.DistanceTo(level.BasePosition(t)) > a.Radius + 800)),"base construction areas remain open " + id);
            }
            Check(LevelCatalog.Get(4).MapSize == LevelCatalog.Get(3).MapSize && LevelCatalog.Get(4).PointCount == LevelCatalog.Get(3).PointCount,"large sectors share seven objectives at the same scale");
            var rock = game.World.Asteroids[0];
            Check(game.World.ValidateYardSite(Team.Player,rock.Position) != "","cannot build on an asteroid");
            var from = rock.Position - Vector2.Right * (rock.Radius + 180);
            var to = rock.Position + Vector2.Right * (rock.Radius + 180);
            var path = Navigation.Route(game.World,from,to,40);
            Check(path.Count > 1,"route bends around an asteroid");
            Vector2 anchor = from;
            foreach (var point in path) { Check(Navigation.Clear(game.World,anchor,point,49),"route segment clears the ship radius"); anchor = point; }
            var unarmed = Fixture(M(ModuleKind.Hull),M(ModuleKind.Engine,-1));
            var navigator = game.World.SpawnShip(Team.Player,unarmed,from);
            navigator.GiveOrder(OrderKind.Move,to); await Advance(8);
            Check(navigator.Position.DistanceTo(to) < 100,"physical ship navigates around an asteroid"); navigator.DestroyShip();
            var noAmmo = BlueprintLibrary.Scout(); noAmmo.Modules.RemoveAll(m => m.Kind == ModuleKind.Ammo);
            Check(BlueprintLibrary.UpgradeLegacyTemplate(noAmmo).Modules.Any(m => m.Kind == ModuleKind.Ammo),"exact legacy stock template gains required supply");
            var custom = noAmmo.Copy(); custom.Name = "My custom scout";
            Check(!BlueprintLibrary.UpgradeLegacyTemplate(custom).Modules.Any(m => m.Kind == ModuleKind.Ammo),"custom blueprints are preserved during migration");
            var dry = game.World.SpawnShip(Team.Player,noAmmo,new Vector2(1400,120));
            Check(noAmmo.Validate() == "" && noAmmo.SupplyWarning() != "","old blueprints remain editable with a supply warning");
            Check(!dry.TryConsume(ModuleKind.Turret) && !dry.TryConsume(ModuleKind.Missile) && !dry.TryConsume(ModuleKind.Flak) && dry.Stats.Dps == 0,"all ballistic weapons require ammunition"); dry.DestroyShip();
            var gun = game.World.SpawnShip(Team.Player,BlueprintLibrary.Scout(),new Vector2(1400,120));
            Check(gun.Ammo == 120 && gun.TryConsume(ModuleKind.Missile) && gun.Ammo == 116,"missiles consume four units of ammunition");
            while (gun.TryConsume(ModuleKind.Turret)) { }
            Check(gun.Ammo == 0 && !gun.TryConsume(ModuleKind.Flak),"empty magazines stop firing");
            await Advance(1); Check(gun.Ammo == 0,"ammunition does not regenerate away from supply");
            gun.Position = game.World.Bases[0].Position + new Vector2(0,-260);
            await Advance(1); Check(gun.Ammo > 0,"friendly base replenishes ammunition");
            gun.Modules.First(m => m.Placement.Kind == ModuleKind.Ammo).Damage(999);
            Check(gun.AmmoCapacity == 0 && gun.Ammo == 0 && !gun.TryConsume(ModuleKind.Turret),"destroyed magazine disables guns immediately"); gun.DestroyShip();
            var escort = game.World.SpawnShip(Team.Player,Fixture(M(ModuleKind.Hull),M(ModuleKind.Interceptor,1),
                M(ModuleKind.Battery,0,1),M(ModuleKind.Engine,-1)),new Vector2(1500,120));
            game.World.RebuildSpatial();
            float intact = escort.Hp;
            var shooter = escort.Position - Vector2.Right * 270;
            game.Combat.Fire(shooter,escort,escort.Position,10,Team.Enemy,ModuleKind.Artillery);
            Check(escort.Energy == 88 && escort.Hp == intact,"ship laser spends battery energy to intercept artillery");
            game.Combat.Fire(shooter,escort,escort.Position,10,Team.Enemy,false);
            Check(escort.Energy == 88 && escort.Hp < intact,"second shot penetrates while the interceptor reloads");
            escort.Interceptors.Single().Cooldown = 0;
            game.Combat.Fire(shooter,escort,escort.Position,10,Team.Enemy,true);
            Check(escort.Energy == 88,"laser defense ignores energy weapons");
            while (escort.TryConsume(ModuleKind.Interceptor)) { }
            intact = escort.Hp;
            game.Combat.Fire(shooter,escort,escort.Position,10,Team.Enemy,false);
            Check(escort.Hp < intact,"defensive laser cannot fire on an empty battery");
            escort.DestroyShip();
            var shield = game.World.SpawnShip(Team.Player,BlueprintLibrary.Frigate(),new Vector2(1500,120));
            Check(shield.TryConsume(ModuleKind.Laser) && shield.Energy == 86,"laser shots consume battery energy");
            float hp = shield.Hp;
            shield.ReceiveHit(50,shield.Position - Vector2.Right * 300,shield.Position,ModuleKind.Laser,out var material);
            Check(material==ImpactType.Shield,"absorbed laser reports a shield contact");
            Check(shield.Hp == hp && shield.Shield == 130,"shield field absorbs damage before modules");
            await Advance(2); Check(shield.Shield == 130 && shield.Energy > 86,"battery recharges while shield recharge is delayed");
            await Advance(4); Check(shield.Shield > 130,"shield recharges after damage delay");
            var full = shield.Shield;
            shield.ReceiveHit(10,shield.Position - Vector2.Right * 300,shield.Position);
            Check(shield.Shield == full && shield.Hp < hp,"kinetic damage bypasses personal shields");
            shield.ReceiveHit(shield.Shield + 10,shield.Position + Vector2.Right * 300,shield.Position,ModuleKind.Laser);
            Check(shield.Shield == 0 && shield.Hp < hp,"excess damage penetrates a depleted shield");
            shield.Modules.First(m => m.Placement.Kind == ModuleKind.Battery).Damage(999);
            Check(shield.EnergyCapacity == 0 && shield.ShieldCapacity == 0 && !shield.TryConsume(ModuleKind.Laser),"battery loss disables lasers and shield field"); shield.DestroyShip();
            var target = game.World.SpawnShip(Team.Enemy,unarmed,new Vector2(2200,120)); target.GiveOrder(OrderKind.Hold,target.Position);
            hp = target.Hp;
            game.Combat.LaunchMissile(new Vector2(1800,120),target,40,Team.Player); game.Combat.SetPhysicsProcess(true);
            await Advance(2); Check(target.Hp < hp && game.Combat.Missiles.Count == 0,"missiles travel and damage a target"); target.DestroyShip();
            var pdPlan = Fixture(M(ModuleKind.Hull),M(ModuleKind.Engine,-1),M(ModuleKind.Ammo,0,1),M(ModuleKind.Flak,1));
            var defender = game.World.SpawnShip(Team.Player,pdPlan,new Vector2(1900,120)); defender.GiveOrder(OrderKind.Hold,defender.Position);
            int interceptions = game.Combat.MissilesIntercepted; hp = defender.Hp;
            var flak=defender.Weapons.Single(m => m.Placement.Kind == ModuleKind.Flak);
            flak.Cooldown=0;
            var missile=game.Combat.LaunchMissile(defender.Position + new Vector2(260,0),defender,70,Team.Enemy);
            game.Combat._PhysicsProcess(.01);
            Check(missile.Hp==1.5f && flak.Cooldown>0 && defender.FlakTimers()!=null,"one flak round cannot intercept a full missile");
            game.Combat._PhysicsProcess(.1);
            Check(missile.Hp==1.5f,"flak must reload between hits");
            await Advance(1); Check(game.Combat.MissilesIntercepted > interceptions && defender.Hp == hp,"flak intercepts incoming rockets before impact");
            Check(defender.Ammo < defender.AmmoCapacity,"interception spends ammunition"); defender.DestroyShip();
            target = game.World.SpawnShip(Team.Enemy,unarmed,to);
            hp = target.Hp; game.Combat.LaunchMissile(from,target,70,Team.Player);
            await Advance(3); Check(target.Hp == hp && game.Combat.Missiles.Count == 0,"asteroids block missile flight");
            game.Combat.Fire(from,target,target.Position,70,Team.Player,true);
            Check(target.Hp == hp,"asteroids block instant weapon fire"); target.DestroyShip();
            var supplyShip = game.World.SpawnShip(Team.Enemy,BlueprintLibrary.Scout(),game.World.Bases[1].Position + new Vector2(-550,-350));
            while (supplyShip.TryConsume(ModuleKind.Turret)) { }
            game.AI.Enabled = true; await Advance(6); game.AI.Enabled = false;
            Check(supplyShip.Ammo > 0 && supplyShip.Destination.DistanceTo(game.World.Bases[1].Position) < 390,"AI retreats to replenish empty magazines"); supplyShip.DestroyShip();
            var sun = new Vector3(-1,0,0);
            Check(PlanetBackdrop.RingLight(new Vector3(1.5f,0,0),sun) < .3f &&
                PlanetBackdrop.RingLight(new Vector3(-1.5f,0,0),sun) == 1 &&
                PlanetBackdrop.RingLight(new Vector3(1.5f,0,1.1f),sun) == 1,
                "ring shadow only covers rays blocked by the planet");
            float penumbra = PlanetBackdrop.RingLight(new Vector3(1.5f,0,1),sun);
            Check(penumbra is > .3f and < 1,"ring shadow softens at the limb");
            Check(game.Settings.Save(),"settings persist without a theme switch");
            using var legacy = new ConfigFile();
            legacy.Load(game.Settings.StoragePath);
            legacy.SetValue("video","dark_theme",false);
            legacy.SetValue("video","model_pack","Studio");
            legacy.Save(game.Settings.StoragePath);
            var loaded = new SettingsStore { StoragePath = game.Settings.StoragePath }; loaded.LoadSettings();
            Check(ModuleCatalog.Ink.R>.7f && UiKit.Box().BgColor.R<.1f,"old light preference does not change contrast");
            loaded.Save(); loaded.Free();
            using var saved = new ConfigFile();
            Check(saved.Load(game.Settings.StoragePath)==Error.Ok && !saved.HasSectionKey("video","dark_theme"),
                "retired theme option is dropped when saving");
            Check(!saved.HasSectionKey("video","model_pack"),"legacy PNG pack selection is dropped when saving");
            GD.Print($"ALL {_passed} SYSTEM CHECKS PASSED"); Engine.TimeScale = 1; game.QuitGame();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); Engine.TimeScale = 1; game.QuitGame(1); }
    }
}
