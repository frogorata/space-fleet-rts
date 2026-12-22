using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

// Draw a model on the slipway. It never participates in combat, collisions or fleet counts.
internal sealed class YardAssembly
{
    private readonly Shipyard _yard;
    private readonly Node2D _model = new(), _weld = new();
    private ProductionItem? _item;
    private int[] _joins = Array.Empty<int>();
    private ModulePlacement[] _parts = Array.Empty<ModulePlacement>();
    private Vector2 _center;
    private float _cell, _scale, _progress, _clock, _seconds;
    private int _installed, _quality;
    private bool _small;
    private static readonly Color Guide = new("3e9eba"), Torch = new("58f7ff"), Spark = new("ffb64d");

    public YardAssembly(Shipyard yard)
    {
        _yard = yard;
        yard.AddChild(_model);
        yard.AddChild(_weld);
        _model.Draw += DrawModel;
        _weld.Draw += DrawWeld;
    }

    public void Clear()
    {
        _item = null;
        _parts = Array.Empty<ModulePlacement>();
        _model.Hide();
        _weld.Hide();
    }

    // Breadth first from a central frame, so each piece is attached to an existing one.
    internal static ModulePlacement[] BuildOrder(Blueprint plan)
    {
        var pending = new List<ModulePlacement>(plan.Modules);
        var pivot=plan.Pivot;
        var result = new ModulePlacement[pending.Count];
        int next = 0;
        for (int i = 0; i < result.Length; i++)
        {
            if (i == next)
            {
                var root = pending.MinBy(p => p.Center.DistanceSquaredTo(pivot) + (ModuleCatalog.IsHull(p.Kind) ? 0 : 100))!;
                result[next++] = root;
                pending.Remove(root);
            }
            for (int j = pending.Count - 1; j >= 0; j--)
            {
                if (!result[i].Touches(pending[j])) continue;
                result[next++] = pending[j];
                pending.RemoveAt(j);
            }
        }
        return result;
    }

    public void Start(ProductionItem item)
    {
        if (_item == item && _scale == _yard.DockScale) return;
        _item = item;
        _parts = BuildOrder(item.Blueprint);
        _joins = Array.ConvertAll(_parts,p=>ModulePainter.Join(p,_parts));
        var bounds = _parts[0].Bounds;
        foreach (var part in _parts) bounds = bounds.Merge(part.Bounds);
        _center = (Vector2)bounds.Position + (Vector2)(bounds.Size-Vector2I.One)*.5f;
        _scale = _yard.DockScale;
        _cell = Mathf.Min(ModuleCatalog.CellSize,Mathf.Min(30f/bounds.Size.X,27f/bounds.Size.Y)*_scale);
        _seconds = item.Progress;
        _clock = 0;
        _installed = -1;
        _model.Hide();
        _weld.Hide();
    }

    public void Update(GameManager game,float dt)
    {
        if (_item == null) return;
        _clock -= dt;
        if (_clock > 0) return;
        float zoom = game.Camera.Zoom.X;
        var view = _yard.GetViewportRect().Size / zoom;
        if (!new Rect2(game.Camera.Position - view/2,view).Grow(120).HasPoint(_yard.Position))
        {
            _clock = .15f;
            return;
        }
        _quality = game.Settings.EffectsQuality;
        bool small = _cell * zoom < 2;
        _clock = small ? .16f : _quality == 0 ? .065f : .03f;
        // Between snapshots only advance the visual clock, never the paid order.
        _seconds = _item.Progress;
        if (game.Network.IsClient && !game.Network.Reconnecting && _seconds < _item.Duration)
            _seconds = Mathf.Min(_item.Duration, _seconds + Math.Min(game.Network.SnapshotAge,200UL)*.001f*_yard.ProductionRate);
        _progress = Mathf.Clamp(_seconds/_item.Duration,0,1);
        int installed = Mathf.FloorToInt(_progress*_parts.Length);
        if (_installed != installed || _small != small)
        {
            _installed = installed;
            _small = small;
            _model.Visible = !small;
            _model.QueueRedraw();
        }
        _weld.Show();
        _weld.QueueRedraw();
    }

