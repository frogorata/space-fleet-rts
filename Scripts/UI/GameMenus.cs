using Godot;
using System.Linq;

namespace SpaceFleet;

/// <summary>Full-screen front-end screens and a small pause card that leaves the battlefield interactive.</summary>
public partial class GameMenus : CanvasLayer
{
    private GameManager _game = null!;
    private Control _root = null!, _full = null!;
    private Control _pause = null!;
    private ColorRect? _reconnect;
    private Label _reconnectStatus = null!;
    private int _lastSeconds = -1;
    public string CurrentScreen { get; private set; } = "Game";
    public bool PauseMenuVisible => _pause.Visible;
    private bool _settingsFromMain;
    private int _selectedLevel;
    public void Initialize(GameManager game)
    {
        _game = game; _selectedLevel = game.Level.Id; Layer = 40;
        _root = new Control { Theme = UiKit.MakeTheme(),MouseFilter = Control.MouseFilterEnum.Ignore }; AddChild(_root); UiKit.Fill(_root);
        _full = new Control(); _root.AddChild(_full); UiKit.Fill(_full); _full.Hide();
        _pause = new ColorRect { Color = new Color("07122248") }; _root.AddChild(_pause); UiKit.Fill(_pause);
        var card = new PanelContainer { OffsetLeft = 24,OffsetTop = 100,OffsetRight = 350 };
        _pause.AddChild(card);
        card.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","b5cdec",14,20));
        var column = UiKit.Column(10); card.AddChild(column);
        column.AddChild(UiKit.Label(L.T("Меню матча"),27));
        column.AddChild(UiKit.Label(game.Network.InMatch ? L.T("Меню не останавливает сетевой матч") : L.T("Игра приостановлена"),13,UiKit.Muted));
        column.AddChild(UiKit.Button(L.T("Вернуться к игре") + " [Esc]",CloseToMatch,true));
        column.AddChild(UiKit.Button(L.T("Настройки"),ShowSettings));
        if (!game.Network.InMatch) column.AddChild(UiKit.Button(L.T("Перезапустить уровень"),game.Restart));
        column.AddChild(UiKit.Button(L.T("Главное меню"),game.ReturnToMainMenu));
        _pause.Hide();
    }
    private VBoxContainer FullPanel(Vector2 size)
    {
        UiKit.Clear(_full); _full.Show(); _pause.Hide();
        var backdrop = new MenuBackdrop(); _full.AddChild(backdrop); UiKit.Fill(backdrop);
        var center = new CenterContainer(); _full.AddChild(center); UiKit.Fill(center);
        var panel = new PanelContainer { CustomMinimumSize = size }; panel.AddThemeStyleboxOverride("panel",UiKit.Box("ffffffed","d6e3f3",20,30)); center.AddChild(panel);
        var column = UiKit.Column(18); panel.AddChild(column); return column;
    }
    private Control Front(string active)
    {
        UiKit.Clear(_full); _full.Show(); _pause.Hide();
        var backdrop = new MenuBackdrop(); _full.AddChild(backdrop); UiKit.Fill(backdrop);
        var left = UiKit.Column(10);
        left.Name="MainNavigation";
        _full.AddChild(left);
        left.AnchorLeft=left.AnchorRight=.055f;
        left.AnchorTop=left.AnchorBottom=.5f;
        left.OffsetTop=-259; left.OffsetBottom=259;
        left.OffsetRight=334;
        left.AddChild(MenuBackdrop.Logo());
        void Navigate(System.Action action)
        {
            if (CurrentScreen=="Settings")
            {
                _game.Settings.Save();
                if (_game.Settings.Language!=L.Language) { _game.ReturnToMainMenu(); return; }
            }
            action();
        }
        void Item(string text,string page,System.Action action)
        {
            var button=MenuBackdrop.Choice(text,()=>Navigate(action),active==page);
            button.Name="Nav"+page;
            left.AddChild(button);
        }
        Item(L.T("Играть"),"Play",()=>{ if (CurrentScreen=="PlayModes") ShowMain(); else ShowPlayModes(); });
        Item(L.T("Конструктор"),"Designer",()=>{ _full.Hide(); CurrentScreen="Hangar"; _game.Hud.OpenHangar(); });
        Item(L.T("История матчей"),"History",ShowHistory);
        Item(L.T("Настройки"),"Settings",ShowSettings);
        Item(L.T("Выход"),"Exit",()=>_game.QuitGame());
        return left;
    }
    private VBoxContainer FrontPanel(string active,float width,float height)
    {
        Front(active);
        var area=new CenterContainer();
        _full.AddChild(area);
        UiKit.Fill(area);
        area.AnchorLeft=.055f;
        area.OffsetLeft=358;
        area.OffsetRight=-25;
        var panel=new PanelContainer { CustomMinimumSize=new Vector2(width,height) };
        panel.AddThemeStyleboxOverride("panel",UiKit.Box("fffffff9","99b9e8",3,24));
        area.AddChild(panel);
        var column=UiKit.Column(14);
        panel.AddChild(column);
        Reveal(panel);
        return column;
    }
    private static void Reveal(Control c)
    {
        c.Modulate=new Color(1,1,1,0);
        c.CreateTween().SetPauseMode(Tween.TweenPauseMode.Process).TweenProperty(c,"modulate:a",1f,.16);
    }
    public void ShowMain()
    {
        CurrentScreen="Main"; _game.Hud.SetGameVisible(false); _game.SetModal(true);
        Front("");
    }
    private void ShowHistory() => ShowHistory(MatchArchive.Load());

