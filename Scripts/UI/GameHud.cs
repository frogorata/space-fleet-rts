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
    private Node2D[] _listedStructures = Array.Empty<Node2D>();
    private YardCards? _yardCards;
    private ShipyardPanel? _classicYard;
    private Minimap _mini = null!;
    private SquadBar _squads = null!;

    private Button _pauseButton = null!;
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
        var alerts = new TacticalAlerts { Position = new Vector2(16,123),MouseFilter = Control.MouseFilterEnum.Ignore };
        _battle.AddChild(alerts); alerts.Initialize(game);
        _notice = UiKit.Label("",14,ModuleCatalog.Blue);
        _notice.Position = new Vector2(17,77); _notice.Size = new Vector2(700,42);
        _notice.AutowrapMode = TextServer.AutowrapMode.WordSmart; _battle.AddChild(_notice);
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
        var row = UiKit.Row(13);
        row.MouseFilter = Control.MouseFilterEnum.Ignore; _top.AddChild(row);
        _resources = UiKit.Label("",18,ModuleCatalog.Blue); row.AddChild(_resources);
        _income = UiKit.Label("",12,UiKit.Muted); row.AddChild(_income);
        _territory = UiKit.Label("",14); row.AddChild(_territory);
        _fleet = UiKit.Label("",12,UiKit.Muted); row.AddChild(_fleet);
        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddChild(spacer);
        _time = UiKit.Label("00:00",15,UiKit.Muted); row.AddChild(_time);
        _fps = UiKit.Label("— FPS",12,UiKit.Muted);
        _fps.Name = "FrameRate";
        _fps.MouseFilter = Control.MouseFilterEnum.Pass;
        _fps.CustomMinimumSize = new Vector2(57,0);
        row.AddChild(_fps);
        _pauseButton = UiKit.Button("Пауза",_game.TogglePause); row.AddChild(_pauseButton);
        var help = UiKit.Button("",ShowHelp);
        _game.Settings.Keys.Track(help,() => help.Text = _game.Settings.Keys.Label(ShortcutId.Help));
        row.AddChild(help);
    }

    private void BuildContext()
    {
        _context = new PanelContainer { Name = "SelectionActions",AnchorLeft = 1,AnchorRight = 1,OffsetTop = 75,OffsetRight = -16 };
        _context.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","dce5f0",8,9));
        _battle.AddChild(_context);
        var sidebar = UiKit.Column(6); _context.AddChild(sidebar);
        _contextTitle = UiKit.Label("",18); sidebar.AddChild(_contextTitle);
        _contextInfo = UiKit.Label("",12,UiKit.Muted); _contextInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart; sidebar.AddChild(_contextInfo);
        _contextScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Reserve,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        sidebar.AddChild(_contextScroll);
        var actions = UiKit.Column(6); actions.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; _contextScroll.AddChild(actions);
        _shipActions = UiKit.Column(5); actions.AddChild(_shipActions);
        var input = _game.InputController;
        var keys = _game.Settings.Keys;
        AddShipActionRow(keys.Button("Атака",ShortcutId.Attack,input.SetAttackMode),keys.Button("Патруль",ShortcutId.Patrol,input.StartPatrol));
        AddShipActionRow(keys.Button("Линия",ShortcutId.Formation,input.StartFormation),keys.Button("Стоп",ShortcutId.Stop,input.Stop));
        AddShipActionRow(keys.Button("Держать",ShortcutId.Hold,input.Hold),keys.Button("Ремонт",ShortcutId.Repair,input.RepairSelected));
        _dockAction = keys.Button("Принять на ремонт",ShortcutId.Repair,input.RepairSelected); actions.AddChild(_dockAction);
        if (_game.Rules.Strategic)
        {
            _construction = new ConstructionPanel(); actions.AddChild(_construction); _construction.Initialize(_game);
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
        var home = UiKit.Button("База",() =>
        {
            _game.Camera.Focus(_game.Home.Position);
            if (_game.Rules.Strategic) _game.InputController.TrySelectStructure(_game.Home.Position);
        });
        _game.Settings.Keys.Track(home,() => home.TooltipText = $"К базе [{_game.Settings.Keys.Label(ShortcutId.Home)}]"); mapHeading.AddChild(home);
        _yardShortcut = UiKit.Button("Верфь",ShowYard);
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
        bool compact = _game.Settings.CompactHud;
        _context.OffsetLeft = compact ? -320 : -372;
        _mapCard.OffsetLeft = compact ? -265 : -327;
        _mapCard.OffsetTop = compact ? -196 : -240;
        _mini.CustomMinimumSize = new Vector2(compact ? 230 : 290,compact ? 126 : 170);
        _top.OffsetRight = compact ? 640 : _battle.Size.X - 16;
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
                s.Kind != targets[0].Kind || s.Upgrade != targets[0].Upgrade || s.Pending != targets[0].Pending))
                targets = Array.Empty<Installation>();
        }
        _structureList.Visible = group;
        if (group)
        {
            var members = input.Structures.Cast<Node2D>().Concat(input.SelectedYards)
                .Concat(station == null ? Array.Empty<Node2D>() : new Node2D[] { station })
                .Where(GodotObject.IsInstanceValid).ToArray();
            if (!_listedStructures.SequenceEqual(members))
            {
                _listedStructures = members;
                UiKit.Clear(_structureList);
                foreach (var member in members)
                    _structureList.AddChild(UiKit.Button("",() =>
                    {
                        if (GodotObject.IsInstanceValid(member)) input.TrySelectStructure(member.Position);
                    }));
            }
            for (int i = 0; i < members.Length; i++)
                _structureList.GetChild<Button>(i).Text = members[i] switch
                {
                    Installation s => $"{s.Title} · {s.Hp:0} HP",
                    Shipyard y => $"Верфь T{y.Tier} · {y.YardNumber:00}",
                    _ => "База"
                };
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
        _yardShortcut.Text = hasBuilder ? "Верфь" : $"Верфь [{_game.Settings.Keys.Label(ShortcutId.Build)}]";
        bool build = hasBuilder || targets.Length > 0;
        if (_construction != null)
        {
            _construction.Visible = build;
            _construction.ShowActions(targets,hasBuilder);
        }
        var production = yard ?? station?.Production;
        if (_yardCards != null) { _yardCards.Visible = production != null; _yardCards.SelectYard(production); }
        if (_classicYard != null) _classicYard.Visible = yard != null;
        _contextTitle.Text = group ? $"Постройки · {count}" : input.SelectedYards.Count > 1 ? $"Верфи · {input.SelectedYards.Count}"
            : yard != null ? $"Верфь T{yard.Tier} · {yard.YardNumber:00}"
            : installation != null ? installation.Title
            : dock != null ? "Ремонтная станция" : station != null ? "База"
            : ships.Length == 1 ? ships[0].BlueprintName : $"Корабли · {ships.Length}";
        _contextInfo.Text = installation != null ? $"{installation.Hp:0}/{installation.MaxHp:0} HP"
            : yard != null ? ""
            : dock != null ? $"{dock.Status} · очередь {dock.Waiting}"
            : station != null ? $"{station.Hp:0}/{station.MaxHp:0} HP"
            : ships.Length == 0 ? "" : $"{ships.Sum(s => s.Hp):0} HP · {ships.Sum(s => s.Stats.Dps):0} DPS";
        if (installation?.Income > 0) _contextInfo.Text += $" · +{installation.Income:0} спл./с";
        if (installation?.ShieldCapacity > 0) _contextInfo.Text += $"\nЩит {installation.Shield:0}/{installation.ShieldCapacity:0} · радиус {installation.ShieldRadius:0}";
        if (installation != null && dock != null) _contextInfo.Text += $"\n{dock.Status} · радиус {RepairDock.ServiceRadius:0}\nПриоритет — ПКМ по кораблю или постройке";
        if (group) _contextInfo.Text = targets.Length > 1 ? $"{targets[0].Title} ×{count} · {targets.Sum(s => s.Hp):0} HP"
            : "Выберите постройку для управления";
        if (ships.Length > 0 && !_game.Settings.CompactHud)
            _contextInfo.Text += $"\nБоезапас {ships.Sum(s => s.Ammo):0} · энергия {ships.Sum(s => s.Energy):0} · щит {ships.Sum(s => s.Shield):0}";
        if (hasBuilder) _contextInfo.Text += $"\nСтройка · {ships.Sum(s => s.BuildPower):0} P/с";
        int empty = ships.Count(s => s.OutOfAmmo);
        if (empty > 0) _contextInfo.Text += $"\nБез боезапаса · {empty} из {ships.Length}. Пополнение у базы или верфи.";
        _contextInfo.Visible = _contextInfo.Text.Length > 0;
        _contextScroll.Visible = group || _shipActions.Visible || _dockAction.Visible || build || production != null;
        float available = _battle.Size.Y + _mapCard.OffsetTop - _context.OffsetTop - 10;
        var common = targets.FirstOrDefault();
        int improvementActions = common == null ? 0 : common.Pending != null ? 2
            : InstallationUpgrades.For(common.Kind).Count(o => o.Parent == common.Upgrade) + (common.UpgradeInfo == null ? 0 : 1);
        if (group) improvementActions += count;
        float desired = production != null ? YardPanelHeight(production) + 47 * improvementActions
            : hasBuilder ? 385 : _shipActions.Visible ? 220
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
        if (yard == null) { Notify("Выберите сборщика и постройте верфь T1."); return; }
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
        var body = Modal($"Верфь T{tier} · слот {slot + 1}",new Vector2(830,600));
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
            var name = UiKit.Label(design.Name,14);
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; heading.AddChild(name);
            var stats = design.Stats();
            column.AddChild(UiKit.Label($"{stats.Cost} рес. · {stats.Hp:0} HP · {stats.Dps:0} DPS",12,UiKit.Muted));
            var assign = UiKit.Button(design.Id == current.Id ? "В этом слоте" : "Назначить",() =>
            {
                if (_game.Library.AssignSlot(design,tier,slot)) CloseModal();
                else error.Text = _game.Library.LastError;
            });
            assign.Disabled = design.Id == current.Id; column.AddChild(assign);
        }
        var footer = UiKit.Row(8); body.AddChild(footer);
        footer.AddChild(UiKit.Button("Создать новый",() => EditYardSlot(null,tier,slot,OpenLibrary),true));
        footer.AddChild(UiKit.Button("Назад",CloseModal));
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
    public void ShowHelp()
    {
        if (_game.Finished) return;
        string K(ShortcutId id) => _game.Settings.Keys.Label(id);
        var body = Modal("Командование флотом",new Vector2(760,620));
        if (_game.Rules.Strategic)
        {
            string goal = _game.Rules.Mode == MatchMode.Sandbox
                ? "В песочнице можно строить и испытывать корабли без противника и цели на победу."
                : _game.Rules.Mode == MatchMode.Control
                ? "Удерживайте точки до 500 очков. Каждая даёт 1 очко в секунду и не приносит ресурсы."
                : $"Строителем возведите шахты на рудных точках. ЛКМ по своей шахте открывает улучшения. Улучшение добычи вызывает взрыв через {Installation.BlastDelay:0} с после уничтожения. Победа за вражескую базу.";
            var scrollBox = new ScrollContainer { CustomMinimumSize = new Vector2(0,420),HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            body.AddChild(scrollBox);
            var instructions = UiKit.Label(goal +
                "\n\nПри прямом приказе атаковать корабли остаются у цели даже без боезапаса. Для пополнения отправьте их к своей базе или верфи. При автоматическом выборе цели корабль может вернуться за боезапасом сам." +
                $"\n\nЛКМ или рамка — выделить. Двойной щелчок по кораблю выбирает видимые корабли того же проекта. ПКМ — приказ, Shift+ПКМ — добавить приказ. {K(ShortcutId.Attack)} и ЛКМ — атака в пути. {K(ShortcutId.Hold)} — удержание, {K(ShortcutId.Stop)} — стоп." +
                $"\n\nВыделите несколько кораблей, коротко удержите ЛКМ на свободном месте и потяните в сторону, куда должен смотреть строй. {K(ShortcutId.Formation)} включает эту команду сразу. {K(ShortcutId.Patrol)}, затем ЛКМ — патруль между текущей позицией и указанной точкой." +
                $"\n\nShift+1…9 — записать отряд, 1…9 — выбрать, дважды — приблизить камеру к отряду. {_game.Settings.Keys.CameraKeys} или средняя кнопка — камера, колесо — масштаб. Двойной щелчок по тревоге слева переносит камеру к событию." +
                $"\n\nНа базе можно заказать сборщиков. Боевые корабли выпускают верфи, которые строит сборщик. Сначала возведите T1, затем T2 и T3. На панели производства можно указать количество кораблей. ПКМ по карте с выбранной верфью задаёт точку сбора. {K(ShortcutId.Designer)} — конструктор. Без выделенного строителя {K(ShortcutId.Build)} открывает верфь." +
                $"\n\nКнопка ∞ у чертежа повторяет его после обычной очереди на выбранных верфях этого уровня. Каждая верфь ждёт сплав на следующий корабль. Нажмите ∞ ещё раз для остановки. При смене уровня верфи повтор выключается. В конструкторе клавиша R поворачивает деталь или кисть." +
                $"\n\nВыделите строителей, выберите постройку справа и нажмите {K(ShortcutId.Build)}. {K(ShortcutId.Cancel)} или Esc — выйти из режима приказа. Укажите место ЛКМ или протяните ЛКМ для ряда. Shift добавляет планы в очередь. Строители работают вместе и расходуют сплав по мере работ. При нехватке сплава прогресс сохраняется." +
                $"\n\nЕсли в рамке нет своих кораблей, выделяются постройки. Для одинаковых построек одного уровня выберите общее улучшение. На кнопке указана цена за всю группу. Доступные улучшения подсвечены синим. Цена списывается сразу, отмена возвращает стоимость оставшейся работы. «Откатить» возвращает на предыдущую ступень. В одной точке могут пересекаться до трёх союзных щитовых полей." +
                $"\n\nСборщик чинит свои постройки по ПКМ. Shift добавляет ремонт в очередь. Ремонтная станция автоматически чинит корабли и соседние постройки за сплав. ПКМ задаёт приоритет. После попадания ремонт ждёт 4 секунды. {K(ShortcutId.Repair)} отправляет выделенные корабли на ремонт." +
                $"\n\n{K(ShortcutId.Dismantle)} и ЛКМ — разобрать свою постройку или незавершённый чертёж. Возвращается 45% вложенного в стройку сплава. ПКМ по обломкам — собрать их. Для нескольких целей нажмите «Зачистить» [{K(ShortcutId.Salvage)}] и протяните ЛКМ от центра к краю круга. Shift добавляет приказ в очередь.",15);
            instructions.CustomMinimumSize = new Vector2(680,0);
            instructions.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            scrollBox.AddChild(instructions);
            body.AddChild(UiKit.Button("Вернуться к игре",CloseModal,true));
            return;
        }
        var copy = UiKit.Label("ЦЕЛЬ\nЗахватите точки (+8 ресурсов/с), постройте флот и уничтожьте базу врага.\nБазовый доход +10/с. Захват занимает 8 с; спорные точки не захватываются.\n\nУПРАВЛЕНИЕ\nЛКМ — выбор; рамка — несколько; Shift — добавить/убрать.\nПКМ — движение, либо атака корабля/базы противника.\nQ, затем ЛКМ — атака в пути. H — удержание. X — остановка.\nWASD / средняя кнопка — камера; колесо — масштаб.\nCtrl+A — весь флот. F — фокус выделения. Home — база.\nCtrl+1…9 — записать группу; 1…9 — выбрать группу.\nTab — конструктор; B — верфь; Space/Esc — пауза; F11 — полный экран.\n\nКОНСТРУКТОР\nЛКМ — добавить; ПКМ — удалить; R — поворот; 1…6 — тип детали.\nСохраняйте под разными именами, чтобы создавать новые чертежи.\nОружию нужна опора из корпуса или брони. Максимум 40 модулей.\n\nБОЙ\nКорабли стреляют автоматически. Лазер работает в секторе ±28°.\nБатареи ускоряют перезарядку. Потеря корпуса может отсечь детали.\nЛёгкие корабли быстрее и дешевле; тяжёлые живучее и мощнее.",15);
        copy.Text = copy.Text.Replace("+8 ресурсов/с",$"+{_game.Level.PointIncome:0} ресурсов/с")
            .Replace("Базовый доход +10/с",$"Базовый доход +{_game.Level.BaseIncome:0}/с")
            .Replace("Захват занимает 8 с",$"Захват занимает {_game.Level.CaptureSeconds:0} с")
            .Replace("Tab — конструктор; B — верфь; Space/Esc","Tab — конструктор; B — верфь; V — вторая верфь (2000).\nSpace/Esc");
        copy.Text = copy.Text.Replace("1…6 — тип детали","1…9, 0 — тип детали")
            .Replace("Ctrl+1…9 — записать группу; 1…9 — выбрать группу.","Ctrl+1…9 — записать группу; Ctrl+Shift+1…9 — дополнить.\n1…9 — выбрать, дважды — камера. Shift+ПКМ — очередь точек.\nЛКМ по верфи — выбрать её; R или ПКМ по ремонтной верфи — ремонт.")
            .Replace("Лёгкие корабли быстрее и дешевле; тяжёлые живучее и мощнее.","Значки при отдалении можно отключить в настройках.\nРемонтная верфь восстанавливает 80 HP/с и утраченные модули.\nЦена полного ремонта детали — половина её цены, списание постепенно.\nПод огнём ремонт приостанавливается; жёлтый ! означает потерю оружия.")
            .Replace("Сохраняйте под разными именами, чтобы создавать новые чертежи.","Имя + «Сохранить изменения» — переименовать выбранный чертёж.\n«Сохранить копию» — отдельный чертёж; «Удалить…» — удалить из библиотеки.")
            .Replace("Батареи ускоряют перезарядку. Потеря корпуса может отсечь детали.","Пушки, ракетницы и зенитки расходуют боезапас. Он пополняется у своих баз и готовых верфей.\nЛазерам и щитам нужны батареи. Зенитки в первую очередь сбивают ракеты.\nЩит поглощает попадания и восстанавливается за энергию после 4 с без урона.\nАстероиды блокируют движение и выстрелы. Корабли прокладывают обход.");
        copy.Text = copy.Text.Replace("Q, затем",$"{K(ShortcutId.Attack)}, затем").Replace("H — удержание. X",$"{K(ShortcutId.Hold)} — удержание. {K(ShortcutId.Stop)}")
            .Replace("WASD",_game.Settings.Keys.CameraKeys).Replace("F — фокус выделения. Home",$"{K(ShortcutId.Focus)} — фокус выделения. {K(ShortcutId.Home)}")
            .Replace("Tab — конструктор; B — верфь; V",$"{K(ShortcutId.Designer)} — конструктор, {K(ShortcutId.Build)} — верфь, {K(ShortcutId.Yard)}")
            .Replace("Space/Esc",$"{K(ShortcutId.Pause)}/Esc").Replace("R или ПКМ",$"{K(ShortcutId.Repair)} или ПКМ");
        copy.AutowrapMode = TextServer.AutowrapMode.WordSmart; copy.CustomMinimumSize = new Vector2(680,0);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0,400),HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; body.AddChild(scroll); scroll.AddChild(copy);
        body.AddChild(UiKit.Button("В бой",CloseModal,true));
        body.AddChild(UiKit.Button("Новый матч",_game.Restart));
    }
    public void ShowResult(bool victory)
    {
        if (_game.Network.Dedicated) return;
        var body = Modal(victory ? "Победа" : "Поражение",new Vector2(960,0));
        body.AddThemeConstantOverride("separation",10);
        var title = body.GetChild<Label>(0);
        body.RemoveChild(title);
        var header = UiKit.Row(18);
        body.AddChild(header);
        header.AddChild(title);
        title.AddThemeColorOverride("font_color",victory ? new Color(VisualStyle.Dark ? "56dfbb":"158066") : ModuleCatalog.Red);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(UiKit.Label($"{_game.Level.Title}    /    {ResultChart.Clock(_game.Elapsed)}",16,UiKit.Muted));
        float score = _game.World.Bases.Where(b => _game.Rules.Allied(b.Team,_game.LocalTeam)).Sum(b => _game.Strategy.Score[(int)b.Team]);
        string reason = _game.Rules.Mode == MatchMode.Control ? $"Контроль сектора   ·   Ваша команда набрала {score:0} очков"
            : victory ? "Все базы противника уничтожены" : "Ваша команда потеряла все базы";
        body.AddChild(UiKit.Label($"{reason}    ·    Заработано за матч  {_game.Report.Final.Sides[(int)_game.LocalTeam].Earned:N0} спл.",15));
        ResultChart.Populate(body,_game);
        var footer = UiKit.Row(10);
        body.AddChild(footer);
        footer.Alignment = BoxContainer.AlignmentMode.End;
        if (!_game.Network.InMatch) footer.AddChild(UiKit.Button("Повторить уровень",_game.Restart));
        footer.AddChild(UiKit.Button("Главное меню",_game.ReturnToMainMenu,true));
    }
    public override void _Process(double delta)
    {
        if (_game == null) return;
        _noticeTime -= (float)delta; _notice.Visible = _noticeTime > 0 && !_game.ModalOpen;
        _pauseButton.Text = _game.ManualPause ? "Продолжить" : "Пауза";
        _clock -= (float)delta; if (_clock > 0) return; _clock = .1f;
        RefreshContext();
        var team = _game.LocalTeam;
        _resources.Text = $"{_game.Economy.Resources(team):N0} {StrategicEconomy.ResourceUnit}";
        _resources.TooltipText = "Сплав · используется для строительства, выпуска кораблей и ремонта";
        _income.Text = $"+{_game.Economy.Income(team):0.#}/с";
        float score = _game.World.Bases.Where(b => _game.Rules.Allied(b.Team,team)).Sum(b => _game.Strategy.Score[(int)b.Team]);
        _territory.Text = _game.Rules.Mode == MatchMode.Control ? $"{score:0} / {MatchRules.TargetScore}"
            : _game.Rules.Mining ? $"Шахт: {_game.Strategy.Installations.Count(s => s.Team == team && s.Kind == InstallationKind.Mine && s.Alive)}"
            : $"{_game.Economy.PointCount(team)} / {_game.World.Points.Count}";
        _fleet.Text = $"Флот {_game.World.Ships.Count(s => s.Team == team)}";
        _time.Text = TimeSpan.FromSeconds(_game.Elapsed).ToString(@"mm\:ss");
        int framesPerSecond = (int)Engine.GetFramesPerSecond();
        var net = _game.Network;
        string ping = net.InMatch && net.PingMs > 0 ? $" · {net.PingMs} мс" : "";
        bool stalled = net.SnapshotAge > 1000;
        _fps.Text = $"{framesPerSecond} FPS{ping}" + (stalled ? $" · пауза сети {net.SnapshotAge/1000} с" : "");
        _fps.Modulate = stalled || net.PingMs > 300 ? new Color(1f,.72f,.33f) : Colors.White;
        _fps.TooltipText = !net.InMatch ? "" : net.IsClient
            ? $"Пинг до сервера. Последнее обновление мира {net.SnapshotAge} мс назад."
            : "Максимальный пинг среди подключённых игроков.";
    }
}
