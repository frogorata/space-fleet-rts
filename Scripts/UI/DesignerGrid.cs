using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class DesignerGrid : Control
{
    [Signal] public delegate void DesignChangedEventHandler();
    public Blueprint Blueprint { get; set; } = new();
    public ModuleKind Brush { get; set; }
    public int BrushRotation { get; set; }
    private Vector2I _hover = new(-100,-100);
    private const int Cell = 36;
    public void Initialize()
    {
        CustomMinimumSize = new Vector2(396,396); MouseDefaultCursorShape = CursorShape.Cross; FocusMode = FocusModeEnum.Click;
        MouseExited += () => { _hover = new Vector2I(-100,-100); QueueRedraw(); };
    }
    public void RotatePart()
    {
        var module = Blueprint.Modules.FirstOrDefault(m => m.Cell == _hover);
        if (module != null) { module.Rotation = (module.Rotation + 1) % 4; EmitSignal(SignalName.DesignChanged); }
        else BrushRotation = (BrushRotation + 1) % 4;
        QueueRedraw();
    }
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion) { _hover = new Vector2I((int)(motion.Position.X / Cell) - 5,(int)(motion.Position.Y / Cell) - 5); QueueRedraw(); }
        if (@event is not InputEventMouseButton { Pressed: true } b || b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
        GrabFocus();
        var cell = new Vector2I((int)(b.Position.X / Cell) - 5,(int)(b.Position.Y / Cell) - 5);
        if (Mathf.Abs(cell.X) > 5 || Mathf.Abs(cell.Y) > 5) return;
        var existing = Blueprint.Modules.FirstOrDefault(m => m.Cell == cell);
        if (b.ButtonIndex == MouseButton.Right && existing != null) Blueprint.Modules.Remove(existing);
        else if (b.ButtonIndex == MouseButton.Left && existing == null && Blueprint.Modules.Count < ModuleCatalog.MaxModules)
            Blueprint.Modules.Add(new ModulePlacement { Kind = Brush, X = cell.X, Y = cell.Y, Rotation = BrushRotation });
        else { AcceptEvent(); return; }
        EmitSignal(SignalName.DesignChanged); QueueRedraw(); AcceptEvent();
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
        DrawLine(new Vector2(0,198),new Vector2(396,198),new Color("cedced"));
        foreach (var m in Blueprint.Modules)
            ModulePainter.Draw(this,m.Kind,new Vector2(m.X + 5.5f,m.Y + 5.5f) * Cell,Cell,m.Rotation * Mathf.Pi / 2,ModuleCatalog.Blue,1,m.Rotation * Mathf.Pi / 2);
        if (Mathf.Abs(_hover.X) <= 5 && Mathf.Abs(_hover.Y) <= 5)
        {
            var rect = new Rect2(new Vector2(_hover.X + 5,_hover.Y + 5) * Cell,Vector2.One * Cell);
            var color = Blueprint.Modules.Any(m => m.Cell == _hover) ? ModuleCatalog.Red : ModuleCatalog.Blue;
            DrawRect(rect,new Color(color,.12f)); DrawRect(rect,color,false,2);
            if (!Blueprint.Modules.Any(m => m.Cell == _hover))
                ModulePainter.Draw(this,Brush,rect.GetCenter(),Cell,BrushRotation * Mathf.Pi / 2,new Color(ModuleCatalog.Blue,.5f),1,BrushRotation * Mathf.Pi / 2);
        }
    }
}
