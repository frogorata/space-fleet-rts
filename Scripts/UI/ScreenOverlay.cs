using Godot;
using System.Linq;

namespace SpaceFleet;

public partial class ScreenOverlay : Control
{
    public GameManager Game { get; set; } = null!;
    public override void _Process(double delta) => QueueRedraw();
    public override void _Draw()
    {
        if (Game == null || Game.ModalOpen) return;
        var input = Game.InputController;
        var canvas = Game.World.GetCanvasTransform();
        float scale = Game.Camera.Zoom.X;
        if (Game.Sandbox?.Target is { Meter:{ } meter } dummy)
            meter.DrawReadout(this,canvas*dummy.Position,scale,Game.Elapsed);
        if (Game.Sandbox is { Active:{ } tool } session && (session.ShipOrigin.HasValue || GetViewport().GuiGetHoveredControl() == null))
        {
            var at = session.ShipOrigin ?? canvas.AffineInverse() * GetLocalMousePosition();
            bool valid = session.CheckSite(tool,ref at).Length==0;
            bool erase = tool.Mode==SandboxSession.Action.Erase;
            var color = valid && !erase ? ModuleCatalog.ColorFor(tool.Side) : ModuleCatalog.Red;
            var center = canvas*at;
            float radius = Mathf.Max(12,(tool.Design?.Radius ?? (tool.Mode is SandboxSession.Action.Bot or SandboxSession.Action.Headquarters ? 100 : 62))*scale);
            if (tool.Mode==SandboxSession.Action.Target)
                DrawCircle(center,Mathf.Max(4,radius*.32f),valid ? VisualStyle.Amber : color);
            if (tool.Mode==SandboxSession.Action.Building)
                StrategicEconomy.DrawBlueprint(this,tool.Kind,center,Mathf.Max(.22f,scale),color);
            DrawCircle(center,radius,new Color(color,.14f));
            DrawArc(center,radius,0,Mathf.Tau,48,color,2,true);
            if (session.ShipOrigin.HasValue && center.DistanceTo(GetLocalMousePosition())>=7)
            {
                var end = GetLocalMousePosition();
                var dir = (end-center).Normalized();
                DrawLine(center,end,color,2,true);
                foreach (int sign in new[] {-1,1}) DrawLine(end,end-dir.Rotated(sign*.5f)*14,color,3,true);
            }
            if (!valid || erase)
            {
                DrawLine(center-Vector2.One*8,center+Vector2.One*8,color,2,true);
                DrawLine(center-new Vector2(8,-8),center+new Vector2(8,-8),color,2,true);
            }
            else DrawString(ThemeDB.FallbackFont,center+new Vector2(12,-14),Game.Rules.PositionName((int)tool.Side)+
                (tool.Count>1 ? $" ×{tool.Count}" : ""),HorizontalAlignment.Left,-1,15,color);
        }
        if (input.SelectedBase is { Alive: true } home)
        {
            DrawArc(canvas * home.Position,(home.Radius + 10) * scale,0,Mathf.Tau,64,VisualStyle.Cyan,1.5f,true);
            DrawFireOrders(canvas * home.Position,BaseStation.FireRange,home.FireOrders());
        }
        void DrawFireOrders(Vector2 center,float range,float[]? orders)
        {
            DrawArc(center,range*scale,0,Mathf.Tau,128,new Color("f1ac49c0"),1.6f,true);
            if (orders==null) return;
            var previous=center;
            for(int i=0;i+1<orders.Length;i+=2)
            {
                var next=canvas*new Vector2(orders[i],orders[i+1]);
                if (next.DistanceSquaredTo(previous)>1) DrawDashedLine(previous,next,ModuleCatalog.Red,1.6f,8);
                DrawArc(next,14,0,Mathf.Tau,32,ModuleCatalog.Red,2,true);
                var badge=next+new Vector2(19,-19);
                DrawCircle(badge,12,VisualStyle.Navy);
                DrawArc(badge,12,0,Mathf.Tau,24,ModuleCatalog.Red,2,true);
                DrawString(ThemeDB.FallbackFont,badge+new Vector2(-12,5),(i/2+1).ToString(),HorizontalAlignment.Center,24,14,Colors.White);
                previous=next;
            }
        }
        foreach (var building in input.Structures)
        {
            if (!GodotObject.IsInstanceValid(building) || !building.Alive) continue;
            var center = canvas * building.Position;
            DrawArc(center,Mathf.Max(8,66 * scale),0,Mathf.Tau,48,VisualStyle.Cyan,1.5f,true);
            if (building.FireRange>0) DrawFireOrders(center,building.FireRange,building.FireOrders());
            if (building.Kind == InstallationKind.Interceptor)
                DrawArc(center,Installation.InterceptorRadius * scale,0,Mathf.Tau,96,new Color("58f7aeaa"),1.5f,true);
            if (building.Dock != null)
                DrawArc(center,RepairDock.ServiceRadius * scale,0,Mathf.Tau,96,new Color(VisualStyle.Cyan,.58f),1.5f,true);
        }
        var salvageRoutes = new System.Collections.Generic.Dictionary<int,(Vector2 End,int Number)>();
        if (input.HasBuilderSelected)
        {
            var shown = new System.Collections.Generic.HashSet<int>();
            foreach (var builder in input.Selected.Where(s => s.CanBuild))
            foreach (var target in Game.Strategy.SalvageTargets(builder.Serial))
            {
                var point = canvas * target.At;
                var previous = salvageRoutes.TryGetValue(builder.Serial,out var route) ? route.End : canvas * builder.Position;
                salvageRoutes[builder.Serial] = (point,target.Number);
                if (!shown.Add(target.Id)) continue;
                if (previous.DistanceSquaredTo(point)>1)
                    DrawDashedLine(previous,point,new Color(VisualStyle.Cyan,.42f),1.2f,8);
                float r = Mathf.Max(12,48 * scale);
                var tint = target.Number == 1 ? VisualStyle.Amber : VisualStyle.Cyan;
                DrawCircle(point,r,new Color(tint,.09f));
                DrawArc(point,r,0,Mathf.Tau,40,tint,1.6f,true);
                var badge = point + new Vector2(.71f,-.71f) * r;
                DrawCircle(badge,13,VisualStyle.Navy);
                DrawArc(badge,13,0,Mathf.Tau,24,tint,1.5f,true);
                DrawString(ThemeDB.FallbackFont,badge+new Vector2(-14,4),target.Number.ToString(),HorizontalAlignment.Center,28,12,Colors.White);
            }
        }
        if (input.SalvageCenter is { } start)
        {
            var center = canvas * start;
            var edge = GetLocalMousePosition();
            float radius = Mathf.Max(1,center.DistanceTo(edge));
            DrawCircle(center,radius,new Color(VisualStyle.Cyan,.09f));
            DrawArc(center,radius,0,Mathf.Tau,128,VisualStyle.Cyan,2,true);
            DrawDashedLine(center,edge,VisualStyle.Cyan,1.5f,7);
            DrawString(ThemeDB.FallbackFont,edge + new Vector2(14,-12),L.F("Зачистка · {0:0}",radius / scale),HorizontalAlignment.Left,-1,14,VisualStyle.Cyan);
        }
        if (input.FormationDragging)
        {
            var transform = Game.World.GetCanvasTransform();
            var direction = Vector2.Right.Rotated(input.FormationFacing);
            var origin = transform * input.FormationCenter;
            var pointer = transform * (input.FormationCenter + direction * 150);
            DrawLine(origin,pointer,VisualStyle.Cyan,2,true);
            DrawColoredPolygon(new[] { pointer,pointer - direction.Rotated(.45f) * 13,pointer - direction.Rotated(-.45f) * 13 },VisualStyle.Cyan);
            foreach (var slot in FleetOrders.Line(input.Selected,input.FormationCenter,input.FormationFacing))
            {
                var at = transform * slot.Position;
                float radius = Mathf.Max(5,slot.Ship.Radius * Game.Camera.Zoom.X);
                DrawCircle(at,radius,new Color(VisualStyle.Cyan,.13f));
                DrawArc(at,radius,0,Mathf.Tau,28,VisualStyle.Cyan,1.5f,true);
                DrawLine(at,at + direction * radius,VisualStyle.Cyan,2,true);
            }
        }
        if (input.Placement is { } kind)
        {
            var transform = Game.World.GetCanvasTransform();
            foreach (var at in input.PlacementSites())
                StrategicEconomy.DrawBlueprint(this,kind,transform * at,Mathf.Max(.22f,Game.Camera.Zoom.X),
                    Game.World.IsClear(at,105) && (kind != InstallationKind.Mine || Game.Strategy.MineRuins(at) == null)
                        ? VisualStyle.Cyan : ModuleCatalog.Red);
        }
        var markedTargets = new System.Collections.Generic.HashSet<Vector2>();
        foreach (var ship in input.Selected.Take(16))
        {
            bool collecting = salvageRoutes.TryGetValue(ship.Serial,out var tail);
            var from = collecting ? tail.End : canvas * ship.Position;
            int index = collecting ? tail.Number : 0;
            var markers = ship.RouteMarkers();
            Vector2? loopStart = null;
            // The approach point belongs to the job. Only show subsequent player waypoints.
            if (collecting && ship.Order == OrderKind.Move) markers = markers.Skip(1);
            foreach (var marker in markers)
            {
                var to = Game.World.GetCanvasTransform() * marker.Position;
                if (ship.Order==OrderKind.Patrol && ship.PendingOrderCount==0) loopStart ??= to;
                var color = marker.Attack ? ModuleCatalog.Red : loopStart.HasValue ? UiKit.Mint : ModuleCatalog.Blue;
                DrawDashedLine(from,to,new Color(color,marker.Attack ? .65f : .35f),1.2f,8);
                index++;
                if (marker.Attack && markedTargets.Add(marker.Position))
                {
                    float radius = Mathf.Max(13,marker.TargetRadius * Game.Camera.Zoom.X + 7);
                    for (int quadrant = 0; quadrant < 4; quadrant++)
                    {
                        float angle = quadrant * Mathf.Pi / 2;
                        DrawArc(to,radius,angle + .2f,angle + Mathf.Pi / 2 - .2f,14,color,2,true);
                        var axis = Vector2.Right.Rotated(angle);
                        DrawLine(to + axis * (radius - 6),to + axis * (radius + 4),color,2,true);
                    }
                    DrawString(ThemeDB.FallbackFont,to + new Vector2(radius + 7,-8),L.T("Атака"),HorizontalAlignment.Left,-1,14,color);
                }
                else if (!marker.Attack)
                {
                    DrawArc(to,5,0,Mathf.Tau,16,color,1.2f,true);
                    if (input.Selected[0] == ship)
                        DrawString(ThemeDB.FallbackFont,to + new Vector2(8,-5),$"{index}",HorizontalAlignment.Left,-1,12,color);
                }
                from = to;
            }
            if (loopStart is { } first && index>2 && from.DistanceTo(first)>1)
                DrawDashedLine(from,first,new Color(UiKit.Mint,.35f),1.2f,8);
        }
        if (input.BuildYardMode)
        {
            Vector2 at = Game.World.GetGlobalMousePosition(),screen = Game.World.GetCanvasTransform() * at;
            Vector2 station = Game.World.GetCanvasTransform() * Game.World.Bases[0].Position;
            float zoom = Game.Camera.Zoom.X;
            bool valid = Game.World.ValidateYardSite(Team.Player,at) == "" && Game.Economy.Resources(Team.Player) >= 2000;
            Color color = valid ? new Color("2aaf96") : ModuleCatalog.Red;
            DrawCircle(station,WorldManager.YardBuildRadius * zoom,new Color(ModuleCatalog.Blue,.025f));
            DrawArc(station,WorldManager.YardBuildRadius * zoom,0,Mathf.Tau,80,new Color(ModuleCatalog.Blue,.5f),1.5f,true);
            var rect = new Rect2(screen - new Vector2(55,42) * zoom,new Vector2(110,84) * zoom);
            DrawRect(rect,new Color(color,.2f)); DrawRect(rect,color,false,2);
            DrawString(ThemeDB.FallbackFont,screen + new Vector2(18,28),L.T("ВЕРФЬ / 2000"),HorizontalAlignment.Left,-1,14,color);
        }
        if (input.Dragging)
        {
            var rect = new Rect2(input.DragStart,input.DragCurrent - input.DragStart).Abs();
            DrawRect(rect,new Color(ModuleCatalog.Blue,.07f)); DrawRect(rect,ModuleCatalog.Blue,false,1);
        }
        if (!input.LastOrderAttack && Game.Elapsed - input.LastOrderTime < .85f)
        {
            var at = Game.World.GetCanvasTransform() * input.LastOrderPosition;
            float progress = (Game.Elapsed - input.LastOrderTime) / .85f;
            DrawArc(at,8 + progress * 15,0,Mathf.Tau,32,new Color(ModuleCatalog.Blue,1 - progress),2,true);
            DrawLine(at - Vector2.Right * 5,at + Vector2.Right * 5,ModuleCatalog.Blue,1,true);
            DrawLine(at - Vector2.Down * 5,at + Vector2.Down * 5,ModuleCatalog.Blue,1,true);
        }
        if (input.PatrolMode && input.PatrolPoints.Count > 0)
        {
            var transform = Game.World.GetCanvasTransform();
            var cursor = GetLocalMousePosition();
            var first = transform * input.PatrolPoints[0];
            var previous = first;
            for (int i=0;i<input.PatrolPoints.Count;i++)
            {
                var point = transform * input.PatrolPoints[i];
                if (i>0) DrawDashedLine(previous,point,UiKit.Mint,2,7);
                DrawCircle(point,6,UiKit.Mint);
                DrawString(ThemeDB.FallbackFont,point+new Vector2(9,-8),(i+1).ToString(),HorizontalAlignment.Left,-1,15,UiKit.Mint);
                previous = point;
            }
            if (previous.DistanceTo(cursor)>1) DrawDashedLine(previous,cursor,UiKit.Mint,1.5f,7);
            if (input.PatrolPoints.Count>1 && first.DistanceTo(cursor)>1)
                DrawDashedLine(cursor,first,new Color(UiKit.Mint,.45f),1,6);
        }
        if (input.AttackMode || input.RallyMode || input.PatrolMode || input.DismantleMode)
        {
            var at = GetLocalMousePosition();
            var color = input.DismantleMode ? VisualStyle.Amber : input.AttackMode ? ModuleCatalog.Red : ModuleCatalog.Blue;
            DrawArc(at,15,0,Mathf.Tau,32,color,1.5f,true);
            DrawLine(at - Vector2.Right * 22,at + Vector2.Right * 22,color,1,true);
            DrawLine(at - Vector2.Down * 22,at + Vector2.Down * 22,color,1,true);
        }
    }
}
