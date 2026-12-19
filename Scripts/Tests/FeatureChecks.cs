using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SpaceFleet;

/// <summary>Real scene integration tests including restarts and transitions through the front end.</summary>
public partial class FeatureChecks : Node
{
    private static int _phase, _passed;
    private GameManager _game = null!;
    private void Check(bool condition,string name) { if (!condition) throw new InvalidOperationException("FAIL: " + name); _passed++; GD.Print("PASS FEATURE: " + name); }
    private async Task Frames(int count = 8) { for (int i = 0; i < count; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
    private async Task Advance(float seconds)
    {
        float until = _game.Elapsed + seconds; int frames = 0;
        while (_game.Elapsed < until) { if (_game.Finished || ++frames > 20000) throw new InvalidOperationException("Simulation stopped during a feature test"); await Frames(1); }
        await Frames(2);
    }
    public async void Run(GameManager game)
    {
        _game = game;
        try
        {
            await Frames(2); Engine.MaxFps = 120; Engine.TimeScale = 6; game.AI.Enabled = false;
            if (_phase == 1)
            {
                Check(game.Level.Id == 2 && game.World.Yards.Count == 2 && game.World.Ships.Count == 4 && !game.MainMenuOpen,"restart creates a clean match of the same level");
                _phase = 2; game.ReturnToMainMenu(); return;
            }
            if (_phase == 2)
            {
                Check(game.MainMenuOpen && game.Menus.CurrentScreen == "Main" && GetTree().Paused,"return to main menu stops the match");
                game.Menus.ShowLevels(); Check(game.Menus.CurrentScreen == "Levels","level selection screen opens");
                game.Settings.SetDifficulty(3,0); _phase = 3; game.StartLevel(3); return;
            }
            if (_phase == 3)
            {
                Check(game.Level.Id == 3 && game.World.MapSize == new Vector2(6400,4000) && game.World.Points.Count == 7,"large level loads shared systems with seven points");
                Check(game.Difficulty == 0,"large map accepts independently selected easy AI");
                Check(game.World.Bases[0].MaxHp == 8500 && game.Economy.Income(Team.Player) == 18,"large level applies economy and base parameters");
                Check(game.World.Ships.Count == 4 && game.Level.AiDecisionSeconds < LevelCatalog.Get(2).AiDecisionSeconds,"large level preserves starters and increases AI responsiveness");
                _phase = 5; game.StartLevel(4); return;
            }
            if (_phase == 5)
            {
                Check(game.Level.Id == 4 && game.World.MapSize == new Vector2(6400,4000) && game.World.Points.Count == 7,"fourth sector is large with seven points");
                Check(game.World.Asteroids.Count > 0 && !game.MainMenuOpen,"fourth sector loads physical asteroids and starts normally");
                _phase = 4; game.StartLevel(1); return;
            }
            if (_phase == 4)
            {
                Check(game.Level.Id == 1 && game.World.MapSize == new Vector2(2400,1600) && game.World.Points.Count == 3,"small level loads three points in the same world system");
                Check(game.Level.BaseHp == 4200 && game.Level.AiAttackAfter > LevelCatalog.Get(2).AiAttackAfter,"small level has quicker battles and a calmer AI");
                game.World.Bases[1].ReceiveHit(100000,Vector2.Zero,game.World.Bases[1].Position);
                Check(game.Finished && game.Victory,"small level supports a complete victory cycle");
                GD.Print($"ALL {_passed} FEATURE CHECKS PASSED"); Engine.TimeScale = 1; game.QuitGame(); return;
            }
            foreach (int id in new[] { 1,2,3,4 })
            {
                var level = LevelCatalog.Get(id);
                Check(level.CapturePositions().Length == level.PointCount && level.CapturePositions().All(p => new Rect2(Vector2.Zero,level.MapSize).HasPoint(p)),"valid map resource " + id);
            }
            var settings = game.Settings;
            settings.MasterVolume = .61f; settings.MusicVolume = .22f; settings.SfxVolume = .73f; settings.Resolution = new Vector2I(1920,1080); settings.EffectsQuality = 0;
            Check(settings.Save(),"settings persist to an isolated config file");
            var copy = new SettingsStore { StoragePath = settings.StoragePath }; copy.LoadSettings();
            Check(Mathf.IsEqualApprox(copy.MasterVolume,.61f) && Mathf.IsEqualApprox(copy.MusicVolume,.22f) && Mathf.IsEqualApprox(copy.SfxVolume,.73f),"three independent volume settings reload");
            Check(copy.Resolution == new Vector2I(1920,1080) && copy.EffectsQuality == 0,"resolution and effect quality reload"); copy.Free();
            settings.MasterVolume = 0; settings.ApplyAudio(); Check(AudioServer.IsBusMute(AudioServer.GetBusIndex("Master")),"master zero really mutes the audio bus");
            settings.MasterVolume = .8f; settings.MusicVolume = .3f; settings.SfxVolume = .75f; settings.Resolution = new Vector2I(1440,900); settings.EffectsQuality = 1; settings.ApplyAudio(); settings.Save();
            Check(AudioServer.GetBusIndex("Music") >= 0 && AudioServer.GetBusIndex("SFX") >= 0,"music and effects have independent audio buses");
            var (calm,pulse) = OrbitalScore.Data;
            Check(calm.Length == pulse.Length && calm.Length > OrbitalScore.Rate*4*80 &&
                calm.Any(b => b != 0) && pulse.Any(b => b != 0),"two nonempty stereo layers share an 85-second loop");
            Engine.TimeScale = 1;
            game.Audio._Process(.01);
            game.Audio.Play(SoundCue.Shield,game.Home.Position);
            game.Audio._Process(1);
            Check(game.Audio.Intensity > 0 && game.Audio.Intensity < 1,"combat music fades in locally");
            game.Audio._Process(7);
            Check(game.Audio.Intensity == 0,"pulse fades away after combat");
            var yard = game.World.YardsFor(Team.Player).First(); Check(yard.Enqueue(BlueprintLibrary.Scout()),"baseline queue still works");
            var ship = game.World.Ships.First(s => s.Team == Team.Player); ship.GiveOrder(OrderKind.Move,ship.Position + new Vector2(500,0)); await Advance(1);
            await SendKey(Key.Space);
            Check(game.ManualPause && !game.Menus.PauseMenuVisible && !game.ModalOpen,"space pauses without a menu");
            double money = game.Economy.Resources(Team.Player); float elapsed = game.Elapsed, progress = yard.Queue[0].Progress;
            Vector2 position = ship.Position, camera = game.Camera.Position;
            game.Camera.Focus(camera + new Vector2(450,-160)); await Frames(15);
            Check(game.Camera.Position.DistanceTo(camera) > 100,"camera smoothing continues while simulation is paused");
            float zoom = game.Camera.Zoom.X;
            using var wheel = new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp,Pressed = true };
            game.Camera._UnhandledInput(wheel); await Frames(12);
            Check(game.Camera.Zoom.X > zoom,"mouse-wheel zoom works while paused");
            Vector2 target = game.Camera.TargetPosition;
            using var middleDown = new InputEventMouseButton { ButtonIndex = MouseButton.Middle,Pressed = true };
            using var motion = new InputEventMouseMotion { Position = new Vector2(70,0),Relative = new Vector2(70,0),ButtonMask = MouseButtonMask.Middle };
            using var middleUp = new InputEventMouseButton { ButtonIndex = MouseButton.Middle,Pressed = false,Position = motion.Position };
            game.Camera._UnhandledInput(middleDown); game.Camera._UnhandledInput(motion); game.Camera._UnhandledInput(middleUp);
            Check(game.Camera.TargetPosition.X < target.X,"middle-button panning works while paused");
            target = game.Camera.TargetPosition;
            using var keyDown = new InputEventKey { PhysicalKeycode = Key.D,Keycode = Key.D,Pressed = true };
            using var keyUp = new InputEventKey { PhysicalKeycode = Key.D,Keycode = Key.D,Pressed = false };
            Input.ParseInputEvent(keyDown); await Frames(8); Input.ParseInputEvent(keyUp); Input.FlushBufferedEvents(); await Frames(2);
            Check(game.Camera.TargetPosition.X > target.X,"WASD keyboard panning works while paused");
            var map = game.Hud.FindChildren("*","",true,false).OfType<Minimap>().First();
            map.Jump(map.Size * .7f); await Frames(10);
            Check(game.Camera.TargetPosition.DistanceTo(game.World.MapSize * .7f) < 1,"interactive minimap moves a paused camera");
            Check(game.Elapsed == elapsed && game.Economy.Resources(Team.Player) == money && ship.Position == position && yard.Queue[0].Progress == progress && !yard.CanProcess(),"pause freezes time, economy, movement, production and assembly");
            game.InputController.Select(new[]{ship});
            game.InputController.Command(position + new Vector2(0,350),false);
            await SendKey(Key.Minus); await SendKey(Key.KpSubtract); await SendKey(Key.Minus);
            Check(game.SpeedIndex == 0 && game.Elapsed == elapsed && ship.Position == position &&
                ship.Order == OrderKind.Move && ship.Destination.Y > position.Y+200,"orders and speed selection during tactical pause");
            await SendKey(Key.Escape);
            Check(game.ManualPause && game.Menus.PauseMenuVisible && game.ModalOpen,"Esc opens a separate menu during tactical pause");
            await SendKey(Key.Escape);
            Check(game.ManualPause && !game.ModalOpen && !game.Menus.PauseMenuVisible,"closing menu keeps tactical pause");
            await SendKey(Key.Space);
            Check(Engine.TimeScale == .25 && !GetTree().Paused,"resume at quarter speed");
            await SendKey(Key.Equal); await SendKey(Key.Plus); await SendKey(Key.KpAdd); await SendKey(Key.Plus);
            Check(Engine.TimeScale == 4 && Engine.PhysicsTicksPerSecond == 240 && ship.Position != position,"4x executes paused order with stable physics steps");
            settings.WarnFastSpeed = true;
            await SendKey(Key.Plus);
            Check(game.ModalOpen && game.SpeedIndex==4,"fast speed waits for confirmation");
            await SendKey(Key.Escape);
            Check(!game.ModalOpen && Engine.TimeScale==4,"cancelling preserves 4x");
            await SendKey(Key.Plus);
            ((Button)game.Hud.FindChild("ConfirmSpeed",true,false)).EmitSignal(Button.SignalName.Pressed);
            Check(Engine.TimeScale==8 && Engine.PhysicsTicksPerSecond==480,"8x keeps the fixed physics step");
            settings.WarnFastSpeed=false;
            await SendKey(Key.Plus);
            Check(!game.ModalOpen && Engine.TimeScale==16 && Engine.PhysicsTicksPerSecond==960,"16x honors the disabled warning");
            await SendKey(Key.Minus); await SendKey(Key.Minus);
            await SendKey(Key.Escape);
            Check(GetTree().Paused && !game.ManualPause && game.Menus.PauseMenuVisible,"menu alone suspends offline play");
            await SendKey(Key.Escape);
            Check(!GetTree().Paused && Engine.TimeScale == 4,"close menu at previous speed");
            await SendKey(Key.Minus); await SendKey(Key.Minus); await SendKey(Key.Space);
            Check(game.SpeedIndex == 2 && Engine.PhysicsTicksPerSecond == 60,"normal physics cadence restored");
            game.Menus.OpenMatchMenu();
            game.Menus.ShowSettings(); Check(game.ModalOpen && game.Menus.CurrentScreen == "Settings","settings open from the pause menu");
            void Press(string name) => ((Button)game.Menus.FindChild(name,true,false)).EmitSignal(BaseButton.SignalName.Pressed);
            async Task SendKey(Key code)
            {
                using var press = new InputEventKey { Keycode = code,PhysicalKeycode = code,Pressed = true };
                using var release = new InputEventKey { Keycode = code,PhysicalKeycode = code,Pressed = false };
                Input.ParseInputEvent(press); Input.ParseInputEvent(release);
                Input.FlushBufferedEvents(); await Frames(2);
            }
            Press("ControlsTab"); Press("ResetKeys"); Press("BindFaster"); await SendKey(Key.K);
            Check(settings.Keys.Find(Key.K)==ShortcutId.Faster && settings.Keys.Find(Key.KpAdd)==null,"speed shortcuts can be reassigned");
            Press("BindDismantle");
            await SendKey(Key.B);
            Check(settings.Keys[ShortcutId.Dismantle] == Key.R,"duplicate binding rejected");
            await SendKey(Key.Escape);
            Check(game.ModalOpen && game.Menus.CurrentScreen == "Settings","escape only cancels pending capture");
            Press("BindDismantle"); await SendKey(Key.J);
            Check(settings.Keys[ShortcutId.Dismantle] == Key.J,"binding captured through the controls tab");
            var limit = (OptionButton)game.Menus.FindChild("FrameLimit",true,false);
            limit.EmitSignal(OptionButton.SignalName.ItemSelected,Array.IndexOf(SettingsStore.FrameLimits,0));
            Check(Engine.MaxFps == 0 && settings.FrameLimit == 0,"settings remove the FPS cap immediately");
            limit.EmitSignal(OptionButton.SignalName.ItemSelected,Array.IndexOf(SettingsStore.FrameLimits,120));
            Check(Engine.MaxFps == 120,"settings apply a 120 FPS cap immediately");
            game.Menus.HandleEscape(); Check(game.ManualPause && !game.ModalOpen,"closing settings preserves manual pause");
            var restored = new SettingsStore { StoragePath = settings.StoragePath };
            try
            {
                restored.LoadSettings();
                Check(restored.FrameLimit == 120,"frame limit survives settings reload");
                Check(!restored.WarnFastSpeed,"fast speed preference persists");
                Check(restored.Keys[ShortcutId.Dismantle] == Key.J,"custom binding persists");
            }
            finally { restored.Free(); }
            settings.Keys.Reset(); settings.Save();
            game.TogglePause();
            game.Economy.Refund(Team.Player,6000); double before = game.Economy.Resources(Team.Player);
            Check(!game.World.TryBuildYard(Team.Player,game.World.Bases[0].Position,out _) && game.Economy.Resources(Team.Player) == before,"invalid construction site does not spend resources");
            Vector2 site = game.World.Bases[0].Position + new Vector2(30,-520);
            Check(game.World.ValidateYardSite(Team.Player,site) == "","a free site near the base is valid");
            var blocker = game.World.SpawnShip(Team.Player,BlueprintLibrary.Scout(),site); game.World.RebuildSpatial();
            Check(game.World.ValidateYardSite(Team.Player,site) != "","construction rejects an occupied site"); blocker.DestroyShip(); game.World.RebuildSpatial();
            before = game.Economy.Resources(Team.Player);
            Check(game.World.TryBuildYard(Team.Player,site,out _) && game.Economy.Resources(Team.Player) == before - 2000,"second shipyard costs exactly 2000");
            var second = game.World.YardsFor(Team.Player).Last();
            Check(!second.ReadyForProduction && !second.Enqueue(BlueprintLibrary.Scout()),"a shipyard cannot produce before construction finishes");
            Check(!game.World.TryBuildYard(Team.Player,site + new Vector2(210,0),out _),"third shipyard is rejected without limiting ships");
            await Advance(11); Check(second.ReadyForProduction,"new shipyard finishes construction in the simulation");
            game.InputController.SelectYard(second); Check(game.InputController.SelectedYard == second,"selecting a shipyard changes the active production queue");
            yard.RallyPoint = game.World.Bases[0].Position + new Vector2(650,-300); second.RallyPoint = game.World.Bases[0].Position + new Vector2(650,300);
            Check(yard.Enqueue(BlueprintLibrary.Scout()) && second.Enqueue(BlueprintLibrary.Scout()),"both shipyards accept independent orders");
            await Advance(3);
            Check(yard.Queue[0].Progress > 2 && second.Queue[0].Progress > 2,"two queues advance concurrently");
            second.Cancel(0); Check(yard.Queue.Count == 1 && second.Queue.Count == 0,"cancelling one queue does not affect the other"); second.Enqueue(BlueprintLibrary.Scout());
            int firstBuilt = yard.ProducedCount, secondBuilt = second.ProducedCount; await Advance(10);
            Check(yard.ProducedCount > firstBuilt && second.ProducedCount > secondBuilt,"both shipyards launch ships simultaneously");
            Check(yard.RallyPoint != second.RallyPoint,"shipyards retain separate rally points");
            game.Economy.Refund(Team.Enemy,6000); before = game.Economy.Resources(Team.Enemy);
            Check(game.AI.TryExpandProduction() && game.World.YardsFor(Team.Enemy).Count() == 2 && game.Economy.Resources(Team.Enemy) == before - 2000,"enemy production expansion pays the same price");
            _phase = 1; game.Restart();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); Engine.TimeScale = 1; game.QuitGame(1); }
    }
}
