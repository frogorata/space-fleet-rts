using Godot;

namespace SpaceFleet;

public partial class FogOverlay : Node2D
{
    public GameManager Game { get; set; } = null!;
    private readonly byte[] _explored = new byte[192 * 120];
    private readonly byte[] _pixels = new byte[192 * 120 * 4];
    private readonly bool[] _current = new bool[192 * 120];
    private ImageTexture? _mask;
    private float _refresh;

    public override void _Process(double delta)
    {
        _refresh -= (float)delta;
        if (_refresh > 0) return;
        _refresh = .22f;
        var team = Game.LocalTeam;
        foreach (var station in Game.Strategy.Installations)
            station.Visible = station.Team == team || Game.World.CanSee(team,station.Position);
        foreach (var yard in Game.World.Yards)
            yard.Visible = yard.Team == team || Game.World.CanSee(team,yard.Position);
        foreach (var dock in Game.World.RepairDocks)
            dock.Visible = dock.Team == team || Game.World.CanSee(team,dock.Position);
        foreach (var station in Game.World.Bases)
            station.Visible = station.Alive && (station.Team == team || Game.World.CanSee(team,station.Position));
        var map = Game.World.MapSize;
        var pixels = _pixels;
        var current = _current;
        System.Array.Clear(current);
        foreach (var source in Game.World.Vision(Game.LocalTeam))
        {
            int left = Mathf.Clamp(Mathf.FloorToInt((source.Center.X - source.Radius) * 192 / map.X),0,191);
            int right = Mathf.Clamp(Mathf.CeilToInt((source.Center.X + source.Radius) * 192 / map.X),0,191);
            int top = Mathf.Clamp(Mathf.FloorToInt((source.Center.Y - source.Radius) * 120 / map.Y),0,119);
            int bottom = Mathf.Clamp(Mathf.CeilToInt((source.Center.Y + source.Radius) * 120 / map.Y),0,119);
            for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
                if (source.Center.DistanceSquaredTo(new Vector2((x + .5f) * map.X / 192,(y + .5f) * map.Y / 120)) < source.Radius * source.Radius)
                    current[y * 192 + x] = true;
        }
        for (int y = 0; y < 120; y++)
        for (int x = 0; x < 192; x++)
        {
            int i = y * 192 + x;
            bool visible = current[i];
            if (visible) _explored[i] = 1;
            pixels[i * 4] = pixels[i * 4 + 1] = pixels[i * 4 + 2] = 255;
            pixels[i * 4 + 3] = visible ? (byte)0 : _explored[i] == 1 ? (byte)125 : (byte)225;
        }
        using var image = Image.CreateFromData(192,120,false,Image.Format.Rgba8,pixels);
        if (_mask == null) _mask = ImageTexture.CreateFromImage(image); else _mask.Update(image);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_mask != null) DrawTextureRect(_mask,new Rect2(Vector2.Zero,Game.World.MapSize),false,
            VisualStyle.Dark ? new Color("080d16") : new Color("98abc2"));
    }
}
