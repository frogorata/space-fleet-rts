using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class RoomSetup : VBoxContainer
{
    private static readonly string[] DifficultyNames = { "Лёгкий", "Нормальный", "Сложный", "Невозможный" };
    private GameManager _game = null!;
    private GameMenus _menus = null!;
    private MatchRules _rules = new(Mode: MatchMode.Attrition,Seats: MatchSeats.Custom,Positions: new[] { new MatchSlot(0,-1),new MatchSlot(1,1) });
    private bool _online;
    private bool _sandbox;
    private int _revision = -1;
    private int _ownSeat;
    private VBoxContainer _table = null!;
    private LevelPreview _preview = null!;
    private Label _description = null!;
    private Label _status = null!;
    private Button _launch = null!, _add = null!;
    private Button? _copy, _rotate;
    private Button? _copyLan;
    private Label? _reachability;
    private OptionButton? _mode;
    private CheckButton? _fog;
    private Button[] _maps = Array.Empty<Button>();

    public void Initialize(GameManager game,GameMenus menus,int map,bool online,bool sandbox = false)
    {
        _game = game; _menus = menus; _online = online; _sandbox = sandbox;
        _rules = sandbox ? _rules with { Map = map, Mode = MatchMode.Sandbox,Fog = false, Positions = new[] { new MatchSlot(0,-1) } }
            : _rules with { Map = map };
        if (online) _rules = game.Network.LobbyRules;
        AddThemeConstantOverride("separation",10);
        AddChild(UiKit.Label(online ? L.T("Онлайн-комната") : sandbox ? L.T("Песочница") : L.T("Сражение"),28));
        AddMaps();

        var row = UiKit.Row(14);
        AddChild(row);
        var left = UiKit.Column(8);
        row.AddChild(left);
        _preview = new LevelPreview { CustomMinimumSize = new Vector2(335,232),MouseFilter = MouseFilterEnum.Ignore };
        left.AddChild(_preview);
        _description = UiKit.Label("",13,UiKit.Muted);
        _description.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        left.AddChild(_description);
        if (!sandbox)
        {
            var options = UiKit.Row(8);
            left.AddChild(options);
            _mode = Choice(new[] { L.T("Захват точек"),L.T("Истощение") },(int)_rules.Mode - 1,index => ChangeMatch(_rules.Map,(MatchMode)(index + 1),_rules.Fog));
            _mode.Name = "MatchMode";
            _mode.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            options.AddChild(_mode);
            _fog = new CheckButton { Text = L.T("Туман войны"),ButtonPressed = _rules.Fog };
            _fog.Toggled += enabled => ChangeMatch(_rules.Map,_rules.Mode,enabled);
            options.AddChild(_fog);
        }
        var right = UiKit.Column(6);
        right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(right);
        var title = UiKit.Row(8);
        right.AddChild(title);
        var players = UiKit.Label(L.T("Игроки и боты"),17);
        players.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.AddChild(players);
        _add = UiKit.Button(L.T(sandbox ? "+ Добавить ИИ" : "+ Добавить место"),AddSeat);
        _add.Name = "AddSeat";
        title.AddChild(_add);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0,254),HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        right.AddChild(scroll);
        _table = UiKit.Column(5);
        _table.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(_table);
        _status = UiKit.Label("",14,UiKit.Muted);
        AddChild(_status);
        if (online && game.Network.LocalRoom)
        {
            _reachability = UiKit.Label("",14,UiKit.Muted);
            _reachability.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            AddChild(_reachability);
        }
        var footer = UiKit.Row(7);
        AddChild(footer);
        footer.AddChild(UiKit.Button(L.T("Назад"),() =>
        {
            if (_online) { game.Network.Close(); menus.ShowMultiplayer(); }
            else menus.ShowPlayModes();
        }));
        if (online)
        {
            _copy = UiKit.Button(L.T("Копировать код"),() =>
            {
                var network = game.Network;
                string invitation = network.LocalRoom
                    ? MatchNetwork.Invitation(network.InternetEndpoint.Length > 0 ? network.InternetEndpoint : network.LanEndpoint,network.RoomCode)
                    : network.RoomCode;
                DisplayServer.ClipboardSet(invitation);
                _copy!.Text = network.LocalRoom ? L.T("Приглашение скопировано") : L.T("Код скопирован");
            });
            footer.AddChild(_copy);
            if (game.Network.LocalRoom && game.Network.LanEndpoint.Length == 0)
            {
                var shortCode = UiKit.Button(L.T("Только код"),() => DisplayServer.ClipboardSet(game.Network.RoomCode));
                shortCode.TooltipText = L.T("Для друзей, которые уже подключались через этот туннель.");
                footer.AddChild(shortCode);
            }
            else if (game.Network.LocalRoom)
            {
                _copyLan = UiKit.Button(L.T("Копировать для LAN"),() =>
                    DisplayServer.ClipboardSet(MatchNetwork.Invitation(game.Network.LanEndpoint,game.Network.RoomCode)));
                footer.AddChild(_copyLan);
            }
            _rotate = UiKit.Button(L.T("Пересоздать код"),game.Network.RegenerateCode);
            _rotate.TooltipText = L.T("Предыдущий код перестанет действовать. Подключённые игроки останутся.");
            footer.AddChild(_rotate);
            _launch = UiKit.Button(L.T("Начать матч"),game.Network.RequestLaunch,true);
            footer.AddChild(_launch);
        }
        else
        {
            _launch = UiKit.Button(L.T("Играть"),() => game.StartMatch(_rules),true);
            footer.AddChild(_launch);
        }
        RefreshRows();
    }

    private void AddMaps()
    {
        var cards = new GridContainer { Columns = 3 };
        cards.AddThemeConstantOverride("h_separation",8);
        cards.AddThemeConstantOverride("v_separation",6);
        AddChild(cards);
        _maps = new Button[LevelCatalog.Count];
        for (int i = 0; i < _maps.Length; i++)
        {
            int map = i + 1;
            var level = LevelCatalog.Get(map).StrategicCopy();
            var button = UiKit.Button("",() => ChangeMatch(map,_rules.Mode,_rules.Fog));
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(296,66);
            button.TooltipText = L.T(level.Description);
            cards.AddChild(button);
            button.ToggleMode = true;
            button.SetPressedNoSignal(map == _rules.Map);
            _maps[i] = button;
            button.AddChild(new LevelPreview
            {
                Level = level,Rules = new MatchRules(map,_rules.Mode),Thumbnail = true,
                Position = new Vector2(6,5),Size = new Vector2(104,56),MouseFilter = MouseFilterEnum.Ignore
            });
            var name = UiKit.Label(L.T(level.Title),15);
            name.Position = new Vector2(119,10);
            button.AddChild(name);
            var details = UiKit.Label($"{level.MapSize.X:0} × {level.MapSize.Y:0}   ·   " + L.F("{0} узл.",level.PointCount),12,UiKit.Muted);
            details.Position = new Vector2(119,36);
            button.AddChild(details);
        }
    }

    private void ChangeMatch(int map,MatchMode mode,bool fog)
    {
        _menus.SetSelectedMap(map);
        if (_online) _game.Network.EditLobbyMap(map,mode,fog);
        else { _rules = _rules with { Map = map,Mode = mode,Fog = fog }; RefreshRows(); }
    }

    private static OptionButton Choice(string[] items,int selected,Action<int> change)
    {
        var button = new OptionButton { FocusMode = FocusModeEnum.None,FitToLongestItem = false };
        foreach (var item in items) button.AddItem(item);
        button.Select(selected);
        button.ItemSelected += value => change((int)value);
        return button;
    }

    private void RefreshRows()
    {
        UiKit.Clear(_table);
        var network = _game.Network;
        if (_online && network.LobbyReady) _rules = network.LobbyRules;
        var positions = _rules.Positions!;
        _preview.Level = LevelCatalog.Get(_rules.Map).StrategicCopy();
        _preview.Rules = _rules;
        _description.Text = L.T(_preview.Level.Description);
        if (_sandbox && _rules.Map >= 6) _description.Text += " " + L.T("В песочнице охрана отключена.");
        _preview.QueueRedraw();
        bool editable = !_online || network.OwnsRoom;
        for (int i = 0; i < _maps.Length; i++)
        {
            _maps[i].Disabled = !editable;
            _maps[i].SetPressedNoSignal(i + 1 == _rules.Map);
        }
        if (_mode != null) { _mode.Disabled = !editable; _mode.Select((int)_rules.Mode - 1); }
        if (_fog != null) { _fog.Disabled = !editable; _fog.SetPressedNoSignal(_rules.Fog); }
        _add.Disabled = positions.Length >= (_sandbox ? SandboxSession.Teams : MatchRules.MaxPositions);
        _add.Visible = editable;
        _launch.Disabled = _online ? !network.CanLaunchOnline : !_sandbox && !_rules.ValidLobby(false);
        _launch.Visible = editable;
        if (_copy != null)
        {
            _copy.Disabled = !network.LobbyReady;
            _copy.Text = !network.LocalRoom ? L.T("Копировать код") : network.InternetEndpoint.Length > 0
                ? L.T("Копировать для интернета") : L.T("Только для LAN");
        }
        if (_copyLan != null) _copyLan.Visible = network.InternetEndpoint.Length > 0;
        if (_reachability != null) _reachability.Text = network.Reachability;
        if (_rotate != null) _rotate.Visible = editable;
        string objective = _rules.Mining ? L.T("Стройте шахты на руде и уничтожьте базы противника.")
            : L.F("Удерживайте точки до {0} очков. Шахты доступны в «Истощении».",MatchRules.TargetScore);
        _status.Text = _online ? network.Status : _sandbox ? L.T("Обычная экономика, без условия победы. В матче нажмите F2, чтобы добавить корабли, постройки и ИИ.")
            : !_rules.ValidLobby(false) ? L.T("Нужно минимум две команды, до пяти мест в каждой.") : objective;
        if (_online && !network.LobbyReady) return;
        if (_online)
        {
            int occupied = network.Occupants.Count(p => p != 0);
            int expected = positions.Count(p => !p.Bot);
            _status.Text = L.F("Код {0}  ·  Игроки {1}/{2}  ·  {3}",network.RoomCode,occupied,expected,objective);
        }
        for (int i = 0; i < positions.Length; i++)
        {
            int index = i;
            var slot = positions[i];
            int peer = _online ? network.Occupants[i] : i == _ownSeat ? 1 : 0;
            bool mine = peer != 0 && (!_online || peer == network.SelfPeer);
            var row = UiKit.Row(6); _table.AddChild(row);
            var identifier = UiKit.Label(_rules.PositionName(i),16,ModuleCatalog.ColorFor((Team)slot.Group));
            identifier.CustomMinimumSize = new Vector2(38,0); row.AddChild(identifier);
            var team = Choice(Enumerable.Range(0,_sandbox ? SandboxSession.Teams : MatchRules.MaxGroups).Select(n => L.F("Команда {0}",(char)('A' + n))).ToArray(),slot.Group,value => Edit(index,slot with { Group = value }));
            team.CustomMinimumSize = new Vector2(116,0); team.Disabled = !editable || _sandbox; row.AddChild(team);
            string[] kinds = { mine ? L.T("Вы") : peer != 0 ? L.F("Игрок {0}",i + 1) : L.T("Открыто для игрока"),L.T("ИИ") };
            var kind = Choice(kinds,slot.Bot ? 1 : 0,value => Edit(index,slot with { Difficulty = value == 0 ? -1 : 1 }));
            kind.CustomMinimumSize = new Vector2(145,0); kind.Disabled = !editable || peer != 0 || !_online; row.AddChild(kind);
            var difficulty = Choice(DifficultyNames.Select(L.T).ToArray(),Math.Max(0,slot.Difficulty),value => Edit(index,slot with { Difficulty = value }));
            difficulty.CustomMinimumSize = new Vector2(112,0);
            difficulty.Disabled = !editable; difficulty.Visible = slot.Bot;
            var difficultyField = new MarginContainer { CustomMinimumSize = new Vector2(112,0) };
            difficultyField.AddChild(difficulty); row.AddChild(difficultyField);
            if (!mine && !_sandbox)
            {
                var select = UiKit.Button(L.T("Занять"),() => TakeSeat(index));
                select.Disabled = peer != 0 || (_online && slot.Bot && !editable);
                row.AddChild(select);
            }
            if (editable && (!_sandbox || slot.Bot))
            {
                var remove = UiKit.Button("×",() => RemoveSeat(index));
                remove.Disabled = peer != 0 || (!_sandbox && positions.Length <= 2);
                remove.TooltipText = L.T("Удалить место");
                row.AddChild(remove);
            }
        }
    }

    private void Edit(int index,MatchSlot slot)
    {
        var positions = _rules.Positions!.ToArray();
        if (positions.Where((_,i) => i != index).Count(p => p.Group == slot.Group) >= 5)
        { RefreshRows(); _status.Text = L.T("В команде может быть до пяти мест."); return; }
        positions[index] = slot;
        Commit(positions);
    }

    private void TakeSeat(int index)
    {
        if (_online) { _game.Network.SelectSeat(index); return; }
        var positions = _rules.Positions!.ToArray();
        var next = positions[index];
        positions[_ownSeat] = positions[_ownSeat] with { Difficulty = next.Difficulty };
        positions[index] = next with { Difficulty = -1 };
        _ownSeat = index;
        Commit(positions);
    }

    private void AddSeat()
    {
        var positions = _rules.Positions!;
        if (_sandbox)
        {
            if (positions.Length<SandboxSession.Teams) Commit(positions.Append(new MatchSlot(positions.Length,1)).ToArray());
            return;
        }
        int group = Enumerable.Range(0,MatchRules.MaxGroups).FirstOrDefault(n => positions.All(p => p.Group != n),-1);
        if (group < 0) group = positions.GroupBy(p => p.Group).MinBy(g => g.Count())!.Key;
        Commit(positions.Append(new MatchSlot(group,1)).ToArray());
    }

    private void RemoveSeat(int index)
    {
        if (!_online && index < _ownSeat) _ownSeat--;
        Commit(_rules.Positions!.Where((_,i) => i != index).ToArray(),index);
    }

    private void Commit(MatchSlot[] positions,int removed = -1)
    {
        if (_sandbox) positions = positions.Select((p,i)=>p with { Group=i }).ToArray();
        if (_online)
        {
            if ((_rules with { Positions = positions }).ValidLobby(true)) _game.Network.EditRoom(positions,removed);
            else { RefreshRows(); _status.Text = L.T("В комнате должны остаться хотя бы две команды."); }
        }
        else { _rules = _rules with { Positions = positions }; RefreshRows(); }
    }

    public override void _Process(double delta)
    {
        if (!_online) return;
        if (_revision != _game.Network.LobbyRevision) { _revision = _game.Network.LobbyRevision; RefreshRows(); }
        if (!_game.Network.LobbyReady) _status.Text = _game.Network.Status;
    }
}
