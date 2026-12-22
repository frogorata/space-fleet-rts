using Godot;
using System;

namespace SpaceFleet;

// Two persistent impact sectors in hull coordinates. One byte per sector
// (16 directions, 15 depths). Only the visuals use these values.
internal struct Plating
{
    // Side byte: 16..31 for soot on live plating, 32..47 for an exposed frame.
    internal const byte FrameFlag=32;
    public ushort Marks { get; private set; }
    // Transient heat stays local. A replica can derive it from a change in the two scar bytes.
    private float _coolA, _coolB;
    internal const float CoolingSeconds = 4;
    internal static float Clock { get; private set; }
    internal float Heat(bool second = false) => Mathf.Clamp(((second ? _coolB : _coolA)-Clock)/CoolingSeconds,0,1);
    internal bool Hot => _coolA > Clock || _coolB > Clock;
    internal bool WasHot(float time) => _coolA > time || _coolB > time;
    internal void UpdateHeat(Plating old,bool damage)
    {
        // The larger of the two marks is stored first. Track sectors even when their order flips.
        float Deadline(int mark)
        {
            if (mark < 16) return 0;
            bool first = (old.Marks&15) == (mark&15) && (old.Marks&255) != 0;
            int previous = first ? old.Marks&255 : old.Marks>>8;
            if ((previous&15)!=(mark&15)) return damage ? Clock+CoolingSeconds : 0;
            if (damage && (mark>>4) > (previous>>4)) return Clock + CoolingSeconds;
            return first ? old._coolA : old._coolB;
        }
        _coolA = Deadline(Marks&255);
        _coolB = Deadline(Marks>>8);
    }
    public int Fracture => (Marks & 240) switch { >=176 => 2, >=80 => 1, _ => 0 };
    public int Depth => ((Marks>>4)&15)+(Marks>>12);
    public Plating(ushort marks) => Marks = marks;
    public static Vector2 Direction(int mark) => Vector2.Right.Rotated((mark & 15)*Mathf.Tau/16);
    public static int Sector(Vector2 v) => Mathf.RoundToInt(v.Angle()*16/Mathf.Tau)&15;
    public void Strike(Vector2 side,float before,float after)
    {
        if (after >= before) return;
        int angle = Sector(side);
        int a = Marks & 255, b = Marks >> 8;
        int depth = Math.Clamp(Mathf.RoundToInt((1-after)*15),1,15);
        int added = depth-Mathf.RoundToInt((1-before)*15);
        bool Near(int mark) => ((angle-(mark&15)+1)&15) <= 2;
        // Anchor existing breaches. Alternating adjacent shooters must not move them.
        int Grow(int mark) => (Math.Clamp((mark>>4)+added,1,depth)<<4) | (mark==0 ? angle : mark&15);
        if (a == 0 || Near(a)) a = Grow(a);
        else if (b == 0 || Near(b)) b = Grow(b);
        else if (added > 0)
        {
            // Spread a third impact into the nearer breach, keeping previous holes in place.
            int Distance(int mark) => Math.Abs(((angle-(mark&15)+8)&15)-8);
            if (Distance(a)<Distance(b)) a = (Grow(a)&240) | (a&15);
            else b = (Grow(b)&240) | (b&15);
        }
        if ((b>>4)>(a>>4)) (a,b)=(b,a);
        Marks = (ushort)(a | b<<8);
    }

    public void Restore(float fraction)
    {
        int limit = Math.Clamp(Mathf.CeilToInt((1-fraction)*15),0,15);
        int Cap(int mark) => limit == 0 ? 0 : (mark&15) | (Math.Min(mark>>4,limit)<<4);
        Marks = (ushort)(Cap(Marks&255) | Cap(Marks>>8)<<8);
    }

    private static ShaderMaterial? _material;
    private static Shader? _shader;
    public static ShaderMaterial Material => _material ??= new ShaderMaterial {
        Shader = _shader = GD.Load<Shader>("res://Scripts/Visuals/Plating.gdshader")
    };
    public static void SetTime(float time) => Clock = time;
    internal Color ModuleTint(ModulePlacement part,byte scorch,bool wreck=false)
    {
        if (Marks == 0 && scorch == 0) return Colors.White;
        bool hull = ModuleCatalog.IsHull(part.Kind);
        var size = ModuleCatalog.Size(part.Kind);
        int geometry = size.X + 4*size.Y;
        int turn = hull ? 0 : part.Rotation*4;
        bool mirror = !hull && part.Mirrored;
        var tint = Marks == 0 ? Color.Color8(0,0,(byte)(128+geometry)) : Tint(geometry,turn*Mathf.Tau/16,mirror);
        if (scorch != 0)
        {
            int sector = ((scorch-turn)*(mirror ? -1 : 1)) & 15;
            tint.B = (geometry + sector*16)/255f;
            // 250/251 carry soot, 252/253 the exposed frame. Odd values are wrecks.
            tint.A = ((scorch&FrameFlag)!=0 ? (wreck ? 253 : 252) : (wreck ? 251 : 250))/255f;
        }
        else if (wreck) tint.A = 249f/255;
        return tint;
    }
    // Alpha 128..248 encodes live heat. 249 selects cold wreckage on the same atlas.
    public Color WreckTint(int geometry,float rotation)
    {
        var tint = Marks == 0 ? Color.Color8(0,0,(byte)(128+geometry)) : Tint(geometry,rotation);
        tint.A = 249f/255;
        return tint;
    }
    public static void Release()
    {
        Clock = 0;
        _material?.Dispose(); _material = null;
        _shader?.Dispose(); _shader = null;
    }
    // Send per-draw data through vertex tint to keep one shared material per game.
    public Color Tint(int geometry,float rotation=0,bool mirror=false)
    {
        if (Marks == 0) return Colors.White;
        int turn = Mathf.RoundToInt(rotation*16/Mathf.Tau);
        byte Local(int mark) => (byte)((mark&240) | (((mark-turn)*(mirror ? -1 : 1))&15));
        // Blue holds tile geometry. Alpha encodes two independent 0..10 temperatures.
        int heat = Mathf.RoundToInt(Heat()*10) + 11*Mathf.RoundToInt(Heat(true)*10);
        return Color.Color8(Local(Marks & 255),Local(Marks >> 8),(byte)(128+geometry),(byte)(128+heat));
    }
}
