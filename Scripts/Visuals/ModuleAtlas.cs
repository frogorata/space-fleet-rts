using Godot;
using System;

namespace SpaceFleet;

/// <summary>Render undamaged, stationary parts once with the same painter as the editor.</summary>
public partial class ModuleAtlas : SubViewport
{
    private const int Tile = 48;
    private const int Padding = 4;
    private readonly ModuleKind[] _kinds = Enum.GetValues<ModuleKind>();
    private int _teams;
    private Texture2D _sheet = null!;
    private static int Row(int team,int detail,int rotation) => (team*2 + detail-1)*4 + rotation;

    public void Initialize(int teams)
    {
        _teams = teams;
        Disable3D = true;
        TransparentBg = true;
        Size = new Vector2I(_kinds.Length*Tile,teams*8*Tile);
        RenderTargetUpdateMode = UpdateMode.Once;
        var layer = new Node2D();
        AddChild(layer);
        layer.Draw += () =>
        {
            for (int team=0; team<teams; team++)
            for (int detail=1; detail<=2; detail++)
            for (int turn=0; turn<4; turn++)
            foreach (var kind in _kinds)
            {
                if (turn != 0 && !Rotates(kind)) continue;
                var center = new Vector2((int)kind+.5f,Row(team,detail,turn)+.5f)*Tile;
                float angle = turn*Mathf.Pi/2;
                ModulePainter.Draw(layer,kind,center,Tile-2*Padding,angle,ModuleCatalog.ColorFor((Team)team),
                    turretAngle:angle,detail:detail);
            }
        };
        _sheet = GetTexture();
    }

    private static bool Rotates(ModuleKind kind) => ModuleCatalog.IsArmor(kind) ||
        kind is ModuleKind.Engine or ModuleKind.Cockpit or ModuleKind.Laser or ModuleKind.Missile or ModuleKind.Turret or ModuleKind.Flak;

    internal bool TryDraw(ShipModule module,int detail,bool thrusting)
    {
        var part = module.Placement;
        int team = (int)module.Ship.Team;
        if (team < 0 || team >= _teams || detail < 1 || module.Hp < module.Definition.HitPoints ||
            part.Kind == ModuleKind.Engine && thrusting ||
            part.Kind is ModuleKind.Turret or ModuleKind.Flak && module.AimAngle != part.Rotation * Mathf.Pi / 2)
            return false;
        int turn = Rotates(part.Kind) ? part.Rotation & 3 : 0;
        var source = new Rect2((int)part.Kind * Tile,Row(team,detail,turn) * Tile,Tile,Tile);
        float side = ModuleCatalog.CellSize * Tile / (Tile-2*Padding);
        module.DrawTextureRectRegion(_sheet,new Rect2(Vector2.One*(-side/2),Vector2.One*side),source);
        return true;
    }
}
