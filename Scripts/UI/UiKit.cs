using Godot;
using System;
using System.Collections.Generic;

namespace SpaceFleet;

public static class UiKit
{
    public static Color Muted => new(VisualStyle.Dark ? "9aabc3" : "6c809d");
    private static readonly List<(WeakReference<StyleBoxFlat> Box,string Fill,string Border)> Boxes = new();
    public static StyleBoxFlat Box(string color = "ffffff", string border = "dce5f0", int radius = 12, int margin = 14)
    {
        var box = new StyleBoxFlat { BgColor = VisualStyle.Surface(color), BorderColor = VisualStyle.Surface(border), BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
            ContentMarginLeft = margin, ContentMarginRight = margin, ContentMarginTop = margin, ContentMarginBottom = margin };
        Boxes.Add((new WeakReference<StyleBoxFlat>(box),color,border)); return box;
    }
    public static void ApplyTheme(Node root,bool dark)
    {
        Color oldInk = ModuleCatalog.Ink,oldMuted = Muted;
        VisualStyle.SetDark(dark);
        Boxes.RemoveAll(entry => !entry.Box.TryGetTarget(out var box) || !GodotObject.IsInstanceValid(box));
        foreach (var entry in Boxes) if (entry.Box.TryGetTarget(out var box)) { box.BgColor = VisualStyle.Surface(entry.Fill); box.BorderColor = VisualStyle.Surface(entry.Border); }
        var theme = MakeTheme();
        void Visit(Node node)
        {
            if (node is Control control)
            {
                if (control.Theme != null) control.Theme = theme;
                foreach (string name in new[] { "font_color","font_hover_color","font_pressed_color" })
                    if (control.HasThemeColorOverride(name))
                    {
                        var color = control.GetThemeColor(name);
                        if (color == oldInk) control.AddThemeColorOverride(name,ModuleCatalog.Ink);
                        else if (color == oldMuted) control.AddThemeColorOverride(name,Muted);
                    }
            }
            if (node is CanvasItem canvas) canvas.QueueRedraw();
            foreach (var child in node.GetChildren()) Visit(child);
        }
        Visit(root);
    }
    public static Theme MakeTheme()
    {
        var theme = new Theme { DefaultFontSize = 15 };
        theme.SetColor("font_color","Label",ModuleCatalog.Ink);
        theme.SetColor("font_color","Button",ModuleCatalog.Ink);
        theme.SetColor("font_hover_color","Button",ModuleCatalog.Blue);
        theme.SetColor("font_pressed_color","Button",ModuleCatalog.Blue);
        theme.SetColor("font_disabled_color","Button",new Color("9ba9bb"));
        theme.SetStylebox("normal","Button",Box("f6f8fc","dce5f0",7,10));
        theme.SetStylebox("hover","Button",Box("eaf2fe","99b9e8",7,10));
        theme.SetStylebox("pressed","Button",Box("dceafd","6d9fe2",7,10));
        theme.SetStylebox("disabled","Button",Box("f3f5f8","e7ecf3",7,10));
        theme.SetStylebox("focus","Button",Box("ffffff00","8bb0e4",7,0));
        theme.SetStylebox("normal","LineEdit",Box("f6f8fc","dce5f0",7,10));
        theme.SetColor("font_color","LineEdit",ModuleCatalog.Ink);
        theme.SetColor("caret_color","LineEdit",ModuleCatalog.Blue);
        theme.SetStylebox("panel","PanelContainer",Box());
        theme.SetStylebox("background","ProgressBar",Box("edf2f8","edf2f8",4,0));
        theme.SetStylebox("fill","ProgressBar",Box("2875dc","2875dc",4,0));
        theme.SetColor("font_color","OptionButton",ModuleCatalog.Ink);
        theme.SetStylebox("normal","OptionButton",Box("f6f8fc","dce5f0",7,10));
        theme.SetStylebox("hover","OptionButton",Box("eaf2fe","99b9e8",7,10));
        theme.SetStylebox("panel","PopupMenu",Box());
        theme.SetColor("font_color","PopupMenu",ModuleCatalog.Ink);
        // A checked switch under the cursor has its own style and font color in Godot.
        foreach (var state in new[] { "normal","pressed","hover","hover_pressed" })
        {
            string font=state=="normal" ? "font_color" : $"font_{state}_color";
            theme.SetColor(font,"CheckButton",ModuleCatalog.Ink);
            theme.SetStylebox(state,"CheckButton",state=="hover_pressed"
                ? Box("c9e2ff","5e93db",7,10) : theme.GetStylebox(state,"Button"));
        }
        var rail = Box("e3ebf6","e3ebf6",4,0); rail.ContentMarginTop = rail.ContentMarginBottom = 3;
        var fill = Box("4388e5","4388e5",4,0); fill.ContentMarginTop = fill.ContentMarginBottom = 3;
        theme.SetStylebox("slider","HSlider",rail); theme.SetStylebox("grabber_area","HSlider",fill); theme.SetStylebox("grabber_area_highlight","HSlider",fill);
        theme.SetIcon("grabber","HSlider",VisualStyle.SliderKnob); theme.SetIcon("grabber_highlight","HSlider",VisualStyle.SliderKnob);
        theme.SetStylebox("separator","HSeparator",new StyleBoxLine { Color = new Color("dce5f2"),Thickness = 1 });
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
            button.AddThemeStyleboxOverride("normal",Box("2875dc","2875dc",7,10));
            button.AddThemeStyleboxOverride("hover",Box("1f65c3","1f65c3",7,10));
            button.AddThemeStyleboxOverride("pressed",Box("1955aa","1955aa",7,10));
            button.AddThemeColorOverride("font_color",Colors.White);
            button.AddThemeColorOverride("font_hover_color",Colors.White);
            button.AddThemeColorOverride("font_pressed_color",Colors.White);
        }
        return button;
    }
    public static VBoxContainer Column(int separation = 10) { var v = new VBoxContainer(); v.AddThemeConstantOverride("separation",separation); return v; }
    public static HBoxContainer Row(int separation = 10) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation",separation); return h; }
    public static void Clear(Node node) { foreach (var child in node.GetChildren()) { node.RemoveChild(child); child.QueueFree(); } }
    public static void Fill(Control control) => control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
}
