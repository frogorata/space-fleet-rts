using Godot;

namespace SpaceFleet;

public static class EnemyDesigns
{
    private static ModulePlacement M(ModuleKind kind,int x,int y) => new() { Kind = kind,X = x,Y = y };
    public static Blueprint MissileCorvette() => new() { Name = L.T("Корсар"),Modules = new()
    {
        M(ModuleKind.Hull,0,0),M(ModuleKind.Armor,1,0),M(ModuleKind.Missile,1,-1),M(ModuleKind.Missile,1,1),
        M(ModuleKind.Engine,-1,0),M(ModuleKind.Engine,-2,0),M(ModuleKind.Ammo,0,1),M(ModuleKind.Flak,0,-1),
        M(ModuleKind.Battery,-1,1),M(ModuleKind.Shield,-1,-1)
    }};
    public static Blueprint LaserEscort() => new() { Name = L.T("Призма"),Modules = new()
    {
        M(ModuleKind.Hull,0,0),M(ModuleKind.Armor,1,0),M(ModuleKind.Laser,2,0),M(ModuleKind.Laser,1,1),
        M(ModuleKind.Engine,-1,0),M(ModuleKind.Engine,-1,-1),M(ModuleKind.Battery,0,1),
        M(ModuleKind.Battery,0,-1),M(ModuleKind.Shield,-2,0)
    }};
}
