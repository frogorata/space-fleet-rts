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
            _ => new[] { new Vector2(.23f,.27f),new Vector2(.34f,.76f),new Vector2(.47f,.22f) }
        };
        return left.Concat(left.Select(p => Vector2.One - p)).Append(new Vector2(.5f,.5f)).Select(p => p * MapSize).ToArray();
    }
    public (Vector2 Position, float Radius)[] AsteroidLayout()
    {
        var result = new List<(Vector2 Position,float Radius)>();
        var rng = new RandomNumberGenerator { Seed = (ulong)(Id * 719 + 42) };
        int pairs = Id == 1 ? 7 : Id == 2 ? 18 : Id == 3 ? 32 : 42;
        if (MapSize.X >= 6000 && (Id < 3 || MapSize.X > 6400))
            pairs = Id switch { 1 => 10, 2 => 18, 3 => 22, _ => 15 };
        var points = CapturePositions();
        for (int attempt = 0; result.Count < pairs * 2 && attempt < 1200; attempt++)
        {
            var at = new Vector2(rng.RandfRange(.17f,.48f) * MapSize.X,rng.RandfRange(.1f,.9f) * MapSize.Y);
            // Two broken belts leave several passages on the frontier map.
            if (Id == 4) at.X = MapSize.X * (attempt % 2 == 0 ? .31f : .43f) + rng.RandfRange(-170,170);
            float radius = rng.RandfRange(26,Id == 1 ? 48 : 72);
            Vector2 mirror = MapSize - at;
            bool Free(Vector2 p) => points.All(c => c.DistanceTo(p) > radius + CapturePoint.CaptureRadius + 150)
                && new[] { Team.Player,Team.Enemy }.All(t => BasePosition(t).DistanceTo(p) > radius + 820)
                && result.All(a => a.Position.DistanceTo(p) > a.Radius + radius + (MapSize.X > 6400 ? 340 : 190));
            if (!Free(at) || !Free(mirror) || at.DistanceTo(mirror) < radius * 2 + 190) continue;
            result.Add((at,radius)); result.Add((mirror,radius));
        }
        return result.ToArray();
    }
}
