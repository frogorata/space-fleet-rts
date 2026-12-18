using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class YardCards : VBoxContainer
{
    private GameManager _game = null!;
    private Shipyard? _yard;
    private int _tier = -1;
    private VBoxContainer _cards = null!, _queue = null!;
    private Label _status = null!;
    private ProgressBar _progress = null!;
    private readonly System.Collections.Generic.List<(Button Button,int Cost)> _buildButtons = new();
    private readonly System.Collections.Generic.List<(Button Button,Blueprint Plan)> _repeatButtons = new();
    private Button _stopRepeat = null!;
    private Button _rally = null!;
    private SpinBox _quantity = null!;
    private ScrollContainer _queueScroll = null!;

    public void Initialize(GameManager game)
    {
        _game = game;
        var header = UiKit.Row(6); AddChild(header);
        _rally = UiKit.Button(L.T("Точка сбора"),game.InputController.SetRallyMode);
        _rally.TooltipText = L.T("Можно сразу указать точку сбора правой кнопкой на карте.");
        _rally.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(_rally);
        header.AddChild(UiKit.Label(L.T("Кол-во"),12,UiKit.Muted));
        _quantity = new SpinBox { MinValue = 1,MaxValue = Shipyard.BatchLimit,Step = 1,Value = 1,CustomMinimumSize = new Vector2(63,0),
            TooltipText = L.T("Количество кораблей в одном заказе") };
        header.AddChild(_quantity);
        _cards = UiKit.Column(5); AddChild(_cards);
        var statusRow = UiKit.Row(4); AddChild(statusRow);
        _status = UiKit.Label("",13,UiKit.Muted); _status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _status.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; statusRow.AddChild(_status);
        _stopRepeat = UiKit.Button("∞ ×",() => _game.Network.RepeatProduction(_game.InputController.SelectedYards,null));
        _stopRepeat.TooltipText = L.T("Остановить повтор на выбранных верфях. Оплаченные заказы останутся в очереди.");
        statusRow.AddChild(_stopRepeat);
        _progress = new ProgressBar { ShowPercentage = false,CustomMinimumSize = new Vector2(0,5) }; AddChild(_progress);
        _queueScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(0,43),Visible = false };
        AddChild(_queueScroll);
        _queue = UiKit.Column(4); _queue.SizeFlagsHorizontal = SizeFlags.ExpandFill; _queueScroll.AddChild(_queue);
        game.Library.LibraryChanged += Refresh;
    }

    public void SelectYard(Shipyard? yard)
    {
        int tier = yard?.Tier ?? -1;
        if (_yard == yard && _tier == tier) return;
        if (GodotObject.IsInstanceValid(_yard)) _yard!.QueueChanged -= RefreshQueue;
        _yard = yard;
        _tier = tier;
        _quantity.Value = 1;
        if (yard != null) yard.QueueChanged += RefreshQueue;
        Refresh(); RefreshQueue();
    }

    private void Refresh()
    {
        UiKit.Clear(_cards); _buildButtons.Clear(); _repeatButtons.Clear();
        if (!GodotObject.IsInstanceValid(_yard)) return;
        var yard = _yard!;
        _rally.Visible = !yard.IsBase;
        var designs = yard.IsBase ? new[] { FleetCatalogue.Builder() } : FleetCatalogue.ForTier(_game.Library,yard.Tier);
        if (designs.Length == 0) _cards.AddChild(UiKit.Button(L.T("Создать чертёж"),_game.Hud.OpenDesigner));
        for (int i = 0; i < designs.Length; i++)
        {
            int slot = i;
            var design = designs[i];
            var card = new PanelContainer(); card.AddThemeStyleboxOverride("panel",UiKit.Box("f6f8fc","dce5f0",7,5)); _cards.AddChild(card);
            var column = UiKit.Column(2); card.AddChild(column);
            var heading = UiKit.Row(6); column.AddChild(heading);
            heading.AddChild(new TextureRect { Texture = BlueprintIcons.Get(design),CustomMinimumSize = new Vector2(34,28),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
            var title = UiKit.Label(design.DisplayName,14);
            title.SizeFlagsHorizontal = SizeFlags.ExpandFill; title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            heading.AddChild(title);
            if (!yard.IsBase)
            {
                var repeat = UiKit.Button("∞",() =>
                {
                    if (!GodotObject.IsInstanceValid(yard)) return;
                    var targets = _game.InputController.SelectedYards.Where(y => y.Tier == yard.Tier).ToArray();
                    _game.Network.RepeatProduction(targets,targets.All(y => y.Repeats(design)) ? null : design);
                });
                repeat.ToggleMode = true;
                repeat.TooltipText = L.F("Бесконечно выпускать «{0}» после очереди. Нажмите ещё раз, чтобы остановить.",design.DisplayName);
                repeat.AddThemeStyleboxOverride("pressed",UiKit.Box("2875dc","2875dc",7,10));
                repeat.AddThemeColorOverride("font_pressed_color",Colors.White);
                heading.AddChild(repeat); _repeatButtons.Add((repeat,design));
                var edit = UiKit.Button("✎",() => _game.Hud.EditYardSlot(design,yard.Tier,slot));
                edit.TooltipText = L.F("Редактировать «{0}»",design.DisplayName); heading.AddChild(edit);
            }
            var actions = UiKit.Row(5); column.AddChild(actions);
            var stats = design.Stats();
            var build = UiKit.Button(L.F("Заказать · {0}",stats.Cost),() =>
            {
                if (!GodotObject.IsInstanceValid(yard)) return;
                _quantity.Apply();
                int count = Input.IsKeyPressed(Key.Shift) ? 5 : (int)_quantity.Value;
                var matching = _game.InputController.SelectedYards.Where(y => y.Tier == yard.Tier).ToArray();
                if (matching.Length == 0) _game.Network.Produce(yard,design,count);
                else foreach (var target in matching) _game.Network.Produce(target,design,count);
            },true);
            build.TooltipText = L.F("{0:0} HP · {1:0} DPS\nShift+нажатие — заказать пять",stats.Hp,stats.Dps);
            build.SizeFlagsHorizontal = SizeFlags.ExpandFill; actions.AddChild(build);
            _buildButtons.Add((build,stats.Cost));
            if (!yard.IsBase)
            {
                var choose = UiKit.Button(L.T("Выбрать"),() => _game.Hud.ChooseYardSlot(yard.Tier,slot));
                actions.AddChild(choose);
            }
        }
    }

    private void RefreshQueue()
    {
        UiKit.Clear(_queue);
        _queueScroll.Visible = false;
        if (!GodotObject.IsInstanceValid(_yard)) return;
        var yard = _yard!;
        _queueScroll.Visible = yard.Queue.Count > 0;
        _queueScroll.CustomMinimumSize = new Vector2(0,Math.Min(3,yard.Queue.Count) * 43);
        for (int i = 0; i < yard.Queue.Count; i++)
        {
            var item = yard.Queue[i];
            var row = UiKit.Row(5); _queue.AddChild(row);
            row.AddChild(new TextureRect { Texture = BlueprintIcons.Get(item.Blueprint),CustomMinimumSize = new Vector2(28,24),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
            var label = UiKit.Label(item.Blueprint.DisplayName,12);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill; label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            row.AddChild(label);
            row.AddChild(UiKit.Label($"×{item.Count}",13,ModuleCatalog.Blue));
            var cancel = UiKit.Button("×",() => _game.Network.CancelProduction(yard,item.OrderId));
            cancel.TooltipText = L.T("Снять один корабль с заказа"); row.AddChild(cancel);
        }
    }

    private float _refreshTime;
    public override void _Process(double delta)
    {
        if (!Visible || !GodotObject.IsInstanceValid(_yard)) return;
        _refreshTime -= GameManager.RealDelta(delta);
        if (_refreshTime > 0) return;
        _refreshTime = .05f;
        var yard = _yard!;
        var item = yard.Queue.FirstOrDefault();
        var selected = _game.InputController.SelectedYards;
        _stopRepeat.Visible = !yard.IsBase && selected.Any(y => y.RepeatPlan != null);
        foreach (var (button,plan) in _repeatButtons)
        {
            button.Disabled = !yard.ReadyForProduction || _game.Finished;
            button.SetPressedNoSignal(selected.Count > 1 ? selected.Where(y => y.Tier == yard.Tier).All(y => y.Repeats(plan)) : yard.Repeats(plan));
        }
        _status.Text = selected.Count > 1 ? L.F("T{0} · {1} верф. · в очередях {2}",yard.Tier,selected.Count(y => y.Tier == yard.Tier),selected.Sum(y => y.QueuedShips))
            : !yard.ReadyForProduction ? L.F("Строится ещё {0:0} с",yard.ConstructionRemaining)
            : yard.RepeatPlan != null && item == null ? L.F("∞ Ждём сплав · {0}",yard.RepeatPlan.DisplayName)
            : item == null ? L.T("Очередь пуста") : L.F("Очередь · {0} · {1:0} с",yard.QueuedShips,Mathf.Max(0,item.Duration - item.Progress)/yard.ProductionRate)
                + (yard.ProductionRate>1 ? $"  ×{yard.ProductionRate:0.##}" : "");
        _status.TooltipText = yard.RepeatPlan == null ? _status.Text : L.F("Повтор · {0}\n{1}",yard.RepeatPlan.DisplayName,_status.Text);
        _progress.Visible = item != null;
        if (item != null) _progress.Value = item.Progress / item.Duration * 100;
        foreach (var (button,cost) in _buildButtons)
            button.Disabled = !yard.ReadyForProduction || _game.Finished ||
                (selected.Count > 1 ? selected.Where(y => y.Tier == yard.Tier).All(y => y.QueuedShips >= Shipyard.QueueLimit) : yard.QueuedShips >= Shipyard.QueueLimit) ||
                _game.Economy.Resources(_game.LocalTeam) < cost;
    }
}