    private Vector2 At(ModulePlacement part) => (part.Center-_center)*_cell;
    private void DrawModel()
    {
        if (_item == null || _installed < 0) return;
        var atlas = ModuleAtlas.Get(ModuleCatalog.ColorFor(_yard.Team));
        for (int i = _installed; i < _parts.Length; i++)
        {
            var p = _parts[i];
            atlas.Body(_model,p.Kind,At(p),_cell,p.Rotation,new Color(Guide,.38f),_joins[i],close:false,mirrored:p.Mirrored);
        }
        for (int i = 0; i < _installed; i++)
        {
            var p = _parts[i];
            atlas.Preview(_model,p.Kind,At(p),_cell,p.Rotation,Colors.White,p.Mirrored,_joins[i]);
        }
    }

    private void DrawWeld()
    {
        if (_item == null || _installed < 0) return;
        float w = _scale*25;
        float y = _small ? -3 : _yard.LabelY-20;
        float h = _small ? 7 : 3;
        _weld.DrawRect(new Rect2(-w/2,y,w,h).Grow(1),VisualStyle.Navy);
        _weld.DrawRect(new Rect2(-w/2,y,w*_progress,h),Torch);
        if (_small || _installed == _parts.Length) return;

        var part = _parts[_installed];
        var at = At(part);
        var size = (Vector2)part.Size*_cell;
        float phase = _progress*_parts.Length-_installed;
        var atlas = ModuleAtlas.Get(ModuleCatalog.ColorFor(_yard.Team));
        atlas.Preview(_weld,part.Kind,at,_cell,part.Rotation,new Color(.72f,1,1,.28f+.72f*phase),part.Mirrored);
        // Move the heads across the gap before welding the next module.
        float scan = _installed == 0 ? phase : Mathf.Max(0,(phase-.18f)/.82f);
        var tip = at + new Vector2((scan-.5f)*size.X,Mathf.Sin(scan*Mathf.Tau)*size.Y*.31f);
        bool moving = _installed > 0 && phase < .18f;
        if (moving)
        {
            var previous = _parts[_installed-1];
            var from = At(previous) + Vector2.Right * (previous.Size.X*_cell*.5f);
            tip = from.Lerp(tip,Mathf.SmoothStep(0,.18f,phase));
        }
        var top = new Vector2(tip.X,at.Y-size.Y*.5f);
        if (!moving) _weld.DrawLine(top,top+Vector2.Down*size.Y,new Color(Torch,.8f),1.2f);
        // Two sliding emitters follow opposite sides of the hull.
        for (int side=-1;side<=1;side+=2)
        {
            float rail = Mathf.Clamp(tip.Y/_scale + side*9,-14,14);
            var origin = new Vector2(side*16,rail)*_scale;
            _weld.DrawRect(new Rect2(origin-Vector2.One*_scale*2,Vector2.One*_scale*4),VisualStyle.Navy);
            _weld.DrawRect(new Rect2(origin-Vector2.One*_scale,Vector2.One*_scale*2),Torch);
            if (_quality > 0)
                _weld.DrawLine(origin,tip,new Color(Torch,.22f),4+Mathf.Sin(_seconds*29),true);
            _weld.DrawLine(origin,tip,Torch,1.8f,true);
            _weld.DrawLine(origin,tip,Colors.White,.8f,true);
        }
        _weld.DrawCircle(tip,2.1f,Colors.White);
        if (_quality == 0 || moving) return;
        VisualStyle.Glow(_weld,tip,13,Torch,.82f);
        for (int i=0;i<(_quality == 2 ? 9 : 5);i++)
        {
            float age = Mathf.PosMod(_seconds*3.4f+i*.39f,1);
            var dir = Vector2.Right.Rotated(i*2.4f+_installed);
            var end = tip+dir*age*(9+i);
            _weld.DrawLine(end-dir*2,end,new Color(Spark,1-age),1.6f);
        }
    }
}
