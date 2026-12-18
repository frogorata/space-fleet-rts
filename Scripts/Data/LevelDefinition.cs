using Godot;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

[GlobalClass]
public partial class LevelDefinition : Resource
{
    [Export] public int Id { get; set; } = 2;
    [Export] public string Title { get; set; } = "Рубеж";
    [Export] public string Description { get; set; } = "";
    [Export] public Vector2 MapSize { get; set; } = new(4000,2600);
    [Export] public int PointCount { get; set; } = 9;
    [Export] public int StartingResources { get; set; } = 800;
    [Export] public float BaseIncome { get; set; } = 10;
    [Export] public float PointIncome { get; set; } = 8;
    [Export] public float BaseHp { get; set; } = 6500;
    [Export] public float CaptureSeconds { get; set; } = 8;
    [Export] public float ProductionSpeed { get; set; } = 1;
    [Export] public float AiDecisionSeconds { get; set; } = 5;
    [Export] public float AiProductionSeconds { get; set; } = 2.5f;
    [Export] public float AiAttackAfter { get; set; } = 95;
    [Export] public float AiHeavyAfter { get; set; } = 130;
    [Export] public int AiGroupSize { get; set; } = 4;
    [Export] public float AiPowerRatio { get; set; } = 1.4f;
    [Export] public float AiExpansionAfter { get; set; } = 180;
    public string Difficulty => Id == 1 ? L.T("Лёгкий") : Id == 2 ? L.T("Средний") : L.T("Сложный");
    public LevelDefinition StrategicCopy()
    {
        var level = (LevelDefinition)Duplicate();
        level.MapSize *= 2.5f;
        return level;
    }
    public Vector2 BasePosition(Team team) => new(team == Team.Player ? (Id == 1 ? 240 : 320) : MapSize.X - (Id == 1 ? 240 : 320),MapSize.Y / 2);
    public Vector2[] CapturePositions()
    {
        // Rotational symmetry gives both sides equal access, without a rectangular grid.
        Vector2[] left = Id switch
        {
            1 => new[] { new Vector2(.32f,.3f) },
            2 => new[] { new Vector2(.23f,.29f),new Vector2(.36f,.15f),new Vector2(.30f,.73f),new Vector2(.46f,.32f) },
            3 => new[] { new Vector2(.23f,.28f),new Vector2(.29f,.72f),new Vector2(.47f,.17f) },
            5 => new[] { new Vector2(.18f,.39f),new Vector2(.42f,.78f) },
            6 => new[] { new Vector2(.157f,.5f),new Vector2(.32f,.22f),new Vector2(.32f,.78f) },
            7 => new[] { new Vector2(.185f,.41f) },
            8 => new[] { new Vector2(.14f,.5f),new Vector2(.31f,.16f),new Vector2(.50f,.32f),new Vector2(.39f,.50f) },
            9 => new[] { new Vector2(.14f,.20f),new Vector2(.22f,.40f),new Vector2(.22f,.60f),
                new Vector2(.14f,.80f),new Vector2(.44f,.31f),new Vector2(.44f,.69f) },
            _ => new[] { new Vector2(.23f,.27f),new Vector2(.34f,.76f),new Vector2(.47f,.22f) }
        };
        var points = left.Concat(left.Select(p => Vector2.One - p));
        if (PointCount % 2 == 1) points = points.Append(new Vector2(.5f,.5f));
        return points.Select(p => p * MapSize).ToArray();
    }

    public Vector2[] Ruins()
    {
        Vector2[] sites = Id switch
        {
            5 => new[] { new Vector2(.13f,.56f),new Vector2(.29f,.27f),new Vector2(.39f,.53f) },
            6 => new[] { new Vector2(.25f,.62f) },
            8 => new[] { new Vector2(.19f,.32f),new Vector2(.43f,.89f) },
            9 => new[] { new Vector2(.27f,.16f),new Vector2(.32f,.76f),new Vector2(.48f,.12f) },
            _ => System.Array.Empty<Vector2>()
        };
        return sites.Concat(sites.Select(p => Vector2.One-p)).Select(p => p*MapSize).ToArray();
    }

    public const float SafeSpawnRadius = 1400;
    public int Guards(int index) => Id switch
    {
        6 => index == 6 ? 3 : index % 3 == 0 ? 1 : 2,
        7 or 8 when index == PointCount-1 => 2,
        9 when index % 6 >= 4 => 2,
        _ => 0
    };

    public (Vector2 Position, float Radius)[] AsteroidLayout()
    {
        var result = new List<(Vector2 Position,float Radius)>();
        var rng = new RandomNumberGenerator { Seed = (ulong)(Id * 719 + 42) };
        int pairs = Id == 1 ? 7 : Id == 2 ? 18 : Id == 3 ? 32 : 42;
        if (MapSize.X >= 6000 && (Id < 3 || MapSize.X > 6400))
            pairs = Id switch { 1 => 10, 2 => 18, 3 => 22, 5 => 19, 6 => 24, 7 => 11, 8 => 40, 9 => 42, _ => 15 };
        var points = CapturePositions();
        var ruins = Ruins();
        for (int attempt = 0; result.Count < pairs * 2 && attempt < 1200; attempt++)
        {
            var at = new Vector2(rng.RandfRange(.17f,.48f) * MapSize.X,rng.RandfRange(.1f,.9f) * MapSize.Y);
            // Two broken belts leave several passages on the frontier map.
            if (Id == 4) at.X = MapSize.X * (attempt % 2 == 0 ? .31f : .43f) + rng.RandfRange(-170,170);
            if (Id == 8)
            {
                float angle = rng.RandfRange(Mathf.Pi/2,Mathf.Pi*1.5f);
                if (Mathf.Abs(Mathf.Sin(angle*4)) < .22f) continue;
                at = MapSize/2 + Vector2.Right.Rotated(angle)*MapSize.Y*rng.RandfRange(.32f,.385f);
            }
            if (Id == 9) at.X = MapSize.X*(attempt%2==0 ? .345f : .49f) + rng.RandfRange(-440,440);
            float radius = rng.RandfRange(26,Id == 1 ? 48 : 72);
            Vector2 mirror = MapSize - at;
            bool Free(Vector2 p) => points.All(c => c.DistanceTo(p) > radius + (Id >= 5 ? 500 : CapturePoint.CaptureRadius + 150))
                && ruins.All(r => r.DistanceTo(p) > radius + 310)
                && new[] { Team.Player,Team.Enemy }.All(t => BasePosition(t).DistanceTo(p) > radius + 820)
                && result.All(a => a.Position.DistanceTo(p) > a.Radius + radius + (MapSize.X > 6400 ? 340 : 190));
            if (!Free(at) || !Free(mirror) || at.DistanceTo(mirror) < radius * 2 + 190) continue;
            result.Add((at,radius)); result.Add((mirror,radius));
        }
        return result.ToArray();
    }
}
