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
        if (game.Rules.Mining) Option("Шахта",InstallationKind.Mine);
        Option("Верфь",InstallationKind.Yard1); Option("Станция",InstallationKind.Station); Option("Турель",InstallationKind.Defense);
        if (!game.Rules.Mining)
        {
            _options.AddItem("Шахта · режим «Истощение»",(int)InstallationKind.Mine);
            _options.SetItemDisabled(_options.ItemCount - 1,true);
        }
        _build = game.Settings.Keys.Button("Строить",ShortcutId.Build,PlaceSelected); row.AddChild(_build);
        _hint = UiKit.Label("ЛКМ с протяжкой — ряд. ПКМ по чертежу — помочь, по повреждённой постройке — ремонт. Shift — в очередь.",12,UiKit.Muted); _building.AddChild(_hint);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var tools = UiKit.Row(5); _building.AddChild(tools);
        var dismantle = game.Settings.Keys.Button("Разобрать",ShortcutId.Dismantle,game.InputController.StartDismantle);
        dismantle.TooltipText = "Разобрать свою постройку или чертёж. Возвращается 45% вложенного сплава.";
        tools.AddChild(dismantle);
        var salvage = game.Settings.Keys.Button("Зачистить",ShortcutId.Salvage,game.InputController.StartSalvage);
        salvage.TooltipText = "Зажмите ЛКМ в центре и растяните круг для сбора обломков. Shift добавит приказ в очередь.";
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
            var cancel = UiKit.Button($"Отменить улучшение{amount}",() => _game.Network.CancelUpgrade(targets,queued.Id));
            cancel.TooltipText = "Вернётся стоимость оставшейся части работы.";
            _improvements.AddChild(cancel);
            RefreshActions();
            return;
        }
        foreach (var option in InstallationUpgrades.For(station.Kind).Where(o => o.Parent == stage))
        {
            var button = UiKit.Button($"{option.Name}{amount} · {option.Cost * count}",
                () => _game.Network.Upgrade(targets,option.Id),true);
            button.AddThemeFontSizeOverride("font_size",count > 1 ? 13 : 15);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _improvements.AddChild(button);
            _buttons.Add((button,option));
        }
        if (station.UpgradeInfo is { } current)
        {
            var rollback = UiKit.Button($"Откатить{amount} · +{current.Cost / 2 * count} спл.",
                () => _game.Network.Rollback(targets,stage));
            rollback.TooltipText = "Вернуться на предыдущую ступень с возвратом половины её цены.";
            _improvements.AddChild(rollback);
        }
        RefreshActions();
    }

    private void RefreshActions()
    {
        if (_targets.Length == 0) return;
        if (_targets[0].Pending is { } pending)
        {
            _timer.Text = $"{pending.Name} · {Mathf.CeilToInt(_targets.Max(s => s.UpgradeRemaining))} с";
            _progress.Value = _targets.Average(s => s.UpgradeProgress) * 100;
        }
        foreach (var (button,option) in _buttons)
        {
            var error = _game.Strategy.UpgradeError(_targets,option);
            button.Disabled = error.Length > 0;
            button.TooltipText = $"{option.Description} · {option.Duration} с" +
                (_targets.Length > 1 ? $"\n{_targets.Length} × {option.Cost} = {_targets.Length * option.Cost} спл." : "") +
                (button.Disabled ? "\n" + error : "");
        }
    }
}
