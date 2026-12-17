using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class ConstructionPanel : VBoxContainer
{
    private GameManager _game = null!;
    private VBoxContainer _improvements = null!;
    private Label _hint = null!;
    private Button _build = null!;
    private OptionButton _options = null!;
    private VBoxContainer _building = null!;
    private Installation[] _targets = System.Array.Empty<Installation>();
    private InstallationUpgrade _stage;
    private InstallationUpgrade _pending;
    private Label _timer = null!;
    private ProgressBar _progress = null!;
    private readonly System.Collections.Generic.List<(Button Button,InstallationUpgrades.Option Option)> _buttons = new();
    public void Initialize(GameManager game)
    {
        _game = game;
        _building = UiKit.Column(5); AddChild(_building);
        var row = UiKit.Row(6); _building.AddChild(row);
        _options = new OptionButton { Name = "BuildOptions",SizeFlagsHorizontal = SizeFlags.ExpandFill,FocusMode = FocusModeEnum.None,FitToLongestItem = false }; row.AddChild(_options);
        void Option(string title,InstallationKind kind) => _options.AddItem($"{title} · {StrategicEconomy.Price(kind)}",(int)kind);
        if (game.Rules.Mining) Option(L.T("Шахта"),InstallationKind.Mine);
        Option(L.T("Верфь"),InstallationKind.Yard1); Option(L.T("Станция"),InstallationKind.Station); Option(L.T("Турель"),InstallationKind.Defense);
        if (!game.Rules.Mining)
        {
            _options.AddItem(L.T("Шахта · режим «Истощение»"),(int)InstallationKind.Mine);
            _options.SetItemDisabled(_options.ItemCount - 1,true);
        }
        _options.ItemSelected += _ =>
        {
            if (game.InputController.Placement.HasValue) PlaceSelected();
        };
        _build = game.Settings.Keys.Button(L.T("Строить"),ShortcutId.Build,PlaceSelected); row.AddChild(_build);
        _hint = UiKit.Label(L.T("ЛКМ с протяжкой — ряд. ПКМ по чертежу — помочь, по повреждённой постройке — ремонт. Shift — в очередь."),12,UiKit.Muted); _building.AddChild(_hint);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var tools = UiKit.Row(5); _building.AddChild(tools);
        var dismantle = game.Settings.Keys.Button(L.T("Разобрать"),ShortcutId.Dismantle,game.InputController.StartDismantle);
        dismantle.TooltipText = L.T("Разобрать свою постройку или чертёж. Возвращается 45% вложенного сплава.");
        tools.AddChild(dismantle);
        var salvage = game.Settings.Keys.Button(L.T("Зачистить"),ShortcutId.Salvage,game.InputController.StartSalvage);
        salvage.TooltipText = L.T("Зажмите ЛКМ в центре и растяните круг для сбора обломков. Shift добавит приказ в очередь.");
        salvage.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        tools.AddChild(salvage);
        _improvements = UiKit.Column(5); AddChild(_improvements);
    }

    public void PlaceSelected()
    {
        if (_options.Selected >= 0 && !_options.IsItemDisabled(_options.Selected))
            _game.InputController.Place((InstallationKind)_options.GetSelectedId());
    }

    public void ShowActions(Installation[] targets,bool hasBuilder)
    {
        var station = targets.FirstOrDefault();
        _building.Visible = hasBuilder && station == null;
        _build.Disabled = !hasBuilder;
        _improvements.Visible = station != null;
        var stage = station?.Upgrade ?? InstallationUpgrade.None;
        var pending = station?.Pending?.Id ?? InstallationUpgrade.None;
        if (_targets.SequenceEqual(targets) && _stage == stage && _pending == pending)
        {
            RefreshActions();
            return;
        }
        _pending = pending;
        _targets = targets;
        _stage = stage;
        UiKit.Clear(_improvements);
        _buttons.Clear();
        if (station == null) return;
        int count = targets.Length;
        string amount = count > 1 ? $" ×{count}" : "";
        if (station.Pending is { } queued)
        {
            _timer = UiKit.Label("",13);
            _improvements.AddChild(_timer);
            _progress = new ProgressBar { ShowPercentage = false,CustomMinimumSize = new Vector2(0,7) };
            _improvements.AddChild(_progress);
            var cancel = UiKit.Button(L.F("Отменить улучшение{0}",amount),() => _game.Network.CancelUpgrade(targets,queued.Id));
            cancel.TooltipText = L.T("Вернётся стоимость оставшейся части работы.");
            _improvements.AddChild(cancel);
            RefreshActions();
            return;
        }
        foreach (var option in InstallationUpgrades.For(station.Kind).Where(o => o.Parent == stage))
        {
            var button = UiKit.Button($"{L.T(option.Name)}{amount} · {option.Cost * count}",
                () => _game.Network.Upgrade(targets,option.Id),true);
            button.AddThemeFontSizeOverride("font_size",count > 1 ? 13 : 15);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _improvements.AddChild(button);
            _buttons.Add((button,option));
        }
        if (station.UpgradeInfo is { } current)
        {
            var rollback = UiKit.Button(L.F("Откатить{0} · +{1} спл.",amount,current.Cost / 2 * count),
                () => _game.Network.Rollback(targets,stage));
            rollback.TooltipText = L.T("Вернуться на предыдущую ступень с возвратом половины её цены.");
            _improvements.AddChild(rollback);
        }
        RefreshActions();
    }

    private void RefreshActions()
    {
        if (_targets.Length == 0) return;
        if (_targets[0].Pending is { } pending)
        {
            _timer.Text = L.F("{0} · {1} с",L.T(pending.Name),Mathf.CeilToInt(_targets.Max(s => s.UpgradeRemaining)));
            _progress.Value = _targets.Average(s => s.UpgradeProgress) * 100;
        }
        foreach (var (button,option) in _buttons)
        {
            var error = L.ReadMessage(_game.Strategy.UpgradeError(_targets,option));
            button.Disabled = error.Length > 0;
            button.TooltipText = L.F("{0} · {1} с",L.T(option.Description),option.Duration) +
                (_targets.Length > 1 ? L.F("\n{0} × {1} = {2} спл.",_targets.Length,option.Cost,_targets.Length * option.Cost) : "") +
                (button.Disabled ? "\n" + error : "");
        }
    }
}
