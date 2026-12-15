using System;

namespace SpaceFleet;

/// <summary>Two phase-locked stereo stems. Render once, including tails across the loop boundary.</summary>
internal static class OrbitalScore
{
    internal const int Rate = 22050;
    private const int Beat = 14700; // 90 BPM
    private const int Frames = Beat * 4 * 32;
    private static readonly Lazy<(byte[] Calm,byte[] Pulse)> Mix = new(Render);
    internal static (byte[] Calm,byte[] Pulse) Data => Mix.Value;
    private enum Voice { Cloud, Bell, Bass, Pluck, Kick, Shaker }
    private static (byte[],byte[]) Render()
    {
        int[][] chords = {
            new[] { 38,50,57,60,65,76 }, new[] { 34,50,53,57,60,69 },
            new[] { 41,48,53,57,60,67 }, new[] { 36,48,55,62,64,67 },
            new[] { 31,46,53,57,62,69 }, new[] { 38,45,53,60,64,69 },
            new[] { 34,46,53,57,62,65 }, new[] { 36,48,55,60,62,67 }
        };
        var calm = new float[Frames * 2];
        var pulse = new float[Frames * 2];
        var noise = new Random(175);
        void Note(float[] track,Voice voice,double beat,int midi,double length,float level,float pan)
        {
            int start = (int)(beat * Beat);
            int count = (int)(length * Beat);
            double f = 440 * Math.Pow(2,(midi - 69) / 12d);
            double phase = 0, rate = Math.Tau * f / Rate;
            float left = level * MathF.Sqrt(1-pan), right = level * MathF.Sqrt(1+pan);
            double previous = 0;
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / Rate, u = (double)i / count;
                double sound;
                switch (voice)
                {
                    case Voice.Cloud:
                        double swell = Math.Min(1,Math.Min(u * 3,(1-u)*2.6));
                        sound = swell * swell * (3-2*swell) *
                            (Math.Sin(phase) + .47*Math.Sin(phase*1.0027+.4) + .16*Math.Sin(phase*2.001));
                        break;
                    case Voice.Bell:
                        sound = (Math.Sin(phase) + .32*Math.Sin(phase*2.003)*Math.Exp(-3*t) +
                            .14*Math.Sin(phase*3.98)*Math.Exp(-6*t)) * Math.Exp(-1.25*t);
                        break;
                    case Voice.Bass:
                        sound = Math.Sin(phase) + .23*Math.Sin(phase*2) + .11*Math.Sin(phase*3);
                        sound *= Math.Min(1,t*5) * Math.Min(1, (1-u)*4);
                        break;
                    case Voice.Kick:
                        sound = Math.Sin(Math.Tau*(50*t + 1.65*(1-Math.Exp(-44*t))))*Math.Exp(-12*t);
                        break;
                    case Voice.Shaker:
                        double n = noise.NextDouble()-.5;
                        sound = (n-previous)*Math.Exp(-38*t);
                        previous = n;
                        break;
                    default:
                        sound = (Math.Sin(phase) + .29*Math.Sin(2*phase))*Math.Exp(-6*t);
                        break;
                }
                phase += rate;
                int j = (start+i)%Frames * 2;
                float sample = (float)(sound * Math.Min(1,i/140d) * Math.Min(1,(count-i)/480d));
                track[j] += sample*left;
                track[j+1] += sample*right;
            }
        }
        int[] melody = { 4,3,2,1,3,4,3,2, 2,4,5,3,4,2,1,3 };
        for (int phrase = 0; phrase < 16; phrase++)
        {
            int[] c = chords[phrase%8];
            int at = phrase * 8;
            Note(calm,Voice.Bass,at,c[0],8.5,.105f,0);
            for (int i = 1; i < 5; i++)
                Note(calm,Voice.Cloud,at+i*.11,c[i],10,.052f,(i%2==0 ? .56f : -.56f));
            Note(calm,Voice.Bell,at+.5,c[melody[phrase]]+12,4,.083f,-.21f);
            if (phrase%4 != 3)
            {
                Note(calm,Voice.Bell,at+3.75,c[3]+12,3,.047f,.43f);
                Note(calm,Voice.Bell,at+5,c[phrase%2==0 ? 2 : 4]+12,4,.063f,-.08f);
            }
            if (phrase >= 8 && phrase < 15)
                Note(calm,Voice.Cloud,at+2,c[5],5,.038f,.23f);
            for (int step=0; step<16; step++)
            {
                double beat = at + step*.5;
                if (step is 0 or 6 or 8 or 12) Note(pulse,Voice.Kick,beat,0,.62,.23f,0);
                if (step%2==1) Note(pulse,Voice.Shaker,beat,0,.21,.057f,step%4==1 ? .35f : -.35f);
                int pitch = step%4==0 ? c[0] : c[1+(step+phrase)%4];
                Note(pulse,Voice.Pluck,beat,pitch,.62,step%4==0 ? .14f : .07f,step%2==0 ? -.14f : .14f);
            }
        }
        return (Encode(calm,.30f),Encode(pulse,.14f));
    }

    private static byte[] Encode(float[] track,float send)
    {
        var bytes = new byte[track.Length*2];
        for (int i=0; i<track.Length; i++)
        {
            int tap = (i + track.Length - Beat*3/2)%track.Length;
            int echo = (i + track.Length - Beat*3)%track.Length;
            float mix = track[i] + send*(track[tap^1] + .48f*track[echo]);
            short value = (short)(Math.Clamp(mix,-1,1)*30000);
            bytes[2*i] = (byte)value;
            bytes[2*i+1] = (byte)(value >> 8);
        }
        return bytes;
    }
}
