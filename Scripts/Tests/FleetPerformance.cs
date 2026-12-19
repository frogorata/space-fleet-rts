using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

public partial class FleetPerformance : Node
{
    public async void Run(GameManager game,bool fullMatch = false)
    {
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        if (OS.GetCmdlineUserArgs().Contains("--battle-perf"))
        {
            await RunBattle(game);
            return;
        }
        if (fullMatch)
        {
            await RunLongMatch(game);
            return;
        }
        game.ApplyReplicaTime(420);
        game.AI.Enabled = false;
        game.Combat.SetPhysicsProcess(false);
        Engine.MaxFps = 120;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        var world = game.World;
        var target = world.Points.MinBy(p => p.Position.DistanceSquaredTo(world.MapSize / 2))!.Position;
        foreach (var i in Enumerable.Range(0,12))
            game.Strategy.Spawn(InstallationKind.Defense,Team.Enemy,target + Vector2.Right.Rotated(i * Mathf.Tau / 12) * 230);
        var rock = world.Asteroids.MinBy(a => a.Position.DistanceSquaredTo(target))!;
        game.Camera.Focus(rock.Position);
        var fleet = new List<ShipController>();
        var design = FleetCatalogue.Defaults().Last();
        for (int i = 0; i < 48; i++)
        {
            var position = rock.Position + new Vector2(-rock.Radius - 450 - 165 * (i % 6),165 * (i / 6 - 4));
            fleet.Add(world.SpawnShip(Team.Player,design,position));
        }
        game.InputController.Select(fleet);
        for (int i = 0; i < 8; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        var ticks = new List<double>();
        long allocated = GC.GetTotalAllocatedBytes();
        int collections = GC.CollectionCount(0);
        ulong start = Time.GetTicksUsec(), previous = start;
        for (int frame = 0; ; frame++)
        {
            if (frame % 120 == 0)
                FleetOrders.Issue(fleet,OrderKind.Move,target + Vector2.Right * (frame % 240 == 0 ? 0 : 80));
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            ulong now = Time.GetTicksUsec();
            ticks.Add((now - previous) / 1000d);
            previous = now;
            if (now - start >= 14_000_000) break;
        }
        ticks.Sort();
        double Percentile(double p) => ticks[(int)((ticks.Count - 1) * p)];
        GD.Print($"FLEET PERF: {ticks.Count} frames · p95 {Percentile(.95):0.0} ms · p99 {Percentile(.99):0.0} ms · max {ticks[^1]:0.0} ms · over 50 ms {ticks.Count(ms => ms > 50)}");
        GD.Print($"FLEET PERF: {1000/ticks.Average():0.0} FPS · {(GC.GetTotalAllocatedBytes()-allocated)/1048576.0:0.0} MiB allocated · {GC.CollectionCount(0)-collections} gen0 collections");
        game.QuitGame();
    }

    private async System.Threading.Tasks.Task RunBattle(GameManager game)
    {
        game.AI.Enabled = false;
        Engine.MaxFps = 0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        UiKit.ApplyTheme(GetTree().Root,true);
        async System.Threading.Tasks.Task Sample(string name,int seconds)
        {
            var ticks = new List<double>(4096);
            for (int i=0;i<30;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            long allocated = GC.GetTotalAllocatedBytes();
            ulong start = Time.GetTicksUsec(),previous = start;
            while (previous-start < (ulong)seconds*1000000)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                ulong now = Time.GetTicksUsec();
                ticks.Add((now-previous)/1000d);
                previous = now;
            }
            ticks.Sort();
            GD.Print($"BATTLE PERF: {name} · {game.World.Ships.Count} ships left · {game.Combat.ShotsFired} shots · {game.World.Ships.Count(s=>s.Visible)} visible · {1000/ticks.Average():0.0} FPS · p95 {ticks[(int)(ticks.Count*.95)]:0.0} ms · p99 {ticks[(int)(ticks.Count*.99)]:0.0} ms · over 50 ms {ticks.Count(t => t>50)} · {(GC.GetTotalAllocatedBytes()-allocated)/1048576d/seconds:0.0} MiB/s");
        }
        await Sample("start",4);
        var center = game.Home.Position + new Vector2(2200,-1200);
        game.Camera.Focus(center);
        using var zoom = new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown,Pressed = true };
        if (!OS.GetCmdlineUserArgs().Contains("--close-fleet"))
            for (int i=0;i<5;i++) game.Camera._UnhandledInput(zoom);
        var designs = FleetCatalogue.Defaults();
        // Keep the 0.6 benchmark geometry available when comparing renderers.
        if (OS.GetCmdlineUserArgs().Contains("--legacy-fleet"))
        {
            designs[6] = FleetCatalogue.Design("A",2,"  BAA"," EEHT"," SCHT","  HHM","  W  ");
            designs[7] = FleetCatalogue.Design("B",2,"  BB "," EEHF"," SCHT","  HHA","  WE ");
            designs[8] = FleetCatalogue.Design("C",3,"  BHM)"," EBHHT/","EECHHA>","  SHHM(","  SBHW","     A");
            designs[9] = FleetCatalogue.Design("D",3,"  BHL/","EECHHL)","EEBHHL>","  SHHA(","  SBA\\");
            foreach (var m in designs[8].Modules) m.X++;
            foreach (var m in designs[9].Modules) m.X++;
        }
        bool stress = OS.GetCmdlineUserArgs().Contains("--stress-fleet");
        bool scarred = OS.GetCmdlineUserArgs().Contains("--scarred");
        if (stress) for (int i=0;i<6;i++) game.Camera._UnhandledInput(zoom);
        // Wheel zoom follows the system pointer. Always sample the same part of the battlefield.
        game.Camera.Focus(center);
        game.Camera.Position=center;
        for (int i=0; i<(stress ? 124 : 30); i++)
        {
            var offset = stress ? new Vector2(330+225*(i/20),(i%20-9.5f)*225)
                : new Vector2(330+195*(i/10),(i%10-4.5f)*170);
            var a = game.World.SpawnShip(Team.Player,designs[6+i%4],center + offset * new Vector2(-1,1));
            var b = game.World.SpawnShip(Team.Enemy,designs[6+i%4],center + offset);
            if (scarred && i%2 == 0)
                foreach (var ship in new[] { a,b })
                    foreach (var part in ship.Modules.Where(m => m.Offset.X > 0))
                        part.Damage(part.Hp*.8f,Vector2.Right);
            a.GiveOrder(OrderKind.Attack,b.Position,b);
            b.GiveOrder(OrderKind.Attack,a.Position,a);
        }
        await Sample("combat",12);
        game.QuitGame();
    }

