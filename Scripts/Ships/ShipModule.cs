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
    internal float LastFired = -1;
    public float AimAngle { get; set; }
    internal float ReplicaAngle { get; set; }
    public Vector2 Position => Offset;
    public Vector2 GlobalPosition => Ship.ToGlobal(Offset);
    public Rect2 HitBox { get; private set; }
    internal int Wear => Hp < Definition.HitPoints * .45f ? 2 : Hp < Definition.HitPoints * .85f ? 1 : 0;
    internal Plating Skin;
    internal byte Scorch { get; private set; }
    internal void SetScorch(byte side)
    {
        if (Scorch == side) return;
        Scorch = side;
        Ship.Visual.RefreshHull();
    }
    internal int HullMask;
    internal Vector2 Offset { get; private set; }
    public void Initialize(ShipController ship, ModulePlacement placement,float healthFraction = 1)
    {
        Ship = ship; Placement = placement.Copy(); Definition = ModuleCatalog.Get(placement.Kind);
        Hp = Definition.HitPoints * healthFraction; Offset = (placement.Center-ship.Pivot) * ModuleCatalog.CellSize;
        var size = (Vector2)placement.Size * ModuleCatalog.CellSize;
        HitBox = new Rect2(Offset - size/2,size);
        Cooldown = placement.Kind == ModuleKind.Interceptor ? 0 : (placement.X * 7 + placement.Y * 11 + 37) % 9 * .055f;
        ReplicaAngle = AimAngle = placement.Rotation * Mathf.Pi / 2;
    }
    public void Damage(float amount) => Damage(amount,Offset);
    internal void Damage(float amount,Vector2 entry)
    {
        if (!Alive) return;
        float hp = Mathf.Max(0, Hp - amount);
        var skin = Skin;
        skin.Strike(entry,Hp/Definition.HitPoints,hp/Definition.HitPoints);
        SetHealth(hp,skin);
        if (!Alive) Ship.OnModuleDestroyed(this,entry);
    }
    public void Repair(float amount)
    {
        float hp = Mathf.Min(Definition.HitPoints,Hp+amount);
        var skin = Skin;
        skin.Restore(hp/Definition.HitPoints);
        SetHealth(hp,skin);
    }
    public void ApplyReplica(float hp,ushort marks=0,bool known=true)
    {
        if (hp != Hp || marks != Skin.Marks) SetHealth(hp,new Plating(marks),known);
    }
    private void SetHealth(float value,Plating skin,bool known=true)
    {
        int wear = Wear;
        skin.UpdateHeat(Skin,known && value < Hp);
        if (known && value>0 && value<Hp && skin.Fracture>Skin.Fracture) Ship.ShedPlate(this,skin);
        Hp = value;
        if (Wear != wear || Ship.Visual.Detail==2 && Skin.Marks != skin.Marks) Ship.Visual.RefreshHull();
        Skin = skin;
    }
}
