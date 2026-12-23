using Godot;
using System;
using System.Collections.Generic;

namespace SpaceFleet;

// A flat pixel illustration. The horizon stays fixed while dust moves in a separate layer.
public partial class MenuBackdrop : Control
{
    private static readonly int Season = Random.Shared.Next(3);
    private ShaderMaterial? _sky;
    public MenuBackdrop() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Ready()
    {
        if (DisplayServer.GetName()=="headless") { SetProcess(false); return; }
        var pixels=new byte[256*256];
        new Random(7345).NextBytes(pixels);
        using var img=Image.CreateFromData(256,256,false,Image.Format.R8,pixels);
        _sky=new ShaderMaterial { Shader=GD.Load<Shader>("res://Scripts/UI/MenuSky.gdshader") };
        _sky.SetShaderParameter("noise_map",ImageTexture.CreateFromImage(img));
        _sky.SetShaderParameter("season",(float)Season);
        Material=_sky;
        Resized+=ResizeSky;
        ResizeSky();
    }
    private void ResizeSky()
    {
        _sky!.SetShaderParameter("viewport_size",Size);
        QueueRedraw();
    }
    public override void _Process(double delta)
    {
        if (IsVisibleInTree()) _sky?.SetShaderParameter("age",(Time.GetTicksMsec()%3600000)*.001f);
    }
    public override void _Draw() => DrawRect(new Rect2(Vector2.Zero,Size),Colors.White);

    // Hand-lettered five-column bitmap glyphs keep the menu at an integer pixel pitch.
    private static readonly Dictionary<char,string> Glyphs=new()
    {
        ['A']="0e11111f111111", ['B']="1e11111e11111e", ['C']="0f10101010100f",
        ['D']="1e11111111111e", ['E']="1f10101e10101f", ['F']="1f10101e101010",
        ['G']="0f10101711110f", ['H']="1111111f111111", ['I']="0e04040404040e",
        ['J']="0702020212120c", ['K']="11121418141211", ['L']="1010101010101f",
        ['M']="111b1515111111", ['N']="11191515131111", ['O']="0e11111111110e",
        ['P']="1e11111e101010", ['Q']="0e11111115120d", ['R']="1e11111e141211",
        ['S']="0f10100e01011e", ['T']="1f040404040404", ['U']="1111111111110e",
        ['V']="11111111110a04", ['W']="1111111515150a", ['X']="11110a040a1111",
        ['Y']="11110a04040404", ['Z']="1f01020408101f", ['-']="0000001f000000",
        ['Г']="1f101010101010", ['Д']="060a0a0a0a1f11", ['И']="11111315191111",
        ['Й']="0a041113151911", ['П']="1f111111111111", ['У']="1111110f01011e",
        ['Ч']="1111110f010101", ['Ы']="11111119151519", ['Ь']="1010101e11111e",
        ['Ю']="1215151d151512", ['Я']="0f11110f050911", ['Ж']="1515150e151515",
        ['Б']="1f10101e11111e", ['З']="1e01010e01011e", ['Л']="07090909090911",
        ['Э']="1e01010701011e", ['Ц']="12121212121f01", ['Ш']="1515151515151f",
        ['Щ']="15151515151f01", ['Ъ']="1810101e11111e", ['Ё']="0a001f101e101f",
        ['Ф']="040e1515150e04", ['0']="0e11131519110e", ['1']="040c040404040e",
        ['2']="0e11010204081f", ['3']="1e01010e01011e", ['4']="02060a121f0202",
        ['5']="1f10101e01011e", ['6']="0e10101e11110e", ['7']="1f010204080808",
        ['8']="0e11110e11110e", ['9']="0e11110f01010e", ['.']="00000000000606"
    };
    internal static void Letters(Control canvas,string text,Vector2 origin,int pitch,Color ink)
    {
        foreach(char ch in text.ToUpperInvariant())
        {
            int same="АВСЕНКМОРТХ".IndexOf(ch);
            char c=same<0 ? ch : "ABCEHKMOPTX"[same];
            if (Glyphs.TryGetValue(c,out var bits))
            {
                for(int y=0;y<7;y++)
                {
                    int row=Convert.ToInt32(bits.Substring(y*2,2),16);
                    for(int x=0;x<5;x++)
                        if ((row&(16>>x))!=0)
                            canvas.DrawRect(new Rect2(origin+new Vector2(x,y)*pitch,Vector2.One*pitch),ink);
                }
            }
            origin.X+=pitch*(ch==' ' ? 4 : 6);
        }
    }

