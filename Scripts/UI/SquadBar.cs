using Godot;

namespace SpaceFleet;

public partial class SquadBar : FlowContainer
{
    private GameManager _game = null!;
    private readonly Button[] _cards = new Button[9];
    private readonly Blueprint?[] _designs = new Blueprint?[9];
    private Button _empty = null!;
    private int _next;
    private float _refresh;

    public void Initialize(GameManager game)
    {
        _game = game;
        GrowVertical = GrowDirection.Begin;
        for (int i = 0; i < _cards.Length; i++)
        {
            int number = i + 1;
            var card = UiKit.Button("",() => game.InputController.RecallGroup(number));
            card.TooltipText = L.F("Отряд {0} · {1} — выбрать · Shift+{2} — заменить · двойной щелчок — камера",number,number,number);
            card.AddThemeConstantOverride("icon_max_width",27);
            var row = UiKit.Row(1);
            var remove = UiKit.Button("×",() =>
            {
                game.InputController.RemoveGroup(number);
                _refresh = 0;
            });
            remove.Name = $"RemoveGroup{number}";
            remove.TooltipText = L.F("Расформировать отряд {0}. Корабли останутся под вашим управлением.",number);
            _cards[i] = card;
            row.AddChild(card); row.AddChild(remove); AddChild(row); row.Hide();
        }
        _empty = UiKit.Button(L.T("+ Отряд"),() =>
        {
            if (_next == 0) return;
            if (game.InputController.Selected.Count == 0) game.Hud.Notify(L.T("Выделите корабли для нового отряда."));
            else game.InputController.StoreGroup(_next);
        });
        _empty.TooltipText = L.T("Выделите корабли и нажмите сюда или Shift + номер от 1 до 9.");
        AddChild(_empty);
    }

    public override void _Process(double delta)
    {
        _refresh -= GameManager.RealDelta(delta);
        if (_refresh > 0) return;
        _refresh = .15f;
        _next = 0;
        for (int i = 0; i < _cards.Length; i++)
        {
            int number = i + 1;
            var card = _cards[i];
            int count = _game.InputController.GroupSize(number);
            card.GetParent<Control>().Visible = count > 0;
            if (count == 0) { if (_next == 0) _next = number; continue; }
            card.Text = L.F("{0} · {1} кор.",number,count);
            var design = _game.InputController.GroupDesign(number);
            if (_designs[i] != design)
            {
                _designs[i] = design;
                card.Icon = design == null ? null : BlueprintIcons.Get(design);
            }
        }
        _empty.Visible = _next > 0;
    }
}
