using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Mode = SpaceFleet.SandboxSession.Action;
using Tool = SpaceFleet.SandboxSession.Tool;

namespace SpaceFleet;

internal partial class SandboxPanel : Control
{
    private GameManager _game = null!;
    private SandboxSession _session = null!;
    private Team _side = Team.Enemy;
    private readonly PanelContainer _panel = new() { OffsetTop = 42, OffsetRight = 306 };
    private readonly List<Button> _sides = new();
    private readonly List<Tool> _structures = new();
    private Blueprint[] _designs = Array.Empty<Blueprint>();
    private Button _toggle = null!, _bot = null!, _control = null!, _clear = null!, _kill = null!;
    private Label _balance = null!, _hint = null!;
    private Button _range = null!, _resetDamage = null!, _endRange = null!;
    private OptionButton _ships = null!, _buildings = null!, _difficulty = null!;
    private ulong _confirmUntil;
    private bool _killPending;
    private float _refresh;

    private static Button ButtonIn(Container parent,string text,System.Action action,bool primary=false)
    {
        var button = UiKit.Button(text,action,primary);
        button.AddThemeFontSizeOverride("font_size",14);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        parent.AddChild(button);
        return button;
    }

    private static OptionButton Options(Container parent)
    {
        var choice = new OptionButton { FocusMode = FocusModeEnum.None, FitToLongestItem = false,
            CustomMinimumSize = new Vector2(0,36), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        choice.AddThemeFontSizeOverride("font_size",14);
        parent.AddChild(choice);
        return choice;
    }

    internal void Initialize(GameManager game,SandboxSession session)
    {
        _game = game;
        _session = session;
        MouseFilter = MouseFilterEnum.Ignore;
        _toggle = UiKit.Button("",Toggle);
        _toggle.Name = "SandboxToggle";
        _toggle.Size = new Vector2(306,38);
        AddChild(_toggle);
        AddChild(_panel);
        _panel.Hide();
        _panel.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","dce5f0",10,10));
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _panel.AddChild(scroll);
        var column = UiKit.Column(3);
        column.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(column);
        HBoxContainer Row()
        {
            var row = UiKit.Row(5);
            column.AddChild(row);
            return row;
        }
        void Header(string title)
        {
            column.AddChild(new HSeparator());
            column.AddChild(UiKit.Label(L.T(title),13,UiKit.Muted));
        }
        column.AddChild(UiKit.Label(L.T("Команда для создания"),14));
        var sides = Row();
        for (int i=0;i<game.Rules.PositionCount;i++)
        {
            if (i==4) sides = Row();
            var team = (Team)i;
            var button = ButtonIn(sides,game.Rules.PositionName(i),() =>
            {
                _side = team;
                _session.Cancel();
                _confirmUntil = 0;
                Refresh();
            });
            button.ToggleMode = true;
            button.Name = $"SandboxSide{i}";
            var color = ModuleCatalog.ColorFor(team);
            button.AddThemeColorOverride("font_color",color);
            button.AddThemeColorOverride("font_pressed_color",color);
            button.AddThemeColorOverride("font_hover_pressed_color",color);
            var pressed = new StyleBoxFlat { BgColor = new Color(color,.15f),BorderColor = color };
            pressed.SetBorderWidthAll(2);
            pressed.SetCornerRadiusAll(7);
            button.AddThemeStyleboxOverride("pressed",pressed);
            button.AddThemeStyleboxOverride("hover_pressed",pressed);
            _sides.Add(button);
        }
        var money = Row();
        _balance = UiKit.Label("",14);
        _balance.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        money.AddChild(_balance);
        ButtonIn(money,"+1 000",() => { game.Economy.Refund(_side,1000); Refresh(); }).Name = "SandboxGrant";
        _control = ButtonIn(column,L.T("Взять управление"),() => { session.Control(_side); Refresh(); });
        _control.Name = "SandboxControl";
        Header("Корабли");
        _ships = Options(column);
        _ships.Name = "SandboxDesign";
        _ships.ItemSelected += _ => session.Cancel();
        var shipRow = Row();
        var count = Options(shipRow);
        count.Name = "SandboxCount";
        int[] counts = { 1,3,5,10,20 };
        foreach (int quantity in counts) count.AddItem($"×{quantity}");
        count.ItemSelected += _ => session.Cancel();
        ButtonIn(shipRow,L.T("Разместить флот"),() =>
            Begin(new Tool(Mode.Ship,_side,_designs[_ships.Selected],counts[count.Selected])),true).Name = "SandboxSpawn";
        Header("Постройки");
        _buildings = Options(column);
        _buildings.Name = "SandboxBuilding";
        _buildings.ItemSelected += _ => session.Cancel();
        void Add(string name,Tool tool)
        {
            _buildings.AddItem(name);
            _structures.Add(tool);
        }
        foreach (int tier in new[] {1,2}) Add(L.F("Штаб T{0}",tier),new Tool(Mode.Headquarters,_side,Tier:tier));
        foreach (var kind in Enum.GetValues<InstallationKind>())
        {
            Add(L.T(StrategicEconomy.NameOf(kind)),new Tool(Mode.Building,_side,Kind:kind));
            foreach (var option in InstallationUpgrades.For(kind))
                Add(L.T(option.Name),new Tool(Mode.Building,_side,Kind:kind,Upgrade:option.Id));
        }
        ButtonIn(column,L.T("Разместить постройку"),() =>
            Begin(_structures[_buildings.Selected] with { Side = _side }),true).Name = "SandboxPlace";
        Header("Управление ИИ");
        var ai = Row();
        _difficulty = Options(ai);
        foreach (var key in new[] { "Лёгкий","Нормальный","Сложный","Невозможный" }) _difficulty.AddItem(L.T(key));
        _difficulty.Select(1);
        _difficulty.ItemSelected += _ => session.Cancel();
        _bot = ButtonIn(ai,"",ToggleBot);
        _bot.Name = "SandboxBot";
        var range = Row();
        _range = ButtonIn(range,L.T("Испытание оружия"),()=>Begin(new Tool(Mode.Target,Team.Neutral)));
        _range.Name = "SandboxRange";
        _resetDamage = ButtonIn(range,L.T("Сброс DPS"),()=>session.Target?.Meter?.Reset());
        _resetDamage.Name = "SandboxResetDps";
        _endRange = ButtonIn(range,L.T("Убрать"),()=>{ session.CloseRange(); Refresh(); });
        _endRange.Name = "SandboxEndRange";
        _resetDamage.Hide();
        _endRange.Hide();
        _range.ClipText = true;
        foreach (var button in new[] { _range,_resetDamage,_endRange })
            button.AddThemeFontSizeOverride("font_size",13);
        column.AddChild(new HSeparator());
        var tools = Row();
        ButtonIn(tools,L.T("Ластик"),() => Begin(new Tool(Mode.Erase,_side))).Name = "SandboxErase";
        ButtonIn(tools,L.T("Статистика"),game.Hud.ShowSandboxStats).Name = "SandboxStats";
        var reset = Row();
        _kill = ButtonIn(reset,"",()=>Clear(true));
        _kill.Name = "SandboxKill";
        _kill.AddThemeColorOverride("font_color",ModuleCatalog.Red);
        _clear = ButtonIn(reset,"",()=>Clear(false));
        _clear.Name = "SandboxClear";
        _clear.AddThemeColorOverride("font_color",ModuleCatalog.Red);
        _hint = UiKit.Label("",13,UiKit.Muted);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_hint);
        _game.Library.LibraryChanged += RefreshDesigns;
        RefreshDesigns();
        Refresh();
    }

