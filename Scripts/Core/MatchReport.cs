using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

public sealed class MatchReport
{
    public readonly record struct Totals(float Income,float Fleet,float Buildings,float Reserve,float Earned,float Score)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public float Value => Reserve + Fleet + Buildings;
        public float Metric(int index) => index switch { 0 => Income,1 => Fleet,2 => Buildings,3 => Value,4 => Earned,_ => throw new ArgumentOutOfRangeException(nameof(index)) };
    }
    public sealed record Sample(float Time,Totals[] Sides);
    public List<Sample> History { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore]
    public Sample Final => History[^1];
    private float _interval = 5;

    public void Record(GameManager game,bool final = false)
    {
        if (game.Network.IsClient) return;
        if (!final && History.Count > 0 && game.Elapsed < Final.Time + _interval) return;
        int count = game.Rules.PositionCount;
        var sides = new Totals[count];
        var fleet = new float[count];
        var buildings = new float[count];
        foreach (var home in game.World.Bases)
            if (home.Alive && home.Tier == 2) buildings[(int)home.Team] += BaseStation.UpgradeCost * home.Hp / home.MaxHp;
        foreach (var ship in game.World.Ships)
            if (ship.Alive)
                foreach (var part in ship.Modules)
                    fleet[(int)ship.Team] += part.Definition.Cost * (part.Hp / part.Definition.HitPoints);
        foreach (var s in game.Strategy.Installations)
            if (s.Alive && s.Team != Team.Neutral) buildings[(int)s.Team] += s.SalvageValue * (s.Hp / s.MaxHp);
        if (!game.Rules.Strategic)
            foreach (var yard in game.World.Yards)
                if (yard.YardNumber > 1) buildings[(int)yard.Team] += WorldManager.ExtraYardCost;
        for (int i = 0; i < count; i++)
        {
            var side = (Team)i;
            sides[i] = new(game.Economy.Income(side),fleet[i],buildings[i],(float)game.Economy.Resources(side),
                (float)game.Economy.Earned(side),game.Strategy.Score[i]);
        }
        // Keep a bounded history for long matches while retaining the start and end.
        if (History.Count > 0 && game.Elapsed == Final.Time) History.RemoveAt(History.Count-1);
        if (History.Count >= 480)
        {
            History = History.Where((_,i) => i % 2 == 0).ToList();
            _interval *= 2;
        }
        History.Add(new(game.Elapsed,sides));
    }
}
