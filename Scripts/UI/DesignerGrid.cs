using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class DesignerGrid : Control
{
    [Signal] public delegate void DesignChangedEventHandler();
    public Blueprint Blueprint { get; set; } = new();
    private readonly ModulePlacement _brush = new();
    public ModuleKind Brush { get => _brush.Kind; set => _brush.Kind = value; }
    public int BrushRotation => _brush.Rotation;
    public bool BrushMirrored => _brush.Mirrored;
    public bool Symmetry { get; private set; }
    private static readonly Vector2I Outside = new(-100,-100);
    private Vector2I _hover = Outside;
    private const int Cell = 36;
    private Label _info = null!;
    private Timer _delay = null!;
    private ModulePlacement? _inspect;

    public void Initialize()
    {
        TextureFilter=TextureFilterEnum.Nearest;
        CustomMinimumSize = new Vector2(396,396); MouseDefaultCursorShape = CursorShape.Cross; FocusMode = FocusModeEnum.Click;
        _info = UiKit.Label("",13);
        _info.Name = "PartInfo";
        _info.MouseFilter = MouseFilterEnum.Ignore;
        _info.AddThemeStyleboxOverride("normal",UiKit.Box("ffffff","99b9e8",6,8));
        AddChild(_info); _info.Hide();
        _delay = new Timer { OneShot=true, WaitTime=1.5, IgnoreTimeScale=true, ProcessMode=ProcessModeEnum.Always };
        AddChild(_delay);
        _delay.Timeout += ShowInfo;
        MouseExited += () => Hover(Outside);
        VisibilityChanged += () => Hover(Outside);
    }
    private void Hover(Vector2I cell)
    {
        _hover = cell;
        var part = At(cell);
        if (_inspect != part)
        {
            _inspect = part;
            _info.Hide();
            _delay.Stop();
            if (part != null) _delay.Start();
        }
        QueueRedraw();
    }
    private void ShowInfo()
    {
        if (_inspect == null || At(_hover) != _inspect || !IsVisibleInTree()) return;
        var d = ModuleCatalog.Get(_inspect.Kind);
        _info.Text = L.T(d.DisplayName) + "\n" + L.F("{0:0} HP · {1:0} т · {2} спл.",d.HitPoints,d.Mass,d.Cost);
        _info.ResetSize();
        var corner = (Vector2)(_inspect.Cell + Vector2I.One*5)*Cell;
        float y = corner.Y - _info.Size.Y - 6;
        if (y < 0) y = corner.Y + _inspect.Size.Y * Cell + 6;
        _info.Position = new Vector2(Mathf.Min(corner.X,396-_info.Size.X),y);
        _info.Show();
    }
    private ModulePlacement? At(Vector2I cell) => Blueprint.Modules.FirstOrDefault(m => m.Bounds.HasPoint(cell));
    private ModulePlacement Draft(Vector2I cell)
    {
        var p = _brush.Copy();
        p.X = cell.X; p.Y = cell.Y;
        return p;
    }
    public void SetSymmetry(bool enabled)
    {
        Symmetry = enabled;
        QueueRedraw();
    }
    private ModulePlacement? Opposite(ModulePlacement p)
    {
        if (!Symmetry || p.Kind == ModuleKind.Cockpit) return null;
        int y = 1 - p.Bounds.End.Y;
        if (y == p.Y) return null;
        var other = p.Copy();
        other.Y = y;
        other.Flip(false);
        return other;
    }
    private ModulePlacement? Partner(ModulePlacement p)
    {
        var mirror = Opposite(p);
        return mirror == null ? null : Blueprint.Modules.FirstOrDefault(m => m.Kind == p.Kind && m.Bounds == mirror.Bounds);
    }
    private bool Fits(ModulePlacement p,ModulePlacement? pair,ModulePlacement? old=null,ModulePlacement? oldPair=null)
    {
        if (!p.Inside || pair != null && (!pair.Inside || pair.Bounds.Intersects(p.Bounds))) return false;
        // Editing in place keeps the same number of occupied cells.
        int added = old == null ? p.Size.X * p.Size.Y * (pair == null ? 1 : 2) : 0;
        int count = Blueprint.CellCount + added;
        return count <= (Blueprint.Tier > 0 ? MatchRules.Parts(Blueprint.Tier) : ModuleCatalog.MaxModules)
            && !Blueprint.Modules.Any(m => m != old && m != oldPair &&
                (m.Bounds.Intersects(p.Bounds) || pair != null && m.Bounds.Intersects(pair.Bounds)));
    }
    public void RotatePart() => TransformPart(null);
    public void FlipPart(bool leftRight) => TransformPart(leftRight);
    private void TransformPart(bool? flip)
    {
        var old = At(_hover);
        var next = old?.Copy() ?? _brush;
        if (flip.HasValue) next.Flip(flip.Value);
        else next.Rotation = (next.Rotation + 1) % 4;
        if (old != null)
        {
            var partner = Partner(old);
            var pair = partner == null ? null : Opposite(next);
            if ((partner != null && pair == null) || !Fits(next,pair,old,partner)) return;
            Blueprint.Modules[Blueprint.Modules.IndexOf(old)] = next;
            if (partner != null) Blueprint.Modules[Blueprint.Modules.IndexOf(partner)] = pair!;
            EmitSignal(SignalName.DesignChanged);
            Hover(_hover);
        }
        else QueueRedraw();
    }
    private static Vector2I CellAt(Vector2 p) => new(Mathf.FloorToInt(p.X / Cell)-5,Mathf.FloorToInt(p.Y / Cell)-5);
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion) Hover(CellAt(motion.Position));
        if (@event is not InputEventMouseButton { Pressed: true } b || b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
        GrabFocus();
        AcceptEvent();
        var cell = CellAt(b.Position);
        var existing = At(cell);
        if (b.ButtonIndex == MouseButton.Right && existing != null)
        {
            var partner = Partner(existing);
            if (partner != null) Blueprint.Modules.Remove(partner);
            Blueprint.Modules.Remove(existing);
        }
        else if (b.ButtonIndex == MouseButton.Left && existing == null)
        {
            var p = Draft(cell);
            var other = Opposite(p);
            if (!Fits(p,other)) return;
            Blueprint.Modules.Add(p);
            if (other != null) Blueprint.Modules.Add(other);
        }
        else return;
        EmitSignal(SignalName.DesignChanged);
        Hover(cell);
    }
    public override void _Draw()
    {
        DrawRect(new Rect2(0,0,396,396),VisualStyle.Surface("f5f8fc"));
        for (int i = 0; i <= 11; i++)
        {
            DrawLine(new Vector2(i * Cell,0),new Vector2(i * Cell,396),VisualStyle.Surface("dce5f0"));
            DrawLine(new Vector2(0,i * Cell),new Vector2(396,i * Cell),VisualStyle.Surface("dce5f0"));
        }
        DrawLine(new Vector2(198,0),new Vector2(198,396),new Color("cedced"));
        DrawLine(new Vector2(0,198),new Vector2(396,198),Symmetry ? VisualStyle.Cyan : new Color("cedced"),Symmetry ? 2 : 1);
        var atlas = ModuleAtlas.Get(ModuleCatalog.Blue);
        Vector2 Center(ModulePlacement p) => (p.Center + Vector2.One * 5.5f)*Cell;
        foreach (var m in Blueprint.Modules)
            atlas.Body(this,m.Kind,Center(m),Cell,m.Rotation,Colors.White,mirrored:m.Mirrored);
        foreach (var m in Blueprint.Modules)
            atlas.Head(this,m.Kind,Center(m),Cell,m.Rotation*Mathf.Pi/2,Colors.White,m.Mirrored);
        if (Mathf.Abs(_hover.X) > 5 || Mathf.Abs(_hover.Y) > 5) return;
        var existing = At(_hover);
        var p = existing ?? Draft(_hover);
        var other = existing == null ? Opposite(p) : Partner(p);
        var color = existing != null || Fits(p,other) ? VisualStyle.Cyan : ModuleCatalog.Red;
        void Outline(ModulePlacement part)
        {
            var rect = new Rect2(((Vector2)part.Cell + Vector2.One*5)*Cell,(Vector2)part.Size*Cell)
                .Intersection(new Rect2(0,0,396,396));
            if (existing == null && part.Inside)
                atlas.Preview(this,part.Kind,Center(part),Cell,part.Rotation,new Color(1,1,1,.6f),part.Mirrored);
            DrawRect(rect,new Color(color,.15f)); DrawRect(rect,color,false,2);
        }
        Outline(p);
        if (other != null) Outline(other);
    }
}
