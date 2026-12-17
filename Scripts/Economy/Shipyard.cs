using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

public sealed class ProductionItem
{
    public Blueprint Blueprint { get; init; } = null!;
    public float Duration { get; init; }
    public float Progress { get; set; }
    public int Paid { get; init; }
    public int Count { get; set; } = 1;
    public int OrderId { get; init; }
}

public partial class Shipyard : Node2D
{
    public const int BatchLimit = 20;
    public const int QueueLimit = 80;
    [Signal] public delegate void QueueChangedEventHandler();
    [Signal] public delegate void ShipProducedEventHandler(ShipController ship);
    public Team Team { get; private set; }
    public int YardNumber { get; private set; } = 1;
    public int Tier { get; private set; } = 1;
    public bool IsBase => Tier == 0;
    public float ConstructionRemaining { get; private set; }
    public bool ReadyForProduction => ConstructionRemaining <= 0 && (!IsBase || _game.World.Bases[(int)Team].Alive);
    public bool Selected { get; set; }
    public List<ProductionItem> Queue { get; } = new();
    public int QueuedShips => Queue.Sum(i => i.Count);
    public Vector2 RallyPoint { get; set; }
    public bool RallyAttackMove { get; set; }
    public int ProducedCount { get; private set; }
    public Blueprint? RepeatPlan { get; private set; }
    private int _repeatCost;
    public bool Repeats(Blueprint plan) => RepeatPlan != null && SameDesign(RepeatPlan,plan);
    public void SetRepeat(Blueprint? plan)
    {
        if (plan != null && (IsBase || !ReadyForProduction || _game.Finished ||
            (_game.Rules.Strategic ? plan.Tier != Tier || plan.ValidateStrategic() != "" : plan.Validate() != ""))) return;
        RepeatPlan = plan?.Copy();
        _repeatCost = plan?.Stats().Cost ?? 0;
        QueueRedraw();
    }
    public bool SpawnBlocked { get; private set; }
    public string LastError { get; private set; } = "";
    private GameManager _game = null!;
    private int _nextOrder;
    public void Initialize(GameManager game, Team team, Vector2 at,int number = 1,float construction = 0,int tier = 1)
    {
        _game = game; Team = team; Position = at; YardNumber = number; ConstructionRemaining = construction; Tier = tier;
        RallyPoint = at + game.World.Inward(at) * 230 + new Vector2(0,60);
    }
    public bool Enqueue(Blueprint blueprint,int count = 1)
    {
        if (IsBase)
        {
            if (blueprint.Id != FleetCatalogue.Builder().Id) { LastError = "База производит только сборщиков."; return false; }
            blueprint = FleetCatalogue.Builder();
        }
        LastError = _game.Rules.Strategic ? blueprint.ValidateStrategic() : blueprint.Validate();
        if (LastError != "" || _game.Finished) return false;
        if (_game.Rules.Strategic && !IsBase && blueprint.Tier != Tier) { LastError = L.Message("Верфь производит только T{0}.",Tier); return false; }
        int room = (_game.Rules.Strategic ? QueueLimit : 30) - QueuedShips;
        if (room <= 0) { LastError = "Очередь заполнена."; return false; }
        if (!ReadyForProduction) { LastError = "Верфь ещё строится."; return false; }
        var stats = blueprint.Stats();
        int accepted = Math.Min(Math.Clamp(count,1,BatchLimit),Math.Min(room,(int)Math.Min(BatchLimit,_game.Economy.Resources(Team) / stats.Cost)));
        if (accepted <= 0 || !_game.Economy.Spend(Team, stats.Cost * accepted)) { LastError = "Недостаточно ресурсов."; return false; }
        var last = Queue.LastOrDefault();
        if (_game.Rules.Strategic && last != null && SameDesign(last.Blueprint,blueprint)) last.Count += accepted;
        else Queue.Add(new ProductionItem { Blueprint = blueprint.Copy(), Duration = stats.BuildTime / _game.Level.ProductionSpeed,
            Paid = stats.Cost, Count = accepted, OrderId = ++_nextOrder });
        if (accepted < count) LastError = L.Message("Принято {0} из {1}. Проверьте ресурсы и место в очереди.",accepted,count);
        EmitSignal(SignalName.QueueChanged); return true;
    }

    public void SetTier(int tier)
    {
        if (Tier == tier) return;
        SetRepeat(null);
        Tier = tier;
        QueueRedraw();
    }

    public void CancelProduction()
    {
        SetRepeat(null);
        while (Queue.Count > 0) Cancel(0);
    }
    private static bool SameDesign(Blueprint first,Blueprint second) => first.Id == second.Id && first.Name == second.Name &&
        first.Modules.Count == second.Modules.Count && first.Modules.Zip(second.Modules).All(pair =>
            pair.First.Kind == pair.Second.Kind && pair.First.Cell == pair.Second.Cell && pair.First.Rotation == pair.Second.Rotation && pair.First.Mirrored == pair.Second.Mirrored);