    private static readonly Color Mint=new("67f9ee"), Paper=new("edf7ff");
    public static Control Logo()
    {
        var mark=new Control { CustomMinimumSize=new Vector2(322,175),MouseFilter=MouseFilterEnum.Ignore };
        string[][] lines={
            new[]{"0111111","1100000","1100000","0111110","0000011","0000011","1111110"},
            new[]{"1111110","1100011","1100011","1111110","1100000","1100000","1100000"},
            new[]{"0011100","0110110","1100011","1100011","1111111","1100011","1100011"},
            new[]{"0111111","1100000","1100000","1100000","1100000","1100000","0111111"},
            new[]{"1111111","1100000","1100000","1111110","1100000","1100000","1111111"},
            new[]{"1111111","1100000","1100000","1111110","1100000","1100000","1100000"},
            new[]{"1100000","1100000","1100000","1100000","1100000","1100000","1111111"},
            new[]{"1111111","1111111","0011100","0011100","0011100","0011100","0011100"}
        };
        int[] word={0,1,2,3,4,5,6,4,4,7};
        mark.Draw+=()=>
        {
            for(int i=0;i<word.Length;i++)
                for(int y=0;y<7;y++)
                for(int x=0;x<7;x++)
                {
                    if (lines[word[i]][y][x]!='1') continue;
                    var rect=new Rect2((i%5*8+x)*8,(i/5*8+y)*8,8,8);
                    mark.DrawRect(new Rect2(rect.Position+Vector2.Down*4,rect.Size),new Color("115a8c"));
                    mark.DrawRect(rect,i<5 ? Paper : Mint.Lerp(new Color("3caddb"),y*.066f));
                }
            for(int i=0;i<3;i++)
                mark.DrawRect(new Rect2(256+8*i,97+8*i,32-8*i,5),Mint);
            Letters(mark,"ALPHA "+GameManager.VersionLabel,new Vector2(0,142),2,new Color("89adc3"));
            mark.DrawLine(new Vector2(175,149),new Vector2(312,149),new Color("355065"),2);
            mark.DrawRect(new Rect2(302,146,10,6),Mint);
        };
        return mark;
    }

    public static Button Choice(string text,Action action,bool selected=false,bool child=false)
    {
        var button=UiKit.Button(text,action);
        button.CustomMinimumSize=new Vector2(child ? 294 : 334,56);
        button.FocusMode=FocusModeEnum.All;
        var empty=new StyleBoxEmpty();
        foreach (string state in new[]{"normal","hover","pressed","hover_pressed","focus","disabled"})
            button.AddThemeStyleboxOverride(state,empty);
        foreach (string part in new[]{"font_color","font_hover_color","font_pressed_color","font_hover_pressed_color","font_focus_color","font_disabled_color"})
            button.AddThemeColorOverride(part,Colors.Transparent);
        float highlight=selected ? 1 : 0;
        Tween? tween=null;
        void Sync()
        {
            if (!button.IsInsideTree() || button.Disabled) return;
            tween?.Kill();
            tween=button.CreateTween().SetPauseMode(Tween.TweenPauseMode.Process);
            tween.TweenMethod(Callable.From<float>(v=>{highlight=v;button.QueueRedraw();}),highlight,
                button.IsHovered() || button.HasFocus() || selected ? 1f : 0f,.12);
        }
        button.MouseEntered+=Sync; button.MouseExited+=Sync;
        button.FocusEntered+=Sync; button.FocusExited+=Sync;
        button.Draw+=()=>
        {
            float w=button.Size.X, h=button.Size.Y;
            if (button.Disabled)
            {
                button.DrawRect(new Rect2(0,0,w,h),new Color("151f2a"));
                button.DrawRect(new Rect2(0,0,4,h),new Color("657686"));
                Letters(button,text,new Vector2(20,7),3,new Color("8594a2"));
                return;
            }
            float shift=Mathf.Round(highlight*6);
            bool down=button.GetDrawMode()==BaseButton.DrawMode.Pressed;
            var fill=new Color("071726").Lerp(down ? Paper : Mint,highlight);
            var ink=Paper.Lerp(new Color("042332"),highlight);
            button.DrawRect(new Rect2(0,0,w-8,h),fill);
            button.DrawRect(new Rect2(w-8,0,4,h-4),fill);
            button.DrawRect(new Rect2(w-4,0,4,h-8),fill);
            button.DrawRect(new Rect2(0,0,4,h),Mint);
            button.DrawRect(new Rect2(4,h-2,w-12,2),new Color("275474").Lerp(new Color("1da3b7"),highlight));
            Letters(button,text,new Vector2(20+shift,17+(down?2:0)),3,ink);
            for(int i=0;i<5;i++)
                button.DrawRect(new Rect2(w-32+Mathf.Min(i,4-i)*4,18+i*4,6,4),ink);
        };
        return button;
    }
}
