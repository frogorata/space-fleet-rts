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
    private Label _stats = null!, _validation = null!, _description = null!, _rotation = null!, _count = null!;
    private Button _save = null!, _copy = null!, _delete = null!;
    private ConfirmationDialog _deleteDialog = null!;
    private string? _editingId, _pendingDeleteId;
    private readonly System.Collections.Generic.Dictionary<ModuleKind,Button> _moduleButtons = new();
    private int? _yardTier, _yardSlot;
    private Action? _returnToLibrary;
    private bool _loading;
    public void Initialize(GameManager game)
    {
        _game = game; UiKit.Fill(this);
        var shade = new ColorRect { Color = new Color("20324c70") }; UiKit.Fill(shade); AddChild(shade);
        var center = new CenterContainer(); UiKit.Fill(center); AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(1000,660) }; panel.AddThemeStyleboxOverride("panel",UiKit.Box("ffffff","d3deed",16,24)); center.AddChild(panel);
        var column = UiKit.Column(14); panel.AddChild(column);
        var header = UiKit.Row(); column.AddChild(header);
        var title = UiKit.Label(L.T("Конструктор кораблей"),26); title.SizeFlagsHorizontal = SizeFlags.ExpandFill; header.AddChild(title);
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
        var body = UiKit.Row(22); column.AddChild(body);
        var paletteScroll = new ScrollContainer { CustomMinimumSize = new Vector2(230,396),HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,SizeFlagsVertical = SizeFlags.Fill }; body.AddChild(paletteScroll);
        var palette = UiKit.Column(5); palette.CustomMinimumSize = new Vector2(205,0); paletteScroll.AddChild(palette);
        palette.AddChild(UiKit.Label(L.T("МОДУЛИ"),12,UiKit.Muted));
        ModuleKind[] paletteOrder =
        {
            ModuleKind.Cockpit, ModuleKind.Hull, ModuleKind.Armor, ModuleKind.ArmorCorner,
            ModuleKind.ArmorSlope, ModuleKind.ArmorWedge, ModuleKind.Engine,
            ModuleKind.Battery, ModuleKind.Ammo, ModuleKind.Fabricator,
            ModuleKind.Turret, ModuleKind.Laser, ModuleKind.Missile, ModuleKind.Flak, ModuleKind.Shield
        };
        foreach (var kind in paletteOrder)
        {
            var local = kind; var definition = ModuleCatalog.Get(kind);
            var button = UiKit.Button($"{L.T(definition.DisplayName)} · {definition.Cost}",() => Choose(local));
            button.AddThemeFontSizeOverride("font_size",13);
            button.Alignment = HorizontalAlignment.Left; button.TooltipText = L.T(definition.Description);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var line = UiKit.Row(4); palette.AddChild(line);
            var preview = new ModuleThumbnail { Kind = kind,CustomMinimumSize = new Vector2(27,30),MouseFilter = MouseFilterEnum.Ignore,TooltipText = L.T(definition.Description) };
            line.AddChild(preview); line.AddChild(button); _moduleButtons.Add(kind,button);
        }
        _rotation = UiKit.Label("",13,ModuleCatalog.Blue); palette.AddChild(_rotation);
        palette.AddChild(UiKit.Button(L.T("Повернуть [R]"),() => { _grid.RotatePart(); UpdateStats(); }));
        _description = UiKit.Label("",13,UiKit.Muted); _description.AutowrapMode = TextServer.AutowrapMode.WordSmart; _description.CustomMinimumSize = new Vector2(205,70); palette.AddChild(_description);
        var gridColumn = UiKit.Column(10); body.AddChild(gridColumn);
        _grid = new DesignerGrid(); _grid.Initialize(); _grid.DesignChanged += UpdateStats; gridColumn.AddChild(_grid);
        var front = UiKit.Label(L.T("НОС КОРАБЛЯ →  /  ЛКМ добавить · ПКМ удалить"),12,UiKit.Muted); front.HorizontalAlignment = HorizontalAlignment.Center; gridColumn.AddChild(front);
        var specs = UiKit.Column(12); specs.CustomMinimumSize = new Vector2(205,0); body.AddChild(specs);
        specs.AddChild(UiKit.Label(L.T("ХАРАКТЕРИСТИКИ"),12,UiKit.Muted));
        _count = UiKit.Label("",24); specs.AddChild(_count);
        _stats = UiKit.Label("",13); specs.AddChild(_stats);
        specs.AddChild(new HSeparator());
        var rules = UiKit.Label(L.T("Оружие, кабина и строитель крепятся к каркасу.\nПушки требуют боезапас.\nR — повернуть деталь."),13,UiKit.Muted);
        rules.AutowrapMode = TextServer.AutowrapMode.WordSmart; rules.CustomMinimumSize = new Vector2(205,0); specs.AddChild(rules);
        _validation = UiKit.Label("",13); _validation.AutowrapMode = TextServer.AutowrapMode.WordSmart; _validation.CustomMinimumSize = new Vector2(900,40); column.AddChild(_validation);
        var hint = UiKit.Label(L.T("Измените имя и сохраните — выбранный чертёж переименуется. Для отдельного корабля нажмите «Сохранить копию»."),12,UiKit.Muted);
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
        _loading = true; _grid.Blueprint = blueprint.Copy(); _name.Text = blueprint.DisplayName;
        _editingId = !BlueprintLibrary.IsStock(blueprint) && _game.Library.Blueprints.Any(b => b.Id == blueprint.Id) ? blueprint.Id : null;
        _loading = false; RefreshTier(); RefreshSaved(); _grid.QueueRedraw(); UpdateStats();
    }
    private void NewBlueprint() => LoadBlueprint(new Blueprint { Name = _game.Library.UniqueName(L.T("Мой корабль")),Tier = Strategic ? _tier.Selected + 1 : 0 });
    private void Choose(ModuleKind kind)
    {
        if (Strategic && _grid.Blueprint.Tier == 1 && kind == ModuleKind.Shield) return;
        _grid.Brush = kind;
        foreach (var button in _moduleButtons.Values) button.Modulate = Colors.White;
        _moduleButtons[kind].Modulate = new Color("b7d5fc");
        var d = ModuleCatalog.Get(kind);
        string buildPower = d.BuildPower > 0 ? L.F(" · {0:0} P/с",d.BuildPower) : "";
        _description.Text = L.F("{0:0} HP · {1:0} т{2}\n{3}",d.HitPoints,d.Mass,buildPower,L.T(d.Description));
        _grid.QueueRedraw();
        UpdateStats();
    }
    private void UpdateStats()
    {
        var b = _grid.Blueprint; var s = b.Stats();
        _count.Text = Strategic && b.Tier > 0 ? $"T{b.Tier} · {b.Modules.Count}/{MatchRules.Parts(b.Tier)}" : $"{b.Modules.Count:00} / 40";
        int batteries = b.Modules.Count(m => m.Kind == ModuleKind.Battery);
        _stats.Text = L.F("Прочность       {0:0}\nМасса               {1:0} т\nСкорость          {2:0}\nDPS                     {3:0.0}\nЩит                    {4}\nБоезапас          {5}\nЭнергия             {6}\n\nСтоимость      {7}\nСборка               {8:0.0} с",s.Hp,s.Mass,s.Speed,s.Dps,(batteries > 0 ? b.Modules.Count(m => m.Kind == ModuleKind.Shield) * 180 : 0),b.Modules.Count(m => m.Kind == ModuleKind.Ammo) * 120,batteries * 100,s.Cost,s.BuildTime / _game.Level.ProductionSpeed);
        string error = _game.Library.ValidateSave(b); _save.Disabled = error != "";
        _moduleButtons[ModuleKind.Shield].Disabled = Strategic && b.Tier == 1;
        if (Strategic && b.Tier == 1 && _grid.Brush == ModuleKind.Shield)
        {
            Choose(ModuleKind.Hull);
            return;
        }
        if (Strategic && b.Tier > 0) _stats.Text += L.F("\nБюджет              {0}/{1}\nЛимит щитов    {2}",s.Cost,MatchRules.Budget(b.Tier),MatchRules.Shields(b.Tier));
        float buildPower = b.Modules.Where(m => m.Kind == ModuleKind.Fabricator).Sum(m => ModuleCatalog.Get(m.Kind).BuildPower);
        if (buildPower > 0) _stats.Text += L.F("\nСтройка             {0:0} P/с",buildPower);
        _copy.Disabled = (Strategic ? b.ValidateStrategic() : b.Validate()) != ""; _delete.Disabled = _editingId == null;
        _save.Text = _yardSlot != null ? L.T("Сохранить в верфь") : _editingId == null ? L.T("Сохранить чертёж") : L.T("Сохранить изменения");
        string warning = b.SupplyWarning();
        _validation.Text = error != "" ? error : warning != "" ? warning : L.T("✓ Конструкция готова к производству.");
        _validation.AddThemeColorOverride("font_color",error != "" ? ModuleCatalog.Red : warning != "" ? new Color("be873d") : new Color("298568"));
        _rotation.Text = L.F("Направление кисти: {0}°",_grid.BrushRotation * 90);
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
            _validation.Text = L.T("✓ Изменения сохранены. Чертёж обновлён на верфи."); _validation.AddThemeColorOverride("font_color",new Color("298568")); _game.Hud.Notify(L.T("Чертёж сохранён: ") + _grid.Blueprint.Name);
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
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || GetViewport().GuiGetFocusOwner() is LineEdit) return;
        if (@event is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.Keycode == Key.R) { _grid.RotatePart(); UpdateStats(); GetViewport().SetInputAsHandled(); }
        if (k.Keycode >= Key.Key1 && k.Keycode <= Key.Key9) { Choose((ModuleKind)((int)k.Keycode - (int)Key.Key1)); GetViewport().SetInputAsHandled(); }
        if (k.Keycode == Key.Key0) { Choose(ModuleKind.Shield); GetViewport().SetInputAsHandled(); }
    }
}
