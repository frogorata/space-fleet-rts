using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class ShipyardPanel : VBoxContainer
{
    private GameManager _game = null!;
    private OptionButton _plans = null!;
    private OptionButton _yards = null!;
    private Label _stats = null!, _count = null!, _production = null!;
    private Label _repairInfo = null!;
    private Button _build = null!;
    private Button _buildThree = null!;
    private Button _repeat = null!;
    private string? _selectedPlanId;
    private Button _expand = null!;
    private ProgressBar _progress = null!;
    private VBoxContainer _queue = null!;
    private float _clock;
    private Shipyard Yard => _game.InputController.SelectedYard;
    private Blueprint[] _designs = System.Array.Empty<Blueprint>();
    private readonly System.Collections.Generic.HashSet<Shipyard> _observed = new();
    public void Initialize(GameManager game)
    {
        _game = game; AddThemeConstantOverride("separation",7);
        AddChild(UiKit.Label("ПРОИЗВОДСТВО",12,UiKit.Muted));
        _yards = new OptionButton { CustomMinimumSize = new Vector2(0,34),FocusMode = FocusModeEnum.None }; AddChild(_yards);
        _yards.ItemSelected += index => _game.InputController.SelectYard(_game.World.YardsFor(_game.LocalTeam).ElementAt((int)index));
        _plans = new OptionButton { Name = "ShipyardBlueprints",CustomMinimumSize = new Vector2(0,40), FocusMode = FocusModeEnum.None,FitToLongestItem = false }; AddChild(_plans);
        _plans.AddThemeConstantOverride("icon_max_width",48); _plans.AddThemeConstantOverride("h_separation",10);
        _plans.ItemSelected += _ => UpdatePlan();
        _stats = UiKit.Label("",14); _stats.AutowrapMode = TextServer.AutowrapMode.WordSmart; AddChild(_stats);
        var row = UiKit.Row(6); AddChild(row);
        _build = UiKit.Button("Построить",() => Build(1),true); _build.Name = "BuildShip"; _build.SizeFlagsHorizontal = SizeFlags.ExpandFill; row.AddChild(_build);
        _buildThree = UiKit.Button("×3",() => Build(3)); row.AddChild(_buildThree);
        _repeat = UiKit.Button("∞",() =>
        {
            if (Yard.RepeatPlan != null) Yard.SetRepeat(null);
            else if (_plans.Selected >= 0) Yard.SetRepeat(_designs[_plans.Selected]);
        });
        row.AddChild(_repeat);
        var tools = UiKit.Row(5); AddChild(tools);
        var edit = game.Settings.Keys.Button("Чертежи",ShortcutId.Designer,() => _game.Hud.OpenDesigner()); edit.SizeFlagsHorizontal = SizeFlags.ExpandFill; tools.AddChild(edit);
        var rally = UiKit.Button("Точка сбора",() => _game.InputController.SetRallyMode()); tools.AddChild(rally);
        _expand = UiKit.Button($"+ Вторая верфь · 2000 [{_game.Settings.Keys.Label(ShortcutId.Yard)}]",game.InputController.SetBuildYardMode); AddChild(_expand);
        _expand.Visible = !game.Rules.Strategic;
        var repair = game.Settings.Keys.Button("На ремонт",ShortcutId.Repair,game.InputController.RepairSelected); repair.TooltipText = "80 HP/с. Полное восстановление детали стоит половину её цены. Восстанавливает потерянные модули."; AddChild(repair);
        _repairInfo = UiKit.Label("",12,UiKit.Muted); _repairInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart; AddChild(_repairInfo);
        AddChild(new HSeparator());
        _count = UiKit.Label("ОЧЕРЕДЬ / 0",12,UiKit.Muted); AddChild(_count);
        _production = UiKit.Label("Верфь свободна",13); _production.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; AddChild(_production);
        _progress = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0,7) }; AddChild(_progress);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0,40), SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; AddChild(scroll);
        _queue = UiKit.Column(5); _queue.SizeFlagsHorizontal = SizeFlags.ExpandFill; scroll.AddChild(_queue);
        game.Library.LibraryChanged += RefreshPlans; game.World.ShipyardsChanged += RefreshYards;
        game.InputController.YardSelectionChanged += OnYardSelected;
        RefreshYards(); RefreshPlans(); RefreshQueue();
    }
    private void RefreshYards()
    {
        var yards = _game.World.YardsFor(_game.LocalTeam).ToArray();
        _yards.Clear(); foreach (var yard in yards)
        {
            _yards.AddItem($"T{yard.Tier} · Верфь {yard.YardNumber:00}");
            if (_observed.Add(yard)) yard.QueueChanged += RefreshQueue;
        }
        _observed.RemoveWhere(y => !_game.World.Yards.Contains(y));
        if (!yards.Contains(Yard)) _game.InputController.SelectYard(yards[0]); else OnYardSelected();
    }
    private void OnYardSelected() { _yards.Select(_game.World.YardsFor(_game.LocalTeam).ToList().IndexOf(Yard)); RefreshPlans(); RefreshQueue(); }
    private void RefreshPlans()
    {
        int old = _plans.Selected; _plans.Clear();
        _designs = _game.Rules.Strategic ? FleetCatalogue.ForTier(_game.Library,Yard.Tier) : _game.Library.Blueprints.ToArray();
        foreach (var b in _designs) _plans.AddIconItem(BlueprintIcons.Get(b),b.Name);
        int selected = System.Array.FindIndex(_designs,b => b.Id == _selectedPlanId);
        _plans.Disabled = _plans.ItemCount == 0;
        _plans.Select(_plans.ItemCount == 0 ? -1 : selected >= 0 ? selected : Mathf.Clamp(old,0,_plans.ItemCount - 1)); UpdatePlan();
    }
    private void UpdatePlan()
    {
        if (_plans.Selected < 0)
        {
            _selectedPlanId = null; _plans.Text = "Нет сохранённых чертежей";
            _stats.Text = "Создайте корабль в конструкторе."; _stats.TooltipText = "";
            _build.Text = "Построить"; _build.Disabled = _buildThree.Disabled = true; return;
        }
        var b = _designs[_plans.Selected]; var s = b.Stats();
        _selectedPlanId = b.Id;
        _stats.Text = $"{b.Modules.Count} мод.  ·  {s.Hp:0} HP  ·  {s.Dps:0} DPS\n{s.Speed:0} скорость  ·  {s.BuildTime / _game.Level.ProductionSpeed:0.0} с / корабль";
        _build.Text = $"Построить · {s.Cost}";
        _stats.TooltipText = b.SupplyWarning();
        if (b.SupplyWarning() != "") _stats.Text += "\n⚠ Нет снабжения: откройте конструктор";
    }
    private void Build(int count)
    {
        if (_plans.Selected < 0) return;
        if (_game.Rules.Strategic) _game.Network.Produce(Yard,_designs[_plans.Selected],count);
        else for (int i = 0; i < count; i++)
            if (!Yard.Enqueue(_designs[_plans.Selected])) { _game.Hud.Notify(Yard.LastError); break; }
    }
    private void RefreshQueue()
    {
        UiKit.Clear(_queue); _count.Text = $"ОЧЕРЕДЬ / {Yard.Queue.Count}";
        for (int i = 0; i < Yard.Queue.Count; i++)
        {
            var item = Yard.Queue[i]; var row = UiKit.Row(4);
            row.AddChild(new TextureRect { Texture = BlueprintIcons.Get(item.Blueprint),CustomMinimumSize = new Vector2(32,24),ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
            var name = UiKit.Label($"{i + 1:00}   {item.Blueprint.Name}",13); name.SizeFlagsHorizontal = SizeFlags.ExpandFill; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; row.AddChild(name);
            var cancel = UiKit.Button("×",() => _game.Network.CancelProduction(Yard,item.OrderId)); cancel.TooltipText = "Отменить. Возврат за невыполненную часть работы."; row.AddChild(cancel); _queue.AddChild(row);
        }
    }
    public override void _Process(double delta)
    {
        if (_game == null) return; _clock -= (float)delta; if (_clock > 0) return; _clock = .15f;
        var dock = _game.World.RepairDocks.FirstOrDefault(d => d.Team == _game.LocalTeam);
        _repairInfo.Text = dock == null ? "Ремонтная станция не построена" : $"Ремонт: {dock.Status} · очередь {dock.Waiting}";
        if (!Yard.ReadyForProduction) { _progress.Value = 100 - Yard.ConstructionRemaining * 10; _production.Text = $"Строительство · {Yard.ConstructionRemaining:0.0} с"; }
        else if (Yard.Queue.Count == 0) { _progress.Value = 0; _production.Text = "Верфь свободна"; }
        else
        {
            var item = Yard.Queue[0]; _progress.Value = item.Progress / item.Duration * 100;
            _production.Text = Yard.SpawnBlocked ? "Освободите место вокруг верфи" : $"{item.Blueprint.Name} · {Mathf.Max(0,item.Duration - item.Progress):0.0} с";
        }
        bool expanded = _game.World.YardsFor(Team.Player).Count() >= 2;
        _expand.Disabled = expanded || _game.Economy.Resources(Team.Player) < 2000; _expand.Text = expanded ? "Две верфи / производство расширено" : $"+ Вторая верфь · 2000 [{_game.Settings.Keys.Label(ShortcutId.Yard)}]";
        if (_plans.Selected >= 0) _build.Disabled = !Yard.ReadyForProduction || _game.Finished || _game.Economy.Resources(_game.LocalTeam) < _designs[_plans.Selected].Stats().Cost;
        else _build.Disabled = true;
        _buildThree.Disabled = _build.Disabled;
        _repeat.Disabled = !Yard.ReadyForProduction || (Yard.RepeatPlan == null && _plans.Selected < 0);
        _repeat.Text = Yard.RepeatPlan == null ? "∞" : "∞ ×";
        _repeat.TooltipText = Yard.RepeatPlan == null ? "Бесконечное производство после очереди" : $"Остановить повтор · {Yard.RepeatPlan.Name}";
        if (Yard.RepeatPlan != null && Yard.Queue.Count == 0) _production.Text = $"∞ Ждём сплав · {Yard.RepeatPlan.Name}";
    }
}
