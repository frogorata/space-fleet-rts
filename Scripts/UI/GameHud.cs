using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class GameHud : CanvasLayer
{
    public ShipDesigner Designer { get; private set; } = null!;
    private GameManager _game = null!;
    private Control _root = null!, _modal = null!, _battle = null!;
    private Label _resources = null!, _income = null!, _territory = null!, _fleet = null!, _time = null!, _notice = null!;
    private Label _fps = null!;
    private Label _contextTitle = null!, _contextInfo = null!;
    private PanelContainer _context = null!, _mapCard = null!, _top = null!;
    private ScrollContainer _contextScroll = null!;
    private VBoxContainer _shipActions = null!;
    private Button _dockAction = null!;
    private Button _yardShortcut = null!;
    private ConstructionPanel? _construction;
    private VBoxContainer _structureList = null!;
    private (InstallationKind,InstallationUpgrade,InstallationUpgrade)[] _listedStages = Array.Empty<(InstallationKind,InstallationUpgrade,InstallationUpgrade)>();
    private Node2D[][] _stacks = Array.Empty<Node2D[]>();
    private Node2D[] _listedStructures = Array.Empty<Node2D>();
    private YardCards? _yardCards;
    private ShipyardPanel? _classicYard;
    private Minimap _mini = null!;
    private SquadBar _squads = null!;

    private Button _pauseButton = null!, _slower = null!, _faster = null!;
    private Label _speed = null!, _voteText = null!;
    private PanelContainer _vote = null!;
    private TacticalAlerts _alerts = null!;
    internal SandboxPanel? Admin { get; private set; }
    private Button _agree = null!, _decline = null!;
    private float _noticeTime, _clock;
    public void Initialize(GameManager game)
    {
        _game = game;
        Layer = 20;
        _root = new Control { Theme = UiKit.MakeTheme(),MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_root);
        UiKit.Fill(_root);
        var overlay = new ScreenOverlay { Game = game,MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.AddChild(overlay); UiKit.Fill(overlay);
        _battle = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.AddChild(_battle);
        BuildStatus();
        BuildContext();
        BuildMap();
        var squads = new SquadBar { AnchorRight = 1,AnchorTop = 1,AnchorBottom = 1,OffsetLeft = 16,OffsetTop = -52,OffsetBottom = -12,
            MouseFilter = Control.MouseFilterEnum.Ignore };
        _squads = squads; _battle.AddChild(squads); squads.Initialize(game);
        _alerts = new TacticalAlerts { Position = new Vector2(16,123),MouseFilter = Control.MouseFilterEnum.Ignore };
        _battle.AddChild(_alerts); _alerts.Initialize(game);
        _notice = UiKit.Label("",14,ModuleCatalog.Blue);
        _notice.Position = new Vector2(17,77); _notice.Size = new Vector2(700,42);
        _notice.AutowrapMode = TextServer.AutowrapMode.WordSmart; _battle.AddChild(_notice);
        if (game.Sandbox is { } sandbox)
        {
            Admin = new SandboxPanel { Name = "SandboxPanel",Position = new Vector2(16,76) };
            _battle.AddChild(Admin);
            Admin.Initialize(game,sandbox);
            _notice.Position = new Vector2(332,78);
            if (game.IsDesignerTrial)
            {
                var back=UiKit.Button(L.T("В конструктор"),()=>game.QuitGame(),true);
                back.Name="ReturnToDesigner";
                back.Position=new Vector2(332,76);
                _battle.AddChild(back);
                _notice.Position=new Vector2(332,121);
            }
        }
        _modal = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _root.AddChild(_modal); UiKit.Fill(_modal); _modal.Hide();
        Designer = new ShipDesigner();
        _root.AddChild(Designer); Designer.Initialize(game);
        _root.Resized += ApplyHudLayout;
        ApplyHudLayout();
        RefreshContext();
    }

    private void BuildStatus()
    {
        _top = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore,
            OffsetLeft = 16,OffsetTop = 12 };
        _battle.AddChild(_top);
        _top.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","dce5f0",8,8));
        var row = UiKit.Row(9);
        row.MouseFilter = Control.MouseFilterEnum.Ignore; _top.AddChild(row);
        var menu = UiKit.Button(L.T("Меню"),() => _game.Menus.OpenMatchMenu());
        menu.TooltipText = L.T("Меню матча") + " [Esc]";
        row.AddChild(menu);
        _resources = UiKit.Label("",18,ModuleCatalog.Blue); row.AddChild(_resources);
        _income = UiKit.Label("",12,UiKit.Muted); row.AddChild(_income);
        _territory = UiKit.Label("",14); row.AddChild(_territory);
        _fleet = UiKit.Label("",12,UiKit.Muted); row.AddChild(_fleet);
        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddChild(spacer);
        _fps = UiKit.Label("— FPS",12,UiKit.Muted);
        _fps.Name = "FrameRate";
        _fps.MouseFilter = Control.MouseFilterEnum.Pass;
        _fps.CustomMinimumSize = new Vector2(57,0);
        row.AddChild(_fps);
        _time = UiKit.Label("00:00",15,UiKit.Muted); row.AddChild(_time);
        var tempo = UiKit.Row(4); row.AddChild(tempo);
        _slower = UiKit.Button("−",() => _game.ChangeSpeed(-1));
        _faster = UiKit.Button("+",() => _game.ChangeSpeed(1));
        _speed = UiKit.Label("×1",15,ModuleCatalog.Blue);
        _speed.HorizontalAlignment = HorizontalAlignment.Center;
        _speed.CustomMinimumSize = new Vector2(54,0);
        _pauseButton = UiKit.Button(L.T("Пауза"),_game.TogglePause);
        _pauseButton.CustomMinimumSize = new Vector2(L.Language == "ru" ? 124 : 86,0);
        tempo.AddChild(_slower); tempo.AddChild(_speed); tempo.AddChild(_faster); tempo.AddChild(_pauseButton);
        var keys = _game.Settings.Keys;
        keys.Track(tempo,() =>
        {
            _slower.TooltipText = L.T("Замедлить игру") + $" [{keys.Label(ShortcutId.Slower)}]";
            _faster.TooltipText = L.T("Ускорить игру") + $" [{keys.Label(ShortcutId.Faster)}]";
            _pauseButton.TooltipText = L.T("Тактическая пауза") + $" [{keys.Label(ShortcutId.Pause)}]";
        });
        var help = UiKit.Button("",ShowHelp);
        _game.Settings.Keys.Track(help,() => help.Text = _game.Settings.Keys.Label(ShortcutId.Help));
        row.AddChild(help);
        _vote = new PanelContainer { OffsetLeft = 16,OffsetTop = 78,Visible = false };
        _vote.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","2875dc",8,7));
        _battle.AddChild(_vote);
        var voteRow = UiKit.Row(9); _vote.AddChild(voteRow);
        _voteText = UiKit.Label("",15); voteRow.AddChild(_voteText);
        _agree = UiKit.Button(L.T("Согласен"),() => _game.Network.VoteTempo(true),true);
        _decline = UiKit.Button(L.T("Против"),() => _game.Network.VoteTempo(false));
        voteRow.AddChild(_agree); voteRow.AddChild(_decline);
    }

    private void RefreshTempo()
    {
        var net = _game.Network;
        bool pending = net.TempoVoteId != 0 && !_game.Finished;
        _speed.Text = GameManager.SpeedLabel(_game.SpeedIndex);
        _pauseButton.Text = _game.ManualPause ? L.T("Продолжить") : L.T("Пауза");
        _pauseButton.SelfModulate = _game.ManualPause ? new Color("ffd171") : Colors.White;
        _slower.Disabled = pending || _game.SpeedIndex == 0;
        _faster.Disabled = pending || _game.SpeedIndex == GameManager.Speeds.Length-1;
        _pauseButton.Disabled = pending;
        if (_vote.Visible != pending)
        {
            _vote.Visible = pending;
            _alerts.Position = new Vector2(16,pending ? 144 : 123);
        }
        if (!pending) return;
        string proposal = net.ProposedPause != _game.ManualPause
            ? net.ProposedPause ? L.T("Поставить на паузу?") : L.T("Продолжить матч?")
            : L.F("Скорость {0}?",GameManager.SpeedLabel(net.ProposedSpeed));
        _voteText.Text = L.F("{0}   ·   За {1}/{2}   ·   {3} с",proposal,net.Approvals,net.Voters,net.VoteSeconds);
        _agree.Visible = !net.ApprovedTempo;
        _decline.Text = net.ApprovedTempo ? L.T("Отмена") : L.T("Против");
    }

    private Button? _headquarters;
    private void BuildContext()
    {
        _context = new PanelContainer { Name = "SelectionActions",AnchorLeft = 1,AnchorRight = 1,
            GrowHorizontal = Control.GrowDirection.Begin,OffsetTop = 75,OffsetRight = -16 };
        _context.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","dce5f0",8,9));
        _battle.AddChild(_context);
        var sidebar = UiKit.Column(6); _context.AddChild(sidebar);
        _contextTitle = UiKit.Label("",18);
        _contextTitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        sidebar.AddChild(_contextTitle);
        _contextInfo = UiKit.Label("",12,UiKit.Muted); _contextInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart; sidebar.AddChild(_contextInfo);
        _contextScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Reserve,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        sidebar.AddChild(_contextScroll);
        var actions = UiKit.Column(6); actions.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; _contextScroll.AddChild(actions);
        _shipActions = UiKit.Column(5); actions.AddChild(_shipActions);
        var input = _game.InputController;
        var keys = _game.Settings.Keys;
        AddShipActionRow(keys.Button(L.T("Атака"),ShortcutId.Attack,input.SetAttackMode),keys.Button(L.T("Патруль"),ShortcutId.Patrol,input.StartPatrol));
        AddShipActionRow(keys.Button(L.T("Линия"),ShortcutId.Formation,input.StartFormation),keys.Button(L.T("Стоп"),ShortcutId.Stop,input.Stop));
        AddShipActionRow(keys.Button(L.T("Держать"),ShortcutId.Hold,input.Hold),keys.Button(L.T("Ремонт"),ShortcutId.Repair,input.RepairSelected));
        _dockAction = keys.Button(L.T("Принять на ремонт"),ShortcutId.Repair,input.RepairSelected); actions.AddChild(_dockAction);
        if (_game.Rules.Strategic)
        {
            _construction = new ConstructionPanel(); actions.AddChild(_construction); _construction.Initialize(_game); actions.MoveChild(_construction,0);
            _headquarters=UiKit.Button("",()=>_game.Network.Headquarters(_game.Home),true);
            _headquarters.Name="UpgradeHQ";
            actions.AddChild(_headquarters);
            _yardCards = new YardCards(); actions.AddChild(_yardCards); _yardCards.Initialize(_game);
        }
        else
        {
            _classicYard = new ShipyardPanel(); actions.AddChild(_classicYard); _classicYard.Initialize(_game);
        }
        _structureList = UiKit.Column(5); actions.AddChild(_structureList);
    }

    private void BuildMap()
    {
        _mapCard = new PanelContainer { AnchorLeft = 1,AnchorRight = 1,AnchorTop = 1,AnchorBottom = 1,OffsetRight = -16,OffsetBottom = -14 };
        _mapCard.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","dce5f0",8,6)); _battle.AddChild(_mapCard);
        var mapColumn = UiKit.Column(3); _mapCard.AddChild(mapColumn);
        var mapHeading = UiKit.Row(4); mapColumn.AddChild(mapHeading);
        var home = UiKit.Button(L.T("База"),() =>
        {
            _game.Camera.Focus(_game.Home.Position);
            if (_game.Rules.Strategic) _game.InputController.TrySelectStructure(_game.Home.Position);
        });
        _game.Settings.Keys.Track(home,() => home.TooltipText = L.F("К базе [{0}]",_game.Settings.Keys.Label(ShortcutId.Home))); mapHeading.AddChild(home);
        _yardShortcut = UiKit.Button(L.T("Верфь"),ShowYard);
        mapHeading.AddChild(_yardShortcut);
        _mini = new Minimap(); _mini.Initialize(_game); mapColumn.AddChild(_mini);
    }

    private void AddShipActionRow(Button first,Button second)
    {
        var row = UiKit.Row(5); _shipActions.AddChild(row);
        foreach (var button in new[] { first,second })
        {
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(button);
        }
    }

    public void ApplyHudLayout()
    {
        float scale = _game.Settings.HudScale;
        _battle.Scale = Vector2.One * scale;
        _battle.Size = _root.Size / scale;
        Admin?.Fit(_battle.Size);
        if (Admin != null) _notice.Size = new Vector2(Mathf.Clamp(_battle.Size.X-720,210,700),56);
        bool compact = _game.Settings.CompactHud;
        _context.OffsetLeft = compact ? -320 : -372;
        _mapCard.OffsetLeft = compact ? -265 : -327;
        _mapCard.OffsetTop = compact ? -196 : -240;
        _mini.CustomMinimumSize = new Vector2(compact ? 230 : 290,compact ? 126 : 170);
        _top.OffsetRight = compact ? 790 : _battle.Size.X - 16;
        _squads.OffsetRight = compact ? -281 : -343;
        RefreshContext();
    }

    private void RefreshContext()
    {
        var input = _game.InputController;
        var yard = input.YardFocused && GodotObject.IsInstanceValid(input.SelectedYard) ? input.SelectedYard : null;
        var dock = GodotObject.IsInstanceValid(input.SelectedRepairDock) ? input.SelectedRepairDock : null;
        var station = input.SelectedBase;
        var installation = GodotObject.IsInstanceValid(input.SelectedInstallation) ? input.SelectedInstallation
            : yard != null && input.SelectedYards.Count == 1 ? _game.Strategy.Installations.Find(s => s.Yard == yard)
            : dock != null ? _game.Strategy.Installations.Find(s => s.Dock == dock) : null;
        if (installation is { Alive: false }) installation = null;
        int count = input.Structures.Count + input.SelectedYards.Count + (station != null ? 1 : 0);
        bool group = count > 1 && count != input.SelectedYards.Count;
        Installation[] targets = installation == null ? Array.Empty<Installation>() : new[] { installation };
        if (count > 1)
        {
            targets = input.Structures.Count == count ? input.Structures.ToArray()
                : input.SelectedYards.Count == count ? _game.Strategy.Installations
                    .Where(s => s.Yard != null && input.SelectedYards.Contains(s.Yard)).ToArray()
                : Array.Empty<Installation>();
            if (targets.Length != count || targets.Any(s => !GodotObject.IsInstanceValid(s) || !s.Alive ||
                s.Kind != targets[0].Kind || (s.Kind != InstallationKind.Yard1 &&
                    (s.Upgrade != targets[0].Upgrade || s.Pending != targets[0].Pending))))
                targets = Array.Empty<Installation>();
        }
        bool mixed = group && targets.Length == 0;
        _structureList.Visible = mixed;
        if (mixed)
        {
            var members = input.Structures.Cast<Node2D>().Concat(input.SelectedYards)
                .Concat(station == null ? Array.Empty<Node2D>() : new Node2D[] { station })
                .Where(GodotObject.IsInstanceValid).ToArray();
            var stages = input.Structures.Select(s => (s.Kind,s.Upgrade,s.Pending?.Id ?? InstallationUpgrade.None)).ToArray();
            if (!_listedStructures.SequenceEqual(members) || !_listedStages.SequenceEqual(stages))
            {
                _listedStructures = members;
                _listedStages = stages;
                _stacks = members.GroupBy(m => m is Installation s
                    ? (s.Kind,s.Upgrade,s.Pending?.Id ?? InstallationUpgrade.None,0UL)
                    : (default,default,default,m.GetInstanceId())).Select(g => g.ToArray()).ToArray();
                UiKit.Clear(_structureList);
                foreach (var stack in _stacks)
                    _structureList.AddChild(UiKit.Button("",() =>
                    {
                        if (stack.Length > 1) input.SelectStructures(stack.Cast<Installation>());
                        else if (GodotObject.IsInstanceValid(stack[0])) input.TrySelectStructure(stack[0].Position);
                    }));
            }
            for (int i = 0; i < _stacks.Length; i++)
            {
                var stack = _stacks[i];
                string countLabel = stack.Length == 1 ? "" : $" ×{stack.Length}";
                _structureList.GetChild<Button>(i).Text = stack[0] switch
                {
                    Installation s => $"{s.Title}{countLabel} · {stack.Cast<Installation>().Sum(x => x.Hp):0} HP",
                    Shipyard y => L.F("Верфь T{0} · {1:00}",y.Tier,y.YardNumber),
                    _ => L.T("База")
                };
            }
        }
        if (group)
        {
            yard = null;
            station = null;
            dock = null;
            installation = null;
        }
        dock = installation?.Dock ?? dock;
        var ships = input.Selected.Where(s => GodotObject.IsInstanceValid(s) && s.Alive).ToArray();
        _context.Visible = group || yard != null || installation != null || dock != null || station != null || ships.Length != 0;
        _shipActions.Visible = ships.Length != 0 && yard == null && dock == null;
        _dockAction.Visible = dock != null && ships.Length != 0;
        bool hasBuilder = input.HasBuilderSelected;
        _yardShortcut.Text = hasBuilder ? L.T("Верфь") : L.F("Верфь [{0}]",_game.Settings.Keys.Label(ShortcutId.Build));
        bool build = hasBuilder || targets.Length > 0;
        if (_construction != null)
        {
            _construction.Visible = build;
            _construction.ShowActions(targets,hasBuilder);
        }
        var production = yard ?? station?.Production;
        if (_headquarters!=null)
        {
            _headquarters.Visible=station is { Alive:true } && !group;
            if (station!=null)
            {
                _headquarters.Disabled = station.Remaining <= 0 && station.Tier == 1 &&
                    _game.Economy.Resources(station.Team) < BaseStation.UpgradeCost;
                _headquarters.Text=station.Remaining>0
                    ? L.F("Отменить · {0} с",Mathf.CeilToInt(station.Remaining))
                    : station.Tier==1 ? L.F("Штаб T2 · {0} спл.",BaseStation.UpgradeCost)
                    : L.F("Откатить{0} · +{1} спл.","",BaseStation.UpgradeCost/2);
                _headquarters.TooltipText=station.Tier==1 ? L.T("18 с · +50% прочности и два дополнительных орудия.")
                    : L.F("Откат займёт {0} с. Половина цены вернётся после завершения.",station.Duration);
                if (_headquarters.Disabled)
                    _headquarters.TooltipText += "\n" + L.F("Не хватает сплава. Нужно {0} спл.",BaseStation.UpgradeCost);
            }
        }
        if (_yardCards != null) { _yardCards.Visible = production != null; _yardCards.SelectYard(production); }
        if (_classicYard != null) _classicYard.Visible = yard != null;
        _contextTitle.Text = group ? L.F("Постройки · {0}",count) : input.SelectedYards.Count > 1 ? L.F("Верфи · {0}",input.SelectedYards.Count)
            : yard != null ? L.F("Верфь T{0} · {1:00}",yard.Tier,yard.YardNumber)
            : installation != null ? installation.Title
            : dock != null ? L.T("Ремонтная станция") : station != null ? L.F("Штаб T{0}",station.Tier)
            : ships.Length == 1 ? ships[0].BlueprintName : L.F("Корабли · {0}",ships.Length);
        _contextInfo.Text = installation != null ? $"{installation.Hp:0}/{installation.MaxHp:0} HP"
            : yard != null ? ""
            : dock != null ? L.F("{0} · очередь {1}",dock.Status,dock.Waiting)
            : station != null ? $"{station.Hp:0}/{station.MaxHp:0} HP"
            : ships.Length == 0 ? "" : $"{ships.Sum(s => s.Hp):0} HP · {ships.Sum(s => s.Stats.Dps):0} DPS";
        if (installation?.Kind == InstallationKind.Interceptor)
            _contextInfo.Text += L.F("\nЗаряд {0:0}/100 · радиус {1:0}",installation.Charge,Installation.InterceptorRadius);
        if (installation?.Income > 0) _contextInfo.Text += L.F(" · +{0:0} спл./с",installation.Income);
        if (installation?.ShieldCapacity > 0) _contextInfo.Text += L.F("\nЩит {0:0}/{1:0} · радиус {2:0}",installation.Shield,installation.ShieldCapacity,installation.ShieldRadius);
        if (installation != null && dock != null)
            _contextInfo.Text += dock.RepairEnabled
                ? L.F("\n{0} · радиус {1:0}\nПриоритет — ПКМ по кораблю или постройке",dock.Status,RepairDock.ServiceRadius)
                : L.F("\n{0} · радиус {1:0}",dock.Status,RepairDock.ServiceRadius);
        if (group) _contextInfo.Text = targets.Length > 1 ? $"{targets[0].Title} ×{count} · {targets.Sum(s => s.Hp):0} HP"
            : L.T("Выберите постройку для управления");
        if (station != null && !group)
            _contextInfo.Text+=L.F("\nДальность {0} · ПКМ — цель, Shift — очередь",BaseStation.FireRange);
        if (targets.FirstOrDefault() is { HasGun:true } gun)
            _contextInfo.Text+=L.F("\nДальность {0} · ПКМ — цель, Shift — очередь",gun.FireRange);
        if (targets.Length == 1 && (targets[0].HasGun || targets[0].Kind == InstallationKind.Interceptor))
        {
            float left = targets[0].ReloadRemaining;
            _contextInfo.Text += "\n" + (left > 0 ? L.F("Перезарядка · {0:0.0} с",Mathf.Ceil(left*10)/10) : L.T("Орудие заряжено"));
        }
        if (targets.FirstOrDefault()?.Dock is { } supply)
            _contextInfo.Text += L.F("\nБоезапас +{0:0}/с · бесплатно",supply.AmmoRate);
        if (ships.Length > 0 && !_game.Settings.CompactHud)
            _contextInfo.Text += L.F("\nБоезапас {0:0} · энергия {1:0} · щит {2:0}",ships.Sum(s => s.Ammo),ships.Sum(s => s.Energy),ships.Sum(s => s.Shield));
        if (hasBuilder) _contextInfo.Text += L.F("\nСтройка · {0:0} P/с",ships.Sum(s => s.BuildPower));
        int lowAmmo = ships.Count(s => s.AmmoCapacity > 0 && !s.OutOfAmmo && s.Ammo <= s.AmmoCapacity * .2f);
        if (lowAmmo > 0) _contextInfo.Text += L.F("\nБоезапас ≤ 20% · {0} из {1}",lowAmmo,ships.Length);
        int empty = ships.Count(s => s.OutOfAmmo);
        if (empty > 0) _contextInfo.Text += L.F("\nБез боезапаса · {0} из {1}. Пополнение у базы, верфи или ремонтной станции.",empty,ships.Length);
        _contextInfo.Visible = _contextInfo.Text.Length > 0;
        _contextScroll.Visible = group || _shipActions.Visible || _dockAction.Visible || build || production != null;
        float available = _battle.Size.Y + _mapCard.OffsetTop - _context.OffsetTop - 10;
        var common = targets.FirstOrDefault();
        int improvementActions = common == null ? 0 : common.Pending != null ? 2
            : InstallationUpgrades.For(common.Kind).Count(o => o.Parent == common.Upgrade) + (common.UpgradeInfo == null ? 0 : 1);
        if (mixed) improvementActions += _stacks.Length;
        if (input.SelectedYards.Count > 1) improvementActions = Math.Max(2,improvementActions);
        if (station!=null) improvementActions++;
        if (common?.HasGun == true) improvementActions++;
        if (installation?.Kind == InstallationKind.Interceptor) improvementActions++;
        if (targets.Length == 1 && (targets[0].HasGun || targets[0].Kind == InstallationKind.Interceptor)) improvementActions++;
        if (common?.Dock != null) improvementActions += 2;
        float desired = production != null ? YardPanelHeight(production) + 47 * improvementActions
            : hasBuilder ? 490 : _shipActions.Visible ? 250
            : 81 + 47 * improvementActions + (dock != null ? 44 : installation?.ShieldCapacity > 0 ? 20 : 0);
        _context.OffsetBottom = _context.OffsetTop + Mathf.Max(80,Mathf.Min(available,desired));
    }
    private float YardPanelHeight(Shipyard yard)
    {
        int cards = yard.IsBase ? 1 : _game.Rules.Strategic ? MatchRules.Slots(yard.Tier) : 4;
        return 165 + 102 * cards + 45 * Math.Min(yard.Queue.Count,3) + (yard.RepeatPlan == null ? 0 : 24);
    }


    public void SetGameVisible(bool visible) => _root.Visible = visible;
    public void Notify(string message, float duration = 4) { _notice.Text = message; _noticeTime = duration; }
    public void OpenDesigner() { if (!_game.Finished) { _modal.Hide(); Designer.Open(); } }
    public void OpenHangar() { _root.Show(); foreach (Control child in _root.GetChildren()) if (child != Designer) child.Hide(); Designer.Open(); }
    public void BuildOrShowYard()
    {
        if (_game.InputController.HasBuilderSelected) _construction!.PlaceSelected();
        else ShowYard();
    }

    public void ShowYard()
    {
        if (_game.Finished) return;
        var yard = _game.InputController.SelectedYard;
        if (!GodotObject.IsInstanceValid(yard) || !_game.World.Yards.Contains(yard))
            yard = _game.World.YardsFor(_game.LocalTeam).FirstOrDefault();
        if (yard == null) { Notify(L.T("Выберите сборщика и постройте верфь T1.")); return; }
        _game.InputController.Select(Array.Empty<ShipController>());
        _game.InputController.SelectYard(yard);
        RefreshContext();
    }

    public void EditYardSlot(Blueprint? design,int tier,int slot,Action? back = null)
    {
        _modal.Hide();
        Designer.OpenForSlot(design,tier,slot,back);
    }

    public void ChooseYardSlot(int tier,int slot)
    {
        var body = Modal(L.F("Верфь T{0} · слот {1}",tier,slot + 1),new Vector2(830,600));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0,395),HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var cards = new GridContainer { Columns = 3,SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        cards.AddThemeConstantOverride("h_separation",8); cards.AddThemeConstantOverride("v_separation",8);
        scroll.AddChild(cards);
        var current = FleetCatalogue.ForTier(_game.Library,tier)[slot];
        void OpenLibrary() => ChooseYardSlot(tier,slot);
        var designs = _game.Library.DesignsForTier(tier).OrderByDescending(b => b.Id == current.Id);
        var error = UiKit.Label("",13,ModuleCatalog.Red);
        foreach (var design in designs)
        {
            var card = new PanelContainer { CustomMinimumSize = new Vector2(234,120),SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel",UiKit.Box("f6f8fc",design.Id == current.Id ? "699fdb" : "dce5f0",8,8));
            cards.AddChild(card);
            var column = UiKit.Column(4); card.AddChild(column);
            var heading = UiKit.Row(6); column.AddChild(heading);
            heading.AddChild(new TextureRect { Texture = BlueprintIcons.Get(design),CustomMinimumSize = new Vector2(42,32) });
            var name = UiKit.Label(design.DisplayName,14);
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; heading.AddChild(name);
            var stats = design.Stats();
            column.AddChild(UiKit.Label(L.F("{0} рес. · {1:0} HP · {2:0} DPS",stats.Cost,stats.Hp,stats.Dps),12,UiKit.Muted));
            var assign = UiKit.Button(design.Id == current.Id ? L.T("В этом слоте") : L.T("Назначить"),() =>
            {
                if (_game.Library.AssignSlot(design,tier,slot)) CloseModal();
                else error.Text = _game.Library.LastError;
            });
            assign.Disabled = design.Id == current.Id; column.AddChild(assign);
        }
        var footer = UiKit.Row(8); body.AddChild(footer);
        footer.AddChild(UiKit.Button(L.T("Создать новый"),() => EditYardSlot(null,tier,slot,OpenLibrary),true));
        footer.AddChild(UiKit.Button(L.T("Назад"),CloseModal));
        footer.AddChild(error);
    }
    public void CloseModal()
    {
        if (_game.MainMenuOpen && _game.Menus.CurrentScreen == "Hangar")
        {
            Designer.Hide();
            foreach (Control child in _root.GetChildren()) if (child != Designer && child != _modal) child.Show();
            _game.Menus.ShowMain(); return;
        }
        if (_game.Finished) return;
        var back = Designer.Visible ? Designer.TakeReturnAction() : null;
        Designer.Hide(); _modal.Hide(); _game.SetModal(false); _root.GetViewport().GuiReleaseFocus();
        back?.Invoke();
    }
    private VBoxContainer Modal(string title, Vector2 size)
    {
        Designer.Hide(); UiKit.Clear(_modal); _modal.Show(); _game.SetModal(true); _game.InputController.CancelMode();
        var shade = new ColorRect { Color = new Color("20324c70") }; _modal.AddChild(shade); UiKit.Fill(shade);
        var center = new CenterContainer(); _modal.AddChild(center); UiKit.Fill(center);
        var panel = new PanelContainer { CustomMinimumSize = size }; panel.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","d3deed",16,28)); center.AddChild(panel);
        var column = UiKit.Column(16); panel.AddChild(column); column.AddChild(UiKit.Label(title,30)); return column;
    }
    internal void ConfirmSpeed(int index,bool pause)
    {
        var body = Modal(L.F("Ускорить до {0}?",GameManager.SpeedLabel(index)),new Vector2(510,230));
        var note = UiKit.Label(L.T("Высокая скорость увеличивает нагрузку на процессор. В крупных боях возможны задержки и падение FPS."));
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(note);
        var skip = new CheckBox { Text=L.T("Больше не предупреждать"),FocusMode=Control.FocusModeEnum.None };
        body.AddChild(skip);
        var row = UiKit.Row();
        body.AddChild(row);
        row.AddChild(UiKit.Button(L.T("Отмена"),CloseModal));
        var confirm = UiKit.Button(L.T("Ускорить"),() =>
        {
            if (skip.ButtonPressed)
            {
                _game.Settings.WarnFastSpeed = false;
                _game.Settings.Save();
            }
            CloseModal();
            _game.SetRequestedTempo(index,pause);
        },true);
        confirm.Name = "ConfirmSpeed";
        row.AddChild(confirm);
    }

    internal void ShowSandboxStats()
    {
        if (_game.Sandbox == null) return;
        _game.Report.Record(_game,true);
        var body = Modal(L.T("Статистика матча")+"  ·  "+ResultChart.Clock(_game.Elapsed),new Vector2(960,570));
        ResultChart.Populate(body,_game);
        body.AddChild(UiKit.Button(L.T("Назад"),CloseModal));
    }

    public void ShowHelp()
    {
        if (_game.Finished) return;
        string K(ShortcutId id) => _game.Settings.Keys.Label(id);
        var body = Modal(L.T("Командование флотом"),new Vector2(760,620));
        if (_game.Rules.Strategic)
        {
            string goal = _game.Rules.Mode == MatchMode.Sandbox
                ? L.T("F2 — панель песочницы. Протяните ЛКМ для выбора курса. Щелчок по чужому кораблю переключает команду, ИИ остаётся включённым. Условия победы нет.")
                : _game.Rules.Mode == MatchMode.Control
                ? L.T("Удерживайте точки до 500 очков. Каждая даёт 1 очко в секунду и не приносит ресурсы.")
                : L.F("Строителем возведите шахты на рудных точках. ЛКМ по своей шахте открывает улучшения. Улучшение добычи вызывает взрыв через {0:0} с после уничтожения. Победа за вражескую базу.",Installation.BlastDelay);
            var scrollBox = new ScrollContainer { CustomMinimumSize = new Vector2(0,420),HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            body.AddChild(scrollBox);
        var instructions = UiKit.Label(goal +
                L.F("\n\n{0} — тактическая пауза. На паузе можно перемещать камеру и отдавать приказы. {1} и {2} меняют скорость от ×0,25 до ×16. Esc — меню матча. В сети паузу и скорость подтверждают все игроки.",K(ShortcutId.Pause),K(ShortcutId.Slower),K(ShortcutId.Faster)) +
                L.T("\n\nПри прямом приказе атаковать корабли остаются у цели даже без боезапаса. Для пополнения отправьте их к своей базе, верфи или ремонтной станции. При автоматическом выборе цели корабль может вернуться за боезапасом сам.") +
                L.F("\n\nЛКМ или рамка — выделить. Двойной щелчок по кораблю выбирает видимые корабли того же проекта. ПКМ — приказ, Shift+ПКМ — добавить приказ. {0} и ЛКМ — атака в пути. {1} — удержание, {2} — стоп.",K(ShortcutId.Attack),K(ShortcutId.Hold),K(ShortcutId.Stop)) +
                L.F("\n\nВыделите несколько кораблей, коротко удержите ЛКМ на свободном месте и потяните в сторону, куда должен смотреть строй. {0} включает эту команду сразу. {1}, затем ЛКМ — патруль между текущей позицией и указанной точкой.",K(ShortcutId.Formation),K(ShortcutId.Patrol)) +
                L.F("\n\nShift+1…9 — записать отряд, 1…9 — выбрать, дважды — приблизить камеру к отряду. {0} или средняя кнопка — камера, колесо — масштаб. Двойной щелчок по тревоге слева переносит камеру к событию.",_game.Settings.Keys.CameraKeys) +
                L.F("\n\nНа базе можно заказать сборщиков. Боевые корабли выпускают верфи, которые строит сборщик. Сначала возведите T1, затем T2 и T3. На панели производства можно указать количество кораблей. ПКМ по карте с выбранной верфью задаёт точку сбора. {0} — конструктор. Без выделенного строителя {1} открывает верфь.",K(ShortcutId.Designer),K(ShortcutId.Build)) +
                L.T("\n\nКнопка ∞ у чертежа повторяет его после обычной очереди на выбранных верфях этого уровня. Каждая верфь ждёт сплав на следующий корабль. Нажмите ∞ ещё раз для остановки. При смене уровня верфи повтор выключается. В конструкторе клавиша R поворачивает деталь или кисть.") +
                L.F("\n\nВыделите строителей и нажмите на значок постройки. Повторить выбор — {0} или СКМ. {1} или Esc — выйти из режима приказа. Укажите место ЛКМ или протяните ЛКМ для ряда. Shift добавляет планы в очередь. Строители работают вместе и расходуют сплав по мере работ. При нехватке сплава прогресс сохраняется.",K(ShortcutId.Build),K(ShortcutId.Cancel)) +
                L.T("\n\nЕсли в рамке нет своих кораблей, выделяются постройки. Для одинаковых построек одного уровня выберите общее улучшение. На кнопке указана цена за всю группу. Доступные улучшения подсвечены синим. Цена списывается сразу, отмена возвращает стоимость оставшейся работы. «Откатить» возвращает на предыдущую ступень. Щиты поглощают только энергетический урон. В одной точке могут пересекаться до трёх союзных полей. От пуль и снарядов защищают лазерные перехватчики. На ракету нужно три импульса.") +
                L.F("\n\nСборщик чинит свои постройки по ПКМ. Shift добавляет ремонт в очередь. Ремонтная станция автоматически чинит корабли и соседние постройки за сплав. Ремонт можно выключить. Боезапас пополняется бесплатно в том же радиусе. ПКМ задаёт приоритет. После попадания ремонт ждёт 4 секунды. {0} отправляет выделенные корабли на ремонт.",K(ShortcutId.Repair)) +
                L.F("\n\n{0} и ЛКМ — разобрать свою постройку или незавершённый чертёж. Возвращается 45% вложенного в стройку сплава. ПКМ по обломкам — собрать их. Для нескольких целей нажмите «Зачистить» [{1}] и протяните ЛКМ от центра к краю круга. Shift добавляет приказ в очередь.",K(ShortcutId.Dismantle),K(ShortcutId.Salvage)),15);
            instructions.CustomMinimumSize = new Vector2(680,0);
            instructions.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            scrollBox.AddChild(instructions);
            body.AddChild(UiKit.Button(L.T("Вернуться к игре"),CloseModal,true));
            return;
        }
        var copy = UiKit.Label(
            L.F("Захватывайте точки (+{0:0} спл./с), стройте флот и уничтожьте базу. Доход базы +{1:0}/с. Захват занимает {2:0} с.\n\n",_game.Level.PointIncome,_game.Level.BaseIncome,_game.Level.CaptureSeconds) +
            L.F("ЛКМ или рамка — выбор, Shift — добавить. ПКМ — приказ, Shift+ПКМ — маршрут. {0} — атака в пути, {1} — удержание, {2} — стоп.\n\n",K(ShortcutId.Attack),K(ShortcutId.Hold),K(ShortcutId.Stop)) +
            L.F("{0} или средняя кнопка — камера, колесо — масштаб. {1} — к выделению, {2} — к базе. Ctrl+A — весь флот. Ctrl+1…9 — создать отряд, 1…9 — выбрать.\n\n",_game.Settings.Keys.CameraKeys,K(ShortcutId.Focus),K(ShortcutId.Home)) +
            L.F("{0} — конструктор, {1} — верфь, {2} — вторая верфь, {3} — ремонт. {4} — пауза, {5} и {6} — скорость, Esc — меню.\n\n",K(ShortcutId.Designer),K(ShortcutId.Build),K(ShortcutId.Yard),K(ShortcutId.Repair),K(ShortcutId.Pause),K(ShortcutId.Slower),K(ShortcutId.Faster)) +
            L.T("Конструктор. ЛКМ добавляет блок, ПКМ удаляет, R поворачивает. Пушки расходуют боезапас, лазеры и щиты — энергию. Пополняйте запасы у базы и верфей. Ремонт возвращает утраченные блоки за сплав."),15);
        copy.AutowrapMode = TextServer.AutowrapMode.WordSmart; copy.CustomMinimumSize = new Vector2(680,0);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0,400),HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; body.AddChild(scroll); scroll.AddChild(copy);
        body.AddChild(UiKit.Button(L.T("В бой"),CloseModal,true));
        body.AddChild(UiKit.Button(L.T("Новый матч"),_game.Restart));
    }
    public void ShowResult(bool victory)
    {
        if (_game.Network.Dedicated) return;
        var body = Modal(victory ? L.T("Победа") : L.T("Поражение"),new Vector2(960,0));
        body.AddThemeConstantOverride("separation",10);
        var title = body.GetChild<Label>(0);
        body.RemoveChild(title);
        var header = UiKit.Row(18);
        body.AddChild(header);
        header.AddChild(title);
        title.AddThemeColorOverride("font_color",victory ? new Color(VisualStyle.Dark ? "56dfbb":"158066") : ModuleCatalog.Red);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(UiKit.Label($"{L.T(_game.Level.Title)}    /    {ResultChart.Clock(_game.Elapsed)}",16,UiKit.Muted));
        float score = _game.World.Bases.Where(b => _game.Rules.Allied(b.Team,_game.LocalTeam)).Sum(b => _game.Strategy.Score[(int)b.Team]);
        string reason = _game.Rules.Mode == MatchMode.Control ? L.F("Контроль сектора   ·   Ваша команда набрала {0:0} очков",score)
            : victory ? L.T("Все базы противника уничтожены") : L.T("Ваша команда потеряла все базы");
        body.AddChild(UiKit.Label(L.F("{0}    ·    Заработано за матч  {1:N0} спл.",reason,_game.Report.Final.Sides[(int)_game.LocalTeam].Earned),15));
        ResultChart.Populate(body,_game);
        var footer = UiKit.Row(10);
        body.AddChild(footer);
        footer.Alignment = BoxContainer.AlignmentMode.End;
        if (!_game.Network.InMatch) footer.AddChild(UiKit.Button(L.T("Повторить уровень"),_game.Restart));
        footer.AddChild(UiKit.Button(L.T("Главное меню"),_game.ReturnToMainMenu,true));
    }
    public override void _Process(double delta)
    {
        if (_game == null) return;
        float dt = GameManager.RealDelta(delta);
        _noticeTime -= dt; _notice.Visible = _noticeTime > 0 && !_game.ModalOpen && _game.Network.TempoVoteId == 0;
        _clock -= dt; if (_clock > 0) return; _clock = .1f;
        RefreshTempo();
        RefreshContext();
        var team = _game.LocalTeam;
        _resources.Text = $"{_game.Economy.Resources(team):N0} {L.T(StrategicEconomy.ResourceUnit)}";
        _resources.TooltipText = L.T("Сплав · используется для строительства, выпуска кораблей и ремонта");
        _income.Text = L.F("+{0:0.#}/с",_game.Economy.Income(team));
        float score = _game.World.Bases.Where(b => _game.Rules.Allied(b.Team,team)).Sum(b => _game.Strategy.Score[(int)b.Team]);
        _territory.Text = _game.Rules.Mode == MatchMode.Control ? $"{score:0} / {MatchRules.TargetScore}"
            : _game.Rules.Mining ? L.F("Шахт: {0}",_game.Strategy.Installations.Count(s => s.Team == team && s.Kind == InstallationKind.Mine && s.Alive))
            : $"{_game.Economy.PointCount(team)} / {_game.World.Points.Count}";
        _fleet.Text = L.F("Флот {0}",_game.World.Ships.Count(s => s.Team == team));
        _time.Text = ResultChart.Clock(_game.Elapsed);
        int framesPerSecond = (int)Engine.GetFramesPerSecond();
        var net = _game.Network;
        string ping = net.InMatch && net.PingMs > 0 ? L.F(" · {0} мс",net.PingMs) : "";
        bool stalled = net.SnapshotAge > 1000;
        _fps.Text = $"{framesPerSecond} FPS{ping}" + (stalled ? L.F(" · пауза сети {0} с",net.SnapshotAge/1000) : "");
        _fps.Modulate = stalled || net.PingMs > 300 ? new Color(1f,.72f,.33f) : Colors.White;
        _fps.TooltipText = !net.InMatch ? "" : net.IsClient
            ? L.F("Пинг до сервера. Последнее обновление мира {0} мс назад.",net.SnapshotAge)
            : L.T("Максимальный пинг среди подключённых игроков.");
    }
}
