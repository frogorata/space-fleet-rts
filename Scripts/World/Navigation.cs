using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceFleet;

public static class Navigation
{
    public const int SearchBudget = 1600;
    private static bool Blocks(Vector2 center,float size,Vector2 from,Vector2 to,float margin)
    {
        float limit = size + margin;
        var first = center - from;
        var segment = to - from;
        float approach = first.Dot(segment);
        float distance = first.LengthSquared(), threshold = limit * limit;
        // A ship touching terrain may leave its safety margin, never cut further into it.
        if (margin > 0 && distance < threshold && approach <= 0 && center.DistanceSquaredTo(to) > distance) return false;
        float length = segment.LengthSquared();
        if (length > 0 && approach > 0)
            distance = (first - segment * Mathf.Min(1,approach / length)).LengthSquared();
        return distance < threshold;
    }

    public static bool Clear(WorldManager world,Vector2 from,Vector2 to,float margin)
    {
        var min=from.Min(to)-Vector2.One*margin;
        var max=from.Max(to)+Vector2.One*margin;
        foreach (var rock in world.Asteroids)
        {
            var center=rock.Center;
            float r=rock.Radius;
            if (center.X+r<min.X || center.X-r>max.X || center.Y+r<min.Y || center.Y-r>max.Y) continue;
            if (Blocks(center,r,from,to,margin)) return false;
        }
        if (margin > 0)
        {
            foreach (var station in world.Bases)
                if (station.Alive && Blocks(station.Position,station.Radius,from,to,margin)) return false;
            foreach (var dock in world.RepairDocks)
                if (Blocks(dock.Position,RepairDock.BodyRadius,from,to,margin)) return false;
            foreach (var station in world.Installations)
                if (station.BlocksMovement && Blocks(station.Site,Installation.CollisionRadius,from,to,margin)) return false;
        }
        return true;
    }
    public static bool ClearTraffic(WorldManager world,Vector2 from,Vector2 to,float radius,ShipController? actor)
    {
        foreach (var ship in world.TrafficCandidates)
        {
            if (BlocksTraffic(ship,actor) && Blocks(ship.Position,ship.Radius,from,to,radius + 8)) return false;
        }
        return true;
    }

    private static bool BlocksTraffic(ShipController ship,ShipController? actor) => ship != actor && ship.Alive &&
        ship.CanBlockTraffic && ship.Velocity.LengthSquared() <= 225;

    private static bool InCluster(WorldManager world,Vector2 from,float radius)
    {
        float nearby = radius + Installation.CollisionRadius + 65;
        int neighbors = 0;
        foreach (var station in world.Installations)
            if (station.Alive && station.Yard == null && from.DistanceSquaredTo(station.Site) < nearby*nearby && ++neighbors == 2) return true;
        return false;
    }

    public static List<Vector2> Route(WorldManager world,Vector2 from,Vector2 to,float radius,ShipController? actor = null,int visitLimit = 20000)
        => Route(world,from,to,radius,actor,visitLimit,out _);

