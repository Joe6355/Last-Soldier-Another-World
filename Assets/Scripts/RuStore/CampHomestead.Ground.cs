#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed partial class CampHomestead
{
    // SampleScene's existing island is a flat tilemap. The narrow, visible
    // terrace lips are no-build surfaces, not new walls or lethal triggers.
    static readonly Rect Hill = Rect.MinMaxRect(-24, -20, 23, 7.75f);
    static readonly Vector2 Spawn = new Vector2(-5.39f, -.99f);
    static readonly Vector2 Door = new Vector2(-9.5f, .04f);
    static readonly Vector2[] Walk = { Door, new Vector2(-5.5f, .04f), new Vector2(-2.7f, -2.6f),
        new Vector2(-8.5f, -2.92f), new Vector2(-12.65f, -.9f) };
    static readonly Rect[] Banks = {
        new Rect(-12, -4.8f, 5, .42f), new Rect(-6, -4.47f, 5, .42f),
        new Rect(-12, 3.60f, 8, .42f), new Rect(5, -3.6f, 6, .42f),
        new Rect(-18, -10.1f, 7, .42f), new Rect(5, -12.5f, 4, .42f)
    };
    static readonly Rect Cabin = new Rect(-10.49f, .64f, 2.48f, 1.96f);
    static readonly Rect[] FixedSites = {
        Cabin, new Rect(-2.81f, .59f, 2, 2.5f), new Rect(-.56f, .98f, 2.87f, 2.44f),
        new Rect(.14f, -.42f, 1.74f, 1.6f), new Rect(2.17f, -.87f, 1.86f, 2.4f),
        new Rect(12.35f, -1.21f, 2.45f, 3.43f), new Rect(16.55f, -1.21f, 2.45f, 3.43f),
        new Rect(-24, -19.9f, 2.37f, 3.64f), new Rect(-10.58f, .31f, .48f, .56f)
    };
    readonly List<Vector2> visits = new List<Vector2>();
    readonly List<Tilemap> maps = new List<Tilemap>();
    readonly HashSet<Vector2Int> blockedTiles = new HashSet<Vector2Int>();
    CampGround ground;
    int fixedVisits;

    static bool OnIsland(Vector2 p) => p.x >= -26 && p.x <= 25 && p.y >= -22 && p.y < 20;

    static CampLayout Starter()
    {
        var plan = new CampLayout();
        void Place(CampKind kind, float x, float y)
        {
            plan.pieces.Add(new CampPiece { id = plan.pieces.Count + 1, kind = kind, pos = new Vector2(x, y) });
            plan.owned[(int)kind]++;
        }
        for (int i = 0; i < 11; i++) Place(CampKind.Path, -9.5f + i, 0);
        for (int i = 1; i <= 3; i++) Place(CampKind.Path, -8.5f, -i);
        Place(CampKind.Bench, -6.5f, 1.12f);
        Place(CampKind.Apple, -11.58f, .89f);
        return plan;
    }

    void Survey()
    {
        // Sample collidable terrain once. Decorations and actors are not tile obstacles.
        foreach (var map in FindObjectsOfType<Tilemap>())
        {
            if (map.name.StartsWith("Crimson")) continue;
            maps.Add(map);
            if (!map.TryGetComponent<TilemapCollider2D>(out _)) continue;
            for (int x = -25; x <= 23; x++)
            for (int y = -21; y <= 8; y++)
                if (map.HasTile(map.WorldToCell(new Vector3(x + .5f, y + .5f))))
                    blockedTiles.Add(new Vector2Int(x, y));
        }
        visits.Add(Spawn);
        visits.AddRange(Walk);
        visits.Add(new Vector2(1, .21f));      // weapons
        visits.Add(new Vector2(3.04f, -.31f)); // instructor
        visits.Add(new Vector2(13.58f, -.8f));
        visits.Add(new Vector2(17.78f, -.8f));
        visits.Add(new Vector2(-23.14f, -19));
        visits.Add(new Vector2(6, 7));         // northern lane
        fixedVisits = visits.Count;
        ground = new CampGround(Hill, Site, visits, CanWalk);
    }

    static Rect Foot(Vector2 at, Vector2 size) => new Rect(at - size * .5f, size);

    bool Obstructed(Rect r)
    {
        for (int x = Mathf.FloorToInt(r.xMin + .001f); x < r.xMax - .001f; x++)
        for (int y = Mathf.FloorToInt(r.yMin + .001f); y < r.yMax - .001f; y++)
            if (blockedTiles.Contains(new Vector2Int(x, y))) return true;
        return false;
    }

    bool CanWalk(Vector2 p)
    {
        var r = Foot(p, Vector2.one * .72f);
        if (Obstructed(r) || r.Overlaps(Cabin)) return false;
        // Fir, tent, well, house light. Other landmarks must remain reachable.
        return !r.Overlaps(FixedSites[1]) && !r.Overlaps(FixedSites[2]) &&
            !r.Overlaps(FixedSites[FixedSites.Length - 1]);
    }

    string Site(Vector2 at, Vector2 size)
    {
        var r = Foot(at, size);
        if (r.Overlaps(Foot(Spawn, Vector2.one * .94f)))
            return L("Оставь место для возвращения", "Leave the arrival spot clear");
        foreach (var bank in Banks)
            if (r.Overlaps(bank)) return L("Здесь крутой склон", "This slope is too steep");
        for (int i = 0; i < FixedSites.Length; i++)
        {
            // The flat path may meet the edge of the original shop's carpet.
            if (i == 3 && size == Vector2.one && r.yMax <= .51f) continue;
            if (r.Overlaps(FixedSites[i])) return L("Здесь здание или проход", "Keep buildings and entrances clear");
        }
        if (Obstructed(r)) return L("На пути камень или ограда", "A rock or fence is in the way");
        return null;
    }

    void AddCurrentVisit(Vector2 point)
    {
        if (!Hill.Contains(point)) return;
        // A player can already be touching a wall. Use the nearest reachable
        // centre for this session only. Never make existing walls uneditable.
        if (ground.Route(Layout, Spawn, point) != null) { visits.Add(point); return; }
        for (int i = 0; i < 8; i++)
        {
            Vector2 near = point + (Vector2)(Quaternion.Euler(0, 0, i * 45) * Vector2.right * .19f);
            if (ground.Route(Layout, Spawn, near) != null) { visits.Add(near); return; }
        }
    }

    void EnterCamp()
    {
        AtHome = true;
        if (world == null)
        {
            world = new GameObject("Homestead");
            Survey();
            BuildWorld();
            PrepareLight();
        }
        world.SetActive(true);
        RememberScenery();
        ReadClock(true);
        Render(Layout, null, true);
        ClearPasture();
        ReturnToDoor();
    }

    void LeaveCamp()
    {
        if (HasDialog) RuStoreMenu.Close();
        AtHome = false;
        Interaction = null;
        hud.gameObject.SetActive(false);
        if (world != null) world.SetActive(false);
        RestoreLight();
        Save();
    }
}
#endif
