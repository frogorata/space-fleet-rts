using Godot;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SpaceFleet;

public sealed record MatchArchive(DateTime Played,string Map,MatchMode Mode,bool Online,bool Victory,
    int Local,string[] Slots,bool[] Bots,MatchReport Report)
{
    private const int Limit = 20;
    private const string Path = "user://match-history-v1.json";

    public static MatchArchive Capture(GameManager game)
    {
        var sides = Enumerable.Range(0,game.Rules.PositionCount);
        return new(DateTime.Now,game.Level.Title,game.Rules.Mode,game.Network.InMatch,game.Victory,
            (int)game.LocalTeam,sides.Select(i => game.Rules.PositionName(i)).ToArray(),
            sides.Select(i => game.Network.IsBot((Team)i)).ToArray(),game.Report);
    }

    private bool Valid => Slots is { Length: >0 and <=10 } && Bots?.Length == Slots.Length &&
        Local >= 0 && Local < Slots.Length && !string.IsNullOrEmpty(Map) &&
        Report?.History is { Count: >0 and <=480 } && Report.History.All(s => s?.Sides?.Length == Slots.Length);

    private static MatchArchive[] Read(string file) => !File.Exists(file) ? [] :
        (JsonSerializer.Deserialize<MatchArchive[]>(File.ReadAllText(file)) ?? [])
            .Where(item => item?.Valid == true).Take(Limit).ToArray();

    public static MatchArchive[] Load(string path = Path)
    {
        try { return Read(ProjectSettings.GlobalizePath(path)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            GD.PushWarning(ex.Message);
            return [];
        }
    }

    public void Save(string path = Path)
    {
        if (!Valid) return;
        var file = ProjectSettings.GlobalizePath(path);
        try
        {
            var history = Read(file).Prepend(this).Take(Limit);
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(history));
            File.Move(file+".tmp",file,true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            GD.PushWarning(ex.Message);
        }
    }
}
