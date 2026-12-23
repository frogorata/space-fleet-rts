using Godot;
using System;

namespace SpaceFleet;

public static class UiKit
{
    public static readonly Color Muted=new("94b2c7"), Mint=new("67f9ee"), OnMint=new("042332");
    public static StyleBoxFlat Box(string color="081722",string border="24506a",int margin=10)
    {
        var box=new StyleBoxFlat { BgColor=new Color(color), BorderColor=new Color(border),
            ContentMarginLeft=margin,ContentMarginRight=margin,ContentMarginTop=margin,ContentMarginBottom=margin };
        box.SetBorderWidthAll(1);
        return box;
    }

    public static void Frame(PanelContainer panel,int margin)
    {
        panel.AddThemeStyleboxOverride("panel",Box("071523fa","28536a",margin));
        panel.Draw+=()=>
        {
            var end=panel.Size;
            panel.DrawRect(new Rect2(0,0,42,3),Mint);
            panel.DrawRect(new Rect2(0,3,3,12),Mint);
            for (int i=0;i<3;i++)
                panel.DrawRect(new Rect2(end.X-12-i*9,0,6,3),new Color("428296"));
            panel.DrawRect(new Rect2(end.X-24,end.Y-3,24,3),new Color("428296"));
        };
    }

    // Only fixed headings use the display face. Keep player names and body text in the UI font.
    public static Control Heading(string title,int pitch=3,Color? ink=null)
    {
        var h=new Control { MouseFilter=Control.MouseFilterEnum.Ignore,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
        int width=title.Length*6*pitch;
        h.CustomMinimumSize=new Vector2(width,7*pitch+10);
        h.Draw+=()=>
        {
            float y=Mathf.Floor(h.Size.Y/2);
            MenuBackdrop.Letters(h,title,new Vector2(0,y-3*pitch),pitch,ink ?? (pitch>=3 ? ModuleCatalog.Ink : Mint));
            if (h.Size.X>width+22)
                h.DrawRect(new Rect2(width+12,y,h.Size.X-width-12,1),new Color("28536a"));
        };
        return h;
    }

    public static Theme MakeTheme()
    {
        var theme = new Theme { DefaultFontSize = 15 };
        theme.SetColor("font_color","Label",ModuleCatalog.Ink);
        var normal=Box("0c2233","214258");
        normal.BorderWidthLeft=3;
        var hover=Box("123c4c","367183");
        hover.BorderWidthLeft=3;
        var active=Box("124453","54dcd9");
        active.BorderWidthLeft=3;
        var disabled=Box("101e29","24323c");
        foreach (string type in new[]{"Button","CheckButton","OptionButton"})
        {
            theme.SetStylebox("normal",type,normal);
            theme.SetStylebox("hover",type,hover);
            theme.SetStylebox("pressed",type,active);
            theme.SetStylebox("hover_pressed",type,active);
            theme.SetStylebox("disabled",type,disabled);
            theme.SetStylebox("focus",type,Box("00000000","67f9ee",0));
            theme.SetColor("font_color",type,ModuleCatalog.Ink);
            theme.SetColor("font_hover_color",type,Mint);
            theme.SetColor("font_pressed_color",type,Mint);
            theme.SetColor("font_hover_pressed_color",type,Mint);
            theme.SetColor("font_disabled_color",type,new Color("8193a1"));
        }
        theme.SetStylebox("normal","LineEdit",Box("040e18","27495f"));
        theme.SetStylebox("focus","LineEdit",Box("00000000","67f9ee"));
        theme.SetColor("font_color","LineEdit",ModuleCatalog.Ink);
        theme.SetColor("caret_color","LineEdit",Mint);
        theme.SetColor("selection_color","LineEdit",new Color("246274"));
        theme.SetStylebox("panel","PanelContainer",Box(margin:14));
        theme.SetStylebox("background","ProgressBar",Box("04111d","193749",0));
        theme.SetStylebox("fill","ProgressBar",Box("45dfda","67f9ee",0));
        theme.SetStylebox("panel","PopupMenu",Box());
        theme.SetStylebox("hover","PopupMenu",hover);
        theme.SetColor("font_color","PopupMenu",ModuleCatalog.Ink);
        theme.SetColor("font_hover_color","PopupMenu",Mint);
        theme.SetStylebox("panel","TooltipPanel",Box("061320","388090",8));
        theme.SetColor("font_color","TooltipLabel",ModuleCatalog.Ink);
        theme.SetIcon("checked","CheckButton",VisualStyle.Switch(true));
        theme.SetIcon("unchecked","CheckButton",VisualStyle.Switch(false));
        var rail=Box("122f42","122f42",0);
        rail.ContentMarginTop=rail.ContentMarginBottom=3;
        var fill=Box("4de0db","4de0db",0);
        theme.SetStylebox("slider","HSlider",rail);
        theme.SetStylebox("grabber_area","HSlider",fill);
        theme.SetStylebox("grabber_area_highlight","HSlider",fill);
        theme.SetIcon("grabber","HSlider",VisualStyle.SliderKnob);
        theme.SetIcon("grabber_highlight","HSlider",VisualStyle.SliderKnob);
        var track=Box("04111b","102635",0);
        track.ContentMarginLeft=track.ContentMarginRight=5;
        theme.SetStylebox("scroll","VScrollBar",track);
        theme.SetStylebox("grabber","VScrollBar",Box("327388","327388",0));
        theme.SetStylebox("grabber_highlight","VScrollBar",fill);
        theme.SetStylebox("grabber_pressed","VScrollBar",fill);
        theme.SetStylebox("separator","HSeparator",new StyleBoxLine { Color = new Color("28536a"),Thickness = 1 });
        return theme;
    }
    public static Label Label(string text, int size = 15, Color? color = null)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size",size); label.AddThemeColorOverride("font_color",color ?? ModuleCatalog.Ink); return label;
    }
    public static Button Button(string text, System.Action onClick, bool primary = false)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        button.Pressed += () => { AudioService.Instance?.Play(SoundCue.Click); onClick(); };
        if (primary)
        {
            button.AddThemeStyleboxOverride("normal",Box("59e9e2","67f9ee"));
            button.AddThemeStyleboxOverride("hover",Box("adfff9","e4ffff"));
            button.AddThemeStyleboxOverride("pressed",Box("39c1c6","67f9ee"));
            button.AddThemeColorOverride("font_color",OnMint);
            button.AddThemeColorOverride("font_hover_color",OnMint);
            button.AddThemeColorOverride("font_pressed_color",OnMint);
        }
        return button;
    }
    public static VBoxContainer Column(int separation = 10) { var v = new VBoxContainer(); v.AddThemeConstantOverride("separation",separation); return v; }
    public static HBoxContainer Row(int separation = 10) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation",separation); return h; }
    public static void Clear(Node node) { foreach (var child in node.GetChildren()) { node.RemoveChild(child); child.QueueFree(); } }
    public static void Fill(Control control) => control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
}