    private void RefreshDesigns()
    {
        int selected = _ships.Selected;
        _designs = Enumerable.Range(1,3).SelectMany(_game.Library.DesignsForTier).ToArray();
        _ships.Clear();
        foreach (var design in _designs) _ships.AddIconItem(BlueprintIcons.Get(design),$"T{design.Tier} · {design.DisplayName}");
        _ships.Select(Math.Clamp(selected,0,_designs.Length-1));
    }

    internal void Fit(Vector2 size)
    {
        _panel.Size = new Vector2(306,Mathf.Clamp(size.Y-185,130,734));
    }
    internal void Toggle()
    {
        _panel.Visible = !_panel.Visible;
        _confirmUntil = 0;
        _session.Cancel();
        Refresh();
    }
    internal bool Dismiss()
    {
        if (_session.Active != null) { _session.Cancel(); Refresh(); return true; }
        if (!_panel.Visible) return false;
        Toggle();
        return true;
    }

    private void Begin(Tool tool)
    {
        _confirmUntil = 0;
        if (tool.Mode == Mode.Headquarters && _game.World.Bases[(int)_side].Alive)
        {
            _session.Cancel();
            _game.Hud.Notify(L.T("У этой команды уже есть штаб."));
            return;
        }
        _session.Begin(tool);
        Refresh();
        _game.Hud.Notify(_hint.Text);
    }