    public void CancelOrder(int orderId) => Cancel(Queue.FindIndex(item => item.OrderId == orderId));

    public void Cancel(int index)
    {
        if (index < 0 || index >= Queue.Count) return;
        var item = Queue[index];
        _game.Economy.Refund(Team,item.Count > 1 ? item.Paid : (int)(item.Paid * (1 - Mathf.Clamp(item.Progress / item.Duration, 0, 1))));
        if (--item.Count <= 0) Queue.RemoveAt(index);
        if (index == 0 && item.Count <= 0) SpawnBlocked = false;
        EmitSignal(SignalName.QueueChanged);
    }
    public override void _PhysicsProcess(double delta)
    {
        if (_game.Finished) return;
        if (IsBase && !_game.World.Bases[(int)Team].Alive) return;
        if (!ReadyForProduction)
        {
            ConstructionRemaining = Mathf.Max(0,ConstructionRemaining - (float)delta);
            if (ReadyForProduction) { EmitSignal(SignalName.QueueChanged); if (Team == Team.Player) { _game.Hud.Notify(L.T("Вторая верфь готова. Две очереди работают параллельно.")); AudioService.Instance?.Play(SoundCue.YardBuild); } }
            QueueRedraw(); return;
        }
        if (Queue.Count == 0 && RepeatPlan != null && _game.Economy.Resources(Team) >= _repeatCost)
            Enqueue(RepeatPlan);
        if (Queue.Count == 0) return;
        var item = Queue[0]; item.Progress += (float)delta;
        if (item.Progress >= item.Duration)
        {
            SpawnBlocked = !_game.World.FindSpawn(this, item.Blueprint, out var at);
            if (SpawnBlocked) { item.Progress = item.Duration; return; }
            var ship = _game.World.SpawnShip(Team, item.Blueprint, at);
            ship.GiveOrder(RallyAttackMove ? OrderKind.AttackMove : OrderKind.Move, RallyPoint);
            ProducedCount++;
            if (--item.Count == 0) Queue.RemoveAt(0);
            else item.Progress = 0;
            EmitSignal(SignalName.QueueChanged); EmitSignal(SignalName.ShipProduced, ship);
            if (Team == _game.LocalTeam)
            {
                string source = IsBase ? L.T("база") : L.F("верфь {0}",YardNumber);
                _game.Hud?.Notify(L.F("{0} #{1:00} готов · {2}",ship.BlueprintName,ship.Serial,source));
                AudioService.Instance?.Play(SoundCue.Build);
            }
        }
        QueueRedraw();
    }
    public void ApplyReplica(MatchSnapshot.YardState state)
    {
        RallyPoint = new Vector2(state.X,state.Y);
        RepeatPlan = state.Repeat;
        bool changed = Queue.Count != state.Queue.Length ||
            !Queue.Select(i => (i.OrderId,i.Count)).SequenceEqual(state.Queue.Select(i => (i.OrderId,i.Count)));
        if (changed)
        {
            Queue.Clear();
            Queue.AddRange(state.Queue.Select(i => new ProductionItem { Blueprint = i.Plan,Duration = i.Duration,Progress = i.Progress,
                Paid = i.Paid,Count = i.Count,OrderId = i.OrderId }));
            EmitSignal(SignalName.QueueChanged);
        }
        else for (int i = 0; i < Queue.Count; i++) Queue[i].Progress = state.Queue[i].Progress;
        QueueRedraw();
    }
    public override void _Ready() => TextureFilter = TextureFilterEnum.Nearest;
    public override void _Draw()
    {
        if (IsBase) return;
        var color = ModuleCatalog.ColorFor(Team);
        StationPainter.Yard(this,color,Tier);
        if (RepeatPlan != null) DrawString(ThemeDB.FallbackFont,new Vector2(-12,-52),"∞",HorizontalAlignment.Center,24,22,color);
        float progress = !ReadyForProduction ? 1 - ConstructionRemaining / 10 : Queue.Count > 0 ? Mathf.Clamp(Queue[0].Progress / Queue[0].Duration,0,1) : 0;
        if (progress > 0) { DrawRect(new Rect2(-27,-9,54 * progress,12),new Color(VisualStyle.Cyan,.65f)); DrawLine(new Vector2(-27 + 54 * progress,-22),new Vector2(-27 + 54 * progress,17),Colors.White,2,true); }
        if (Selected)
        {
            DrawArc(Vector2.Zero,76,0,Mathf.Tau,40,color,2,true);
            DrawDashedLine(Vector2.Zero,RallyPoint - Position,new Color(color,.5f),1.5f,12);
            DrawArc(RallyPoint - Position,16,0,Mathf.Tau,24,color,2,true);
        }
        DrawString(ThemeDB.FallbackFont,new Vector2(-48,68),!ReadyForProduction ? L.F("СТРОИТСЯ {0:0} с",ConstructionRemaining) : L.F("ВЕРФЬ T{0} / {1:00}",Tier,YardNumber),HorizontalAlignment.Left,-1,13,color.Darkened(.2f));
    }
}
