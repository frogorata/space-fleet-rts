using Godot;
using System;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace SpaceFleet;

public enum SoundCue { Turret, Laser, Hit, ModuleBreak, ShipBreak, Build, Capture, Click, YardBuild, Missile, Shield, Reclaim, Alert }

/// <summary>Small reusable PCM clips, a bounded voice pool, and a synchronized two-layer score.</summary>
public partial class AudioService : Node
{
    public static AudioService? Instance { get; private set; }
    private readonly Dictionary<SoundCue,AudioStreamWav> _clips = new();
    private readonly Dictionary<SoundCue,double> _last = new();
    private readonly List<AudioStreamPlayer> _voices = new();
    private AudioStreamPlayer _ui = null!, _music = null!;
    private static readonly Lazy<Task<(byte[] Calm,byte[] Pulse)>> Score = new(() => Task.Run(() => OrbitalScore.Data));
    private AudioStreamSynchronized? _mix;
    private AudioStreamWav? _calm, _pulse;
    private float _action, _intensity;
    internal float Intensity => _intensity;
    private bool _shuttingDown;
    private GameManager _game = null!;
    private const int Rate = 22050;
    public void Initialize(GameManager game,bool dedicated = false)
    {
        Instance = this; _game = game; ProcessMode = ProcessModeEnum.Always;
        if (dedicated)
        {
            _shuttingDown = true;
            SetProcess(false);
            return;
        }
        foreach (string bus in new[] { "Music","SFX" }) if (AudioServer.GetBusIndex(bus) < 0) { AudioServer.AddBus(); AudioServer.SetBusName(AudioServer.BusCount - 1,bus); AudioServer.SetBusSend(AudioServer.BusCount - 1,"Master"); }
        foreach (SoundCue cue in Enum.GetValues<SoundCue>()) _clips[cue] = MakeCue(cue);
        for (int i = 0; i < 20; i++) { var voice = new AudioStreamPlayer { Bus = "SFX",ProcessMode = ProcessModeEnum.Pausable }; AddChild(voice); _voices.Add(voice); }
        _ui = new AudioStreamPlayer { Bus = "SFX",ProcessMode = ProcessModeEnum.Always }; AddChild(_ui);
        // The designer stays open and keeps playing the score during a trial.
        if (!game.IsDesignerTrial) _ = Score.Value;
        _music = new AudioStreamPlayer { Bus = "Music",ProcessMode = ProcessModeEnum.Always }; AddChild(_music);
        game.Settings.ApplyAudio();
    }
    public override void _Process(double delta)
    {
        if (_shuttingDown || _game.IsDesignerTrial) return;
        if (_mix == null)
        {
            if (!Score.Value.IsCompletedSuccessfully) return;
            var (calm,pulse) = Score.Value.Result;
            _calm = Loop(calm); _pulse = Loop(pulse);
            _mix = new AudioStreamSynchronized { StreamCount = 2 };
            _mix.SetSyncStream(0,_calm);
            _mix.SetSyncStream(1,_pulse);
            _mix.SetSyncStreamVolume(1,-80);
            _music.Stream = _mix;
            _music.Play();
        }
        float dt = GameManager.RealDelta(delta);
        _action = Math.Max(0,_action-dt);
        bool inBattle = _action > 0 && !GetTree().Paused;
        float gain = Mathf.MoveToward(_intensity,inBattle ? 1 : 0,dt / (inBattle ? 2 : 5));
        if (gain == _intensity) return;
        _intensity = gain;
        _mix.SetSyncStreamVolume(1,Mathf.LinearToDb(Math.Max(.0001f,gain)));
    }

