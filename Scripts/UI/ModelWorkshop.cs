using Godot;
using System;
using System.IO;
using System.Linq;

namespace SpaceFleet;

// A preview owns a candidate pack. Only Save and back changes the next scene's atlases.
internal sealed class ModelWorkshop
{
    private readonly OptionButton _packs=Choice("ModelPacks"), _group=Choice("ModelGroup"), _parts=Choice("ModelPart");
    private readonly Label _status=UiKit.Label("",14), _dimensions=UiKit.Label("",14,UiKit.Muted);
    private readonly Button _join;
    private readonly TextureRect[] _samples=new TextureRect[3];
    private string[] _names=Array.Empty<string>();
    private SpriteSlot[] _slots=Array.Empty<SpriteSlot>();
    private ModelPack _candidate=ModelPack.Stock;
    private int _mask;
    private static OptionButton Choice(string name) => new() { Name=name, FitToLongestItem=false, ClipText=true,
        SizeFlagsHorizontal=Control.SizeFlags.ExpandFill, CustomMinimumSize=new(128,38), FocusMode=Control.FocusModeEnum.None };

    public ModelWorkshop(VBoxContainer content)
    {
        var buttons=UiKit.Row(8);
        content.AddChild(buttons);
        buttons.AddChild(_packs);
        buttons.AddChild(UiKit.Button(L.T("Обновить"),()=>Refresh(Selection)));
        buttons.AddChild(UiKit.Button(L.T("Папка модов"),()=>AccessFiles(()=>
        {
            Directory.CreateDirectory(ModelPack.Root);
            if (OS.ShellOpen(ModelPack.Root)!=Error.Ok) throw new IOException();
        })));
        var create=UiKit.Button(L.T("Создать набор"),()=>AccessFiles(()=>Refresh(ModelPack.CreateKit())));
        create.Name="CreatePack";
        buttons.AddChild(create);
        _status.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        content.AddChild(_status);
        var browser=UiKit.Row(8);
        content.AddChild(browser);
        foreach (var category in new[]{"Блоки кораблей","Башни кораблей","Сооружения","Дальний вид"})
            _group.AddItem(L.T(category));
        _parts.SizeFlagsStretchRatio=1.5f;
        browser.AddChild(_group);
        browser.AddChild(_parts);
        _join=UiKit.Button("",()=>{ _mask=(_mask+1)%16; Preview(); });
        _join.TooltipText=L.T("Следующий вариант стыковки");
        _join.CustomMinimumSize=new(108,38);
        browser.AddChild(_join);
        var cards=UiKit.Row(8);
        content.AddChild(cards);
        string[] titles={"Оригинал","Синяя команда","Красная команда"};
        for (int i=0;i<titles.Length;i++)
        {
            var frame=new PanelContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
            UiKit.Frame(frame,9);
            cards.AddChild(frame);
            var col=UiKit.Column(4);
            frame.AddChild(col);
            var label=UiKit.Label(L.T(titles[i]),14,i==0 ? UiKit.Muted : UiKit.Mint);
            label.HorizontalAlignment=HorizontalAlignment.Center;
            col.AddChild(label);
            var image=new TextureRect { CustomMinimumSize=new(0,142),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,TextureFilter=CanvasItem.TextureFilterEnum.Nearest };
            image.TreeExiting+=()=>{ var texture=image.Texture; image.Texture=null; texture?.Dispose(); };
            col.AddChild(image);
            _samples[i]=image;
        }
        content.AddChild(_dimensions);
        var caption=UiKit.Label(L.T("Палитра команды · нажмите на цвет, чтобы скопировать код"),14,UiKit.Muted);
        content.AddChild(caption);
        var palette=UiKit.Row(4);
        content.AddChild(palette);
        foreach (var hex in ModelPack.TeamColors)
        {
            var chip=new Button { TooltipText=hex,CustomMinimumSize=new(18,30),SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,
                FocusMode=Control.FocusModeEnum.None, MouseDefaultCursorShape=Control.CursorShape.PointingHand };
            foreach (var state in new[]{"normal","hover","pressed"})
                chip.AddThemeStyleboxOverride(state,UiKit.Box(hex,state=="normal" ? "24506a" : "ffffff",0));
            chip.Pressed+=()=>{ DisplayServer.ClipboardSet(hex); caption.Text=L.F("Цвет скопирован · {0}",hex); };
            palette.AddChild(chip);
        }
        var help=UiKit.Label(L.T("Создайте набор, измените PNG в его папке и нажмите «Обновить». Розовые оттенки принимают цвет команды. «Сохранить и назад» применит выбранный набор."),14,UiKit.Muted);
        help.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        content.AddChild(help);
        _packs.ItemSelected+=_=>Validate();
        _group.ItemSelected+=_=>ListParts();
        _parts.ItemSelected+=_=>{ _mask=0; Preview(); };
        ListParts();
    }

    public string Selection => _packs.Selected>0 ? _names[_packs.Selected-1] : "";

    private void ListParts()
    {
        _slots=(_group.Selected switch
        {
            1=>SpriteCatalog.Heads.Values.AsEnumerable(),
            2=>SpriteCatalog.Stations.Values.AsEnumerable(),
            3=>SpriteCatalog.Far.Values.AsEnumerable(),
            _=>SpriteCatalog.Bodies.Values.AsEnumerable()
        }).ToArray();
        _parts.Clear();
        foreach (var slot in _slots) _parts.AddItem(Path.GetFileName(slot.Path));
        _mask=0;
        Preview();
    }

    private void Preview()
    {
        var slot=_slots[_parts.Selected];
        _join.Visible=_candidate.Joined(slot);
        _join.Text=L.F("Стык {0}",_mask);
        var size=_candidate.Joined(slot) ? slot.SheetSize : slot.Size;
        _dimensions.Text=$"{slot.Path}   ·   {size.X} × {size.Y} px";
        for (int i=0;i<3;i++)
        {
            using var png=SpriteCatalog.Render(slot,i==0 ? ModelPack.Stock : _candidate,
                i==2 ? ModuleCatalog.Red : ModuleCatalog.Blue,_mask);
            var old=_samples[i].Texture;
            _samples[i].Texture=ImageTexture.CreateFromImage(png);
            old?.Dispose();
        }
    }

    private void AccessFiles(Action work)
    {
        try { work(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _status.Text=L.T("Не удалось открыть папку или записать набор. Проверьте права доступа.");
            _status.AddThemeColorOverride("font_color",ModuleCatalog.Red);
        }
    }

    public void Refresh(string selected)
    {
        AccessFiles(()=>
        {
            _names=ModelPack.Names();
            if (selected!="" && !_names.Contains(selected)) _names=_names.Append(selected).ToArray();
            _packs.Clear();
            _packs.AddItem(L.T("Встроенные модели"));
            foreach (var name in _names) _packs.AddItem(name);
            _packs.Select(Array.IndexOf(_names,selected)+1);
            Validate();
        });
    }

    public bool Validate()
    {
        bool ok=ModelPack.TryLoad(Selection,out _candidate,out string error);
        _status.Text=!ok ? error : Selection=="" ? L.T("Используются стандартные модели игры.")
            : L.F("Набор проверен · PNG загружено {0}",_candidate.Count);
        _status.AddThemeColorOverride("font_color",ok ? UiKit.Mint : new Color("ff987a"));
        Preview();
        return ok;
    }
}
