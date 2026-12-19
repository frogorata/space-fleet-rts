using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class SettingsStore : Node
{
    public GameBindings Keys { get; } = new();
    public string Language { get; set; } = "en";
    public string StoragePath { get; set; } = "user://settings-v04.cfg";
    public float MasterVolume { get; set; } = .8f;
    public float MusicVolume { get; set; } = .3f;
    public float SfxVolume { get; set; } = .75f;
    public bool Fullscreen { get; set; }
    public Vector2I Resolution { get; set; } = new(1440,900);
    public int EffectsQuality { get; set; } = 1;
    public static readonly int[] FrameLimits = { -1,30,45,60,75,90,100,120,0 };
    public int FrameLimit { get; private set; } = -1;
    public bool DarkTheme { get; set; }
    public float HudScale { get; set; } = .85f;
    public bool CompactHud { get; set; } = true;
    public bool WarnFastSpeed { get; set; } = true;
    public bool TacticalIcons { get; set; } = true;
    public string OnlineServer { get; set; } = "";
    public string HostTunnel { get; set; } = "";
    public static readonly Vector2I[] Resolutions = { new(1280,720),new(1440,900),new(1600,900),new(1920,1080),new(2560,1440) };
    public string LastError { get; private set; } = "";
    public void LoadSettings()
    {
        using var file = new ConfigFile(); if (file.Load(StoragePath) != Error.Ok) return;
        // Existing profiles predate localization and used Russian.
        Language = file.GetValue("interface","language","ru").AsString() == "ru" ? "ru" : "en";
        Keys.Load(file);
        float Read(string key,float fallback)
        {
            var value = file.GetValue("audio",key,fallback);
            return value.VariantType is Variant.Type.Float or Variant.Type.Int && float.IsFinite((float)value) ? Mathf.Clamp((float)value,0,1) : fallback;
        }
        MasterVolume = Read("master",.8f); MusicVolume = Read("music",.3f); SfxVolume = Read("sfx",.75f);
        var full = file.GetValue("video","fullscreen",false); if (full.VariantType == Variant.Type.Bool) Fullscreen = (bool)full;
        var size = file.GetValue("video","resolution",Resolution);
        if (size.VariantType == Variant.Type.Vector2I) { var r = (Vector2I)size; if (r.X >= 1100 && r.Y >= 650 && r.X <= 7680 && r.Y <= 4320) Resolution = r; }
        var quality = file.GetValue("video","effects",1); if (quality.VariantType == Variant.Type.Int) EffectsQuality = Mathf.Clamp((int)quality,0,2);
        var limit = file.GetValue("video","frame_limit",-1);
        FrameLimit = limit.VariantType == Variant.Type.Int && Array.IndexOf(FrameLimits,(int)limit) >= 0 ? (int)limit : -1;
        var dark = file.GetValue("video","dark_theme",false); if (dark.VariantType == Variant.Type.Bool) DarkTheme = (bool)dark;
        var hudScale = file.GetValue("video","hud_scale",.85f);
        if (hudScale.VariantType is Variant.Type.Float or Variant.Type.Int && float.IsFinite((float)hudScale))
            HudScale = Mathf.Clamp((float)hudScale,.65f,1.15f);
        var compact = file.GetValue("video","compact_hud",true);
        if (compact.VariantType == Variant.Type.Bool) CompactHud = (bool)compact;
        var warning = file.GetValue("video","warn_fast_speed",true);
        if (warning.VariantType == Variant.Type.Bool) WarnFastSpeed = (bool)warning;
        var icons = file.GetValue("video","tactical_icons",true); if (icons.VariantType == Variant.Type.Bool) TacticalIcons = (bool)icons;
        var online = file.GetValue("network","server","");
        if (online.VariantType == Variant.Type.String) OnlineServer = online.AsString();
        var tunnel = file.GetValue("network","host_tunnel","");
        if (tunnel.VariantType == Variant.Type.String) HostTunnel = tunnel.AsString();
        for (int id = 1; id <= LevelCatalog.Count; id++) { var difficulty = file.GetValue("match",$"difficulty_{id}",GetDifficulty(id)); if (difficulty.VariantType == Variant.Type.Int) SetDifficulty(id,(int)difficulty); }
    }
    public bool Save()
    {
        using var file = new ConfigFile();
        Keys.Save(file);
        file.SetValue("interface","language",Language);
        file.SetValue("audio","master",MasterVolume); file.SetValue("audio","music",MusicVolume); file.SetValue("audio","sfx",SfxVolume);
        file.SetValue("video","fullscreen",Fullscreen); file.SetValue("video","resolution",Resolution); file.SetValue("video","effects",EffectsQuality);
        file.SetValue("video","dark_theme",DarkTheme);
        file.SetValue("video","frame_limit",FrameLimit);
        file.SetValue("video","hud_scale",HudScale); file.SetValue("video","compact_hud",CompactHud);
        file.SetValue("video","warn_fast_speed",WarnFastSpeed);
        file.SetValue("video","tactical_icons",TacticalIcons);
        file.SetValue("network","server",OnlineServer);
        file.SetValue("network","host_tunnel",HostTunnel);
        for (int id = 1; id <= LevelCatalog.Count; id++) file.SetValue("match",$"difficulty_{id}",GetDifficulty(id));
        var error = file.Save(StoragePath); LastError = error == Error.Ok ? "" : L.T("Не удалось сохранить настройки: ") + error; return error == Error.Ok;
    }
    public void ApplyAudio()
    {
        SetBus("Master",MasterVolume); SetBus("Music",MusicVolume); SetBus("SFX",SfxVolume);
    }
    private static void SetBus(string name,float volume)
    {
        int bus = AudioServer.GetBusIndex(name); if (bus < 0) return;
        AudioServer.SetBusMute(bus,volume <= .001f); AudioServer.SetBusVolumeDb(bus,Mathf.LinearToDb(Mathf.Max(volume,.0001f)));
    }
    public void SetFrameLimit(int limit)
    {
        if (Array.IndexOf(FrameLimits,limit) < 0) return;
        FrameLimit = limit;
        Engine.MaxFps = Math.Max(0,limit);
        if (DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetVsyncMode(limit == -1 ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
    }

    public void ApplyWindow(bool resize = true)
    {
        if (DisplayServer.GetName() == "headless") return;
        var mode = DisplayServer.WindowGetMode();
        bool isFullscreen = mode is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        if (Fullscreen != isFullscreen) DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        if (!Fullscreen && resize)
        {
            if (DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Maximized) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
            var usable = DisplayServer.ScreenGetUsableRect();
            var size = new Vector2I(Math.Min(Resolution.X,usable.Size.X),Math.Min(Resolution.Y,usable.Size.Y));
            DisplayServer.WindowSetSize(size); DisplayServer.WindowSetPosition(usable.Position + (usable.Size - size) / 2);
        }
        SetFrameLimit(FrameLimit);
    }
    public void ToggleFullscreen() { Fullscreen = !Fullscreen; ApplyWindow(false); Save(); }
    private readonly int[] _difficulties = Enumerable.Range(0,LevelCatalog.Count+1).Select(id => Math.Clamp(id-1,0,2)).ToArray();
    public int GetDifficulty(int level) => _difficulties[Mathf.Clamp(level,1,LevelCatalog.Count)];
    public void SetDifficulty(int level,int difficulty) => _difficulties[Mathf.Clamp(level,1,LevelCatalog.Count)] = Mathf.Clamp(difficulty,0,3);
}
