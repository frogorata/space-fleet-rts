using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

public enum ShortcutId
{
    Build, Dismantle, Repair, Salvage, Cancel, Stop, Hold, Patrol, Formation, Attack,
    Focus, Home, Designer, Yard, Pause, Help, Up, Left, Down, Right, Slower, Faster
}

public sealed class GameBindings
{
    public static readonly (ShortcutId Id,string Name,Key Default)[] Actions =
    {
        (ShortcutId.Build,"Строить / открыть верфь",Key.B),
        (ShortcutId.Dismantle,"Разобрать постройку или чертёж",Key.R),
        (ShortcutId.Repair,"Отправить на ремонт",Key.T),
        (ShortcutId.Salvage,"Зачистить зону",Key.Z),
        (ShortcutId.Cancel,"Отменить режим приказа",Key.C),
        (ShortcutId.Stop,"Остановить и очистить очередь приказов",Key.X),
        (ShortcutId.Hold,"Удерживать позицию",Key.H),
        (ShortcutId.Patrol,"Патрулировать",Key.P),
        (ShortcutId.Formation,"Построить в линию",Key.G),
        (ShortcutId.Attack,"Атаковать",Key.Q),
        (ShortcutId.Focus,"Камера к выделению",Key.F),
        (ShortcutId.Home,"Камера к базе",Key.Home),
        (ShortcutId.Designer,"Конструктор кораблей",Key.Tab),
        (ShortcutId.Yard,"Поставить верфь",Key.V),
        (ShortcutId.Pause,"Тактическая пауза",Key.Space),
        (ShortcutId.Slower,"Замедлить игру",Key.Minus),
        (ShortcutId.Faster,"Ускорить игру",Key.Plus),
        (ShortcutId.Help,"Справка",Key.F1),
        (ShortcutId.Up,"Камера вверх",Key.W),
        (ShortcutId.Left,"Камера влево",Key.A),
        (ShortcutId.Down,"Камера вниз",Key.S),
        (ShortcutId.Right,"Камера вправо",Key.D)
    };

    private readonly Dictionary<ShortcutId,Key> _keys = Actions.ToDictionary(a => a.Id,a => a.Default);
    public event Action? Changed;
    public Key this[ShortcutId id] => _keys[id];
    public string Label(ShortcutId id) => _keys[id] switch
    {
        Key.Plus => "+", Key.Minus => "−", _ => OS.GetKeycodeString(_keys[id])
    };
    public string CameraKeys => $"{Label(ShortcutId.Up)} / {Label(ShortcutId.Left)} / {Label(ShortcutId.Down)} / {Label(ShortcutId.Right)}";
    private static Key Normalize(Key key) => key switch
    {
        Key.Equal or Key.KpAdd => Key.Plus, Key.KpSubtract => Key.Minus, _ => key
    };
    public static Key Physical(InputEventKey key) => Normalize(key.Keycode is Key.Plus or Key.Minus or Key.KpAdd or Key.KpSubtract
        || key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode);
    public ShortcutId? Find(Key key)
    {
        key = Normalize(key);
        foreach (var pair in _keys) if (pair.Value == key) return pair.Key;
        return null;
    }
    private static bool Allowed(Key key) => key is >= Key.A and <= Key.Z or >= Key.F1 and <= Key.F10
        or Key.F12 or Key.Space or Key.Tab or Key.Home or Key.End or Key.Insert or Key.Delete
        or Key.Up or Key.Down or Key.Left or Key.Right or Key.Pageup or Key.Pagedown or Key.Backspace or Key.Plus or Key.Minus;
    public string Bind(ShortcutId id,Key key)
    {
        key = Normalize(key);
        if (!Allowed(key)) return L.T("Выберите букву, стрелку, клавишу навигации, +, −, Space, Tab или F1–F10, F12.");
        if (Find(key) is { } taken && taken != id)
            return L.F("Эта клавиша занята. Действие «{0}».",L.T(Actions.First(a => a.Id == taken).Name));
        _keys[id] = key;
        Changed?.Invoke();
        return "";
    }
    public void Reset()
    {
        foreach (var a in Actions) _keys[a.Id] = a.Default;
        Changed?.Invoke();
    }
    public void Load(ConfigFile file)
    {
        var next = new Dictionary<ShortcutId,Key>();
        foreach (var a in Actions)
        {
            var data = file.GetValue("keys",a.Id.ToString(),(long)a.Default);
            if (data.VariantType != Variant.Type.Int || !Allowed((Key)(long)data) || next.ContainsValue((Key)(long)data)) return;
            next.Add(a.Id,(Key)(long)data);
        }
        foreach (var pair in next) _keys[pair.Key] = pair.Value;
        Changed?.Invoke();
    }
    public void Save(ConfigFile file)
    {
        foreach (var pair in _keys) file.SetValue("keys",pair.Key.ToString(),(long)pair.Value);
    }
    public void Track(Control control,Action refresh)
    {
        refresh();
        Changed += refresh;
        control.TreeExiting += () => Changed -= refresh;
    }
    public Button Button(string text,ShortcutId id,Action pressed,bool primary = false)
    {
        var button = UiKit.Button("",pressed,primary);
        Track(button,() => button.Text = $"{text} [{Label(id)}]");
        return button;
    }
}