    private static AudioStreamWav Loop(byte[] data) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,MixRate = OrbitalScore.Rate,Stereo = true,Data = data,
        LoopMode = AudioStreamWav.LoopModeEnum.Forward,LoopEnd = data.Length/4
    };

    public void Play(SoundCue cue,Vector2? position = null)
    {
        if (_shuttingDown || !_clips.TryGetValue(cue,out var clip)) return;
        double now = Time.GetTicksMsec() / 1000.0;
        double spacing = cue switch
        {
            SoundCue.Alert => 3.5, SoundCue.ShipBreak => .3, SoundCue.Missile or SoundCue.ModuleBreak => .16,
            SoundCue.Shield or SoundCue.Hit or SoundCue.Laser => .11, SoundCue.Click => .035, _ => .07
        };
        if (_last.TryGetValue(cue,out var previous) && now - previous < spacing) return;
        float volume = 1;
        if (position.HasValue && _game.Camera != null)
        {
            float distance = position.Value.DistanceTo(_game.Camera.Position);
            volume = Mathf.Clamp(1 - distance / (1800 / _game.Camera.Zoom.X),0,1); if (volume <= .02f || !_game.World.CanSee(_game.LocalTeam,position.Value)) return;
            if (cue is SoundCue.Turret or SoundCue.Laser or SoundCue.Missile or SoundCue.Shield or SoundCue.ShipBreak)
                _action = 6;
            volume *= Mathf.Clamp(_game.Camera.Zoom.X * 1.6f,.28f,1);
        }
        AudioStreamPlayer? player = cue == SoundCue.Click ? _ui : _voices.Find(v => !v.Playing);
        if (player == null) return;
        _last[cue] = now; player.Stream = clip; player.VolumeDb = Mathf.LinearToDb(Mathf.Max(.01f,volume)) - 7;
        player.PitchScale = cue == SoundCue.Click ? 1 : 1 + (float)Math.Sin(now * 19) * .035f; player.Play();
    }
    private static AudioStreamWav Pcm(float seconds,Func<double,double> sample,bool loop = false)
    {
        int frames = (int)(Rate * seconds); var bytes = new byte[frames * 2];
        for (int i = 0; i < frames; i++) { short value = (short)(Math.Clamp(sample(i / (double)Rate),-1,1) * 28000); bytes[i * 2] = (byte)(value & 255); bytes[i * 2 + 1] = (byte)(value >> 8); }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits,MixRate = Rate,Stereo = false,Data = bytes,LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,LoopBegin = 0,LoopEnd = frames };
    }
    private static AudioStreamWav MakeCue(SoundCue cue)
    {
        double duration = cue switch
        {
            SoundCue.ShipBreak => 1.25, SoundCue.ModuleBreak => .42, SoundCue.Missile => .48,
            SoundCue.Shield => .33, SoundCue.Capture or SoundCue.YardBuild => .85,
            SoundCue.Build or SoundCue.Alert or SoundCue.Reclaim => .54,
            SoundCue.Laser => .25, SoundCue.Click => .07, _ => .2
        };
        uint noise = 13 + (uint)cue * 37;
        double low = 0, mid = 0;
        return Pcm((float)duration,t =>
        {
            noise = noise * 1664525 + 1013904223;
            double n = noise / (double)uint.MaxValue * 2 - 1;
            low += .027*(n-low);
            mid += .21*(n-mid);
            double S(double cycles) => Math.Sin(Math.Tau * cycles);
            double Ping(double start,double hz) => t < start ? 0 :
                Math.Min(1,(t-start)*230) * Math.Exp(-9*(t-start)) * (S(hz*(t-start))+.2*S(hz*2.01*(t-start)));
            double tone = cue switch
            {
                SoundCue.Turret => (.53*S(74*t+1.6*(1-Math.Exp(-57*t))) + mid*.46)*Math.Exp(-19*t),
                SoundCue.Laser => .21*S(1060*t-1590*t*t+.06*S(33*t))+.09*S(530*t-795*t*t),
                SoundCue.Missile => Math.Min(1,t*28)*((mid-low)*.68+.21*S(86*t+218*t*t)),
                SoundCue.Hit => (mid*.55 + .17*S(167*t) + .09*S(591*t))*Math.Exp(-23*t),
                SoundCue.Shield => .18*S(350*t+120*t*t+.15*S(9*t)) + .11*S(526*t),
                SoundCue.ModuleBreak => low*1.65 + .22*mid + Ping(.025,233)*.18 + Ping(.062,417)*.09,
                SoundCue.ShipBreak => low*1.75 + .38*mid*Math.Exp(-6*t) + .45*S(48*t+2.6*(1-Math.Exp(-25*t)))*Math.Exp(-3*t),
                SoundCue.Click => .16*S(782*t)+.06*S(1174*t),
                SoundCue.Reclaim => .22*(Ping(0,587)+Ping(.11,440)+Ping(.22,293.66)),
                SoundCue.Alert => .2*(Ping(0,659)+Ping(.14,659)),
                SoundCue.Build => .21*(Ping(0,440)+Ping(.1,587.33)),
                SoundCue.YardBuild => .25*(Ping(0,293.66)+Ping(.14,440)+Ping(.27,659)),
                _ => .22*(Ping(0,392)+Ping(.16,493.88)+Ping(.32,587.33))
            };
            return tone * Math.Min(1,t*620) * Math.Pow(1-t/duration,1.35);
        });
    }
    public void StopAll()
    {
        if (GodotObject.IsInstanceValid(_music)) _music.Stop();
        if (GodotObject.IsInstanceValid(_ui)) _ui.Stop();
        foreach (var voice in _voices) if (GodotObject.IsInstanceValid(voice)) voice.Stop();
    }
    public void Shutdown()
    {
        if (_shuttingDown) return; _shuttingDown = true; StopAll();
        foreach (var voice in _voices) { voice.Stream = null; voice.QueueFree(); }
        _ui.Stream = null; _music.Stream = null; _ui.QueueFree(); _music.QueueFree();
    }
    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        StopAll();
        foreach (var voice in _voices) if (GodotObject.IsInstanceValid(voice)) voice.Stream = null;
        if (GodotObject.IsInstanceValid(_ui)) _ui.Stream = null;
        if (GodotObject.IsInstanceValid(_music)) _music.Stream = null;
        _mix?.Dispose(); _calm?.Dispose(); _pulse?.Dispose();
        foreach (var clip in _clips.Values) clip.Dispose(); _clips.Clear();
    }
}
