using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class LevelPreview : Control
{
    public LevelDefinition Level { get; set; } = null!;
    public MatchRules? Rules { get; set; }
    public bool Thumbnail { get; set; }
    private readonly StyleBoxFlat _box = UiKit.Box("edf4fd","d4e2f4",14,0);
    private readonly StyleBoxFlat _night = UiKit.Box("000000","34445e",14,0);
    public override void _Draw()
    {
        if (Level == null) return;
        DrawStyleBox(VisualStyle.Dark ? _night : _box,new Rect2(Vector2.Zero,Size));
        var area = Thumbnail ? new Rect2(Vector2.One * 10,Size - Vector2.One * 20)
            : new Rect2(new Vector2(24,34),Size - new Vector2(48,68));
        Vector2 Map(Vector2 p) => area.Position + p / Level.MapSize * area.Size;
        for (int i = 1; i < 8; i++) DrawLine(new Vector2(area.Position.X + area.Size.X * i / 8,area.Position.Y),new Vector2(area.Position.X + area.Size.X * i / 8,area.End.Y),new Color(VisualStyle.Dark ? "223149" : "dfe9f7"),1,true);
        var starts = Rules == null ? System.Array.Empty<Vector2>() : System.Linq.Enumerable.Range(0,Rules.PositionCount)
            .Select(i => Rules.StartAt(Level,i)).ToArray();
        foreach (var rock in Level.AsteroidLayout())
            if (!starts.Any(start => start.DistanceTo(rock.Position) < rock.Radius + 680))
                DrawCircle(Map(rock.Position),Mathf.Max(1.5f,rock.Radius / Level.MapSize.X * area.Size.X),new Color(VisualStyle.Dark ? "637087" : "a1adbe"));
        foreach (var site in Level.Ruins())
            DrawRect(new Rect2(Map(site)-Vector2.One*2,Vector2.One*4),UiKit.Muted,false);
        var points = Level.CapturePositions();
        for (int i = 0; i < points.Length; i++)
        {
            var at = Map(points[i]);
            bool guarded = Rules?.Mode != MatchMode.Sandbox && Level.Guards(i) > 0 &&
                !starts.Any(s => s.DistanceTo(points[i]) < LevelDefinition.SafeSpawnRadius);
            Color color = guarded ? VisualStyle.Amber : VisualStyle.Violet;
            if (!Thumbnail) VisualStyle.Glow(this,at,22,color,.23f);
            VisualStyle.Plate(this,at,Thumbnail ? 2 : 5,Colors.White,color,4,0);
        }
        if (Rules != null)
        {
            for (int i = 0; i < Rules.PositionCount; i++)
            {
                var at = Map(Rules.StartAt(Level,i));
                var color = ModuleCatalog.ColorFor((Team)Rules.Group((Team)i));
                DrawCircle(at,Thumbnail ? 3 : 6,color);
                if (!Thumbnail) DrawString(ThemeDB.FallbackFont,at + new Vector2(Level.MapSize.X * .5f > Rules.StartAt(Level,i).X ? 9 : -25,-8),
                    Rules.PositionName(i),HorizontalAlignment.Left,-1,12,color);
            }
        }
        else for (int side = 0; side < 2; side++)
        {
            var team = (Team)side;
            Color color = ModuleCatalog.ColorFor(team); var station = Map(Level.BasePosition(team));
            VisualStyle.Glow(this,station,44,color,.32f); VisualStyle.Plate(this,station,13,color.Lightened(.55f),color);
            for (int i = 0; i < 3; i++)
            {
                var at = station + new Vector2(team == Team.Player ? 38 + i * 10 : -38 - i * 10,(i - 1) * 23);
                float angle = team == Team.Player ? 0 : Mathf.Pi;
                DrawColoredPolygon(new[] { at + new Vector2(7,0).Rotated(angle),at + new Vector2(-5,-4).Rotated(angle),at + new Vector2(-5,4).Rotated(angle) },color);
            }
        }
        if (Thumbnail) return;
        DrawString(ThemeDB.FallbackFont,new Vector2(18,22),L.F("СЕКТОР {0:00} / {1} УЗЛОВ",Level.Id,Level.PointCount),HorizontalAlignment.Left,-1,12,UiKit.Muted);
        DrawString(ThemeDB.FallbackFont,new Vector2(18,Size.Y - 14),$"{Level.MapSize.X:0} × {Level.MapSize.Y:0}",HorizontalAlignment.Left,-1,12,UiKit.Muted);
    }
}