    internal void ShowHistory(MatchArchive[] games)
    {
        CurrentScreen = "History";
        var body = FrontPanel("History",940,640);
        body.AddChild(UiKit.Label(L.T("История матчей"),32));
        body.AddChild(UiKit.Label(L.T(games.Length == 0 ? "Завершённые матчи появятся здесь." :
            "Последние 20 матчей на этом устройстве. Выберите матч, чтобы открыть графики."),15,UiKit.Muted));
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var list = UiKit.Column(8);
        list.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(list);
        foreach (var match in games)
        {
            var row = UiKit.Button("",() => ShowHistoryEntry(match));
            row.CustomMinimumSize = new Vector2(0,54);
            var cells = UiKit.Row(12);
            row.AddChild(cells);
            UiKit.Fill(cells);
            cells.OffsetLeft = 18;
            cells.OffsetRight = -18;
            cells.MouseFilter = Control.MouseFilterEnum.Ignore;
            void Cell(string text,int width,Color color)
            {
                var label = UiKit.Label(text,16,color);
                label.CustomMinimumSize = new Vector2(width,0);
                label.ClipText = true; label.TooltipText = text;
                label.VerticalAlignment = VerticalAlignment.Center;
                label.MouseFilter = Control.MouseFilterEnum.Ignore;
                if (width==0) label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                cells.AddChild(label);
            }
            Cell(match.Played.ToString("dd.MM.yyyy   HH:mm"),145,UiKit.Muted);
            Cell(L.T(match.Victory ? "Победа" : "Поражение"),100,match.Victory ? ModuleCatalog.Blue : ModuleCatalog.ColorFor(Team.Enemy));
            Cell(L.T(match.Map),0,ModuleCatalog.Ink);
            Cell(L.T(match.Mode switch { MatchMode.Attrition => "Истощение", MatchMode.Control => "Захват точек",
                MatchMode.Sandbox => "Песочница", _ => "Сражение" }),122,UiKit.Muted);
            Cell(L.T(match.Online ? "Мультиплеер" : "Одиночная игра"),135,UiKit.Muted);
            Cell(ResultChart.Clock(match.Report.Final.Time),74,ModuleCatalog.Ink);
            list.AddChild(row);
        }
        body.AddChild(UiKit.Button(L.T("Назад"),ShowMain));
    }

