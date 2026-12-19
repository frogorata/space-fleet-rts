using Godot;
using System;
using System.Linq;

namespace SpaceFleet;

public partial class ResultChart : Control
{
    private static readonly string[] Titles = { "Доход", "Флот", "Постройки", "ВВП", "Заработано" };
    private static readonly string[] Notes =
    {
        "Сплав в секунду от базы, точек и шахт. В заработок за матч также входит сбор обломков.",
        "Стоимость целых и повреждённых модулей действующих кораблей с учётом их прочности.",
        "Стоимость готовых построек и их улучшений с учётом прочности. Стартовая база не учитывается.",
        "ВВП в игре — запас сплава и текущая стоимость флота и построек.",
        "Весь сплав, полученный с начала матча, включая сбор обломков. Стартовый запас и возвраты не учитываются."
    };
    private MatchReport _report = null!;
    private int _metric, _hover = -1;
    private int _local;
    private string[] _names = null!;
    private Label _note = null!;
    private readonly Button[] _tabs = new Button[Titles.Length];
    private float _ceiling;
    private Rect2 Plot => new(74,27,Size.X-302,Size.Y-63);

    public static string Clock(float seconds)
    {
        int time = (int)seconds;
        return time < 3600 ? $"{time/60:00}:{time%60:00}" : $"{time/3600}:{time/60%60:00}:{time%60:00}";
    }
    public static void Populate(VBoxContainer body,GameManager game)
        => Populate(body,MatchArchive.Capture(game));

    public static void Populate(VBoxContainer body,MatchArchive match)
    {
        var tabs = UiKit.Row(8);
        body.AddChild(tabs);
        var chart = new ResultChart
        {
            Name = "MatchChart",CustomMinimumSize = new Vector2(0,310),
            MouseDefaultCursorShape = CursorShape.Cross,
            _report = match.Report, _local = match.Local,
            _names = match.Slots.Select((slot,i) => slot + (i == match.Local ? L.T(" · вы") : match.Bots[i] ? L.T(" · ИИ") : "")).ToArray(),
            _note = UiKit.Label("",13,UiKit.Muted)
        };
        for (int i=0;i<Titles.Length;i++)
        {
            int metric = i;
            float value = match.Report.Final.Sides[chart._local].Metric(i);
            string unit = i == 0 ? L.T("спл./с") : L.T("спл.");
            var tab = UiKit.Button($"{L.T(Titles[i])}\n{value:N0} {unit}",() => chart.SelectMetric(metric));
            tab.Name = $"ResultMetric{i}";
            tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            tab.TooltipText = L.T(Notes[i]);
            chart._tabs[i] = tab;
            tabs.AddChild(tab);
        }
        body.AddChild(chart);
        body.AddChild(chart._note);
        chart.MouseExited += () => { chart._hover = -1; chart.QueueRedraw(); };
        chart.SelectMetric(0);
    }

    private void SelectMetric(int metric)
    {
        _metric = metric;
        _note.Text = L.T(Notes[metric]);
        for (int i=0;i<_tabs.Length;i++)
        {
            var tab = _tabs[i];
            if (i == metric)
            {
                tab.AddThemeStyleboxOverride("normal",UiKit.Box("2875dc","2875dc",8,8));
                tab.AddThemeColorOverride("font_color",Colors.White);
            }
            else
            {
                tab.RemoveThemeStyleboxOverride("normal");
                tab.RemoveThemeColorOverride("font_color");
            }
        }
        float max = Math.Max(1,_report.History.Max(sample => sample.Sides.Max(side => side.Metric(metric))));
        float unit = MathF.Pow(10,MathF.Floor(MathF.Log10(max/4)));
        _ceiling = 4*MathF.Ceiling(max/4/unit)*unit;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseMotion motion) return;
        int next = -1;
        if (Plot.HasPoint(motion.Position))
        {
            float time = (motion.Position.X-Plot.Position.X)/Plot.Size.X * _report.Final.Time;
            next = _report.History.FindIndex(p => p.Time >= time);
            if (next < 0) next = _report.History.Count-1;
            if (next > 0 && time-_report.History[next-1].Time < _report.History[next].Time-time) next--;
        }
        if (_hover != next) { _hover = next; QueueRedraw(); }
    }

    public override void _Draw()
    {
        var plot = Plot;
        if (plot.Size.X <= 0) return;
        var grid = new Color(UiKit.Muted,.23f);
        var ink = ModuleCatalog.Ink;
        DrawRect(new Rect2(Vector2.Zero,Size),new Color(VisualStyle.Dark ? "0e1624" : "f4f8fe"));
        void Text(float x,float y,string value,Color color,int width,HorizontalAlignment align = HorizontalAlignment.Left,int size=13) =>
            DrawString(ThemeDB.FallbackFont,new Vector2(x,y),value,align,width,size,color);
        float duration = Math.Max(.001f,_report.Final.Time);
        for (int i=0;i<=4;i++)
        {
            float y = plot.End.Y-plot.Size.Y*i/4;
            float v = _ceiling*i/4;
            DrawLine(new(plot.Position.X,y),new(plot.End.X,y),grid);
            Text(0,y+4,v >= 100000 ? L.F("{0:0.#}к",v/1000) : $"{v:N0}",UiKit.Muted,64,HorizontalAlignment.Right);
        }
        for (int i=0;i<=5;i++)
        {
            float x = plot.Position.X + plot.Size.X*i/5;
            DrawLine(new(x,plot.Position.Y),new(x,plot.End.Y),grid);
            if (duration >= 5 || i == 0 || i == 5)
                Text(x-46,plot.End.Y+23,Clock(duration*i/5),UiKit.Muted,92,HorizontalAlignment.Center);
        }
        var current = _hover < 0 ? _report.Final : _report.History[_hover];
        Vector2 At(MatchReport.Sample sample,int side) => new(plot.Position.X+plot.Size.X*sample.Time/duration,
            plot.End.Y-plot.Size.Y*sample.Sides[side].Metric(_metric)/_ceiling);
        if (_hover >= 0)
        {
            float x = At(current,_local).X;
            DrawLine(new(x,plot.Position.Y),new(x,plot.End.Y),UiKit.Muted,1);
        }
        float left = plot.End.X+37;
        DrawLine(new(left-14,14),new(left-14,Size.Y-14),grid);
        Text(left,26,(_hover < 0 ? L.T("ИТОГ") : L.T("ВРЕМЯ")) + "   " + Clock(current.Time),UiKit.Muted,170);
        int row = 0;
        foreach (int i in Enumerable.Range(0,_names.Length).OrderByDescending(i => current.Sides[i].Metric(_metric)))
        {
            var color = ModuleCatalog.ColorFor((Team)i);
            if (VisualStyle.Dark) color = color.Lightened(.17f);
            var points = _report.History.Select(sample => At(sample,i)).ToArray();
            if (points.Length > 1) DrawPolyline(points,color,i == _local ? 3f : 2f,true);
            DrawCircle(At(current,i),4,color,true,-1,true);
            float y = 52 + 26*row++;
            DrawCircle(new(left+4,y-5),4,color,true,-1,true);
            Text(left+16,y,_names[i],i == _local ? color : ink,78);
            Text(left+82,y,$"{current.Sides[i].Metric(_metric):N0}",ink,88,HorizontalAlignment.Right,14);
        }
    }
}
