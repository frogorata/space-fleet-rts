using Godot;

namespace SpaceFleet;

public partial class Asteroid : StaticBody2D
{
    public float Radius { get; private set; }
    // Asteroids are static. Navigation can read the center without calling into Godot per ship.
    public Vector2 Center { get; private set; }
    private Vector2[] _outline = System.Array.Empty<Vector2>();
    public void Initialize(Vector2 position,float radius,int seed)
    {
        Position = Center = position; Radius = radius; CollisionLayer = 1; CollisionMask = 1;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = radius } });
        var rng = new RandomNumberGenerator { Seed = (ulong)seed };
        _outline = new Vector2[11];
        for (int i = 0; i < _outline.Length; i++) _outline[i] = Vector2.Right.Rotated(i * Mathf.Tau / _outline.Length) * radius * rng.RandfRange(.8f,1);
    }
    public override void _Draw()
    {
        VisualStyle.Glow(this,new Vector2(4,8),Radius * 1.3f,VisualStyle.Navy,.12f);
        var stone = new Color(VisualStyle.Dark ? "343d4c" : "aeb8c7");
        DrawColoredPolygon(_outline,stone);
        for (int i = 0; i < _outline.Length; i++)
        {
            var a = _outline[i]; var b = _outline[(i + 1) % _outline.Length];
            var inner = (a + b) * .25f - Vector2.One * Radius * .1f;
            var light = a.Normalized().Dot(new Vector2(-.6f,-.8f));
            DrawColoredPolygon(new[] { a,b,inner },light > 0 ? stone.Lightened(.2f * light) : stone.Darkened(-.45f * light));
        }
        for (int i = 0; i < _outline.Length; i++) DrawLine(_outline[i],_outline[(i + 1) % _outline.Length],new Color(VisualStyle.Dark ? "59677b" : "8392a6"),1.5f,true);
        DrawCircle(new Vector2(-.22f,-.15f) * Radius,Radius * .22f,new Color(0,0,0,.12f));
        DrawArc(new Vector2(.25f,.22f) * Radius,Radius * .16f,.2f,4.5f,12,new Color(0,0,0,.16f),2,true);
    }
}
