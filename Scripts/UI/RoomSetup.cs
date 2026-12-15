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
        AddChild(UiKit.Label(online ? "Онлайн-комната" : sandbox ? "Песочница" : "Сражение",28));
        AddMaps();

        var row = UiKit.Row(14);
        AddChild(row);
        var left = UiKit.Column(8);
        row.AddChild(left);
        _preview = new LevelPreview { CustomMinimumSize = new Vector2(335,232),MouseFilter = MouseFilterEnum.Ignore };
        left.AddChild(_preview);
        if (!sandbox)
        {
            var options = UiKit.Row(8);
            left.AddChild(options);
            _mode = Choice(new[] { "Захват точек","Истощение" },(int)_rules.Mode - 1,index => ChangeMatch(_rules.Map,(MatchMode)(index + 1),_rules.Fog));
            _mode.Name = "MatchMode";
            _mode.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            options.AddChild(_mode);
            _fog = new CheckButton { Text = "Туман войны",ButtonPressed = _rules.Fog };
            _fog.Toggled += enabled => ChangeMatch(_rules.Map,_rules.Mode,enabled);
            options.AddChild(_fog);
        }
        var right = UiKit.Column(6);
        right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(right);
        var title = UiKit.Row(8);
        right.AddChild(title);
        var players = UiKit.Label("Игроки и боты",17);
        players.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.AddChild(players);
        _add = UiKit.Button("+ Добавить место",AddSeat);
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
        footer.AddChild(UiKit.Button("Назад",() =>
        {
            if (_online) { game.Network.Close(); menus.ShowMultiplayer(); }
            else menus.ShowPlayModes();
        }));
        if (online)
        {
            _copy = UiKit.Button("Копировать код",() =>
            {
                var network = game.Network;
                string invitation = network.LocalRoom
                    ? MatchNetwork.Invitation(network.InternetEndpoint.Length > 0 ? network.InternetEndpoint : network.LanEndpoint,network.RoomCode)
                    : network.RoomCode;
                DisplayServer.ClipboardSet(invitation);
                _copy!.Text = network.LocalRoom ? "Приглашение скопировано" : "Код скопирован";
            });
            footer.AddChild(_copy);
            if (game.Network.LocalRoom && game.Network.LanEndpoint.Length == 0)
            {
                var shortCode = UiKit.Button("Только код",() => DisplayServer.ClipboardSet(game.Network.RoomCode));
                shortCode.TooltipText = "Для друзей, которые уже подключались через этот туннель.";
                footer.AddChild(shortCode);
            }
            else if (game.Network.LocalRoom)
            {
                _copyLan = UiKit.Button("Копировать для LAN",() =>
                    DisplayServer.ClipboardSet(MatchNetwork.Invitation(game.Network.LanEndpoint,game.Network.RoomCode)));
                footer.AddChild(_copyLan);
            }
            _rotate = UiKit.Button("Пересоздать код",game.Network.RegenerateCode);
            _rotate.TooltipText = "Предыдущий код перестанет действовать. Подключённые игроки останутся.";
            footer.AddChild(_rotate);
            _launch = UiKit.Button("Начать матч",game.Network.RequestLaunch,true);
            footer.AddChild(_launch);
        }
        else
        {
            _launch = UiKit.Button("Играть",() => game.StartMatch(_rules),true);
            footer.AddChild(_launch);
        }
        RefreshRows();
    }

    private void AddMaps()
    {
        var cards = UiKit.Row(8);
        AddChild(cards);
        _maps = new Button[LevelCatalog.Count];
        for (int i = 0; i < _maps.Length; i++)
        {
            int map = i + 1;
            var level = LevelCatalog.Get(map).StrategicCopy();
            var card = UiKit.Column(2);
            card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            cards.AddChild(card);
            var button = UiKit.Button(level.Title,() => ChangeMatch(map,_rules.Mode,_rules.Fog));
            button.ToggleMode = true;
            button.SetPressedNoSignal(map == _rules.Map);
            _maps[i] = button;
            var mapPreview = new LevelPreview { Level = level,Thumbnail = true,CustomMinimumSize = new Vector2(0,67) };
            mapPreview.MouseDefaultCursorShape = CursorShape.PointingHand;
            mapPreview.GuiInput += input =>
            {
                if (!button.Disabled && input is InputEventMouseButton { Pressed: true,ButtonIndex: MouseButton.Left })
                    button.EmitSignal(BaseButton.SignalName.Pressed);
            };
            card.AddChild(mapPreview);
            card.AddChild(button);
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
        _preview.QueueRedraw();
        bool editable = !_online || network.OwnsRoom;
        for (int i = 0; i < _maps.Length; i++)
        {
            _maps[i].Disabled = !editable;
            _maps[i].SetPressedNoSignal(i + 1 == _rules.Map);
        }
        if (_mode != null) { _mode.Disabled = !editable; _mode.Select((int)_rules.Mode - 1); }
        if (_fog != null) { _fog.Disabled = !editable; _fog.SetPressedNoSignal(_rules.Fog); }
        _add.Disabled = _sandbox || positions.Length >= MatchRules.MaxPositions;
        _add.Visible = editable && !_sandbox;
        _launch.Disabled = _online ? !network.CanLaunchOnline : !_sandbox && !_rules.ValidLobby(false);
        _launch.Visible = editable;
        if (_copy != null)
        {
            _copy.Disabled = !network.LobbyReady;
            _copy.Text = !network.LocalRoom ? "Копировать код" : network.InternetEndpoint.Length > 0
                ? "Копировать для интернета" : "Только для LAN";
        }
        if (_copyLan != null) _copyLan.Visible = network.InternetEndpoint.Length > 0;
        if (_reachability != null) _reachability.Text = network.Reachability;
        if (_rotate != null) _rotate.Visible = editable;
        string objective = _rules.Mining ? "Стройте шахты на руде и уничтожьте базы противника."
            : $"Удерживайте точки до {MatchRules.TargetScore} очков. Шахты доступны в «Истощении».";
        _status.Text = _online ? network.Status : _sandbox ? "Стройте флот и проверяйте чертежи без противников и условия победы."
            : !_rules.ValidLobby(false) ? "Нужно минимум две команды, до пяти мест в каждой." : objective;
        if (_online && !network.LobbyReady) return;
        if (_online)
        {
            int occupied = network.Occupants.Count(p => p != 0);
            int expected = positions.Count(p => !p.Bot);
            _status.Text = $"Код {network.RoomCode}  ·  Игроки {occupied}/{expected}  ·  {objective}";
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
            var team = Choice(Enumerable.Range(0,MatchRules.MaxGroups).Select(n => $"Команда {(char)('A' + n)}").ToArray(),slot.Group,value => Edit(index,slot with { Group = value }));
            team.CustomMinimumSize = new Vector2(116,0); team.Disabled = !editable || _sandbox; row.AddChild(team);
            string[] kinds = { mine ? "Вы" : peer != 0 ? $"Игрок {i + 1}" : "Открыто для игрока","ИИ" };
            var kind = Choice(kinds,slot.Bot ? 1 : 0,value => Edit(index,slot with { Difficulty = value == 0 ? -1 : 1 }));
            kind.CustomMinimumSize = new Vector2(145,0); kind.Disabled = !editable || peer != 0 || !_online; row.AddChild(kind);
            var difficulty = Choice(DifficultyNames,Math.Max(0,slot.Difficulty),value => Edit(index,slot with { Difficulty = value }));
            difficulty.CustomMinimumSize = new Vector2(112,0);
            difficulty.Disabled = !editable; difficulty.Visible = slot.Bot;
            var difficultyField = new MarginContainer { CustomMinimumSize = new Vector2(112,0) };
            difficultyField.AddChild(difficulty); row.AddChild(difficultyField);
            if (!mine)
            {
                var select = UiKit.Button("Занять",() => TakeSeat(index));
                select.Disabled = peer != 0 || (_online && slot.Bot && !editable);
                row.AddChild(select);
            }
            if (editable && !_sandbox)
            {
                var remove = UiKit.Button("×",() => RemoveSeat(index));
                remove.Disabled = peer != 0 || positions.Length <= 2;
                remove.TooltipText = "Удалить место";
                row.AddChild(remove);
            }
        }
    }

    private void Edit(int index,MatchSlot slot)
    {
        var positions = _rules.Positions!.ToArray();
        if (positions.Where((_,i) => i != index).Count(p => p.Group == slot.Group) >= 5)
        { RefreshRows(); _status.Text = "В команде может быть до пяти мест."; return; }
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
        if (_online)
        {
            if ((_rules with { Positions = positions }).ValidLobby(true)) _game.Network.EditRoom(positions,removed);
            else { RefreshRows(); _status.Text = "В комнате должны остаться хотя бы две команды."; }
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
