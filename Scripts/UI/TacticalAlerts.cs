using Godot;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

public enum TacticalEvent { Battle, MineAttack, Capture, Captured }

public sealed class TacticalContact
{
    public TacticalEvent Kind { get; init; }
    public Vector2 Position { get; set; }
    public string Message { get; init; } = "";
    public float Expires { get; set; }
}

public partial class TacticalAlerts : VBoxContainer
{
    private GameManager _game = null!;
    private float _refresh;
    private TacticalContact[] _shown = System.Array.Empty<TacticalContact>();
    public void Initialize(GameManager game) => _game = game;

    public override void _Process(double delta)
    {
        _refresh -= GameManager.RealDelta(delta);
        if (_refresh > 0) return;
        _refresh = .2f;
        var active = _game.Network.Contacts.Where(c => c.Expires > _game.Elapsed)
            .OrderBy(c => c.Kind == TacticalEvent.Battle).ThenByDescending(c => c.Expires).Take(5).ToArray();
        if (_shown.SequenceEqual(active)) return;
        _shown = active;
        UiKit.Clear(this);
        foreach (var contact in active)
        {
            var button = new Button { CustomMinimumSize = new Vector2(42,40),FocusMode = FocusModeEnum.None,TooltipText = contact.Message,
                MouseDefaultCursorShape = CursorShape.PointingHand };
            button.AddThemeStyleboxOverride("normal",UiKit.Box("f6f8fc","dce5f0",7,4));
            button.Draw += () => DrawMarker(button,button.Size / 2,contact.Kind,1.3f);
            button.GuiInput += input =>
            {
                if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left,Pressed: true,DoubleClick: true })
                {
                    _game.Camera.Focus(contact.Position);
                    button.AcceptEvent();
                }
            };
            AddChild(button);
        }
    }

    public static void DrawMarker(CanvasItem canvas,Vector2 at,TacticalEvent kind,float scale)
    {
        Color ink = new("151923");
        if (kind == TacticalEvent.Battle)
        {
            canvas.DrawColoredPolygon(new[] { at + new Vector2(0,-8) * scale,at + new Vector2(8,6) * scale,
                at + new Vector2(-8,6) * scale },VisualStyle.Amber);
            canvas.DrawLine(at - Vector2.Down * 3 * scale,at + Vector2.Down * scale,ink,1.7f * scale,true);
            canvas.DrawCircle(at + Vector2.Down * 3.5f * scale,scale,ink);
            return;
        }
        if (kind == TacticalEvent.MineAttack)
        {
            VisualStyle.Plate(canvas,at,9 * scale,VisualStyle.Amber,ink,6,0);
            canvas.DrawLine(at + new Vector2(-3,4) * scale,at + new Vector2(3,-4) * scale,ink,2 * scale,true);
            canvas.DrawLine(at + new Vector2(-4,-2) * scale,at + new Vector2(5,-2) * scale,ink,2 * scale,true);
            return;
        }
        var color = kind == TacticalEvent.Captured ? VisualStyle.Cyan : new Color("ad94f2");
        canvas.DrawLine(at + new Vector2(-5,-7) * scale,at + new Vector2(-5,7) * scale,color,2 * scale,true);
        canvas.DrawColoredPolygon(new[] { at + new Vector2(-4,-7) * scale,at + new Vector2(7,-4) * scale,
            at + new Vector2(-4,1) * scale },color);
    }
}