    private void ToggleBot()
    {
        _session.Cancel();
        _confirmUntil = 0;
        if (_game.Network.BotDifficulty(_side)>=0) _session.SetBot(_side,-1);
        else if (!_game.World.Bases[(int)_side].Alive)
            Begin(new Tool(Mode.Bot,_side,Difficulty:_difficulty.Selected));
        else
        {
            if (_game.LocalTeam == _side) _game.InputController.ResetSandboxSelection();
            _session.SetBot(_side,_difficulty.Selected);
        }
        Refresh();
    }

    private void Clear(bool kill)
    {
        _session.Cancel();
        if (_confirmUntil > Time.GetTicksMsec() && kill==_killPending)
        {
            if (kill) _session.KillAll();
            else _session.ClearMap();
            _confirmUntil = 0;
        }
        else
        {
            _killPending = kill;
            _confirmUntil = Time.GetTicksMsec()+4500;
        }
        Refresh();
        if (_confirmUntil!=0) _game.Hud.Notify(_hint.Text,4.5f);
        else _game.Hud.Notify(L.T(kill ? "Флоты и постройки уничтожены. Руины сохранены." : "Карта очищена."));
    }

    public override void _Process(double delta)
    {
        _refresh -= (float)delta;
        if (_refresh<=0) { _refresh = .12f; Refresh(); }
    }

    private void Refresh()
    {
        var rules = _game.Rules;
        string side = rules.PositionName((int)_game.LocalTeam);
        string pilot = _game.Network.BotDifficulty(_game.LocalTeam)>=0 ? $" · {L.T("ИИ")}" : "";
        _toggle.Text = $"{L.T("Песочница")} [F2]  ·  {side}{pilot}  {(_panel.Visible ? "−" : "+")}";
        if (!_panel.Visible) return;
        for (int i=0;i<_sides.Count;i++) _sides[i].SetPressedNoSignal(i==(int)_side);
        int difficulty = _game.Network.BotDifficulty(_side);
        bool hasBase = _game.World.Bases[(int)_side].Alive;
        _balance.Text = $"{rules.PositionName((int)_side)} · {_game.Economy.Resources(_side):N0} {L.T(StrategicEconomy.ResourceUnit)}";
        _control.Disabled = _side==_game.LocalTeam;
        _control.Text = _control.Disabled ? L.T(difficulty>=0 ? "Игрок и ИИ" : "Под управлением игрока") : L.T("Взять управление");
        _bot.Text = L.T(difficulty>=0 ? "Отключить ИИ" : hasBase ? "Включить ИИ" : "Создать ИИ");
        _difficulty.Disabled = difficulty>=0;
        bool testing = _session.Target != null;
        _range.Text = L.T(testing ? "Перенести" : "Испытание оружия");
        _resetDamage.Visible = _endRange.Visible = testing;
        if (difficulty>=0) _difficulty.Select(difficulty);
        bool confirm = _confirmUntil>Time.GetTicksMsec();
        _kill.Text = L.T(confirm && _killPending ? "Подтвердить" : "Уничтожить всех");
        _clear.Text = L.T(confirm && !_killPending ? "Подтвердить" : "Очистить карту");
        _hint.Text = L.T(confirm ? (_killPending ? "Уничтожить все корабли, штабы и постройки? Обломки и запасы останутся." :
            "Удалить все штабы, флот, постройки и обломки? ИИ отключится, запасы сбросятся.") :
            _session.Active?.Mode switch
            {
                Mode.Target => "ЛКМ — поставить неразрушимую мишень. ПКМ — отмена.",
                Mode.Bot => "Укажите место для штаба ИИ. Сборщик появится рядом.",
                Mode.Erase => "ЛКМ удаляет объект любой команды. Shift — повтор, ПКМ — отмена.",
                Mode.Ship => "Протяните ЛКМ для выбора направления. Shift — повтор, ПКМ — отмена.",
                Mode.Building or Mode.Headquarters => "ЛКМ — разместить бесплатно. Shift — повтор, ПКМ — отмена.",
                _ when testing => "DPS — урон всех команд за последние 5 игровых секунд, делённый на 5.",
                _ => "ЛКМ по кораблю переключает команду. ИИ продолжает играть до ручного отключения."
            });
    }
}
