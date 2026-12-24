#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed partial class CampHomestead
{
    // SampleScene's existing island is a flat tilemap. The narrow, visible
    // terrace lips can carry a trail but not a building or a bed.
    static readonly Rect Hill = Rect.MinMaxRect(-25, -21, 23.8f, 19);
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
        new Rect(-10.58f, .31f, .48f, .56f)
    };
    readonly List<Vector2> visits = new List<Vector2>();
    readonly List<Tilemap> maps = new List<Tilemap>();
    readonly HashSet<Vector2Int> blockedTiles = new HashSet<Vector2Int>();
    CampGround ground;
    Tilemap terrainMap, decorMap, sea;
    readonly Dictionary<int, (Vector3Int cell, TileBase tile)> flowerTiles = new Dictionary<int, (Vector3Int, TileBase)>();
    readonly HashSet<int> hiddenFlowers = new HashSet<int>();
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

    // Replace only the two wooden runs on this island. The four corner tiles of the
    // large pen become shared posts. The other maps and the scene asset stay intact.
    void ImportRails(Tilemap map)
    {
        for (int y = 8; y <= 18; y++)
        for (int x = -24; x < 24; x++)
        {
            bool pen = x <= 0 && y <= 17 && (y == 8 || y == 17 || x == -24 || x == 0);
            bool chest = x >= 16 && (y == 13 || x == 16 && y > 13);
            if (!pen && !chest) continue;
            var cell = new Vector3Int(x, y, 0);
            switch (map.GetTile(cell)?.name)
            {
                case "sheet_72": case "sheet_73": case "sheet_74": case "sheet_80":
                case "sheet_81": case "sheet_86": case "sheet_87": case "sheet_88":
                    map.SetTile(cell, null);
                    break;
            }
        }
        if (map.TryGetComponent<TilemapCollider2D>(out var walls)) walls.ProcessTilemapChanges();
        if (Layout.importedRails) return;
        int id = 0;
        foreach (var piece in Layout.pieces) id = Mathf.Max(id, piece.id);
        void Run(float x, float y, int length, int turn)
        {
            for (int i = 0; i < length; i++)
            {
                var pos = new Vector2(x, y) + CampLayout.Directions[turn] * (i + .5f);
                Layout.pieces.Add(new CampPiece { id = ++id, kind = CampKind.Fence, turn = turn, pos = pos });
            }
            Layout.owned[(int)CampKind.Fence] += length;
        }
        Run(-23.5f, 8.5f, 24, 0);
        Run(-23.5f, 17.5f, 24, 0);
        Run(-23.5f, 8.5f, 9, 1);
        Run(.5f, 8.5f, 9, 1);
        Run(16.5f, 13, 7, 0);
        Run(16.5f, 13, 6, 1);
        Layout.importedRails = true;
        Save();
    }

    void ReadFlowers(Tilemap map)
    {
        decorMap = map;
        var first = map.WorldToCell(Hill.min);
        var last = map.WorldToCell(Hill.max);
        var area = new BoundsInt(first.x, first.y, 0, last.x - first.x + 1, last.y - first.y + 1, 1);
        var native = map.GetTilesBlock(area);
        int index = 0;
        foreach (var cell in area.allPositionsWithin)
        {
            var tile = native[index++];
            if (tile == null) continue;
            Vector2 pos = map.GetCellCenterWorld(cell);
            if (!Hill.Contains(pos)) continue;
            int variety = CampArt.RegisterFlower(map.GetSprite(cell));
            if (variety < 0) continue;
            // Stable across loads, independent of the order the tilemaps were found.
            int id = -1 - ((cell.y + 128) * 256 + cell.x + 128);
            flowerTiles.Add(id, (cell, tile));
            ground.flowers.Add(id, new CampPiece { id = id, kind = CampKind.Flowers, pos = pos, turn = variety });
        }
    }

    void RenderFlowers(CampLayout plan)
    {
        foreach (int id in hiddenFlowers)
        {
            if (plan.picked.Contains(id)) continue;
            var original = flowerTiles[id];
            decorMap.SetTile(original.cell, original.tile);
        }
        hiddenFlowers.RemoveWhere(id => !plan.picked.Contains(id));
        foreach (int id in plan.picked)
            if (flowerTiles.TryGetValue(id, out var item) && hiddenFlowers.Add(id)) decorMap.SetTile(item.cell, null);
    }

    // The neighbouring arenas share the same Grid. Only the editor gets a
    // non-colliding apron of the native water tile, outside the 49 x 40 island.
    void ShowSea()
    {
        if (terrainMap == null) return;
        if (sea == null)
        {
            var water = terrainMap.GetTile(new Vector3Int(-26, 0, 0));
            if (water == null) return;
            var obj = new GameObject("Camp water", typeof(Tilemap), typeof(TilemapRenderer));
            obj.transform.SetParent(terrainMap.transform, false);
            sea = obj.GetComponent<Tilemap>();
            obj.GetComponent<TilemapRenderer>().sortingOrder = 12;
            int x = Mathf.CeilToInt(36 * Mathf.Max(2.5f, view.aspect)) + 27;
            var area = new BoundsInt(-x, -64, 0, x * 2, 128, 1);
            var tiles = new TileBase[area.size.x * area.size.y];
            int i = 0;
            foreach (var c in area.allPositionsWithin)
            {
                if (c.x < -25 || c.x >= 24 || c.y < -21 || c.y >= 19)
                    tiles[i] = water;
                i++;
            }
            sea.SetTilesBlock(area, tiles);
        }
        sea.gameObject.SetActive(true);
        TintSea();
    }

    void TintSea()
    {
        if (sea == null || !sea.gameObject.activeSelf) return;
        sea.color = terrainMap.color;
        sea.GetComponent<TilemapRenderer>().sharedMaterial = terrainMap.GetComponent<TilemapRenderer>().sharedMaterial;
    }

    void Survey()
    {
        Tilemap decor = null;
        // Sample collidable terrain once. Decorations and actors are not tile obstacles.
        foreach (var map in FindObjectsOfType<Tilemap>())
        {
            if (map.name.StartsWith("Crimson")) continue;
            maps.Add(map);
            if (map.name == "Ground") terrainMap = map;
            if (map.name == "Decor") decor = map;
            if (map.name == "Barear (1)") ImportRails(map);
            if (!map.TryGetComponent<TilemapCollider2D>(out _)) continue;
            for (int x = -25; x <= 23; x++)
            for (int y = -21; y < 19; y++)
                if (map.HasTile(map.WorldToCell(new Vector3(x + .5f, y + .5f))))
                    blockedTiles.Add(new Vector2Int(x, y));
        }
        visits.Add(Spawn);
        visits.AddRange(Walk);
        visits.Add(new Vector2(1, .21f));      // weapons
        visits.Add(new Vector2(3.04f, -.31f)); // instructor
        visits.Add(new Vector2(13.58f, -.8f));
        visits.Add(new Vector2(17.78f, -.8f));
        visits.Add(new Vector2(6, 7));         // northern lane
        fixedVisits = visits.Count;
        ground = new CampGround(Hill, Site, visits, CanWalk, pathOrigin: new Vector2(.5f, 0));
        AlignOldTrails(Layout);
        if (decor != null) ReadFlowers(decor);
        ImportPortals();
    }

    // A pre-grid save can have two overlapping rows offset by a fraction of a tile.
    // Keep ownership, crops and furniture unchanged. A duplicate or obstructed
    // cell becomes available in stock rather than being charged a second time.
    void AlignOldTrails(CampLayout plan)
    {
        var occupied = new HashSet<Vector2>();
        for (int i = plan.pieces.Count - 1; i >= 0; i--)
        {
            var tile = plan.pieces[i];
            if (tile.kind != CampKind.Path) continue;
            var cell = CampLayout.PathGrid(tile.pos, ground.pathOrigin.Value);
            bool clear = occupied.Add(cell);
            if (clear && !cell.Equals(tile.pos))
            {
                tile.pos = cell;
                clear = Hill.Contains(cell - Vector2.one * .5f) && Hill.Contains(cell + Vector2.one * .499f)
                    && Site(cell, Vector2.one) == null;
                if (clear)
                    foreach (var other in plan.pieces)
                        if (other.kind != CampKind.Path && CampLayout.Overlap(tile, other)) { clear = false; break; }
            }
            if (!clear) plan.pieces.RemoveAt(i);
        }
    }

    Portal[] shortcuts;
    readonly PortalAnim[] proximity = new PortalAnim[2];

    void ImportPortals()
    {
        foreach (var gate in FindObjectsOfType<Portal>(true))
        {
            if (!gate.LocalLink || !OnIsland(gate.transform.position) || gate.linkedPortal == null ||
                !gate.linkedPortal.TryGetComponent<Portal>(out var other) || other.linkedPortal != gate.transform ||
                !other.LocalLink || !OnIsland(other.transform.position)) continue;
            shortcuts = new[] { gate, other };
            break;
        }
        if (shortcuts == null) return;
        foreach (var gate in shortcuts) gate.UseCampRing();
        // The sound triggers are siblings of the portal objects in SampleScene.
        foreach (var trigger in FindObjectsOfType<PortalAnim>(true))
            for (int i = 0; i < shortcuts.Length; i++)
                if (trigger.portalAnimator != null && trigger.portalAnimator.transform == shortcuts[i].transform)
                    proximity[i] = trigger;
        if (Layout.owned[(int)CampKind.Portal] != 0) return;
        Layout.owned[(int)CampKind.Portal] = 2;
        int id = 0;
        foreach (var piece in Layout.pieces) id = Mathf.Max(id, piece.id);
        foreach (var gate in shortcuts)
        {
            var endpoint = new CampPiece { kind = CampKind.Portal, id = ++id, pos = gate.transform.position };
            if (!Layout.pieces.Exists(other => CampLayout.Overlap(endpoint, other))) Layout.pieces.Add(endpoint);
        }
        Save();
    }

    bool DeployPortals(CampLayout plan)
    {
        if (shortcuts == null) return false;
        bool active = safe == null && plan.Count(CampKind.Portal) == 2;
        int i = 0;
        if (active)
        {
            foreach (var p in plan.pieces)
            {
                if (p.kind != CampKind.Portal) continue;
                var gate = shortcuts[i++];
                gate.transform.position = new Vector3(p.pos.x, p.pos.y, gate.transform.position.z);
                if ((p.pos - (Vector2)transform.position).sqrMagnitude < 2.25f) gate.DelayReentry();
            }
        }
        for (i = 0; i < shortcuts.Length; i++)
        {
            shortcuts[i].gameObject.SetActive(active);
            if (proximity[i] == null) continue;
            if (active)
            {
                proximity[i].transform.position = shortcuts[i].transform.position;
                if (proximity[i].TryGetComponent<CircleCollider2D>(out var area)) area.offset = Vector2.zero;
            }
            proximity[i].gameObject.SetActive(active);
        }
        return active;
    }

    internal Vector2 Arrival(Vector2 gate)
    {
        if (ground != null && ground.TryLanding(Layout, gate, out var end)) return end;
        return Spawn;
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
        bool path = size == Vector2.one;
        bool flowers = size == CampLayout.Size(CampKind.Flowers, 0);
        var r = Foot(at, path ? Vector2.one * (20f / 24) : size);
        if (flowers) return null;
        if (!path && r.Overlaps(Foot(Spawn, Vector2.one * .94f)))
            return L("Оставь место для возвращения", "Leave the arrival spot clear");
        if (!path)
            foreach (var bank in Banks)
                if (r.Overlaps(bank)) return L("Здесь крутой склон", "This slope is too steep");
        bool portal = size == CampLayout.Size(CampKind.Portal, 0);
        if (!path && r.xMax > 16.65f && r.yMax > 13.2f && (!portal || r.Overlaps(new Rect(20.3f, 16.9f, 1.9f, 2))))
            return L("Оставь проход к порталу и сундуку", "Keep the portal and chest clear");
        for (int i = 0; i < FixedSites.Length; i++)
        {
            // The carpet, trainer, portal entry zones and lamp reserve space for
            // interaction, not for ground paint. Buildings still block a trail.
            if (path && i >= 3) continue;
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
