using Godot;
using System.Collections.Generic;

namespace SpaceFleet;

// A local sandbox target measures impacts after interception, in simulation time.
internal sealed class DamageMeter
{
    internal const int Window = 5;
    private readonly Queue<(float Time,float Damage)> _samples = new();
    private double _recent;
    internal double Total { get; private set; }
    internal int Hits { get; private set; }

    internal void Record(float time,float damage)
    {
        if (damage<=0) return;
        Expire(time);
        _samples.Enqueue((time,damage));
        Total += damage;
        _recent += damage;
        Hits++;
    }

    private void Expire(float now)
    {
        while (_samples.TryPeek(out var sample) && now-sample.Time>=Window)
            _recent -= _samples.Dequeue().Damage;
        if (_samples.Count==0) _recent=0;
    }

    internal double Dps(float now)
    {
        Expire(now);
        return _recent/Window;
    }

    internal void Reset()
    {
        _samples.Clear();
        Total=_recent=0;
        Hits=0;
    }

    internal static void DrawTarget(CanvasItem c)
    {
        var ink = new Color("122133");
        var light = new Color("cce3f2");
        VisualStyle.Glow(c,Vector2.Zero,72,VisualStyle.Amber,.38f);
        c.DrawCircle(Vector2.Zero,39,ink);
        for (int i=0;i<4;i++)
        {
            c.DrawSetTransform(Vector2.Zero,i*Mathf.Pi/2);
            c.DrawRect(new Rect2(27,-9,16,18),ink);
            c.DrawRect(new Rect2(32,-6,8,12),light);
            c.DrawRect(new Rect2(32,-2,8,4),VisualStyle.Amber);
        }
        c.DrawSetTransform(Vector2.Zero);
        for (int i=0;i<5;i++)
            c.DrawCircle(Vector2.Zero,30-i*6,i%2==1 ? ink : i==2 ? light : VisualStyle.Amber);
    }

    internal void DrawReadout(CanvasItem c,Vector2 center,float zoom,float now)
    {
        var at=(center+new Vector2(-125,-54-48*zoom)).Round();
        var box=new Rect2(at,new Vector2(250,48));
        c.DrawRect(box,new Color("0d192bf2"));
        c.DrawRect(box,new Color("51647c"),false,1);
        c.DrawString(ThemeDB.FallbackFont,at+new Vector2(0,19),L.F("МИШЕНЬ  ·  {0:0.0} DPS",Dps(now)),
            HorizontalAlignment.Center,250,16,VisualStyle.Amber);
        c.DrawString(ThemeDB.FallbackFont,at+new Vector2(0,38),L.F("Урон {0:0.#}  ·  Попадания {1}",Total,Hits),
            HorizontalAlignment.Center,250,13,Colors.White);
    }
}
