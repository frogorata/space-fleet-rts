using Godot;
using System;

namespace SpaceFleet;

public partial class SettingsPanel : VBoxContainer
{
    private GameManager _game = null!;
    private CheckButton _fullscreen = null!;
    private ShortcutId? _listening;
    private Label _message = null!;
    private readonly System.Collections.Generic.Dictionary<ShortcutId,Button> _buttons = new();
    public void Initialize(GameManager game,Action back)
    {
        _game = game;
        AddThemeConstantOverride("separation",6);
        AddChild(UiKit.Heading(L.T("Настройки")));
        var tabs = UiKit.Row(6); AddChild(tabs);
        var general = UiKit.Column(6);
        var controls = UiKit.Column(6);
        var display = UiKit.Button(L.T("Звук и экран"),() => {});
        var keys = UiKit.Button(L.T("Управление"),() => {});
        var models=UiKit.Column(8);
        var art=UiKit.Button(L.T("Модели"),()=>{});
        art.Name="ModelsTab";
        art.Visible=game.MainMenuOpen;
        ModelWorkshop? workshop=null;
        display.Pressed += () => ShowTab(0);
        keys.Pressed += () => ShowTab(1);
        art.Pressed += () => ShowTab(2);
        keys.Name = "ControlsTab";
        foreach (var button in new[] { display,keys,art })
        {
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.ToggleMode = true;
            tabs.AddChild(button);
        }
        void ShowTab(int tab)
        {
            _listening = null;
            RefreshBindings();
            display.SetPressedNoSignal(tab==0);
            keys.SetPressedNoSignal(tab==1);
            art.SetPressedNoSignal(tab==2);
            general.Visible = tab==0;
            controls.Visible = tab==1;
            models.Visible = tab==2;
            if (models.Visible && workshop==null)
            {
                workshop=new ModelWorkshop(Scroll(models,410));
                workshop.Refresh(game.Settings.ModelPackName);
            }
        }
        general.SizeFlagsVertical = controls.SizeFlagsVertical = models.SizeFlagsVertical = SizeFlags.ExpandFill;
        AddChild(general); AddChild(controls); AddChild(models);
        var content = Scroll(general,410);
        AddGeneral(game,content);
        _message = UiKit.Label("",14,UiKit.Mint);
        controls.AddChild(_message);
        var list = Scroll(controls,340);
        foreach (var item in GameBindings.Actions)
        {
            var row = UiKit.Row(10);
            list.AddChild(row);
            var title = UiKit.Label(L.T(item.Name),15);
            title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(title);
            var button = UiKit.Button("",() =>
            {
                _listening = _listening == item.Id ? null : item.Id;
                RefreshBindings();
            });
            button.Name = "Bind" + item.Id;
            button.CustomMinimumSize = new Vector2(158,36);
            row.AddChild(button);
            _buttons.Add(item.Id,button);
        }
        list.AddChild(UiKit.Label(L.T("1–9 — отряды    ·    Ctrl+A — весь флот    ·    F11 — полный экран    ·    Esc — назад"),13,UiKit.Muted));
        var reset = UiKit.Button(L.T("Восстановить стандартные клавиши"),() =>
        {
            _listening = null;
            game.Settings.Keys.Reset();
            RefreshBindings();
        });
        reset.Name = "ResetKeys";
        controls.AddChild(reset);
        ShowTab(0);
        var error = UiKit.Label("",12,ModuleCatalog.Red); error.Hide(); AddChild(error);
        var save=UiKit.Button(L.T("Сохранить и назад"),() =>
        {
            _listening = null;
            string previous=game.Settings.ModelPackName;
            if (workshop!=null)
            {
                if (!workshop.Validate()) { ShowTab(2); return; }
                game.Settings.ModelPackName=workshop.Selection;
            }
            if (!game.Settings.Save())
            {
                game.Settings.ModelPackName=previous;
                error.Text = game.Settings.LastError; error.Show();
                return;
            }
            if (workshop!=null && (previous!="" || workshop.Selection!=""))
                Callable.From(game.ReturnToMainMenu).CallDeferred();
            else back();
        },true);
        save.Name="SaveSettings";
        AddChild(save);
    }

