using Godot;

namespace SpaceFleet;

public partial class ShipModule : Node2D
{
    public ModulePlacement Placement { get; private set; } = new();
    public ModuleDefinition Definition { get; private set; } = null!;
    public ShipController Ship { get; private set; } = null!;
    public float Hp { get; private set; }
    public bool Alive => Hp > 0;
    public float Cooldown { get; set; }
    public float AimAngle { get; set; }
    internal float DrawnAngle { get; private set; }
    internal Vector2 Offset { get; private set; }
    public void Initialize(ShipController ship, ModulePlacement placement,float healthFraction = 1)
    {
        Ship = ship; Placement = placement.Copy(); Definition = ModuleCatalog.Get(placement.Kind);
        Hp = Definition.HitPoints * healthFraction; Position = Offset = new Vector2(placement.X, placement.Y) * ModuleCatalog.CellSize;
        Cooldown = (placement.X * 7 + placement.Y * 11 + 37) % 9 * .055f;
        AimAngle = placement.Rotation * Mathf.Pi / 2;
    }
    public void Damage(float amount)
    {
        if (!Alive) return;
        Hp = Mathf.Max(0, Hp - amount); QueueRedraw();
        if (!Alive) Ship.OnModuleDestroyed(this);
    }
    public void Repair(float amount) { Hp = Mathf.Min(Definition.HitPoints,Hp + amount); QueueRedraw(); }
    public void ApplyReplica(float hp) { if (Hp != hp) { Hp = hp; QueueRedraw(); } }
    public override void _Draw()
    {
        DrawnAngle = AimAngle;
        bool thrusting = Placement.Kind == ModuleKind.Engine && Ship.Velocity.LengthSquared() > 900;
        if (Ship.World.Atlas?.TryDraw(this,Ship.Visual.Detail,thrusting) == true) return;
        float wear = Hp / Definition.HitPoints;
        float time = Ship.VisualTime + Placement.Y * .17f + Placement.X * .47f + Ship.Serial * .23f;
        ModulePainter.Draw(this,Placement.Kind,Vector2.Zero,ModuleCatalog.CellSize,
            Placement.Rotation * Mathf.Pi / 2,ModuleCatalog.ColorFor(Ship.Team),wear,AimAngle,
            thrusting,Ship.Visual.Detail,time);
        if (wear >= .45f || Ship.Visual.Detail < 2) return;
        var hot = new Color("ff7533");
        VisualStyle.Glow(this,Vector2.Zero,13 + 3 * Mathf.Sin(time * 17),hot,.8f);
        for (int i = 0; i < 3; i++)
        {
            float t = Mathf.PosMod(time * 1.6f + i / 3f,1);
            var at = new Vector2(-21 * t,Mathf.Sin(time * 7 + i) * 5 * t);
            DrawCircle(at,3 + 6 * t,new Color(.17f,.19f,.23f,.58f * (1 - t)));
            DrawCircle(at + Vector2.Up * 3,1.8f * (1 - t),VisualStyle.Amber);
        }
    }
}
