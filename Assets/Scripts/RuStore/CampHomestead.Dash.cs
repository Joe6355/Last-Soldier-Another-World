#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed partial class CampHomestead
{
    const float Radius = .38f, PickupRadius = .56f;
    readonly List<RaycastHit2D> swept = new List<RaycastHit2D>(24);
    readonly List<Collider2D> drops = new List<Collider2D>(12);
    readonly ContactFilter2D allHits = new ContactFilter2D { useTriggers = true };
    Collider2D bodyCollider, island;
    Tilemap crimson;
    bool crimsonDash;

    // Both saved ranks now improve the player's one stamina dash.
    public float DashCost(float cost) => ready && Market.DashLevel >= 1 ? cost * .8f : cost;

    void BindDash()
    {
        foreach (var collider in GetComponents<Collider2D>())
            if (!collider.isTrigger) { bodyCollider = collider; break; }
    }

    public float DashTravel(Vector2 start, Vector2 direction, float distance)
    {
        float length = LimitCampDash(start, direction, distance);
        if (!ready || Market.DashLevel < 2 || bodyCollider == null || length <= 0 ||
            direction.sqrMagnitude < .001f || GameProgress.IsArenaDemo) return length;
        var arena = WaveSpawner.ActiveArena;
        crimsonDash = arena != null && arena.IsCrimson;
        island = arena != null ? arena.GetComponent<Collider2D>() : null;
        if (crimsonDash && crimson == null)
            foreach (var map in arena.transform.root.GetComponentsInChildren<Tilemap>())
                if (map.name == "CrimsonGround") { crimson = map; break; }
        // Only sweep reachable loot. Preserve the regular arena movement rules.
        float reach = StopAtSolid(start, direction, length, false);
        if (reach > 0) SweepLoot(start, direction, reach);
        return length;
    }

    bool Wall(Collider2D c)
    {
        if (c == null || c.attachedRigidbody == bodyCollider.attachedRigidbody) return false;
        if (c.TryGetComponent<Portal>(out _)) return true;
        if (c.TryGetComponent<DeadZone>(out _)) return !crimsonDash;
        // Slimes, shield skeletons and healers use independent controllers.
        // Use the same target classification as the actual crossbow.
        if (c.isTrigger || ArrowDef.FindEnemy(c) != null) return false;
        return true;
    }

    float StopAtSolid(Vector2 start, Vector2 travel, float step, bool furnishingsOnly)
    {
        Physics2D.CircleCast(start, Radius, travel, allHits, swept, step + .025f);
        foreach (var hit in swept)
        {
            if (furnishingsOnly && !hit.collider.transform.IsChildOf(world.transform)) continue;
            if (!Wall(hit.collider)) continue;
            if (hit.distance <= 0 && Vector2.Dot(travel, start - hit.collider.ClosestPoint(start)) >= .0001f)
                continue; // Only let the player move away from an initial overlap.
            step = Mathf.Min(step, Mathf.Max(0, hit.distance - .025f));
        }
        return step;
    }

    // The original stamina dash keeps its existing rules on every arena.
    // In camp don't teleport inside a new bench, house or pen.
    public float LimitCampDash(Vector2 start, Vector2 travel, float length) =>
        AtHome && world != null && bodyCollider != null && OnIsland(start)
            ? StopAtSolid(start, travel, length, true) : length;

    // DeadZone tolerates a small mismatch between the eight-sided red arena
    // and its stepped artwork. The skill must actually land on a painted cell.
    bool Dry(Vector2 point) => crimsonDash && crimson != null
        ? crimson.HasTile(crimson.WorldToCell(point))
        : island == null || island.OverlapPoint(point);

    void SweepLoot(Vector2 start, Vector2 direction, float length)
    {
        Vector2 mid = start + direction * (length * .5f);
        Physics2D.OverlapCapsule(mid, new Vector2(length + PickupRadius * 2, PickupRadius * 2),
            CapsuleDirection2D.Horizontal, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, allHits, drops);
        foreach (var drop in drops)
        {
            if (drop == null || !drop.isTrigger) continue;
            Vector2 centre = drop.bounds.center;
            float projection = Vector2.Dot(centre - start, direction);
            if (projection < -.001f || projection > length + .001f) continue;
            Vector2 foot = start + direction * projection;
            if ((centre - foot).sqrMagnitude > PickupRadius * PickupRadius) continue;
            if (!Dry(centre) || !Dry((foot + centre) * .5f)) continue;
            Physics2D.Linecast(foot, centre, allHits, swept);
            bool blocked = false;
            foreach (var hit in swept) if (Wall(hit.collider)) { blocked = true; break; }
            if (blocked) continue;
            if (drop.TryGetComponent(out Coin coin)) coin.CollectOnDash(bodyCollider);
            else if (drop.TryGetComponent(out NewArrow arrows)) arrows.CollectOnDash(bodyCollider);
            else if (drop.TryGetComponent(out AddHolyArrow holy)) holy.CollectOnDash(bodyCollider);
        }
    }
}
#endif