    internal void ShowHistoryEntry(MatchArchive match)
    {
        CurrentScreen = "HistoryDetail";
        var body = FrontPanel("History",940,650);
        var title = L.T(match.Victory ? "Победа" : "Поражение");
        body.AddChild(UiKit.Label($"{title}    /    {L.T(match.Map)}    /    {ResultChart.Clock(match.Report.Final.Time)}",28));
        body.AddChild(UiKit.Label(match.Played.ToString("dd.MM.yyyy   HH:mm"),14,UiKit.Muted));
        ResultChart.Populate(body,match);
        body.AddChild(UiKit.Button(L.T("История матчей"),ShowHistory));
    }

    public void ShowPlayModes()
    {
        CurrentScreen="PlayModes";
        Front("Play");
        var branch=new Control { MouseFilter=Control.MouseFilterEnum.Ignore };
        _full.AddChild(branch);
        branch.AnchorLeft=branch.AnchorRight=.055f;
        branch.AnchorTop=branch.AnchorBottom=.5f;
        branch.OffsetLeft=334; branch.OffsetRight=700;
        branch.OffsetTop=-46; branch.OffsetBottom=380;
        var links=new (string title,System.Action action,string tip)[]
        {
            (L.T("Новая игра"),()=>_game.StartMatch(new MatchRules(_selectedLevel,MatchMode.Attrition,true,1)),
                L.T("Быстрый старт против ИИ на выбранной карте.")),
            (L.T("Сражение"),ShowSetup,L.T("Карта, режим, команды и сложность ИИ.")),
            (L.T("Кооператив"),()=>OpenMultiplayer(true),L.T("Два союзника против двух ботов. Состав комнаты можно изменить.")),
            (L.T("Мультиплеер"),ShowMultiplayer,""),
            (L.T("Песочница"),()=>OpenSetup(true),"")
        };
        branch.Draw+=()=>
        {
            Color line=new("53c7d4");
            branch.DrawRect(new Rect2(0,-1,30,2),line);
            branch.DrawRect(new Rect2(29,-67,2,266),line);
            for (int i=0;i<links.Length;i++)
            {
                int y=(i-1)*66;
                branch.DrawRect(new Rect2(30,y-1,31,2),line);
                branch.DrawRect(new Rect2(26,y-4,8,8),line);
            }
        };
        for(int i=0;i<links.Length;i++)
        {
            var (title,action,tip)=links[i];
            var option=MenuBackdrop.Choice(title,action,child:true);
            option.Position=new Vector2(60,(i-1)*66-28);
            option.TooltipText=tip;
            branch.AddChild(option);
        }
        var campaign=UiKit.Button(L.T("Сюжетный режим · в разработке"),()=>{});
        campaign.Disabled=true;
        campaign.Position=new Vector2(60,238);
        campaign.CustomMinimumSize=new Vector2(294,42);
        campaign.AddThemeStyleboxOverride("disabled",UiKit.Box("0b1825","26384a",0,6));
        campaign.AddThemeColorOverride("font_disabled_color",new Color("a5bacd"));
        branch.AddChild(campaign);
        Reveal(branch);
    }

    public void ShowSetup() => OpenSetup(false);

    private void OpenSetup(bool sandbox)
    {
        CurrentScreen = "Setup";
        var body = FullPanel(new Vector2(990,650));
        var room = new RoomSetup();
        body.AddChild(room);
        room.Initialize(_game,this,_selectedLevel,false,sandbox);
    }

    public void SetSelectedMap(int map) => _selectedLevel = map;

    public void ShowCodeLobby()
    {
        CurrentScreen = "OnlineLobby";
        var body = FullPanel(new Vector2(990,650));
        var room = new RoomSetup();
        body.AddChild(room);
        room.Initialize(_game,this,_selectedLevel,true);
    }