    private static VBoxContainer Scroll(Control parent,int height)
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,CustomMinimumSize = new Vector2(0,height) };
        parent.AddChild(scroll);
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_right",12); scroll.AddChild(margin);
        var column = UiKit.Column(6); margin.AddChild(column);
        return column;
    }

    private void RefreshBindings()
    {
        foreach (var (id,button) in _buttons)
            button.Text = id == _listening ? L.T("Нажмите клавишу") : _game.Settings.Keys.Label(id);
        _message.Text = _listening == null ? L.T("Выберите действие и нажмите новую клавишу. Назначения работают в матче.")
            : L.T("Нажмите клавишу без модификаторов. Esc отменяет назначение.");
    }

    public override void _Input(InputEvent input)
    {
        if (_listening is not { } id || !IsVisibleInTree() || input is not InputEventKey { Pressed: true } key) return;
        GetViewport().SetInputAsHandled();
        var code = GameBindings.Physical(key);
        if (key.Echo || key.CtrlPressed || (key.ShiftPressed && code != Key.Plus) || key.AltPressed || key.MetaPressed) return;
        if (code != Key.Escape)
        {
            string error = _game.Settings.Keys.Bind(id,code);
            if (error.Length > 0) { _message.Text = error; return; }
        }
        _listening = null;
        RefreshBindings();
    }

    private void AddGeneral(GameManager game,VBoxContainer content)
    {
        var language = new OptionButton { Name = "Language",CustomMinimumSize = new Vector2(260,38),
            FocusMode = FocusModeEnum.None,Disabled = !game.MainMenuOpen };
        language.AddItem("English");
        language.AddItem("Русский");
        language.Select(game.Settings.Language == "ru" ? 1 : 0);
        language.ItemSelected += index => game.Settings.Language = index == 1 ? "ru" : "en";
        AddRow(content,"Language / Язык",language);
        if (!game.MainMenuOpen) content.AddChild(UiKit.Label(L.T("Язык можно сменить в главном меню."),13,UiKit.Muted));
        AddVolume(content,L.T("Общая громкость"),game.Settings.MasterVolume,v => game.Settings.MasterVolume = v,game);
        AddVolume(content,L.T("Музыка"),game.Settings.MusicVolume,v => game.Settings.MusicVolume = v,game);
        AddVolume(content,L.T("Звуковые эффекты"),game.Settings.SfxVolume,v => game.Settings.SfxVolume = v,game);
        content.AddChild(new HSeparator());
        var fullscreen = new CheckButton { Text = L.T("Полноэкранный режим"),ButtonPressed = game.Settings.Fullscreen,FocusMode = FocusModeEnum.None }; _fullscreen = fullscreen;
        fullscreen.AddThemeColorOverride("font_color",ModuleCatalog.Ink); content.AddChild(fullscreen);
        fullscreen.Toggled += value => { game.Settings.Fullscreen = value; game.Settings.ApplyWindow(false); };
        var resolutions = new OptionButton { CustomMinimumSize = new Vector2(260,38),FocusMode = FocusModeEnum.None };
        int selected = 0; for (int i = 0; i < SettingsStore.Resolutions.Length; i++)
        {
            Vector2I size = SettingsStore.Resolutions[i]; resolutions.AddItem($"{size.X} × {size.Y}"); if (size == game.Settings.Resolution) selected = i;
        }
        resolutions.Select(selected); AddRow(content,L.T("Разрешение окна"),resolutions);
        resolutions.ItemSelected += index => { game.Settings.Resolution = SettingsStore.Resolutions[(int)index]; game.Settings.ApplyWindow(); };
        var frameLimit = new OptionButton { Name = "FrameLimit",CustomMinimumSize = new Vector2(260,38),FocusMode = FocusModeEnum.None };
        foreach (int limit in SettingsStore.FrameLimits)
            frameLimit.AddItem(limit switch { -1 => L.T("По монитору (VSync)"),0 => L.T("Без ограничений"),_ => $"{limit} FPS" });
        frameLimit.Select(Array.IndexOf(SettingsStore.FrameLimits,game.Settings.FrameLimit));
        frameLimit.ItemSelected += index => game.Settings.SetFrameLimit(SettingsStore.FrameLimits[(int)index]);
        AddRow(content,L.T("Лимит FPS"),frameLimit);
        var icons = new CheckButton { Name = "TacticalIcons",Text = L.T("Заменять корабли значками при отдалении"),ButtonPressed = game.Settings.TacticalIcons,FocusMode = FocusModeEnum.None }; content.AddChild(icons);
        icons.Toggled += value => game.Settings.TacticalIcons = value;
        var warning = new CheckButton { Text=L.T("Предупреждать при ускорении ×8 и ×16"),
            ButtonPressed=game.Settings.WarnFastSpeed,FocusMode=FocusModeEnum.None };
        warning.Toggled += value => game.Settings.WarnFastSpeed = value;
        content.AddChild(warning);
        var quality = new OptionButton { CustomMinimumSize = new Vector2(260,38),FocusMode = FocusModeEnum.None };
        foreach (string name in new[] { L.T("Экономный"),L.T("Стандартный"),L.T("Больше частиц") }) quality.AddItem(name);
        quality.Select(game.Settings.EffectsQuality); quality.ItemSelected += i => game.Settings.EffectsQuality = (int)i; AddRow(content,L.T("Эффекты"),quality);
        var layouts = new OptionButton { FocusMode = FocusModeEnum.None,CustomMinimumSize = new Vector2(260,34) };
        layouts.AddItem(L.T("Компактный")); layouts.AddItem(L.T("Подробный"));
        layouts.Select(game.Settings.CompactHud ? 0 : 1);
        layouts.ItemSelected += index => { game.Settings.CompactHud = index == 0; game.Hud.ApplyHudLayout(); };
        AddRow(content,L.T("Интерфейс в матче"),layouts);
        var scaleRow = UiKit.Row(12);
        scaleRow.AddChild(UiKit.Label(L.T("Масштаб интерфейса"),16));
        var scale = new HSlider { MinValue = 65,MaxValue = 115,Step = 5,Value = game.Settings.HudScale * 100,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,CustomMinimumSize = new Vector2(180,30) };
        scaleRow.AddChild(scale);
        var scaleLabel = UiKit.Label($"{scale.Value:0}%",14,UiKit.Mint); scaleRow.AddChild(scaleLabel);
        scale.ValueChanged += value => { game.Settings.HudScale = (float)value / 100; scaleLabel.Text = $"{value:0}%"; game.Hud.ApplyHudLayout(); };
        content.AddChild(scaleRow);
    }
    public override void _Process(double delta)
    {
        if (_game != null && _fullscreen.ButtonPressed != _game.Settings.Fullscreen) _fullscreen.SetPressedNoSignal(_game.Settings.Fullscreen);
    }
    private void AddRow(VBoxContainer content,string title,Control control)
    {
        var row = UiKit.Row(18); var label = UiKit.Label(title,16); label.SizeFlagsHorizontal = SizeFlags.ExpandFill; row.AddChild(label); row.AddChild(control); content.AddChild(row);
    }
    private void AddVolume(VBoxContainer content,string title,float initial,Action<float> set,GameManager game)
    {
        var row = UiKit.Row(12); content.AddChild(row);
        var label = UiKit.Label(title,16); label.CustomMinimumSize = new Vector2(230,0); row.AddChild(label);
        var slider = new HSlider { MinValue = 0,MaxValue = 100,Step = 1,Value = initial * 100,CustomMinimumSize = new Vector2(260,32),SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(slider); var value = UiKit.Label($"{initial * 100:0}%",14,UiKit.Mint); value.CustomMinimumSize = new Vector2(45,0); row.AddChild(value);
        slider.ValueChanged += number => { set((float)number / 100); value.Text = $"{number:0}%"; game.Settings.ApplyAudio(); };
    }
}
