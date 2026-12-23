using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace SpaceFleet;

public static class FleetOrders
{
    public static IEnumerable<(ShipController Ship,Vector2 Position)> Line(IEnumerable<ShipController> fleet,Vector2 center,float facing)
    {
        var side = Vector2.Right.Rotated(facing).Orthogonal();
        var ships = fleet.Where(s => s.Alive).OrderBy(s => s.Position.Dot(side)).ThenBy(s => s.Serial).ToArray();
        float width = ships.Sum(s => s.Radius * 2 + 32);
        float cursor = -width / 2;
        var reserved = new List<(Vector2 Position,float Radius)>();
        foreach (var ship in ships)
        {
            float half = ship.Radius + 16;
            var position = ship.World.FleetSlot(center + side * (cursor + half),ship.Radius,reserved);
            reserved.Add((position,ship.Radius));
            yield return (ship,position);
            cursor += half * 2;
        }
    }
    public const int MaxPatrolPoints = 16;
    public static void Issue(IEnumerable<ShipController> fleet, OrderKind kind, Vector2 target, ICombatTarget? enemy = null,bool append = false,bool playerAttack = false,Vector2[]? patrol = null)
    {
        var ships = fleet.Where(s => s.Alive).ToList();
        if (ships.Count == 0) return;
        float spacing = ships.Max(s => s.Radius) * 2 + 65;
        int columns = (int)Math.Ceiling(Math.Sqrt(ships.Count));
        int rows = (int)Math.Ceiling((double)ships.Count / columns);
        var center = ships.Aggregate(Vector2.Zero,(v,s) => v + (append ? s.OrderEnd : s.Position)) / ships.Count;
        float angle = (target - center).Angle();
        int slot = 0;
        var reserved = new List<(Vector2 Position,float Radius)>();
        while (ships.Count > 0)
        {
            var offset = new Vector2((slot / columns - (rows - 1) / 2f) * spacing,(slot % columns - (columns - 1) / 2f) * spacing).Rotated(angle);
            var closest = ships.MinBy(s => (append ? s.OrderEnd : s.Position).DistanceSquaredTo(target + offset))!;
            ships.Remove(closest);
            var destination = kind is OrderKind.Hold or OrderKind.Idle ? closest.Position : closest.World.FleetSlot(target + offset,closest.Radius,reserved);
            reserved.Add((destination,closest.Radius));
            if (kind == OrderKind.Patrol && patrol != null)
            {
                var route = new Vector2[patrol.Length];
                route[0] = destination;
                for (int i=1;i<route.Length;i++)
                    route[i] = closest.World.NavigablePosition(patrol[i]+offset,closest.Radius+5);
                closest.Patrol(route);
            }
            else closest.GiveOrder(kind,destination,enemy,append,playerAttack);
            slot++;
        }
    }
}
