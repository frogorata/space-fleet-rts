using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class ConstructionPanel : VBoxContainer
{
    private GameManager _game = null!;
    private VBoxContainer _improvements = null!;
    private Label _hint = null!;
    private Button _build = null!;
    private InstallationKind _choice;
    private Button? _toggle;
    private readonly System.Collections.Generic.Dictionary<InstallationKind,Button> _icons = new();
    private VBoxContainer _building = null!;
    private Installation[] _targets = System.Array.Empty<Installation>();
    private (InstallationUpgrade Stage,InstallationUpgrade? Pending)[] _stages = System.Array.Empty<(InstallationUpgrade,InstallationUpgrade?)>();
    private bool _mixedYards;
    private Label _timer = null!;
    private ProgressBar _progress = null!;
    private readonly System.Collections.Generic.List<(Button Button,InstallationUpgrades.Option Option,Installation[] Targets)> _buttons = new();
    public void Initialize(GameManager game)
    {
        _game = game;
        _building = UiKit.Column(5); AddChild(_building);
        var row = UiKit.Row(3); _building.AddChild(row);
        _choice = game.Rules.Mining ? InstallationKind.Mine : InstallationKind.Yard1;
        foreach (var kind in new[] { InstallationKind.Mine,InstallationKind.Yard1,InstallationKind.Station,InstallationKind.Defense,InstallationKind.Interceptor })
        {
            var icon = UiKit.Button(StrategicEconomy.Price(kind).ToString(),() =>
            {
                _choice = kind;
                RefreshChoice();
                PlaceSelected();
            });
            icon.Name = $"Build{kind}";
            icon.Icon = StationPainter.Icon(kind,ModuleCatalog.ColorFor(game.LocalTeam));
            icon.TextureFilter = TextureFilterEnum.Nearest;
            icon.IconAlignment = HorizontalAlignment.Center;
            icon.VerticalIconAlignment = VerticalAlignment.Top;
            icon.ExpandIcon = true;
            icon.CustomMinimumSize = new Vector2(0,70);
            icon.AddThemeConstantOverride("icon_max_width",32);
            icon.AddThemeFontSizeOverride("font_size",12);
            icon.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            icon.ToggleMode = true;
            icon.Disabled = kind == InstallationKind.Mine && !game.Rules.Mining;
            icon.TooltipText = icon.Disabled ? L.T("Шахта · режим «Истощение»") : L.T(StrategicEconomy.NameOf(kind));
            if (kind == InstallationKind.Interceptor) icon.TooltipText += "\n" + L.T("Сбивает снаряды. На ракету нужно 3 импульса.");
            _icons.Add(kind,icon);
            row.AddChild(icon);
        }
        _build = UiKit.Button("",PlaceSelected);
        // Share the row with Assist even when the structure name or key binding is long.
        _build.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _build.AddThemeFontSizeOverride("font_size",13);
        var actions = UiKit.Row(5);
        _building.AddChild(actions);
        _build.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        actions.AddChild(_build);
        var assist = UiKit.Button(L.T("Помощь"),game.InputController.StartAssist);
        assist.Name = "AssistBuilder";
        assist.TooltipText = L.T("ЛКМ по другому сборщику — помочь со всем планом строительства. Shift — добавить в очередь.");
        actions.AddChild(assist);
        game.Settings.Keys.Track(_build,RefreshChoice);
        _hint = UiKit.Label(L.T("Протяните ЛКМ для ряда. ПКМ по чертежу или верфи — помощь, по повреждённой цели — ремонт. Shift — очередь."),12,UiKit.Muted); _building.AddChild(_hint);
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

    private void RefreshChoice()
    {
        foreach (var (kind,button) in _icons) button.SetPressedNoSignal(kind == _choice);
        _build.Text = L.F("{0} [{1} / СКМ]",L.T(StrategicEconomy.NameOf(_choice)),_game.Settings.Keys.Label(ShortcutId.Build))
            .Replace(" / ","\u00a0/\u00a0");
    }
    public void PlaceSelected() => _game.InputController.Place(_choice);

    public void ShowActions(Installation[] targets,bool hasBuilder)
    {
        var station = targets.FirstOrDefault();
        _building.Visible = hasBuilder && station == null;
        _build.Disabled = !hasBuilder;
        _improvements.Visible = station != null;
        var stage = station?.Upgrade ?? InstallationUpgrade.None;
        var stages = targets.Select(s => (s.Upgrade,s.Pending?.Id));
        if (_targets.SequenceEqual(targets) && _stages.SequenceEqual(stages))
        {
            RefreshActions();
            return;
        }
        _stages = stages.ToArray();
        _targets = targets;
        _mixedYards = station?.Kind == InstallationKind.Yard1 && _stages.Any(s => s != _stages[0]);
        UiKit.Clear(_improvements);
        _buttons.Clear();
        _toggle = null;
        if (station == null) return;
        if (_mixedYards)
        {
            foreach (var option in InstallationUpgrades.For(InstallationKind.Yard1))
            {
                var eligible = targets.Where(s => s.Pending == null && s.Upgrade == option.Parent).ToArray();
                if (eligible.Length > 0) AddUpgrade(eligible,option);
            }
            RefreshActions();
            return;
        }
        int count = targets.Length;
        string amount = count > 1 ? $" ×{count}" : "";
        if (station.Dock != null)
        {
            _toggle = UiKit.Button("",() => _game.Network.SetRepair(targets,!targets.All(s => s.Dock?.RepairEnabled == true)));
            _toggle.Name = "ToggleRepair";
            _toggle.TooltipText = L.T("Ремонт расходует сплав. Боезапас пополняется бесплатно даже при выключенном ремонте.");
            _improvements.AddChild(_toggle);
        }
        if (station.Pending is { } queued)
        {
            _timer = UiKit.Label("",13);
            _improvements.AddChild(_timer);
            _progress = new ProgressBar { ShowPercentage = false,CustomMinimumSize = new Vector2(0,7) };
            _improvements.AddChild(_progress);
            var cancel = UiKit.Button(L.F(station.RollingBack ? "Отменить откат{0}" : "Отменить улучшение{0}",amount),() => _game.Network.CancelUpgrade(targets,queued.Id));
            if (!station.RollingBack) cancel.TooltipText = L.T("Вернётся стоимость оставшейся части работы.");
            _improvements.AddChild(cancel);
            RefreshActions();
            return;
        }
        foreach (var option in InstallationUpgrades.For(station.Kind).Where(o => o.Parent == stage))
            AddUpgrade(targets,option);
        if (station.UpgradeInfo is { } current)
        {
            var rollback = UiKit.Button(L.F("Откатить{0} · +{1} спл.",amount,current.Cost / 2 * count),
                () => _game.Network.Rollback(targets,stage));
            rollback.TooltipText = L.F("Откат займёт {0} с. Половина цены вернётся после завершения.",Installation.RollbackSeconds(current));
            _improvements.AddChild(rollback);
        }
        RefreshActions();
    }

    private void AddUpgrade(Installation[] targets,InstallationUpgrades.Option option)
    {
        int count = targets.Length;
        string amount = count > 1 || _mixedYards ? $" ×{count}" : "";
        var button = UiKit.Button($"{L.T(option.Name)}{amount} · {option.Cost * count}",
            () => _game.Network.Upgrade(targets,option.Id),true);
        button.AddThemeFontSizeOverride("font_size",count > 1 ? 13 : 15);
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _improvements.AddChild(button);
        _buttons.Add((button,option,targets));
    }

    private void RefreshActions()
    {
        if (_targets.Length == 0) return;
        if (_toggle != null)
            _toggle.Text = _targets.All(s => s.Dock?.RepairEnabled == true) ? L.T("Выключить ремонт") : L.T("Включить ремонт");
        if (!_mixedYards && _targets[0].Pending is { } pending)
        {
            _timer.Text = L.F("{0} · {1} с",_targets[0].RollingBack ? L.T("Откат") : L.T(pending.Name),Mathf.CeilToInt(_targets.Max(s => s.UpgradeRemaining)));
            _progress.Value = _targets.Average(s => s.UpgradeProgress) * 100;
        }
        foreach (var (button,option,targets) in _buttons)
        {
            var error = L.ReadMessage(_game.Strategy.UpgradeError(targets,option));
            button.Disabled = error.Length > 0;
            button.TooltipText = L.F("{0} · {1} с",L.T(option.Description),option.Duration) +
                (targets.Length > 1 ? L.F("\n{0} × {1} = {2} спл.",targets.Length,option.Cost,targets.Length * option.Cost) : "") +
                (button.Disabled ? "\n" + error : "");
        }
    }
}
