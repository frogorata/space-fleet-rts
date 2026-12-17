using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public enum MatchMode { Classic, Control, Attrition, Sandbox }
public enum MatchSeats { Solo, Duel, Teams, Coop, Custom }
public sealed record MatchSlot(int Group,int Difficulty)
{
    public bool Bot => Difficulty >= 0;
}

public sealed record MatchRules(int Map = 1, MatchMode Mode = MatchMode.Control, bool Fog = true,
    int Difficulty = 1, MatchSeats Seats = MatchSeats.Solo, MatchSlot[]? Positions = null)
{
    public const int MaxPositions = 10;
    public const int MaxGroups = 7;
    public int PositionCount => Positions?.Length ?? 2;
    public int Group(Team side) => side == Team.Neutral ? -1 : Positions?[(int)side].Group ?? (int)side;
    public bool Allied(Team a,Team b) => Group(a) == Group(b);
    public string PositionName(int index) => Positions == null ? $"{(char)('A' + index)}1"
        : $"{(char)('A' + Positions[index].Group)}{Positions.Take(index + 1).Count(s => s.Group == Positions[index].Group)}";
    public bool ValidLobby(bool online) => Map >= 1 && Map <= LevelCatalog.Count &&
        Mode is (MatchMode.Control or MatchMode.Attrition) && Seats == MatchSeats.Custom &&
        Positions is { Length: >= 2 and <= MaxPositions } &&
        Positions.All(p => p != null && p.Group is >= 0 and < MaxGroups && p.Difficulty is >= -1 and <= 3) &&
        Positions.GroupBy(p => p.Group).Count() >= 2 && Positions.GroupBy(p => p.Group).All(g => g.Count() <= 5) &&
        Positions.Count(p => !p.Bot) >= 1 && (online || Positions.Count(p => !p.Bot) == 1);
    public Vector2 StartAt(LevelDefinition level,int index)
    {
        if (Positions == null || Positions.Length == 1) return level.BasePosition((Team)index);
        var groups = Positions.Select(p => p.Group).Distinct().Order().ToArray();
        int group = Array.IndexOf(groups,Positions[index].Group);
        int member = Positions.Take(index).Count(p => p.Group == Positions[index].Group);
        int count = Positions.Count(p => p.Group == Positions[index].Group);
        if (groups.Length == 2)
            return new Vector2(level.BasePosition((Team)group).X,level.MapSize.Y * (.5f + (member - (count - 1) / 2f) * .15f));
        float angle = Mathf.Pi + (group + (member - (count - 1) / 2f) * .87f / count) * Mathf.Tau / groups.Length;
        return level.MapSize / 2 + Vector2.Right.Rotated(angle) * (level.MapSize / 2 - Vector2.One * 520);
    }
    public bool Strategic => Mode != MatchMode.Classic;
    public bool Mining => Mode is MatchMode.Attrition or MatchMode.Sandbox;
    public const int TargetScore = 500;
    public static bool ValidTier(int tier) => tier is >= 1 and <= 3;
    public static int Slots(int tier) => tier == 3 ? 2 : 4;
    public static int Parts(int tier) => tier switch { 1 => 14, 2 => 28, _ => 56 };
    public static int Budget(int tier) => tier switch { 1 => 580, 2 => 1450, _ => 3200 };
    public static int Shields(int tier) => tier - 1;
}