    private async System.Threading.Tasks.Task RunLongMatch(GameManager game)
    {
        Engine.TimeScale = 10;
        Engine.MaxFps = 120;
        var defender = FleetCatalogue.Defaults().Last();
        for (int i = 0; i < 16; i++)
        {
            var at = game.Home.Position + new Vector2(440 + i % 4 * 180,(i / 4 - 1.5f) * 190);
            game.World.SpawnShip(game.LocalTeam,defender,at);
        }
        ulong start = Time.GetTicksMsec();
        ulong previous = Time.GetTicksUsec();
        var frames = new List<double>();
        long allocated = GC.GetTotalAllocatedBytes();
        float sample = 60;
        while (game.Elapsed < 510 && !game.Finished)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            ulong now = Time.GetTicksUsec();
            frames.Add((now - previous) / 1000d);
            previous = now;
            if (Time.GetTicksMsec() - start > 130_000)
            {
                GD.PushError($"Long match exceeded 130 s at game time {game.Elapsed:0.0}.");
                game.QuitGame(1);
                return;
            }
            if (game.Elapsed < sample) continue;
            frames.Sort();
            GD.Print($"LONG MATCH: {game.Elapsed:0} game seconds · {game.World.Ships.Count} ships · p95 {frames[(int)(frames.Count*.95)]:0.0} ms · max {frames[^1]:0.0} ms · {(GC.GetTotalAllocatedBytes()-allocated)/1048576.0:0.0} MiB allocated");
            allocated = GC.GetTotalAllocatedBytes();
            frames.Clear();
            sample += 60;
        }
        GD.Print($"LONG MATCH: finished at {game.Elapsed:0.0} game seconds · {game.World.Ships.Count} ships · wall time {(Time.GetTicksMsec()-start)/1000d:0.0} s");
        if (game.Rules.PositionCount > 2 && !game.Finished)
        {
            Engine.TimeScale = 1;
            Engine.MaxFps = 0;
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            frames.Clear();
            ulong begin = Time.GetTicksUsec();
            previous = begin;
            while (previous - begin < 8_000_000)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                ulong now = Time.GetTicksUsec();
                frames.Add((now - previous) / 1000d);
                previous = now;
            }
            frames.Sort();
            GD.Print($"LATE GAME: {game.World.Ships.Count} ships at 1x · {1000/frames.Average():0.0} FPS · p95 {frames[(int)(frames.Count*.95)]:0.0} ms · max {frames[^1]:0.0} ms");
        }
        game.QuitGame(game.Elapsed >= 480 ? 0 : 1);
    }
}