    public static List<Vector2> Route(WorldManager world,Vector2 from,Vector2 to,float radius,ShipController? actor,int visitLimit,out bool tight)
    {
        // Use the physical separation (+8) and one extra pixel inside clusters.
        tight = InCluster(world,from,radius);
        float padding = tight ? 1 : 10;
        // Read scene positions once per search, rather than crossing into the engine for every grid edge.
        var obstacles = world.Asteroids.Select(a => (a.Center,a.Radius + 10))
            .Concat(world.Bases.Where(b => b.Alive).Select(b => (b.Position,b.Radius + 10)))
            .Concat(world.RepairDocks.Select(d => (d.Position,RepairDock.BodyRadius + padding)))
            .Concat(world.Installations.Where(s => s.BlocksMovement).Select(s => (s.Site,Installation.CollisionRadius + padding)));
        if (actor != null)
            obstacles = obstacles.Concat(world.Ships.Where(s => BlocksTraffic(s,actor)).Select(s => (s.Position,s.Radius + 8)));
        const float bucketSize = 480;
        Vector2I Bucket(Vector2 p) => new(Mathf.FloorToInt(p.X / bucketSize),Mathf.FloorToInt(p.Y / bucketSize));
        var circles = new Dictionary<Vector2I,List<(Vector2 Center,float Size)>>();
        foreach (var (center,size) in obstacles)
        {
            var startBucket = Bucket(center - Vector2.One * (size + radius));
            var endBucket = Bucket(center + Vector2.One * (size + radius));
            for (int y = startBucket.Y; y <= endBucket.Y; y++)
            for (int x = startBucket.X; x <= endBucket.X; x++)
            {
                var key = new Vector2I(x,y);
                if (!circles.TryGetValue(key,out var local)) circles[key] = local = new();
                local.Add((center,size));
            }
        }
        bool Passable(Vector2 a,Vector2 b)
        {
            var startBucket = Bucket(a.Min(b));
            var endBucket = Bucket(a.Max(b));
            for (int y = startBucket.Y; y <= endBucket.Y; y++)
            for (int x = startBucket.X; x <= endBucket.X; x++)
                if (circles.TryGetValue(new Vector2I(x,y),out var local))
                    foreach (var (center,size) in local)
                        if (Blocks(center,size,a,b,radius)) return false;
            return true;
        }
        if (Passable(from,to)) return new() { to };
        // In a station cluster an entire exit can fall between two coarse grid rows.
        float cell = tight ? 16 : from.DistanceSquaredTo(to) > 4000 * 4000 ? 120 : 72;
        Vector2 origin = tight ? from : Vector2.Zero;
        Vector2I Cell(Vector2 p) => new(Mathf.RoundToInt((p.X-origin.X) / cell),Mathf.RoundToInt((p.Y-origin.Y) / cell));
        Vector2 At(Vector2I p) => origin + new Vector2(p.X * cell,p.Y * cell);
        var start = Cell(from); var end = Cell(to);
        var open = new PriorityQueue<Vector2I,float>(); open.Enqueue(start,0);
        var costs = new Dictionary<Vector2I,float> { [start] = 0 };
        var previous = new Dictionary<Vector2I,Vector2I>();
        var closed = new HashSet<Vector2I>();
        var goal = start; bool found = false;
        float closest = from.DistanceSquaredTo(to);
        while (closed.Count < visitLimit && open.TryDequeue(out var current,out _))
        {
            if (!closed.Add(current)) continue;
            var position = current == start ? from : At(current);
            if ((current == end || position.DistanceTo(to) < cell * 1.5f) && Passable(position,to)) { goal = current; found = true; break; }
            // Only use fine steps to leave the cluster. Resume long-range routing outside it.
            if (tight && position.DistanceSquaredTo(from) >= 320*320)
            {
                goal = current;
                found = Passable(position,to);
                break;
            }
            float remaining = position.DistanceSquaredTo(to);
            if (remaining < closest) { goal = current; closest = remaining; }
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0) continue;
                var next = current + new Vector2I(x,y); var at = At(next);
                float cost = costs[current] + position.DistanceTo(at);
                if (closed.Contains(next) || world.ClampPosition(at,radius + 12) != at) continue;
                if (costs.TryGetValue(next,out float old) && old <= cost) continue;
                if (!Passable(position,at)) continue;
                costs[next] = cost; previous[next] = current;
                open.Enqueue(next,cost + at.DistanceTo(to));
            }
        }
        if (!found && (open.Count == 0 || goal == start || from.DistanceTo(At(goal)) < cell * 2)) return new();
        var raw = new List<Vector2>();
        if (found) raw.Add(to);
        while (goal != start) { raw.Add(At(goal)); goal = previous[goal]; }
        raw.Reverse();
        var route = new List<Vector2>(); var anchor = from;
        for (int i = 0; i < raw.Count;)
        {
            int furthest = i;
            while (furthest + 1 < raw.Count && Passable(anchor,raw[furthest + 1])) furthest++;
            anchor = raw[furthest]; route.Add(anchor); i = furthest + 1;
        }
        return route;
    }
}
