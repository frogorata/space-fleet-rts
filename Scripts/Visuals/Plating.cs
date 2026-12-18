using Godot;
using System;

namespace SpaceFleet;

// Two persistent impact sectors in hull coordinates. One byte per sector
// (16 directions, 15 depths). Only the visuals use these values.
internal struct Plating
{
    public ushort Marks { get; private set; }
    public int Fracture => (Marks & 240) switch { >=176 => 2, >=80 => 1, _ => 0 };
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
    private static readonly StringName TimeKey = "battle_time";
    public static void SetTime(float time) => _material?.SetShaderParameter(TimeKey,time);
    public static void Release()
    {
        _material?.Dispose(); _material = null;
        _shader?.Dispose(); _shader = null;
    }
    // Send per-draw data through vertex tint to keep one shared material per game.
    public Color Tint(int geometry,float rotation=0,bool mirror=false)
    {
        if (Marks == 0) return Colors.White;
        int turn = Mathf.RoundToInt(rotation*16/Mathf.Tau);
        byte Local(int mark) => (byte)((mark&240) | (((mark-turn)*(mirror ? -1 : 1))&15));
        return Color.Color8(Local(Marks & 255),Local(Marks >> 8),(byte)geometry,254);
    }
}
