using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class EconomySystem : Node
{
    [Signal] public delegate void ResourcesChangedEventHandler();
    private readonly double[] _resources = new double[MatchRules.MaxPositions];
    private readonly double[] _earned = new double[MatchRules.MaxPositions];
    public double Earned(Team side) => _earned[(int)side];
    public void Collect(Team side,int salvage)
    {
        _earned[(int)side] += salvage;
        Refund(side,salvage);
    }
    private GameManager _game = null!;
    private float _clock;
    public void Initialize(GameManager game)
    {
        _game = game;
        System.Array.Fill(_resources,game.Rules.Strategic ? 640 : game.Level.StartingResources);
    }
    public double Resources(Team team) => _resources[(int)team];
    public int PointCount(Team team) => _game.World.Points.Count(p => p.Owner == team);
    public float Income(Team team)
    {
        if (!_game.Rules.Strategic) return _game.Level.BaseIncome + PointCount(team) * _game.Level.PointIncome;
        float mining = _game.Strategy.Installations.Where(s => s.Team == team).Sum(s => s.Income);
        float baseline = _game.Rules.Mode == MatchMode.Control ? 12 :
            _game.Sandbox != null && !_game.World.Bases[(int)team].Alive ? 0 : 5;
        float income = baseline + mining;
        return income * (_game.Network.BotDifficulty(team) == 3 ? 1.65f : 1);
    }
    public void ApplyReplica(double player,double opponent) { _resources[0] = player; _resources[1] = opponent; }
    public void ApplySideResources(Team team,double resources) => _resources[(int)team] = resources;
    public bool Spend(Team team, double amount)
    {
        if (!double.IsFinite(amount) || amount < 0 || _resources[(int)team] < amount) return false;
        _resources[(int)team] -= amount; EmitSignal(SignalName.ResourcesChanged); return true;
    }
    public void Refund(Team team, int amount) { _resources[(int)team] += amount; EmitSignal(SignalName.ResourcesChanged); }
    public override void _PhysicsProcess(double delta)
    {
        if (_game == null || _game.Finished) return;
        for (int i = 0; i < _game.Rules.PositionCount; i++)
        {
            double amount = Income((Team)i) * delta;
            _resources[i] += amount;
            _earned[i] += amount;
        }
        _clock += (float)delta;
        if (_clock > .25f) { _clock = 0; EmitSignal(SignalName.ResourcesChanged); }
    }
}
