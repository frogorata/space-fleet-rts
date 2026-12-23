using Godot;
using System.Linq;
using System.Collections.Generic;

namespace SpaceFleet;

public partial class DesignerGrid : Control
{
    [Signal] public delegate void DesignChangedEventHandler();
    private Blueprint _blueprint=new();
    public Blueprint Blueprint
    {
        get => _blueprint;
        set
        {
            _blueprint=value;
            _undo.Clear(); _redo.Clear(); EndStroke();
            _origin=Vector2.Zero; Cell=BaseCell;
            Hover(Outside);
        }
    }
    private readonly ModulePlacement _brush = new();
    public ModuleKind Brush { get => _brush.Kind; set => _brush.Kind = value; }
    public int BrushRotation => _brush.Rotation;
    public bool BrushMirrored => _brush.Mirrored;
    public bool Symmetry { get; private set; }
    private static readonly Vector2I Outside = new(-100,-100);
    private Vector2I _hover = Outside;
    private Label _info = null!;
    private Timer _delay = null!;
    private ModulePlacement? _inspect;

    public void Initialize()
    {
        ClipContents=true;
        TextureFilter=TextureFilterEnum.Nearest;
        CustomMinimumSize = new Vector2(Extent,Extent); MouseDefaultCursorShape = CursorShape.Cross; FocusMode = FocusModeEnum.Click;
        _info = UiKit.Label("",13);
        _info.Name = "PartInfo";
        _info.MouseFilter = MouseFilterEnum.Ignore;
        _info.AddThemeStyleboxOverride("normal",UiKit.Box("081a29","388499",8));
        AddChild(_info); _info.Hide();
        _delay = new Timer { OneShot=true, WaitTime=1.5, IgnoreTimeScale=true, ProcessMode=ProcessModeEnum.Always };
        AddChild(_delay);
        _delay.Timeout += ShowInfo;
        MouseExited += () => Hover(Outside);
        VisibilityChanged += () => { EndStroke(); Hover(Outside); };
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
        var corner = _origin + (Vector2)(_inspect.Cell + Vector2I.One*5)*Cell;
        float y = corner.Y - _info.Size.Y - 6;
        if (y < 0) y = corner.Y + _inspect.Size.Y * Cell + 6;
        _info.Position = new Vector2(Mathf.Clamp(corner.X,0,Extent-_info.Size.X),Mathf.Clamp(y,0,Extent-_info.Size.Y));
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
        if (Blueprint.Tier>0 && ModuleCatalog.Tier(p.Kind)>Blueprint.Tier) return false;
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
        EndStroke();
        var old = At(_hover);
        var next = old?.Copy() ?? _brush;
        if (flip.HasValue) next.Flip(flip.Value);
        else next.Rotation = (next.Rotation + 1) % 4;
        if (old != null)
        {
            var partner = Partner(old);
            var pair = partner == null ? null : Opposite(next);
            if ((partner != null && pair == null) || !Fits(next,pair,old,partner)) return;
            Record();
            Blueprint.Modules[Blueprint.Modules.IndexOf(old)] = next;
            if (partner != null) Blueprint.Modules[Blueprint.Modules.IndexOf(partner)] = pair!;
            EmitSignal(SignalName.DesignChanged);
            Hover(_hover);
        }
        else QueueRedraw();
    }
    internal enum Layer { Design, Health, Weapons, Connections, Preview }
    private Layer _layer;
    internal void SetLayer(Layer layer)
    {
        _layer=layer;
        EndStroke();
        Hover(Outside);
    }
    internal const int BaseCell=44, Extent=BaseCell*11;
    internal static Vector2 GridCenter=>Vector2.One*(Extent/2);
    private int Cell=BaseCell;
    private Vector2 _origin;
    private Vector2I CellAt(Vector2 p) => (Vector2I)((p-_origin)/Cell).Floor()-Vector2I.One*5;
    private void Zoom(Vector2 cursor,int change)
    {
        int next=Mathf.Clamp(Cell+change,BaseCell,92);
        var origin=cursor-(cursor-_origin)*next/Cell;
        Cell=next;
        _origin=origin.Clamp(Vector2.One*(Extent-11*Cell),Vector2.Zero).Round();
        Hover(CellAt(cursor));
    }
    private readonly List<List<ModulePlacement>> _undo=new(), _redo=new();
    private MouseButton _stroke;
    private Vector2I _last=Outside;
    private bool _recorded;
    public System.Action<ModuleKind>? Picked;
    internal bool CanUndo => _undo.Count>0;
    internal bool CanRedo => _redo.Count>0;
    private void EndStroke() { _stroke=MouseButton.None; _last=Outside; _recorded=false; }
    private void Record()
    {
        if (_recorded) return;
        _recorded=_stroke!=MouseButton.None;
        if (_undo.Count>=80) _undo.RemoveAt(0);
        _undo.Add(Blueprint.Modules.Select(m=>m.Copy()).ToList());
        _redo.Clear();
    }
    internal void History(bool redo)
    {
        EndStroke();
        var from=redo ? _redo : _undo;
        if (from.Count==0) return;
        (redo ? _undo : _redo).Add(Blueprint.Modules);
        Blueprint.Modules=from[^1];
        from.RemoveAt(from.Count-1);
        Changed();
    }
    internal void ShiftDesign(Vector2I by)
    {
        EndStroke();
        if (Blueprint.Modules.Count==0 || Blueprint.Modules.Any(p=>p.X+by.X < -5 || p.Y+by.Y < -5 ||
            p.Bounds.End.X+by.X>6 || p.Bounds.End.Y+by.Y>6)) return;
        Record();
        foreach(var p in Blueprint.Modules) { p.X+=by.X; p.Y+=by.Y; }
        Changed();
    }
    private void Changed()
    {
        EmitSignal(SignalName.DesignChanged);
        Hover(_hover);
    }
    private void Paint(Vector2I cell,bool replace)
    {
        if (Mathf.Abs(cell.X)>5 || Mathf.Abs(cell.Y)>5) return;
        var old=At(cell);
        if (_stroke==MouseButton.Right)
        {
            if (old==null) return;
            Record();
            var partner=Partner(old);
            if (partner!=null) Blueprint.Modules.Remove(partner);
            Blueprint.Modules.Remove(old);
        }
        else
        {
            if (old!=null && !replace) return;
            var p=Draft(old?.Cell ?? cell);
            if (old!=null && old.Size!=p.Size) return;
            var oldPair=old==null ? null : Partner(old);
            var pair=Opposite(p);
            if (old!=null && (oldPair==null || pair==null)) { oldPair=null; pair=null; }
            if (!Fits(p,pair,old,oldPair)) return;
            Record();
            if (old!=null) Blueprint.Modules.Remove(old);
            if (oldPair!=null) Blueprint.Modules.Remove(oldPair);
            Blueprint.Modules.Add(p);
            if (pair!=null) Blueprint.Modules.Add(pair);
        }
        Changed();
    }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            if (_layer==Layer.Preview) return;
            var next=CellAt(motion.Position);
            var held=_stroke==MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right;
            if ((motion.ButtonMask&held)==0) EndStroke();
            if (_stroke!=MouseButton.None && _last!=Outside && _last!=next)
            {
                var delta=(next-_last).Abs();
                int steps=Mathf.Max(delta.X,delta.Y);
                for(int i=1;i<=steps;i++)
                    Paint((Vector2I)((Vector2)_last).Lerp(next,(float)i/steps).Round(),motion.ShiftPressed);
            }
            _last=next;
            Hover(next);
        }
        if (e is not InputEventMouseButton b || _layer==Layer.Preview) return;
        AcceptEvent();
        if (!b.Pressed) { if (b.ButtonIndex==_stroke) EndStroke(); return; }
        GrabFocus();
        EndStroke();
        if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            Zoom(b.Position,b.ButtonIndex==MouseButton.WheelUp ? 8 : -8);
            return;
        }
        var cell=CellAt(b.Position);
        Hover(cell);
        if (b.ButtonIndex==MouseButton.Middle && At(cell) is { } part)
        {
            _brush.Rotation=part.Rotation; _brush.Mirrored=part.Mirrored;
            Brush=part.Kind;
            Picked?.Invoke(Brush);
        }
        if (b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
        _stroke=b.ButtonIndex;
        _last=cell;
        Paint(cell,b.ShiftPressed);
    }

    private void DrawOverlay(ModulePlacement p,Vector2 center,HashSet<Vector2I> connected)
    {
        var def=ModuleCatalog.Get(p.Kind);
        var size=(Vector2)p.Size*Cell;
        var rect=new Rect2(center-size/2,size).Grow(-1);
        bool frame=ModuleCatalog.IsHull(p.Kind);
        bool mount=ModuleCatalog.IsWeapon(p.Kind) || Blueprint.Tier>0 && p.Kind is ModuleKind.Cockpit or ModuleKind.Fabricator;
        bool invalid=!connected.Contains(p.Cell) || Blueprint.Tier>0 && ModuleCatalog.Tier(p.Kind)>Blueprint.Tier ||
            mount && !Blueprint.Modules.Any(q=>(ModuleCatalog.IsHull(q.Kind) || Blueprint.Tier==0 && ModuleCatalog.IsArmor(q.Kind)) && q.Touches(p));
        if (_layer==Layer.Health)
        {
            var color=new Color("a6403b").Lerp(new Color("147260"),Mathf.Clamp(def.HitPoints/(180*p.Size.X*p.Size.Y),0,1));
            DrawRect(rect,new Color(color,.88f));
            DrawString(ThemeDB.FallbackFont,rect.Position+Vector2.Down*(rect.Size.Y/2+5),$"{def.HitPoints:0}",HorizontalAlignment.Center,rect.Size.X,14);
        }
        if (_layer==Layer.Connections || invalid && _layer==Layer.Design)
        {
            Color c=invalid ? ModuleCatalog.Red : frame ? VisualStyle.Cyan : new Color("5bdb95");
            DrawRect(rect,new Color(c,.27f)); DrawRect(rect,c,false,2);
        }
        if (_layer!=Layer.Weapons || !ModuleCatalog.IsWeapon(p.Kind)) return;
        float a=p.Rotation*Mathf.Pi/2, half=ModuleCatalog.Rotating(p.Kind) ? Mathf.Pi : Mathf.DegToRad(def.ArcDegrees/2);
        float radius=half==Mathf.Pi ? size.X*.60f : Cell*2.6f;
        DrawArc(center,radius,a-half,a+half,48,VisualStyle.Cyan,2,true);
        if (half<Mathf.Pi)
            foreach(float edge in new[]{a-half,a+half}) DrawLine(center,center+Vector2.FromAngle(edge)*radius,VisualStyle.Cyan,2);
    }
    public override void _Draw()
    {
        bool preview=_layer==Layer.Preview;
        DrawRect(new Rect2(0,0,Extent,Extent),preview ? new Color("060b15") : new Color("04101b"));
        if (!preview)
        {
            for(int i=0;i<=11;i++)
            {
                var c=new Color("153449");
                DrawLine(_origin+new Vector2(i*Cell,0),_origin+new Vector2(i*Cell,11*Cell),c);
                DrawLine(_origin+new Vector2(0,i*Cell),_origin+new Vector2(11*Cell,i*Cell),c);
            }
            DrawLine(_origin+new Vector2(5.5f*Cell,0),_origin+new Vector2(5.5f*Cell,11*Cell),new Color("326177"));
            DrawLine(_origin+new Vector2(0,5.5f*Cell),_origin+new Vector2(11*Cell,5.5f*Cell),Symmetry ? VisualStyle.Cyan : new Color("326177"),Symmetry ? 2 : 1);
        }
        if (!preview)
        {
            for (int x=1;x<11;x++)
            for (int y=1;y<11;y++)
                DrawRect(new Rect2(_origin+new Vector2(x*Cell-1,y*Cell-1),Vector2.One*3),new Color("315369"));
            for (int i=0;i<4;i++)
            {
                bool left=i%2==0,top=i<2;
                DrawRect(new Rect2(left?0:Extent-19,top?0:Extent-3,19,3),UiKit.Mint);
                DrawRect(new Rect2(left?0:Extent-3,top?0:Extent-19,3,19),UiKit.Mint);
            }
        }
        var atlas=ModuleAtlas.Get(ModuleCatalog.Blue);
        var parts=Blueprint.Modules;
        float scale=Cell;
        var pivot=Blueprint.Pivot;
        if (preview && parts.Count>0)
        {
            var bounds=parts.Select(m=>m.Bounds).Aggregate((a,b)=>a.Merge(b));
            scale=Mathf.Min(90,(Extent-BaseCell)/Mathf.Max(bounds.Size.X,bounds.Size.Y));
        }
        Vector2 Center(ModulePlacement p) => preview ? GridCenter+(p.Center-pivot)*scale : _origin+(p.Center+Vector2.One*5.5f)*Cell;
        foreach(var m in parts)
            atlas.Body(this,m.Kind,Center(m),scale,m.Rotation,Colors.White,ModulePainter.Join(m,parts),mirrored:m.Mirrored);
        foreach(var m in parts)
            atlas.Head(this,m.Kind,Center(m),scale,m.Rotation*Mathf.Pi/2,Colors.White,m.Mirrored);
        if (preview) return;
        var connected=Blueprint.ConnectedTo(parts.Where(m=>ModuleCatalog.IsHull(m.Kind)).Take(1).Select(m=>m.Cell),parts.SelectMany(m=>m.Cells()));
        foreach(var m in parts) DrawOverlay(m,Center(m),connected);
        if (Mathf.Abs(_hover.X) > 5 || Mathf.Abs(_hover.Y) > 5) return;
        var existing = At(_hover);
        bool replace = existing != null && Input.IsKeyPressed(Key.Shift);
        var p = replace ? Draft(existing!.Cell) : existing ?? Draft(_hover);
        var partner = existing==null ? null : Partner(existing);
        var other = existing==null ? Opposite(p) : replace ? (partner==null ? null : Opposite(p)) : partner;
        bool valid = replace ? existing!.Size==p.Size && Fits(p,other,existing,partner) : existing!=null || Fits(p,other);
        var color = valid ? VisualStyle.Cyan : ModuleCatalog.Red;
        void Outline(ModulePlacement part)
        {
            var rect = new Rect2(_origin+((Vector2)part.Cell + Vector2.One*5)*Cell,(Vector2)part.Size*Cell)
                .Intersection(new Rect2(0,0,Extent,Extent));
            if ((existing == null || replace) && part.Inside)
                atlas.Preview(this,part.Kind,Center(part),Cell,part.Rotation,new Color(1,1,1,.6f),part.Mirrored);
            DrawRect(rect,new Color(color,.15f)); DrawRect(rect,color,false,2);
        }
        Outline(p);
        if (other != null) Outline(other);
    }
}
