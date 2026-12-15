using Godot;
using System;

namespace SpaceFleet;

public partial class WindowChecks : Node
{
    private static int _phase;
    private static Vector2I _size;
    public async void Run(GameManager game)
    {
        try
        {
            for (int i = 0; i < 12; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if (_phase == 0)
            {
                game.Settings.SetFrameLimit(0);
                if (Engine.MaxFps != 0 || DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Disabled)
                    throw new Exception("Unlimited mode still limits rendering");
                game.Settings.SetFrameLimit(120);
                if (Engine.MaxFps != 120 || DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Disabled)
                    throw new Exception("120 FPS did not disable VSync");
                GD.Print("PASS WINDOW: unlimited and 120 FPS disable VSync");
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Maximized);
                for (int i = 0; i < 12; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                _size = DisplayServer.WindowGetSize(); _phase = 1; game.Restart(); return;
            }
            if (_phase == 1)
            {
                if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Maximized || DisplayServer.WindowGetSize() != _size) throw new Exception("Maximized window changed on round load");
                GD.Print("PASS WINDOW: maximized window survives round load");
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1500,850));
                for (int i = 0; i < 12; i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                _size = DisplayServer.WindowGetSize(); _phase = 2; game.StartLevel(3); return;
            }
            if (_phase == 2)
            {
                if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Windowed || DisplayServer.WindowGetSize() != _size) throw new Exception("Custom window size changed on map load");
                GD.Print("PASS WINDOW: resized window survives map load");
                game.Settings.Fullscreen = true; game.Settings.ApplyWindow(false); _phase = 3; game.Restart(); return;
            }
            if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Fullscreen) throw new Exception("Fullscreen changed on round load");
            GD.Print("PASS WINDOW: fullscreen survives round load");
            if (game.Settings.FrameLimit != 120 || Engine.MaxFps != 120) throw new Exception("Frame limit changed on round load");
            game.Settings.SetFrameLimit(-1);
            if (Engine.MaxFps != 0 || DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Enabled)
                throw new Exception("Monitor sync did not recover");
            GD.Print("PASS WINDOW: frame limit survives reload and VSync can be restored");
            game.Settings.Fullscreen = false; game.Settings.ApplyWindow(false); GD.Print("ALL 5 WINDOW CHECKS PASSED"); game.QuitGame();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); game.QuitGame(1); }
    }
}
