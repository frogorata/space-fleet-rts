using Godot;

namespace SpaceFleet;

public partial class CameraController : Camera2D
{
    public Vector2 TargetPosition { get; private set; } = new(880,1300);
    private float _targetZoom = .85f;
    private GameManager _game = null!;
    private bool _panning, _dragged;
    private Vector2 _press;
    public void Initialize(GameManager game)
    {
        _game = game; TargetPosition = game.Home.Position + game.World.Inward(game.Home.Position) * 560; Position = TargetPosition; Zoom = Vector2.One * _targetZoom; Enabled = true; MakeCurrent();
    }
    public void Focus(Vector2 at) => TargetPosition = _game.World.ClampPosition(at,20);
    public override void _Process(double delta)
    {
        float dt = GameManager.RealDelta(delta);
        if (GetViewport().GuiGetFocusOwner() is not LineEdit && !_game.ModalOpen && !_game.MainMenuOpen && !Input.IsKeyPressed(Key.Ctrl))
        {
            int Held(ShortcutId id) => Input.IsPhysicalKeyPressed(_game.Settings.Keys[id]) ? 1 : 0;
            var direction = new Vector2(Held(ShortcutId.Right) - Held(ShortcutId.Left),Held(ShortcutId.Down) - Held(ShortcutId.Up));
            TargetPosition += direction.Normalized() * 850 * dt / _targetZoom;
        }
        TargetPosition = _game.World.ClampPosition(TargetPosition,0);
        Position = Position.Lerp(TargetPosition,1 - Mathf.Exp(-dt * 10));
        Zoom = Zoom.Lerp(Vector2.One * _targetZoom,1 - Mathf.Exp(-dt * 12));
    }
    public override void _UnhandledInput(InputEvent @event)
    {
        if (_game.ModalOpen || _game.MainMenuOpen) return;
        if (@event is InputEventMouseButton b)
        {
            if (b.ButtonIndex == MouseButton.Middle)
            {
                if (b.Pressed) { _press = b.Position; _dragged = false; }
                else if (_panning && !_dragged && _press.DistanceSquaredTo(b.Position) < 25 && _game.InputController.HasBuilderSelected)
                    _game.Hud.BuildOrShowYard();
                _panning = b.Pressed;
            }
            if (b.Pressed && b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                float old = _targetZoom;
                _targetZoom = Mathf.Clamp(_targetZoom * (b.ButtonIndex == MouseButton.WheelUp ? 1.16f : 1 / 1.16f), _game.Rules.Strategic ? .065f : .2f, 2.2f);
                Vector2 mouseWorld = GetGlobalMousePosition();
                TargetPosition = mouseWorld + (TargetPosition - mouseWorld) * old / _targetZoom;
                GetViewport().SetInputAsHandled();
            }
        }
        if (@event is InputEventMouseMotion m && _panning)
        {
            _panning = (m.ButtonMask & MouseButtonMask.Middle) != 0;
            if (_panning)
            {
                if (_dragged) TargetPosition -= m.Relative / Zoom;
                else if (_press.DistanceSquaredTo(m.Position) >= 25)
                {
                    _dragged = true;
                    TargetPosition -= (m.Position - _press) / Zoom;
                }
            }
        }
    }
}
