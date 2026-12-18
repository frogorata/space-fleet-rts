using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class FleetPanel : VBoxContainer
{
    private GameManager _game = null!;
    private Label _title = null!, _stats = null!;
    private float _clock;
    private TextureRect _thumbnail = null!;
    private readonly System.Collections.Generic.List<Button> _groupButtons = new();
    public void Initialize(GameManager game)
    {
        _game = game; AddThemeConstantOverride("separation",8);
        var row = UiKit.Row(); AddChild(row);
        _thumbnail = new TextureRect { CustomMinimumSize = new Vector2(42,32),ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered }; row.AddChild(_thumbnail);
        _title = UiKit.Label(L.T("ФЛОТ"),18); _title.SizeFlagsHorizontal = SizeFlags.ExpandFill; row.AddChild(_title);
        row.AddChild(UiKit.Button(L.T("Выбрать всех"),game.InputController.SelectAll));
        row.AddChild(game.Settings.Keys.Button(L.T("Фокус"),ShortcutId.Focus,game.InputController.FocusSelected));
        _stats = UiKit.Label("",13,UiKit.Muted); _stats.AutowrapMode = TextServer.AutowrapMode.WordSmart; AddChild(_stats);
        var groups = UiKit.Row(5); AddChild(groups);
        for (int i = 1; i <= 9; i++)
        {
            int number = i;
            var button = UiKit.Button($"{i} · 0",() => { if (Input.IsKeyPressed(Key.Ctrl) || game.InputController.GroupSize(number) == 0) game.InputController.StoreGroup(number,Input.IsKeyPressed(Key.Shift)); else game.InputController.RecallGroup(number,Input.IsKeyPressed(Key.Shift)); });
            button.TooltipText = L.T("Пустая группа — записать выделение. Ctrl+нажатие — перезаписать; Ctrl+Shift — добавить. Дважды — камера."); button.CustomMinimumSize = new Vector2(49,28); groups.AddChild(button); _groupButtons.Add(button);
        }
        var commands = UiKit.Row(6); AddChild(commands);
        commands.AddChild(game.Settings.Keys.Button(L.T("Атака"),ShortcutId.Attack,game.InputController.SetAttackMode,true));
        commands.AddChild(game.Settings.Keys.Button(L.T("Удерживать"),ShortcutId.Hold,game.InputController.Hold));
        commands.AddChild(game.Settings.Keys.Button(L.T("Стоп"),ShortcutId.Stop,game.InputController.Stop));
        commands.AddChild(game.Settings.Keys.Button(L.T("Ремонт"),ShortcutId.Repair,game.InputController.RepairSelected));
        var hint = UiKit.Label(L.T("Shift+ПКМ — маршрут · Ctrl+1…9 — группы"),12,UiKit.Muted); hint.SizeFlagsHorizontal = SizeFlags.ExpandFill; hint.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; hint.HorizontalAlignment = HorizontalAlignment.Right; commands.AddChild(hint);
    }
    public override void _Process(double delta)
    {
        if (_game == null) return; _clock -= GameManager.RealDelta(delta); if (_clock > 0) return; _clock = .1f;
        var selected = _game.InputController.Selected;
        _thumbnail.Visible = selected.Count > 0; if (selected.Count > 0) _thumbnail.Texture = BlueprintIcons.Get(selected[0].Design);
        for (int i = 0; i < _groupButtons.Count; i++) _groupButtons[i].Text = $"{i + 1} · {_game.InputController.GroupSize(i + 1)}";
        _title.Text = selected.Count == 1 ? $"{selected[0].BlueprintName.ToUpper()} / #{selected[0].Serial:00}" : L.F("ВЫБРАНО / {0:00}",selected.Count);
        _stats.Text = selected.Count == 0 ? L.F("Выберите корабль или обведите флот рамкой. Захват точки: {0:0} с в круге.",_game.Level.CaptureSeconds)
            : L.F("{0:0} HP · {1:0} DPS · {2}\nБоезапас {3:0}/{4:0} · Энергия {5:0}/{6:0} · Щит {7:0}/{8:0}",selected.Sum(s => s.Hp),selected.Sum(s => s.Stats.Dps),OrderLabel(selected[0].Order),selected.Sum(s => s.Ammo),selected.Sum(s => s.AmmoCapacity),selected.Sum(s => s.Energy),selected.Sum(s => s.EnergyCapacity),selected.Sum(s => s.Shield),selected.Sum(s => s.ShieldCapacity));
        if (selected.Any(s => !s.HasWeapons && !s.CanBuild)) _stats.Text += L.T(" · ⚠ Есть корабли без оружия");
        if (selected.Count > 0 && selected[0].PendingOrderCount > 0) _stats.Text += L.F(" · Точек в очереди: {0}",selected[0].PendingOrderCount);
    }
    private static string OrderLabel(OrderKind order) => order switch { OrderKind.Attack => L.T("атака цели"),OrderKind.AttackMove => L.T("атака в пути"),OrderKind.Move => L.T("движение"),OrderKind.Hold => L.T("удержание"),OrderKind.Repair => L.T("ремонт у базы"),_ => L.T("ожидание") };
}
