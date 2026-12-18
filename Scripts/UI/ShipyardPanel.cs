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
        AddChild(UiKit.Label(L.T("ПРОИЗВОДСТВО"),12,UiKit.Muted));
        _yards = new OptionButton { CustomMinimumSize = new Vector2(0,34),FocusMode = FocusModeEnum.None }; AddChild(_yards);
        _yards.ItemSelected += index => _game.InputController.SelectYard(_game.World.YardsFor(_game.LocalTeam).ElementAt((int)index));
        _plans = new OptionButton { Name = "ShipyardBlueprints",CustomMinimumSize = new Vector2(0,40), FocusMode = FocusModeEnum.None,FitToLongestItem = false }; AddChild(_plans);
        _plans.AddThemeConstantOverride("icon_max_width",48); _plans.AddThemeConstantOverride("h_separation",10);
        _plans.ItemSelected += _ => UpdatePlan();
        _stats = UiKit.Label("",14); _stats.AutowrapMode = TextServer.AutowrapMode.WordSmart; AddChild(_stats);
        var row = UiKit.Row(6); AddChild(row);
        _build = UiKit.Button(L.T("Построить"),() => Build(1),true); _build.Name = "BuildShip"; _build.SizeFlagsHorizontal = SizeFlags.ExpandFill; row.AddChild(_build);
        _buildThree = UiKit.Button("×3",() => Build(3)); row.AddChild(_buildThree);
        _repeat = UiKit.Button("∞",() =>
        {
            if (Yard.RepeatPlan != null) Yard.SetRepeat(null);
            else if (_plans.Selected >= 0) Yard.SetRepeat(_designs[_plans.Selected]);
        });
        row.AddChild(_repeat);
        var tools = UiKit.Row(5); AddChild(tools);
        var edit = game.Settings.Keys.Button(L.T("Чертежи"),ShortcutId.Designer,() => _game.Hud.OpenDesigner()); edit.SizeFlagsHorizontal = SizeFlags.ExpandFill; tools.AddChild(edit);
        var rally = UiKit.Button(L.T("Точка сбора"),() => _game.InputController.SetRallyMode()); tools.AddChild(rally);
        _expand = UiKit.Button(L.F("+ Вторая верфь · 2000 [{0}]",_game.Settings.Keys.Label(ShortcutId.Yard)),game.InputController.SetBuildYardMode); AddChild(_expand);
        _expand.Visible = !game.Rules.Strategic;
        var repair = game.Settings.Keys.Button(L.T("На ремонт"),ShortcutId.Repair,game.InputController.RepairSelected); repair.TooltipText = L.T("80 HP/с. Полное восстановление детали стоит половину её цены. Восстанавливает потерянные модули."); AddChild(repair);
        _repairInfo = UiKit.Label("",12,UiKit.Muted); _repairInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart; AddChild(_repairInfo);
        AddChild(new HSeparator());
        _count = UiKit.Label(L.T("ОЧЕРЕДЬ / 0"),12,UiKit.Muted); AddChild(_count);
        _production = UiKit.Label(L.T("Верфь свободна"),13); _production.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; AddChild(_production);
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
            _yards.AddItem(L.F("T{0} · Верфь {1:00}",yard.Tier,yard.YardNumber));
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
        foreach (var b in _designs) _plans.AddIconItem(BlueprintIcons.Get(b),b.DisplayName);
        int selected = System.Array.FindIndex(_designs,b => b.Id == _selectedPlanId);
        _plans.Disabled = _plans.ItemCount == 0;
        _plans.Select(_plans.ItemCount == 0 ? -1 : selected >= 0 ? selected : Mathf.Clamp(old,0,_plans.ItemCount - 1)); UpdatePlan();
    }
    private void UpdatePlan()
    {
        if (_plans.Selected < 0)
        {
            _selectedPlanId = null; _plans.Text = L.T("Нет сохранённых чертежей");
            _stats.Text = L.T("Создайте корабль в конструкторе."); _stats.TooltipText = "";
            _build.Text = L.T("Построить"); _build.Disabled = _buildThree.Disabled = true; return;
        }
        var b = _designs[_plans.Selected]; var s = b.Stats();
        _selectedPlanId = b.Id;
        _stats.Text = L.F("{0} мод.  ·  {1:0} HP  ·  {2:0} DPS\n{3:0} скорость  ·  {4:0.0} с / корабль",b.Modules.Count,s.Hp,s.Dps,s.Speed,s.BuildTime / _game.Level.ProductionSpeed);
        _build.Text = L.F("Построить · {0}",s.Cost);
        _stats.TooltipText = b.SupplyWarning();
        if (b.SupplyWarning() != "") _stats.Text += L.T("\n⚠ Нет снабжения: откройте конструктор");
    }
    private void Build(int count)
    {
        if (_plans.Selected < 0) return;
        if (_game.Rules.Strategic) _game.Network.Produce(Yard,_designs[_plans.Selected],count);
        else for (int i = 0; i < count; i++)
            if (!Yard.Enqueue(_designs[_plans.Selected])) { _game.Hud.Notify(L.ReadMessage(Yard.LastError)); break; }
    }
    private void RefreshQueue()
    {
        UiKit.Clear(_queue); _count.Text = L.F("ОЧЕРЕДЬ / {0}",Yard.Queue.Count);
        for (int i = 0; i < Yard.Queue.Count; i++)
        {
            var item = Yard.Queue[i]; var row = UiKit.Row(4);
            row.AddChild(new TextureRect { Texture = BlueprintIcons.Get(item.Blueprint),CustomMinimumSize = new Vector2(32,24),ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
            var name = UiKit.Label($"{i + 1:00}   {item.Blueprint.DisplayName}",13); name.SizeFlagsHorizontal = SizeFlags.ExpandFill; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; row.AddChild(name);
            var cancel = UiKit.Button("×",() => _game.Network.CancelProduction(Yard,item.OrderId)); cancel.TooltipText = L.T("Отменить. Возврат за невыполненную часть работы."); row.AddChild(cancel); _queue.AddChild(row);
        }
    }
    public override void _Process(double delta)
    {
        if (_game == null) return; _clock -= GameManager.RealDelta(delta); if (_clock > 0) return; _clock = .15f;
        var dock = _game.World.RepairDocks.FirstOrDefault(d => d.Team == _game.LocalTeam);
        _repairInfo.Text = dock == null ? L.T("Ремонтная станция не построена") : L.F("Ремонт: {0} · очередь {1}",dock.Status,dock.Waiting);
        if (!Yard.ReadyForProduction) { _progress.Value = 100 - Yard.ConstructionRemaining * 10; _production.Text = L.F("Строительство · {0:0.0} с",Yard.ConstructionRemaining); }
        else if (Yard.Queue.Count == 0) { _progress.Value = 0; _production.Text = L.T("Верфь свободна"); }
        else
        {
            var item = Yard.Queue[0]; _progress.Value = item.Progress / item.Duration * 100;
            _production.Text = Yard.SpawnBlocked ? L.T("Освободите место вокруг верфи") : L.F("{0} · {1:0.0} с",item.Blueprint.DisplayName,Mathf.Max(0,item.Duration - item.Progress));
        }
        bool expanded = _game.World.YardsFor(Team.Player).Count() >= 2;
        _expand.Disabled = expanded || _game.Economy.Resources(Team.Player) < 2000; _expand.Text = expanded ? L.T("Две верфи / производство расширено") : L.F("+ Вторая верфь · 2000 [{0}]",_game.Settings.Keys.Label(ShortcutId.Yard));
        if (_plans.Selected >= 0) _build.Disabled = !Yard.ReadyForProduction || _game.Finished || _game.Economy.Resources(_game.LocalTeam) < _designs[_plans.Selected].Stats().Cost;
        else _build.Disabled = true;
        _buildThree.Disabled = _build.Disabled;
        _repeat.Disabled = !Yard.ReadyForProduction || (Yard.RepeatPlan == null && _plans.Selected < 0);
        _repeat.Text = Yard.RepeatPlan == null ? "∞" : "∞ ×";
        _repeat.TooltipText = Yard.RepeatPlan == null ? L.T("Бесконечное производство после очереди") : L.F("Остановить повтор · {0}",Yard.RepeatPlan.DisplayName);
        if (Yard.RepeatPlan != null && Yard.Queue.Count == 0) _production.Text = L.F("∞ Ждём сплав · {0}",Yard.RepeatPlan.DisplayName);
    }
}
