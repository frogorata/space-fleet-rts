using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class ShipDesigner : Control
{
    private GameManager _game = null!;
    private DesignerGrid _grid = null!;
    private LineEdit _name = null!;
    private OptionButton _saved = null!;
    private OptionButton _tier = null!;
    private bool Strategic => _game.Rules.Strategic || _game.MainMenuOpen;
    private Blueprint[] _shown = System.Array.Empty<Blueprint>();
    private readonly Label[] _values=new Label[12];
    private readonly Control[] _statRows=new Control[12];
    private ProgressBar _cells=null!,_budget=null!;
    private readonly Button[] _tabs=new Button[4];
    private readonly System.Collections.Generic.Dictionary<ModuleKind,Control> _groups=new();
    private int _category;
    private readonly ModuleKind[] _recent={ModuleKind.Hull,ModuleKind.Hull,ModuleKind.Engine,ModuleKind.Turret};
    private ScrollContainer _palette=null!;
    private Label _partName=null!;
    private Label _validation = null!, _description = null!, _rotation = null!, _count = null!;
    private Button _save = null!, _copy = null!, _delete = null!;
    private ConfirmationDialog _deleteDialog = null!;
    private string? _editingId, _pendingDeleteId;
    private readonly System.Collections.Generic.Dictionary<ModuleKind,Button> _moduleButtons = new();
    private readonly System.Collections.Generic.Dictionary<ModuleKind,Control> _rows = new();
    private int? _yardTier, _yardSlot;
    private Action? _returnToLibrary;
    private Button _undo=null!, _redo=null!, _trial=null!;
    private OptionButton _layer=null!;
    private int _trialPid=-1;
    private bool _loading;
    public void Initialize(GameManager game)
    {
        _game = game; UiKit.Fill(this);
        var sky=new MenuBackdrop();
        AddChild(sky); UiKit.Fill(sky);
        VisibilityChanged+=()=>sky.Visible=_game.MainMenuOpen;
        var shade = new ColorRect { Color = new Color("0208119c") }; UiKit.Fill(shade); AddChild(shade);
        var center = new CenterContainer(); UiKit.Fill(center); AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(1120,790) }; UiKit.Frame(panel,20); center.AddChild(panel);
        var column = UiKit.Column(9); panel.AddChild(column);
        var header = UiKit.Row(); column.AddChild(header);
        var title = UiKit.Heading(L.T("Конструктор кораблей")); title.SizeFlagsHorizontal = SizeFlags.ExpandFill; header.AddChild(title);
        _undo=UiKit.Button("↶",()=>_grid.History(false));
        _redo=UiKit.Button("↷",()=>_grid.History(true));
        _undo.TooltipText=L.T("Отменить [Ctrl+Z]"); _redo.TooltipText=L.T("Повторить [Ctrl+Y]");
        header.AddChild(_undo); header.AddChild(_redo);
        _layer=new OptionButton { FocusMode=FocusModeEnum.None, Name="DesignLayer" };
        foreach (var label in new[] { L.T("Чертёж"),L.T("Прочность блоков"),L.T("Секторы огня"),L.T("Связность"),L.T("Предпросмотр") }) _layer.AddItem(label);
        _layer.ItemSelected+=index=>_grid.SetLayer((DesignerGrid.Layer)index);
        header.AddChild(_layer);
        _trial=UiKit.Button(L.T("Испытать корабль"),LaunchTrial,true);
        _trial.Name="TestBlueprint";
        _trial.Visible=!game.IsDesignerTrial;
        _trial.TooltipText=L.T("Открыть черновик с мишенью в отдельном окне. Сохранять чертёж не нужно.");
        header.AddChild(_trial);
        header.AddChild(UiKit.Button(L.T("Закрыть [Esc]"),game.Hud.CloseModal));
        var files = UiKit.Row(8); column.AddChild(files);
        _saved = new OptionButton { Name = "SavedBlueprints",CustomMinimumSize = new Vector2(300,40),SizeFlagsHorizontal = SizeFlags.ExpandFill,FocusMode = FocusModeEnum.None }; files.AddChild(_saved);
        _saved.AddThemeConstantOverride("icon_max_width",48); _saved.AddThemeConstantOverride("h_separation",10);
        _saved.ItemSelected += i => { if (!_loading) LoadBlueprint(_shown[(int)i]); };
        _tier = new OptionButton { FocusMode = FocusModeEnum.None,TooltipText = L.T("Класс корабля") }; files.AddChild(_tier);
        foreach (string tier in new[] { "T1","T2","T3" }) _tier.AddItem(tier);
        _tier.ItemSelected += index =>
        {
            _grid.Blueprint.Tier = (int)index + 1;
            _grid.Blueprint.SetProductionSlots(Array.Empty<int>());
            RefreshTier(); RefreshSaved(); UpdateStats();
        };
        var create = UiKit.Button(L.T("Новый"),NewBlueprint); create.Name = "NewBlueprint"; files.AddChild(create);
        _copy = UiKit.Button(L.T("Сохранить копию"),SaveCopy); _copy.Name = "CopyBlueprint"; files.AddChild(_copy);
        _delete = UiKit.Button(L.T("Удалить…"),RequestDelete); _delete.Name = "DeleteBlueprint"; files.AddChild(_delete);
        var editName = UiKit.Row(8); column.AddChild(editName);
        _name = new LineEdit { Name = "BlueprintName",PlaceholderText = L.T("Название чертежа"),MaxLength = 28,SizeFlagsHorizontal = SizeFlags.ExpandFill }; editName.AddChild(_name);
        _name.TextChanged += text => { if (!_loading) { _grid.Blueprint.Name = text; UpdateStats(); } };
        _save = UiKit.Button(L.T("Сохранить изменения"),Save,true); _save.Name = "SaveBlueprint"; editName.AddChild(_save);
        var body = UiKit.Row(18); column.AddChild(body);
        var rack=UiKit.Column(7);
        rack.CustomMinimumSize=new Vector2(284,0);
        body.AddChild(rack);
        rack.AddChild(UiKit.Heading(L.T("МОДУЛИ"),2));
        var tabs=UiKit.Row(3);
        rack.AddChild(tabs);
        var categories=new[]{L.T("Все"),L.T("Корпус"),L.T("Системы"),L.T("Оружие")};
        for(int i=0;i<categories.Length;i++)
        {
            int index=i;
            var tab=_tabs[i]=UiKit.Button(categories[i],()=>Filter(index));
            tab.ToggleMode=true;
            tab.Name="PartsTab"+i;
            tab.AddThemeFontSizeOverride("font_size",12);
            tab.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            tabs.AddChild(tab);
        }
        _tabs[0].SetPressedNoSignal(true);
        _palette = new ScrollContainer { Name="ModulePalette",CustomMinimumSize = new Vector2(284,310),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,SizeFlagsVertical = SizeFlags.ExpandFill };
        rack.AddChild(_palette);
        var palette=UiKit.Column(4);
        palette.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        _palette.AddChild(palette);
        ModuleKind[] paletteOrder =
        {
            ModuleKind.Cockpit, ModuleKind.Hull, ModuleKind.HeavyHull, ModuleKind.Armor, ModuleKind.HeavyArmor,
            ModuleKind.ArmorCorner, ModuleKind.ArmorSlope, ModuleKind.ArmorRampBase, ModuleKind.ArmorRampTip,
            ModuleKind.ArmorWedge, ModuleKind.ArmorBevel, ModuleKind.ArmorFin,
            ModuleKind.Engine, ModuleKind.Battery, ModuleKind.Ammo, ModuleKind.Fabricator, ModuleKind.Shield, ModuleKind.Interceptor,
            ModuleKind.Turret, ModuleKind.Cannon, ModuleKind.Artillery, ModuleKind.Flak,
            ModuleKind.Blaster, ModuleKind.TwinBlaster, ModuleKind.Laser, ModuleKind.Railgun, ModuleKind.Missile
        };
        foreach (var kind in paletteOrder)
        {
            string group = kind switch
            {
                ModuleKind.Hull => L.T("Каркас и броня"), ModuleKind.Engine => L.T("Системы"),
                ModuleKind.Turret => L.T("Кинетика"), ModuleKind.Blaster => L.T("Энергетическое"),
                ModuleKind.Missile => L.T("Ракетное"), _ => ""
            };
            if (group != "")
            {
                var heading=UiKit.Label(group.ToUpperInvariant(),12,UiKit.Muted);
                _groups.Add(kind,heading);
                palette.AddChild(heading);
            }
            var local = kind; var definition = ModuleCatalog.Get(kind);
            var size = ModuleCatalog.Size(kind);
            string dimensions = size.X > 1 ? $" {size.X}×{size.Y}" : "";
            var button = UiKit.Button(L.T(definition.DisplayName)+dimensions,() => Choose(local));
            button.Name="Part"+kind;
            button.ToggleMode=true;
            var cost=UiKit.Label(definition.Cost.ToString(),13,VisualStyle.Amber);
            cost.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            cost.OffsetRight=-10;
            cost.HorizontalAlignment=HorizontalAlignment.Right;
            cost.VerticalAlignment=VerticalAlignment.Center;
            button.AddChild(cost);
            button.AddThemeFontSizeOverride("font_size",13);
            button.Alignment = HorizontalAlignment.Left; button.TooltipText = L.T(definition.DisplayName) + "\n" + L.T(definition.Description);
            if (definition.Damage > 0) button.TooltipText += "\n" + L.F("Урон {0} · Дальность {1} · Интервал {2} с",definition.Damage,definition.Range,definition.Reload);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var line = UiKit.Row(6); palette.AddChild(line); _rows.Add(kind,line);
            var preview = new ModuleThumbnail { Kind = kind,CustomMinimumSize = new Vector2(32,32),MouseFilter = MouseFilterEnum.Ignore,TooltipText = button.TooltipText };
            line.AddChild(preview); line.AddChild(button); _moduleButtons.Add(kind,button);
        }
        rack.AddChild(new HSeparator());
        _partName=UiKit.Label("",15,UiKit.Mint); rack.AddChild(_partName);
        _description=UiKit.Label("",13,UiKit.Muted);
        _description.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        _description.CustomMinimumSize=new Vector2(264,65); rack.AddChild(_description);
        _rotation=UiKit.Label("",12,UiKit.Muted); rack.AddChild(_rotation);
        var gridColumn = UiKit.Column(8); body.AddChild(gridColumn);
        _grid = new DesignerGrid(); _grid.Initialize(); _grid.DesignChanged += UpdateStats; _grid.Picked=Choose; gridColumn.AddChild(_grid);
        var tools = UiKit.Row(4); gridColumn.AddChild(tools);
        Button Tool(string text,Action? action,string tooltip)
        {
            var button = UiKit.Button(text,() => { action?.Invoke(); UpdateStats(); });
            button.AddThemeFontSizeOverride("font_size",13);
            button.TooltipText = tooltip;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            tools.AddChild(button);
            return button;
        }
        Tool(L.T("Повернуть [R]"),_grid.RotatePart,L.T("Повернуть кисть. R над деталью поворачивает её на месте."));
        Tool("↔ [F]",() => _grid.FlipPart(true),L.T("Отразить по горизонтали. F над деталью отражает её на месте."));
        Tool("↕ [V]",() => _grid.FlipPart(false),L.T("Отразить по вертикали. V над деталью отражает её на месте."));
        var symmetry = Tool(L.T("Симметрия"),null,L.T("Ставить и снимать парные детали по обе стороны от оси корабля."));
        symmetry.Name = "Symmetry";
        symmetry.ToggleMode = true;
        symmetry.Toggled += _grid.SetSymmetry;
        var specs = UiKit.Column(6);
        specs.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        specs.CustomMinimumSize=new Vector2(245,0);
        body.AddChild(specs);
        specs.AddChild(UiKit.Heading(L.T("ХАРАКТЕРИСТИКИ"),2));
        _count=UiKit.Label("",23); specs.AddChild(_count);
        ProgressBar Meter()
        {
            var bar=new ProgressBar { ShowPercentage=false,CustomMinimumSize=new Vector2(0,6) };
            specs.AddChild(bar);
            return bar;
        }
        _cells=Meter();
        string[] labels={L.T("Прочность"),L.T("Масса"),L.T("Скорость"),"DPS",L.T("Щит"),L.T("Боезапас"),
            L.T("Энергия"),L.T("Стройка"),L.T("Лимит щитов"),L.T("Сборка"),L.T("Стоимость"),L.T("Бюджет")};
        for(int i=0;i<labels.Length;i++)
        {
            if(i==9) specs.AddChild(new HSeparator());
            var row=UiKit.Row(4);
            _statRows[i]=row;
            var label=UiKit.Label(labels[i],14,UiKit.Muted);
            label.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            row.AddChild(label);
            _values[i]=UiKit.Label("",14,i==10 ? VisualStyle.Amber : ModuleCatalog.Ink);
            row.AddChild(_values[i]);
            specs.AddChild(row);
        }
        _budget=Meter();
        specs.AddChild(new HSeparator());
        var rules = UiKit.Label(L.T("Лимит считается по клеткам.\n2×2 занимает 4, 3×2 — 6."),13,UiKit.Muted);
        rules.AutowrapMode = TextServer.AutowrapMode.WordSmart; rules.CustomMinimumSize = new Vector2(205,0); specs.AddChild(rules);
        var front = UiKit.Label(L.T("Нос →   ЛКМ добавить\nПКМ удалить · R повернуть\nF и V отразить деталь"),12,UiKit.Muted);
        front.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        front.CustomMinimumSize = new Vector2(205,0); specs.AddChild(front);
        _validation = UiKit.Label("",13); _validation.AutowrapMode = TextServer.AutowrapMode.WordSmart; _validation.CustomMinimumSize = new Vector2(900,40); column.AddChild(_validation);
        var hint = UiKit.Label(L.T("Зажмите ЛКМ или ПКМ для рисования и стирания · Shift+ЛКМ заменить · СКМ копировать · Колесо масштаб · Стрелки сдвинуть корабль"),12,UiKit.Muted);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart; hint.CustomMinimumSize = new Vector2(900,0); column.AddChild(hint);
        _deleteDialog = new ConfirmationDialog { Name = "DeleteBlueprintDialog",Title = L.T("Удалить чертёж?"),Exclusive = true,ProcessMode = ProcessModeEnum.Always };
        AddChild(_deleteDialog); _deleteDialog.GetOkButton().Text = L.T("Удалить"); _deleteDialog.GetCancelButton().Text = L.T("Отмена");
        _deleteDialog.Confirmed += DeleteSelected; _deleteDialog.Canceled += () => _pendingDeleteId = null;
        game.Library.LibraryChanged += RefreshSaved;
        if (game.Library.Blueprints.Count > 0) LoadBlueprint(game.Library.Blueprints[0]); else NewBlueprint();
        Choose(ModuleKind.Hull); Hide();
    }
    public void Open(Blueprint? blueprint = null)
    {
        _yardTier = _yardSlot = null; _returnToLibrary = null;
        if (blueprint != null) LoadBlueprint(blueprint);
        else if (Strategic && _grid.Blueprint.Tier == 0) LoadBlueprint(FleetCatalogue.Builder());
        RefreshTier(); RefreshSaved(); UpdateStats(); Show(); _game.SetModal(true); _game.InputController.CancelMode();
    }
    public void OpenForSlot(Blueprint? blueprint,int tier,int slot,Action? back = null)
    {
        Open();
        _yardTier = tier; _yardSlot = slot; _returnToLibrary = back;
        var draft = blueprint?.Copy() ?? new Blueprint { Name = _game.Library.UniqueName(L.F("Новый T{0}",tier)),Tier = tier };
        if (BlueprintLibrary.IsStock(draft))
        {
            draft.Name = draft.DisplayName;
            draft.Id = Guid.NewGuid().ToString("N");
            draft.Name = _game.Library.UniqueName(draft.Name);
            draft.SetProductionSlots(Array.Empty<int>());
        }
        if (!draft.ProductionSlots().Contains(slot))
            draft.SetProductionSlots(draft.ProductionSlots().Append(slot));
        LoadBlueprint(draft);
    }
    public Action? TakeReturnAction()
    {
        var action = _returnToLibrary;
        _returnToLibrary = null;
        return action;
    }
    private void RefreshSaved()
    {
        _loading = true; _saved.Clear();
        _shown = Strategic
            ? _game.Library.DesignsForTier(_grid.Blueprint.Tier).ToArray()
            : _game.Library.Blueprints.Where(b => !BlueprintLibrary.IsStock(b)).ToArray();
        foreach (var b in _shown) _saved.AddIconItem(BlueprintIcons.Get(b),b.DisplayName);
        _saved.Select(System.Array.FindIndex(_shown,b => b.Id == _editingId || (b.DisplayName == _grid.Blueprint.DisplayName && _editingId == null)));
        _saved.Disabled = _saved.ItemCount == 0 || _yardSlot != null;
        if (_saved.ItemCount == 0) _saved.Text = L.T("Нет сохранённых чертежей");
        _loading = false;
    }
    private void RefreshTier()
    {
        _tier.Visible = Strategic;
        _tier.Disabled = _yardTier != null;
        if (Strategic) _tier.Select(Mathf.Clamp(_grid.Blueprint.Tier,1,3) - 1);
    }
    private void LoadBlueprint(Blueprint blueprint)
    {
        _layer.Select(0); _grid.SetLayer(DesignerGrid.Layer.Design);
        _loading = true; _grid.Blueprint = blueprint.Copy(); _name.Text = blueprint.DisplayName;
        _editingId = !BlueprintLibrary.IsStock(blueprint) && _game.Library.Blueprints.Any(b => b.Id == blueprint.Id) ? blueprint.Id : null;
        _loading = false; RefreshTier(); RefreshSaved(); _grid.QueueRedraw(); UpdateStats();
    }
    private void NewBlueprint() => LoadBlueprint(new Blueprint { Name = _game.Library.UniqueName(L.T("Мой корабль")),Tier = Strategic ? _tier.Selected + 1 : 0 });
    private void Choose(ModuleKind kind)
    {
        if (Strategic && _grid.Blueprint.Tier > 0 && _grid.Blueprint.Tier < ModuleCatalog.Tier(kind)) return;
        _grid.Brush = kind;
        _recent[Category(kind)]=kind;
        foreach (var (id,button) in _moduleButtons) button.SetPressedNoSignal(id==kind);
        if (_category!=0 && Category(kind)!=_category) Filter(Category(kind));
        var d = ModuleCatalog.Get(kind);
        string buildPower = d.BuildPower > 0 ? L.F(" · {0:0} P/с",d.BuildPower) : "";
        _partName.Text=L.T(d.DisplayName);
        _description.Text = L.F("{0:0} HP · {1:0} т{2}\n{3}",d.HitPoints,d.Mass,buildPower,L.T(d.Description));
        _grid.QueueRedraw();
        UpdateStats();
    }
    private static int Category(ModuleKind kind) =>
        ModuleCatalog.IsHull(kind) || ModuleCatalog.IsArmor(kind) || kind==ModuleKind.Cockpit ? 1 :
        ModuleCatalog.IsWeapon(kind) ? 3 : 2;
    private void Filter(int index)
    {
        _category=index;
        for(int i=0;i<_tabs.Length;i++) _tabs[i].SetPressedNoSignal(i==index);
        _palette.ScrollVertical=0;
        RefreshPalette();
        if (index!=0 && Category(_grid.Brush)!=index)
        {
            var recent=_recent[index];
            Choose(_rows[recent].Visible ? recent : _rows.First(kv=>kv.Value.Visible).Key);
        }
        Callable.From(()=>{ if (IsInsideTree() && Visible) _palette.EnsureControlVisible(_rows[_grid.Brush]); }).CallDeferred();
    }
    private void RefreshPalette()
    {
        int tier=Strategic && _grid.Blueprint.Tier>0 ? _grid.Blueprint.Tier : 3;
        foreach (var (kind,row) in _rows)
            row.Visible=ModuleCatalog.Tier(kind)<=tier && (_category==0 || Category(kind)==_category);
        foreach (var (kind,label) in _groups) label.Visible=_rows[kind].Visible;
    }
    private void UpdateStats()
    {
        var b = _grid.Blueprint; var s = b.Stats();
        _count.Text = Strategic && b.Tier > 0 ? $"T{b.Tier} · {b.CellCount}/{MatchRules.Parts(b.Tier)}" : $"{b.CellCount:00} / {ModuleCatalog.MaxModules}";
        _count.TooltipText = L.T("Занято клеток");
        int batteries = b.Modules.Count(m => m.Kind == ModuleKind.Battery);
        bool limited=Strategic && b.Tier>0;
        _cells.MaxValue=limited ? MatchRules.Parts(b.Tier) : ModuleCatalog.MaxModules;
        _cells.Value=b.CellCount;
        _count.AddThemeColorOverride("font_color",b.CellCount>_cells.MaxValue ? ModuleCatalog.Red : UiKit.Mint);
        _values[0].Text=$"{s.Hp:0}";
        _values[1].Text=L.F("{0:0} т",s.Mass);
        _values[2].Text=$"{s.Speed:0}";
        _values[3].Text=$"{s.Dps:0.0}";
        _values[4].Text=(batteries>0 ? b.Modules.Count(m=>m.Kind==ModuleKind.Shield)*180 : 0).ToString();
        _values[5].Text=(b.Modules.Count(m=>m.Kind==ModuleKind.Ammo)*120).ToString();
        _values[6].Text=(batteries*100).ToString();
        _values[9].Text=L.F("{0:0.0} с",s.BuildTime/_game.Level.ProductionSpeed);
        _values[10].Text=s.Cost.ToString();
        _budget.Visible=_statRows[8].Visible=_statRows[11].Visible=limited;
        if(limited)
        {
            _values[8].Text=MatchRules.Shields(b.Tier).ToString();
            _budget.MaxValue=MatchRules.Budget(b.Tier);
            _budget.Value=s.Cost;
            _values[11].Text=$"{s.Cost} / {_budget.MaxValue:0}";
            _values[11].AddThemeColorOverride("font_color",s.Cost>_budget.MaxValue ? ModuleCatalog.Red : UiKit.Mint);
        }
        string error = _game.Library.ValidateSave(b); _save.Disabled = error != "";
        int available = Strategic && b.Tier > 0 ? b.Tier : 3;
        RefreshPalette();
        if (ModuleCatalog.Tier(_grid.Brush) > available)
        {
            Choose(ModuleKind.Hull);
            return;
        }
        float buildPower = b.Modules.Where(m => m.Kind == ModuleKind.Fabricator).Sum(m => ModuleCatalog.Get(m.Kind).BuildPower);
        _statRows[7].Visible=buildPower>0;
        _values[7].Text=L.F("{0:0} P/с",buildPower);
        _copy.Disabled = (Strategic ? b.ValidateStrategic() : b.Validate()) != ""; _delete.Disabled = _editingId == null;
        _undo.Disabled=!_grid.CanUndo; _redo.Disabled=!_grid.CanRedo;
        _trial.Disabled=_copy.Disabled;
        _save.Text = _yardSlot != null ? L.T("Сохранить в верфь") : _editingId == null ? L.T("Сохранить чертёж") : L.T("Сохранить изменения");
        string warning = b.SupplyWarning();
        _validation.Text = error != "" ? error : warning != "" ? warning : L.T("✓ Конструкция готова к производству.");
        _validation.AddThemeColorOverride("font_color",error != "" ? ModuleCatalog.Red : warning != "" ? VisualStyle.Amber : UiKit.Mint);
        _rotation.Text = L.F("Направление кисти: {0}°",_grid.BrushRotation * 90) + (_grid.BrushMirrored ? "  ↕" : "");
    }
    private void LaunchTrial()
    {
        if (_trialPid>0 && OS.IsProcessRunning(_trialPid))
        {
            _game.Hud.Notify(L.T("Испытание уже открыто в другом окне."));
            return;
        }
        _trialPid=GameManager.LaunchDesignerTrial(_grid.Blueprint);
        if (_trialPid<=0) _game.Hud.Notify(L.T("Не удалось открыть испытание корабля."));
    }
    private void Save()
    {
        var draft = _grid.Blueprint.Copy();
        if (BlueprintLibrary.IsStock(draft))
        {
            draft.Name = draft.DisplayName;
            draft.Id = Guid.NewGuid().ToString("N");
            draft.Name = _game.Library.UniqueName(draft.Name);
        }
        if (_yardSlot is { } slot)
        {
            draft.Tier = _yardTier!.Value;
            draft.SetProductionSlots(draft.ProductionSlots().Append(slot));
        }
        if (_game.Library.Save(draft))
        {
            if (_yardSlot != null)
            {
                _returnToLibrary = null;
                _game.Hud.CloseModal();
                _game.Hud.Notify(L.F("{0} назначен в верфь",draft.Name));
                return;
            }
            LoadBlueprint(_game.Library.Blueprints.First(b => b.Id == draft.Id));
            _validation.Text = L.T("✓ Изменения сохранены. Чертёж обновлён на верфи."); _validation.AddThemeColorOverride("font_color",UiKit.Mint); _game.Hud.Notify(L.T("Чертёж сохранён: ") + _grid.Blueprint.Name);
        }
        else { _validation.Text = _game.Library.LastError; _validation.AddThemeColorOverride("font_color",ModuleCatalog.Red); }
    }
    private void SaveCopy()
    {
        var copy = _game.Library.Duplicate(_grid.Blueprint);
        if (copy != null) { LoadBlueprint(copy); _game.Hud.Notify(L.T("Создана отдельная копия: ") + copy.Name); }
        else { _validation.Text = _game.Library.LastError; _validation.AddThemeColorOverride("font_color",ModuleCatalog.Red); }
    }
    private void RequestDelete()
    {
        var blueprint = _game.Library.Blueprints.FirstOrDefault(b => b.Id == _editingId); if (blueprint == null) return;
        _pendingDeleteId = blueprint.Id; _deleteDialog.Theme = UiKit.MakeTheme();
        _deleteDialog.DialogText = L.F("Удалить «{0}» из библиотеки?\nПостроенные корабли и заказы на верфи сохранятся.",blueprint.Name);
        _deleteDialog.PopupCentered(new Vector2I(520,160));
    }
    private void DeleteSelected()
    {
        if (_pendingDeleteId == null) return;
        string id = _pendingDeleteId; _pendingDeleteId = null;
        int index = _game.Library.Blueprints.FindIndex(b => b.Id == id);
        if (!_game.Library.Delete(id)) { _validation.Text = _game.Library.LastError; _validation.AddThemeColorOverride("font_color",ModuleCatalog.Red); return; }
        if (_game.Library.Blueprints.Count > 0) LoadBlueprint(_game.Library.Blueprints[Mathf.Clamp(index,0,_game.Library.Blueprints.Count - 1)]); else NewBlueprint();
        _game.Hud.Notify(L.T("Чертёж удалён из библиотеки."));
    }
    public override void _Input(InputEvent @event)
    {
        // Consume arrows before Godot moves keyboard focus from the grid to the name field.
        if (@event is not InputEventKey { Pressed: true } k || !IsVisibleInTree()) return;
        var key = GameBindings.Physical(k);
        if (key is not (Key.Left or Key.Right or Key.Up or Key.Down)) return;
        var focus = GetViewport().GuiGetFocusOwner();
        if (focus != null && focus != _grid) return;
        GetViewport().SetInputAsHandled();
        if (k.Echo || _layer.Selected == (int)DesignerGrid.Layer.Preview) return;
        _grid.ShiftDesign(key switch
        {
            Key.Left => Vector2I.Left, Key.Right => Vector2I.Right,
            Key.Up => Vector2I.Up, _ => Vector2I.Down
        });
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || GetViewport().GuiGetFocusOwner() is LineEdit) return;
        if (@event is not InputEventKey { Pressed: true, Echo: false } k) return;
        var key = GameBindings.Physical(k);
        if (k.CtrlPressed && key is Key.Z or Key.Y)
        {
            _grid.History(key==Key.Y || k.ShiftPressed);
            GetViewport().SetInputAsHandled(); return;
        }
        if (_layer.Selected==(int)DesignerGrid.Layer.Preview) return;
        if (key is Key.R or Key.F or Key.V)
        {
            if (key == Key.R) _grid.RotatePart();
            else _grid.FlipPart(key == Key.F);
            UpdateStats(); GetViewport().SetInputAsHandled();
        }
        if (k.Keycode >= Key.Key1 && k.Keycode <= Key.Key9) { Choose((ModuleKind)((int)k.Keycode - (int)Key.Key1)); GetViewport().SetInputAsHandled(); }
        if (k.Keycode == Key.Key0) { Choose(ModuleKind.Shield); GetViewport().SetInputAsHandled(); }
    }
}
