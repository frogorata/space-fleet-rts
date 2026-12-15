using Godot;

namespace SpaceFleet;

public partial class ModuleThumbnail : Control
{
    public ModuleKind Kind { get; init; }
    public override void _Draw() => ModulePainter.Draw(this,Kind,Size / 2,24,0,ModuleCatalog.Blue);
}
