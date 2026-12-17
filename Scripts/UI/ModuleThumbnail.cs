using Godot;

namespace SpaceFleet;

public partial class ModuleThumbnail : Control
{
    public ModuleKind Kind { get; init; }
    public override void _Ready() => TextureFilter = TextureFilterEnum.Nearest;
    public override void _Draw() => ModuleAtlas.Get(ModuleCatalog.Blue).Preview(this,Kind,Size/2,24f/ModuleCatalog.Size(Kind).X,0,Colors.White);
}
