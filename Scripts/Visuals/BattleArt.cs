using Godot;
using System;

namespace SpaceFleet;

internal static class BattleArt
{
    // One small, shared sheet. Build the lobes once instead of spawning particles,
    // timers and lights for every explosion. A frame is a single textured quad.
    private const int Size=64, Frames=24;
    private static ImageTexture? _blast;
    public static void Release() { _blast?.Dispose(); _blast=null; }
    public static void Prepare()
    {
        if (_blast!=null || DisplayServer.GetName()=="headless") return;
        var pixels=new byte[Size*Size*Frames*4];
        Color[] ramp = {new("302c3f"),new("58404a"),new("903239"),new("dc4220"),
                        new("ff7e22"),new("ffbc39"),new("ffe884"),new("fffce0")};
        var lobes=new Vector2[12];
        var invArea=new float[lobes.Length];
        for (int f=0;f<Frames;f++)
        {
            float t=(float)f/(Frames-1);
            float travel=1-(1-t)*(1-t);
            invArea[0]=1/Mathf.Pow(6+13*Mathf.Sin(t*Mathf.Pi),2);
            for (int i=1;i<lobes.Length;i++)
            {
                lobes[i]=Vector2.Right.Rotated(2.4f*i)*((4+14*travel)*(1-.12f*(i%3)));
                invArea[i]=1/Mathf.Pow(3+(8+i%4)*Mathf.Sin((.04f+.92f*t)*Mathf.Pi),2);
            }
            for (int y=0;y<Size;y++)
            for (int x=0;x<Size;x++)
            {
                var point=new Vector2(x-31.5f,y-31.5f);
                float body=1-point.LengthSquared()*invArea[0];
                for (int i=1;i<lobes.Length;i++)
                    body=Mathf.Max(body,1-point.DistanceSquaredTo(lobes[i])*invArea[i]);
                // The same noise field every frame keeps the pixel edges stable.
                uint hash=unchecked((uint)(x*73856093 ^ y*19349663));
                hash=unchecked((hash^(hash>>16))*0x7feb352du);
                float grain=((hash^(hash>>15))&255)/255f-.5f;
                body+=grain*.27f;
                if (body<0) continue;
                float heat=.89f+body*.55f-t*1.64f+grain*.085f;
                Color c=ramp[Math.Clamp((int)(heat*7),0,ramp.Length-1)];
                int p=4*((y*Frames+f)*Size+x);
                pixels[p]=(byte)c.R8; pixels[p+1]=(byte)c.G8; pixels[p+2]=(byte)c.B8;
                pixels[p+3]=(byte)(255*Mathf.Clamp((1-t)*2.1f,0,1)*Mathf.Clamp(heat+.65f,.4f,1));
            }
        }
        using var img=Image.CreateFromData(Size*Frames,Size,false,Image.Format.Rgba8,pixels);
        _blast=ImageTexture.CreateFromImage(img);
    }

    public static void Blast(CanvasItem canvas,Vector2 at,float radius,float t,float phase,int satellites)
    {
        if (_blast==null) return;
        for (int i=0;i<=satellites;i++)
        {
            float start=i==0 ? 0 : .055f+i*.079f;
            float age=(t-start)/(i==0 ? .87f : .59f);
            if (age<0 || age>=1) continue;
            float r=radius*(i==0 ? .79f : .32f+.075f*(i%3));
            var pos=at;
            if (i>0) pos+=Vector2.Right.Rotated(phase+i*2.4f)*radius*(.29f+.19f*age+.07f*i);
            canvas.DrawTextureRectRegion(_blast,new Rect2(pos-Vector2.One*r,Vector2.One*r*2),
                new Rect2((int)(age*Frames)*Size,0,Size,Size));
        }
    }

    public static bool Vent(CanvasItem canvas,Plating skin,Vector2 center,Vector2 extent,float scale,bool yard=false)
    {
        bool second = skin.Heat(true)>skin.Heat() && skin.Marks>>12>=6;
        int mark = second ? skin.Marks>>8 : skin.Marks&255;
        float heat=skin.Heat(second);
        if (mark<96 || heat<.04f) return false;
        var side=Plating.Direction(mark);
        // Move the vent inward as the frame gives way beneath the original impact.
        float penetration=Mathf.Clamp(((mark>>4)-7)*.09f,0,.62f);
        var offset=side*extent*(1-penetration);
        if (yard)
        {
            // Dock interiors are hollow. Follow the side gantry to its surviving corner.
            float sign=side.Y<0 ? -1 : 1;
            if (Mathf.Abs(side.X)>.45f)
                offset=new Vector2(Mathf.Sign(side.X),sign*Mathf.Min(.99f,Mathf.Abs(side.Y)+penetration))*extent;
            else offset=new Vector2(side.X*.75f,sign*1.04f)*extent;
        }
        var origin=center+offset;
        float phase=Plating.Clock*2.35f+origin.X*.031f+origin.Y*.053f;
        float pulse=.91f+.09f*Mathf.Sin(phase*7);
        float length=(5+(mark>>4)*.7f)*heat*pulse;
        VisualStyle.Glow(canvas,origin,scale*(9+length),new Color("ff6322"),heat*.72f);
        canvas.DrawSetTransform(origin,side.Angle(),Vector2.One*scale);
        float drift=Mathf.Round(Mathf.Sin(phase*3)*2);
        canvas.DrawRect(new Rect2(-3,-3,length*.43f+3,6),new Color(1,.16f,.03f,heat*.8f));
        canvas.DrawRect(new Rect2(0,drift-2,length*.74f,4),new Color(1,.31f,.04f,heat*.93f));
        canvas.DrawRect(new Rect2(length*.5f,drift*2-1,length*.48f,2),new Color(1,.49f,.07f,heat*.75f));
        canvas.DrawRect(new Rect2(-2,-2,length*.59f,4),new Color(1,.65f,.06f,heat));
        canvas.DrawRect(new Rect2(-2,-1,length*.38f+1,2),new Color(1,.95f,.65f,heat));
        for (int i=0;i<3;i++)
        {
            float age=Mathf.PosMod(phase*.72f+i*.37f,1);
            float y=(i-1)*11*age+drift;
            canvas.DrawRect(new Rect2(length*.48f+age*21,y,2,1.4f),new Color(1,.84f-.56f*age,.2f,(1-age)*heat));
        }
        if (Mathf.PosMod(phase,3)<.32f)
        {
            var arc=new Color(.39f,.88f,1,heat);
            canvas.DrawLine(new Vector2(-4,-6),new Vector2(1,-3),arc,1.4f);
            canvas.DrawLine(new Vector2(1,-3),new Vector2(-3,4),arc,1.4f);
        }
        canvas.DrawSetTransform(Vector2.Zero);
        return true;
    }
}
