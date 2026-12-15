using Godot;

namespace SpaceFleet;

public partial class MenuBackdrop : Control
{
    public MenuBackdrop() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Ready() { Resized += QueueRedraw; }
    public override void _Draw()
    {
        DrawTextureRect(VisualStyle.Background,new Rect2(Vector2.Zero,Size),false);
        VisualStyle.Glow(this,new Vector2(Size.X * .85f,Size.Y * .3f),Size.Y * .7f,new Color("afc9fa"),VisualStyle.Dark ? .1f : .4f);
        VisualStyle.Glow(this,new Vector2(Size.X * .12f,Size.Y * .9f),Size.Y * .55f,VisualStyle.Violet,.13f);
        for (int x = 0; x < Size.X; x += 72) DrawLine(new Vector2(x,0),new Vector2(x,Size.Y),VisualStyle.Surface("dae6f340"),1,true);
        for (int y = 0; y < Size.Y; y += 72) DrawLine(new Vector2(0,y),new Vector2(Size.X,y),VisualStyle.Surface("dae6f340"),1,true);
        DrawArc(new Vector2(Size.X * .8f,Size.Y * .4f),Size.Y * .6f,0,Mathf.Tau,100,VisualStyle.Surface("b7cbed60"),1.5f,true);
    }
}
