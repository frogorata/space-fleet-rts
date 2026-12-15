using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

/// <summary>Capture the game's own mix only, including the transition into combat.</summary>
public partial class AudioChecks : Node
{
    public async void Run(GameManager game)
    {
        try
        {
            game.AI.Enabled = false;
            game.Combat.SetPhysicsProcess(false);
            int bus = AudioServer.GetBusIndex("Master");
            using var capture = new AudioEffectCapture { BufferLength = 1 };
            int index = AudioServer.GetBusEffectCount(bus);
            AudioServer.AddBusEffect(bus,capture);
            int rate = (int)AudioServer.GetMixRate();
            var frames = new List<Vector2>(rate*16);
            ulong start = Time.GetTicksMsec();
            int cue = 0;
            var cues = new[] { SoundCue.Click,SoundCue.YardBuild,SoundCue.Reclaim,SoundCue.Missile,
                SoundCue.Laser,SoundCue.Shield,SoundCue.ShipBreak };
            while (frames.Count < rate*15)
            {
                if (Time.GetTicksMsec() - start > 24000) throw new Exception("Mixer timeout");
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                int available = capture.GetFramesAvailable();
                if (available == 0) continue;
                frames.AddRange(capture.GetBuffer(available));
                if (cue < cues.Length && frames.Count >= rate*(3+cue))
                    game.Audio.Play(cues[cue++],game.Home.Position);
            }
            AudioServer.RemoveBusEffect(bus,index);
            var pcm = new byte[frames.Count*4];
            float peak = 0;
            for (int i=0;i<frames.Count;i++)
            for (int channel=0;channel<2;channel++)
            {
                float sample = frames[i][channel];
                peak = Math.Max(peak,Math.Abs(sample));
                short value = (short)(sample * 32767);
                int j = i*4+channel*2;
                pcm[j] = (byte)value;
                pcm[j+1] = (byte)(value >> 8);
            }
            if (peak is <= .005f or >= 1 || !frames.Take(rate*3).Any(v => Math.Abs(v.X-v.Y) > .0001f))
                throw new Exception("Silent, mono or clipped music");
            using var preview = new AudioStreamWav { Stereo = true,Format = AudioStreamWav.FormatEnum.Format16Bits,
                MixRate = rate,Data = pcm };
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://Artifacts"));
            if (preview.SaveToWav(ProjectSettings.GlobalizePath("res://Artifacts/orbital-preview.wav")) != Error.Ok)
                throw new Exception("Cannot save preview");
            GD.Print($"AUDIO QA: peak {peak:0.000}, rate {rate}, dropped {capture.GetDiscardedFrames()}");
            game.QuitGame();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); game.QuitGame(1); }
    }
}
