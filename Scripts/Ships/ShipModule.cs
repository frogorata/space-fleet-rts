using Godot;

namespace SpaceFleet;

public sealed class ShipModule
{
    public ModulePlacement Placement { get; private set; } = new();
    public ModuleDefinition Definition { get; private set; } = null!;
    public ShipController Ship { get; private set; } = null!;
    public float Hp { get; private set; }
    public bool Alive => Hp > 0;
    public float Cooldown { get; set; }
    public float AimAngle { get; set; }
    internal float ReplicaAngle { get; set; }
    public Vector2 Position => Offset;
    public Vector2 GlobalPosition => Ship.ToGlobal(Offset);
    public Rect2 HitBox { get; private set; }
    internal int Wear => Hp < Definition.HitPoints * .45f ? 2 : Hp < Definition.HitPoints * .85f ? 1 : 0;
    internal Vector2 Offset { get; private set; }
    public void Initialize(ShipController ship, ModulePlacement placement,float healthFraction = 1)
    {
        Ship = ship; Placement = placement.Copy(); Definition = ModuleCatalog.Get(placement.Kind);
        Hp = Definition.HitPoints * healthFraction; Offset = placement.Center * ModuleCatalog.CellSize;
        var size = (Vector2)placement.Size * ModuleCatalog.CellSize;
        HitBox = new Rect2(Offset - size/2,size);
        Cooldown = placement.Kind == ModuleKind.Interceptor ? 0 : (placement.X * 7 + placement.Y * 11 + 37) % 9 * .055f;
        ReplicaAngle = AimAngle = placement.Rotation * Mathf.Pi / 2;
    }
    public void Damage(float amount)
    {
        if (!Alive) return;
        SetHealth(Mathf.Max(0, Hp - amount));
        if (!Alive) Ship.OnModuleDestroyed(this);
    }
    public void Repair(float amount) => SetHealth(Mathf.Min(Definition.HitPoints,Hp + amount));
    public void ApplyReplica(float hp) { if (hp != Hp) SetHealth(hp); }
    private void SetHealth(float value)
    {
        int wear = Wear;
        Hp = value;
        if (Wear != wear) Ship.Visual.RefreshHull();
    }
}