    private bool _cooperative;
    public void ShowMultiplayer() => OpenMultiplayer(false);
    internal void LeaveLobby()
    {
        _game.Network.Close();
        OpenMultiplayer(_cooperative);
    }
    private void OpenMultiplayer(bool cooperative)
    {
        _cooperative=cooperative;
        CurrentScreen = "Multiplayer";
        var body = FrontPanel("Play",580,365);
        body.AddChild(UiKit.Label(L.T(cooperative ? "Кооператив" : "Мультиплеер"),30));
        if (cooperative) body.AddChild(UiKit.Label(L.T("Два союзника против двух ботов. Состав комнаты можно изменить."),14,UiKit.Muted));
        body.AddChild(UiKit.Button(L.T("Создать через Playit"),HostTunnel,true));
        body.AddChild(UiKit.Button(L.T("Создать комнату"),HostOnThisPc));
        body.AddChild(UiKit.Button(L.T("Войти по коду"),() => Connect(ConnectionKind.Code)));
        body.AddChild(UiKit.Button(L.T("Прямое подключение"),() => Connect(ConnectionKind.Direct)));
        body.AddChild(UiKit.Button(L.T("Создать на выделенном сервере"),() => Connect(ConnectionKind.Create)));
        _hostStatus = UiKit.Label("",14,UiKit.Muted);
        _hostStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_hostStatus);
        body.AddChild(UiKit.Button(L.T("Назад"),ShowPlayModes));
    }

    private enum ConnectionKind { Create, Code, Direct }
    private Window? _connectionDialog;
    private System.Action? _pollConnection;
    private Label? _hostStatus;

    private MatchRules NewOnlineRules() => new(_selectedLevel,MatchMode.Attrition,true,Seats: MatchSeats.Custom,
        Positions: _cooperative
            ? new[] { new MatchSlot(0,-1),new MatchSlot(0,-1),new MatchSlot(1,1),new MatchSlot(1,1) }
            : new[] { new MatchSlot(0,-1),new MatchSlot(1,-1) });

    private void HostOnThisPc()
    {
        if (_game.Network.HostLocalRoom(NewOnlineRules(),mapRouter:DisplayServer.GetName() != "headless")) ShowCodeLobby();
        else if (_hostStatus != null) _hostStatus.Text = _game.Network.Status;
    }

    private void HostTunnel()
    {
        var dialog = new ConfirmationDialog
        {
            Name = "TunnelDialog",Title = L.T("Сервер на этом ПК · Playit"),Theme = _root.Theme,
            DialogHideOnOk = false, Exclusive = true
        };
        StyleDialog(dialog);
        _connectionDialog = dialog; AddChild(dialog);
        var body = UiKit.Column(10); dialog.AddChild(body);
        body.AddChild(UiKit.Label(L.T("Запустите агент Playit и направьте UDP на 127.0.0.1:24731.\nВставьте публичный адрес туннеля с внешним портом."),15));
        var address = new LineEdit { Name = "TunnelAddress",Text = _game.Settings.HostTunnel,MaxLength = 220,
            PlaceholderText = L.T("Домен:порт из Playit"),CustomMinimumSize = new Vector2(460,38) };
        body.AddChild(address);
        var status = UiKit.Label("",14,UiKit.Muted); body.AddChild(status);
        var button = dialog.GetOkButton();
        button.Text = L.T("Создать комнату");
        void Validate(string value)
        {
            button.Disabled = !MatchNetwork.ValidTunnel(value.Trim());
            status.Text = button.Disabled ? L.T("Нужен внешний адрес, например server.example.org:32541") :
                L.T("Первый раз отправьте другу полное приглашение.");
        }
        void Start()
        {
            if (button.Disabled) return;
            string endpoint = address.Text.Trim();
            if (!_game.Network.HostLocalRoom(NewOnlineRules(),mapRouter:false,tunnel:endpoint))
            { status.Text = _game.Network.Status; return; }
            _game.Settings.HostTunnel = endpoint;
            _game.Settings.Save();
            DismissConnection(false);
            ShowCodeLobby();
        }
        Validate(address.Text);
        address.TextChanged += Validate;
        address.TextSubmitted += _ => Start();
        dialog.Confirmed += Start;
        dialog.Canceled += () => DismissConnection(true);
        dialog.PopupCentered(); address.GrabFocus();
    }

    private string DefaultServer()
    {
        string path = OS.GetExecutablePath().GetBaseDir().PathJoin("online-server.txt");
        if (FileAccess.FileExists(path))
            return FileAccess.GetFileAsString(path).Split('\n')[0].Trim();
        return OS.GetEnvironment("SPACE_FLEET_SERVER").Trim();
    }

    private void DismissConnection(bool cancel)
    {
        _connectionDialog?.QueueFree(); _connectionDialog = null; _pollConnection = null;
        if (cancel) _game.Network.Close();
    }

    private void Connect(ConnectionKind kind)
    {
        var network = _game.Network;
        bool direct = kind == ConnectionKind.Direct;
        bool create = kind == ConnectionKind.Create;
        string bundled = DefaultServer();
        string configured = direct ? "" : string.IsNullOrWhiteSpace(_game.Settings.OnlineServer) ? bundled : _game.Settings.OnlineServer;
        var dialog = new ConfirmationDialog
        {
            Name = "ConnectionDialog",DialogHideOnOk = false, Exclusive = true, Theme = _root.Theme,
            Title = direct ? L.T("Подключение по адресу") : create ? L.T("Создать комнату") : L.T("Войти по коду")
        };
        StyleDialog(dialog);
        _connectionDialog = dialog; AddChild(dialog);
        var body = UiKit.Column(8);
        dialog.AddChild(body);
        var code = new LineEdit { Name = "RoomCode",PlaceholderText = L.T("Приглашение или код"),MaxLength = 256,
            CustomMinimumSize = new Vector2(390,36),Visible = !direct && !create };
        body.AddChild(code);
        var address = new LineEdit { Name = "ServerAddress",Text = configured,PlaceholderText = direct ? L.T("IP-адрес или имя хоста") : L.T("Адрес выделенного сервера"),
            CustomMinimumSize = new Vector2(390,36), Visible = direct };
        body.AddChild(address);
        if (!direct)
            body.AddChild(UiKit.Button(L.T("Настройки сервера"),() => { address.Visible = !address.Visible; if (address.Visible) address.GrabFocus(); }));
        var status = UiKit.Label("",14,UiKit.Muted);
        status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        status.CustomMinimumSize = new Vector2(390,20);
        body.AddChild(status);
        var submit = dialog.GetOkButton();
        submit.Text = direct ? L.T("Подключиться") : create ? L.T("Создать") : L.T("Войти");
        void SetValidation()
        {
            submit.Disabled = network.Connecting ||
                (!direct && !create && !MatchNetwork.TryInvitation(code.Text,out _,out _)) ||
                (direct && (network.DirectLobbyConnected || !MatchNetwork.TryEndpoint(address.Text,out _,out _)));
        }
        bool submitted = false;
        string submittedEndpoint = "";
        void Submit()
        {
            if (submit.Disabled) return;
            string endpoint = address.Text.Trim(), roomCode = "";
            if (!direct && !create)
            {
                if (!MatchNetwork.TryInvitation(code.Text,out var inviteEndpoint,out roomCode)) return;
                if (inviteEndpoint.Length != 0) endpoint = inviteEndpoint;
            }
            if (!MatchNetwork.TryEndpoint(endpoint,out _,out _))
            {
                status.Text = endpoint.Length == 0 && !direct
                    ? L.T("Вставьте приглашение целиком или задайте адрес общего сервера для короткого кода.")
                    : L.T("Проверьте адрес сервера и порт.");
                return;
            }
            if (direct) network.Join(endpoint);
            else
            {
                submittedEndpoint = endpoint;
                network.OpenOnline(endpoint,create ? NewOnlineRules() : null,roomCode);
            }
            submitted = true;
            SetValidation();
        }
        code.TextChanged += _ => SetValidation();
        address.TextChanged += _ => SetValidation();
        code.TextSubmitted += _ => Submit();
        address.TextSubmitted += _ => Submit();
        dialog.Confirmed += Submit;
        dialog.Canceled += () => DismissConnection(true);
        _pollConnection = () =>
        {
            if (!submitted) return;
            if (!direct && network.LobbyReady)
            {
                if (submittedEndpoint == address.Text.Trim() || MatchNetwork.ValidTunnel(submittedEndpoint))
                {
                    _game.Settings.OnlineServer = submittedEndpoint == bundled ? "" : submittedEndpoint;
                    _game.Settings.Save();
                }
                DismissConnection(false);
                ShowCodeLobby();
                return;
            }
            if (network.InMatch) { DismissConnection(false); return; }
            status.Text = network.Status;
            SetValidation();
        };
        if (create)
        {
            address.Visible = true;
            status.Text = configured.Length == 0 ? L.T("Укажите адрес запущенного выделенного сервера.") :
                L.T("Проверьте адрес выделенного сервера перед созданием.");
        }
        else if (!direct)
            status.Text = configured.Length > 0 ? L.F("Сервер для короткого кода · {0}",configured) : L.T("При первом входе вставьте приглашение целиком.");
        SetValidation();
        dialog.PopupCentered();
        if (!direct && !create) code.GrabFocus();
        if (direct || create) address.GrabFocus();
    }

    private static void StyleDialog(ConfirmationDialog dialog)
    {
        var theme = (Theme)dialog.Theme.Duplicate();
        var frame = UiKit.Box("ffffff","b5cdec",8,15);
        frame.ExpandMarginTop = 34;
        theme.SetStylebox("embedded_border","Window",frame);
        theme.SetStylebox("embedded_unfocused_border","Window",frame);
        theme.SetColor("title_color","Window",ModuleCatalog.Ink);
        theme.SetStylebox("panel","AcceptDialog",UiKit.Box("ffffff","b5cdec",8,15));
        theme.SetColor("font_placeholder_color","LineEdit",UiKit.Muted);
        dialog.Theme = theme;
        dialog.GetCancelButton().Text = L.T("Отмена");
    }
    public void ShowLevels()
    {
        CurrentScreen = "Levels"; _game.SetModal(true);
        var body = FullPanel(new Vector2(1080,660)); body.AddChild(UiKit.Label(L.T("Выберите сектор"),32));
        body.AddChild(UiKit.Label(L.T("Девять секторов с разными маршрутами, руинами и укреплениями."),15,UiKit.Muted));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0,482) };
        body.AddChild(scroll);
        var row = new GridContainer { Columns = 3,SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(row);
        for (int id = 1; id <= LevelCatalog.Count; id++)
        {
            int choice = id; var level = LevelCatalog.Get(id);
            var card = new PanelContainer { CustomMinimumSize = new Vector2(246,430) }; card.AddThemeStyleboxOverride("panel",UiKit.Box(id == _selectedLevel ? "edf5ff" : "f8faff",id == _selectedLevel ? "8eb7eb" : "dce5f0",12,14)); row.AddChild(card);
            var col = UiKit.Column(12); card.AddChild(col);
            col.AddChild(new LevelPreview { Level = level,CustomMinimumSize = new Vector2(218,160) });
            col.AddChild(UiKit.Label($"0{id} / {L.T(level.Title)}",17));
            col.AddChild(UiKit.Label(L.F("{0} точек\nДоход: {1:0} + {2:0} / точка",level.PointCount,level.BaseIncome,level.PointIncome),14,ModuleCatalog.Blue));
            col.AddChild(DifficultyChoice(id));
            var text = UiKit.Label(L.T(level.Description),14,UiKit.Muted); text.AutowrapMode = TextServer.AutowrapMode.WordSmart; text.CustomMinimumSize = new Vector2(218,115); col.AddChild(text);
            col.AddChild(UiKit.Button(L.T("Выбрать"),() => { _selectedLevel = choice; GameManager.SelectedLevelId = choice; ShowMain(); },id == _selectedLevel));
        }
        body.AddChild(UiKit.Button(L.T("Назад"),ShowMain));
    }
    public void ShowSettings()
    {
        _settingsFromMain = _game.MainMenuOpen || CurrentScreen is "Main" or "Levels" or "History" or "HistoryDetail" or "PlayModes"
            || (CurrentScreen == "Settings" && _settingsFromMain);
        CurrentScreen = "Settings"; _game.SetModal(true);
        var body = _settingsFromMain ? FrontPanel("Settings",790,724) : FullPanel(new Vector2(760,620));
        var settings = new SettingsPanel { SizeFlagsVertical=Control.SizeFlags.ExpandFill };
        body.AddChild(settings);
        settings.Initialize(_game,BackFromSettings);
    }
    private OptionButton DifficultyChoice(int level)
    {
        var choice = new OptionButton { Name = $"Difficulty{level}",FocusMode = Control.FocusModeEnum.None,TooltipText = L.T("Сложность противника для этой карты") };
        foreach (string label in new[] { L.T("Лёгкий ИИ"),L.T("Средний ИИ"),L.T("Сложный ИИ") }) choice.AddItem(label);
        choice.Select(_game.Settings.GetDifficulty(level));
        choice.ItemSelected += value => { _game.Settings.SetDifficulty(level,(int)value); _game.Settings.Save(); };
        return choice;
    }
    private void BackFromSettings()
    {
        _game.Settings.Save();
        if (_settingsFromMain && _game.Settings.Language != L.Language) _game.ReturnToMainMenu();
        else if (_settingsFromMain) ShowMain();
        else CloseToMatch();
    }
    public void CloseToMatch()
    {
        _full.Hide(); _pause.Hide(); CurrentScreen = "Game"; _game.SetModal(false); _game.Hud.SetGameVisible(true); GetViewport().GuiReleaseFocus();
    }
    public void OpenMatchMenu()
    {
        if (_game.MainMenuOpen || _game.ModalOpen || _game.Finished) return;
        _game.InputController.CancelMode();
        _game.SetModal(true);
        _pause.Show();
        GetViewport().GuiReleaseFocus();
    }
    public bool HandleEscape()
    {
        if (_pause.Visible) { CloseToMatch(); return true; }
        if (_connectionDialog != null) { DismissConnection(true); return true; }
        if (CurrentScreen == "Settings") { BackFromSettings(); return true; }
        if (CurrentScreen == "OnlineLobby") { LeaveLobby(); return true; }
        if (CurrentScreen == "Hangar") { _game.Hud.CloseModal(); return true; }
        if (CurrentScreen == "HistoryDetail") { ShowHistory(); return true; }
        if (CurrentScreen is "Levels" or "PlayModes" or "History") { ShowMain(); return true; }
        if (CurrentScreen is "Setup" or "Multiplayer") { ShowPlayModes(); return true; }
        return CurrentScreen == "Main";
    }
    private void UpdateReconnect()
    {
        var network = _game.Network;
        if (!network.Reconnecting)
        {
            _reconnect?.Hide();
            return;
        }
        if (_reconnect == null)
        {
            _reconnect = new ColorRect { Name = "Reconnect",Color = new Color("060e1e9c"),MouseFilter = Control.MouseFilterEnum.Stop };
            _root.AddChild(_reconnect); UiKit.Fill(_reconnect);
            GetViewport().GuiReleaseFocus();
            var center = new CenterContainer(); _reconnect.AddChild(center); UiKit.Fill(center);
            var panel = new PanelContainer { CustomMinimumSize = new Vector2(448,0) };
            panel.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","b5cdec",14,24));
            center.AddChild(panel);
            var column = UiKit.Column(14); panel.AddChild(column);
            column.AddChild(UiKit.Label(L.T("Связь с сервером потеряна"),23));
            _reconnectStatus = UiKit.Label("",16,UiKit.Muted); column.AddChild(_reconnectStatus);
            column.AddChild(UiKit.Button(L.T("Выйти в главное меню"),_game.ReturnToMainMenu));
        }
        if (!_reconnect.Visible)
        {
            _reconnect.Show();
            GetViewport().GuiReleaseFocus();
        }
        int seconds = network.SecondsLeft;
        if (_lastSeconds == seconds) return;
        _lastSeconds = seconds;
        _reconnectStatus.Text = seconds > 0
            ? L.F("Возвращаемся в матч · осталось {0}:{1:00}\nМатч продолжается. Приказы временно недоступны.",seconds / 60,seconds % 60)
            : L.T("Не удалось вернуться за две минуты.\nПроверьте связь и доступность сервера.");
    }

    public override void _Process(double delta)
    {
        if (_game == null) return;
        UpdateReconnect();
        if (_game.Finished) { _pause.Hide(); _full.Hide(); }
        _pollConnection?.Invoke();
    }
}
