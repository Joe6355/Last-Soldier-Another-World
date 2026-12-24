#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using UnityEngine;

// No scene, game profile or wallet required. Run from the Android Editor fixture.
public static class CampLayoutChecks
{
    static int assertions;

    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("CampLayout: " + reason);
        assertions++;
    }

    static CampGround Plain() => new CampGround(new Rect(-6, -6, 12, 12), null,
        new[] { new Vector2(-5, 0), new Vector2(5, 0) }, p => true);

    static void Inventory()
    {
        var saved = new CampLayout();
        int[] stock = { 1, 8, 4, 1, 1, 0, 1, 1 };
        for (int i = 0; i < stock.Length; i++) Check(saved.Free((CampKind)i) == stock[i], "initial stock " + i);
        var draft = new CampDraft(saved, Plain(), 149);
        Check(!draft.Preview(CampKind.Lamp, default, Vector2.zero) && draft.NextCost == 150 &&
            !draft.Apply() && draft.Plan.pieces.Count == 0, "insufficient coins");
        draft = new CampDraft(saved, Plain(), 150);
        Check(draft.Preview(CampKind.Lamp, default, Vector2.zero, 1, 2) && draft.Cost == 0 && draft.NextCost == 150,
            "price before placement");
        Check(draft.Apply() && !draft.Apply() && draft.Cost == 150 && draft.Plan.Free(CampKind.Lamp) == 0, "double apply");
        var lamp = draft.Plan.pieces[0];
        var destination = new Vector2(1.124f, .831f);
        Check(draft.Preview(lamp.kind, lamp.pos, destination, 3, 1, lamp) && draft.Underneath.pieces.Count == 0
            && draft.Apply() && draft.Plan.pieces[0].pos == destination && draft.Plan.pieces[0].light == 1
            && draft.Plan.pieces[0].turn == 3 && draft.Cost == 150, "light and free placement");
        var purchased = draft.Plan.Copy();
        Check(draft.Remove(lamp.id) && draft.Cost == 0 && draft.Plan.owned[(int)CampKind.Lamp] == 0, "revoke purchase");
        draft.Undo();
        Check(draft.Cost == 150 && draft.Plan.pieces.Count == 1, "undo price");
        draft.Redo();
        Check(draft.Cost == 0 && draft.Plan.pieces.Count == 0, "redo price");
        draft.Undo();
        Check(draft.Preview(CampKind.Apple, default, new Vector2(3, 3), 1) && draft.Apply() && !draft.CanRedo,
            "editing after undo invalidates redo");
        Check(saved.pieces.Count == 0 && saved.Free(CampKind.Lamp) == 0 && saved.Free(CampKind.Apple) == 1,
            "editing leaves saved data untouched");
        draft = new CampDraft(purchased, Plain(), 0);
        Check(draft.Remove(lamp.id) && draft.Plan.Free(CampKind.Lamp) == 1 && draft.Cost == 0, "return to stock");
        Check(draft.Preview(CampKind.Lamp, default, Vector2.zero) && draft.Apply() && draft.Cost == 0,
            "reuse bought lamp");
        var existing = draft.Plan.pieces[0];
        Check(draft.Preview(CampKind.Lamp, default, existing.pos, moving: existing) && draft.Apply(),
            "finish an unchanged selection");
        draft.Undo();
        Check(draft.Plan.pieces.Count == 0, "unchanged selection must not consume undo");
        draft.Redo();
        Check(!draft.Preview(CampKind.Chicken, default, new Vector2(3, 3), moving: existing) && !draft.Apply(),
            "moving cannot change the item type");
#if UNITY_EDITOR
        var loaded = JsonUtility.FromJson<CampLayout>(JsonUtility.ToJson(purchased));
        Check(loaded.pieces.Count == 1 && loaded.pieces[0].light == 1 && loaded.pieces[0].pos == destination &&
            loaded.pieces[0].turn == 3 && loaded.Free(CampKind.Lamp) == 0, "light after save");
#endif
    }

    static void Beds()
    {
        var saved = new CampLayout();
        saved.pieces.Add(new CampPiece { kind = CampKind.Bed, id = 7, planted = new long[] { 1, 0, 1797288812 } });
        var draft = new CampDraft(saved, Plain(), 1000);
        Check(!draft.Remove(7) && draft.Error.Contains("урожай") && !draft.Apply(), "crop removal");
        var bed = draft.Plan.pieces[0];
        Check(draft.Preview(CampKind.Bed, bed.pos, new Vector2(2, 2), 1, moving: bed) && draft.Apply() &&
            draft.Plan.pieces[0].planted[0] == 1 && draft.Plan.pieces[0].planted[2] == 1797288812,
            "preserve seed timestamps");
        Check(saved.pieces[0].pos == Vector2.zero && saved.pieces[0].planted != draft.Plan.pieces[0].planted,
            "no alias to save");
        var corrupt = draft.Plan.Copy();
        corrupt.pieces[0].planted[2]--;
        Check(Plain().Validate(corrupt, saved) != null, "rotation cannot change growth time");
        corrupt.pieces[0].kind = CampKind.Apple;
        Check(Plain().Validate(corrupt, saved) != null, "crop substitution");
        corrupt = draft.Plan.Copy();
        corrupt.pieces[0].id++;
        Check(Plain().Validate(corrupt, saved) != null, "cannot duplicate seeded bed with another id");
        corrupt = draft.Plan.Copy();
        corrupt.pieces[0].planted = new long[4];
        Check(Plain().Validate(corrupt, saved) != null, "cannot add crop slots");
        Check(draft.Preview(CampKind.Bed, default, Vector2.zero) && draft.NextCost == 300 && draft.Apply(), "second bed");
        Check(!draft.PreviewRemoval(new[] { draft.Plan.pieces[1].id, 7 }) && !draft.Apply() &&
            draft.Plan.pieces.Count == 2 && draft.Plan.pieces[0].HasCrop && draft.Cost == 300, "no partial erasure on crops");
        Check(draft.Preview(CampKind.Bed, default, new Vector2(-2, 2)) && draft.NextCost == 600, "third bed");
        var farm = new CampDraft(new CampLayout(), Plain(), 3000);
        for (int i = 0; i < 10; i++)
        {
            var pos = new Vector2(i % 5 * 2 - 4, i < 5 ? -2 : 2);
            Check(farm.Preview(CampKind.Bed, pos, pos) && farm.Apply() && farm.Cost == 300 * i, "bed " + i);
        }
        Check(!farm.Preview(CampKind.Bed, default, Vector2.zero) && farm.Error.Contains("10") &&
            !farm.Apply() && farm.Plan.Count(CampKind.Bed) == 10, "eleventh bed rejected");
        Check(!draft.Preview(CampKind.Apple, default, new Vector2(2, 2)) && !draft.Apply(), "overlap");
        Check(!draft.Preview(CampKind.Bench, default, new Vector2(5.7f, 0)), "outside footprint");
        var terrain = new CampGround(new Rect(-6, -6, 12, 12),
            (at, size) => at.y < -1 ? "Вода" : at.y > 1 ? "Склон" : null,
            new[] { new Vector2(-4, 0), new Vector2(4, 0) }, p => Mathf.Abs(p.y) < .45f);
        draft = new CampDraft(new CampLayout(), terrain, 0);
        Check(!draft.Preview(CampKind.Bed, default, Vector2.down * 2) && draft.Error == "Вода", "water");
        Check(!draft.Preview(CampKind.Bed, default, Vector2.up * 2) && draft.Error == "Склон", "slope");
        Check(!draft.Preview(CampKind.Bed, default, Vector2.zero) && draft.Error.Contains("проход"), "narrow path");
        Check(!draft.Preview(CampKind.Bed, default, new Vector2(-4, 0)) && draft.Error.Contains("появления"), "spawn");
        draft = new CampDraft(new CampLayout(), terrain, 0, (ru, en) => en);
        Check(!draft.Preview(CampKind.Bed, default, new Vector2(-4, 0)) && draft.Error == "Keep the spawn clear",
            "English placement reason");
    }

    static void Lines()
    {
        var draft = new CampDraft(new CampLayout(), Plain(), 1000);
        Check(draft.Preview(CampKind.Path, new Vector2(-2.3f, 1.2f), new Vector2(.7f, 3.2f))
            && draft.preview.Count == 6 && draft.NextCost == 0 && draft.Apply(), "draw a path");
        var cells = draft.Plan.pieces;
        Check(CampLayout.Sides(cells[0], cells) == 1 && CampLayout.Sides(cells[3], cells) == 6 &&
            CampLayout.Sides(cells[5], cells) == 8, "path corners and ends");
        var point = new Vector2(1.75f, 3.18f);
        Check(draft.Preview(CampKind.Path, point, point) && draft.preview[0].pos == new Vector2(1.7f, 3.2f)
            && draft.Apply(), "soft snap");
        Check(draft.Remove(cells[1].id) && draft.Plan.pieces.Count == 6 &&
            CampLayout.Sides(draft.Plan.pieces[0], draft.Plan.pieces) == 0, "erase one section");
        Check(draft.Preview(CampKind.Fence, new Vector2(-2, -3), new Vector2(1, -1)) && draft.preview.Count == 5
            && draft.NextCost == CampLayout.Price(CampKind.Fence) && draft.Apply(), "corner fence by drag");
        point = new Vector2(.5f, -3);
        Check(draft.Preview(CampKind.Gate, point, point) && draft.Replacing && draft.Apply() &&
            draft.Plan.Count(CampKind.Fence) == 4 && draft.Plan.Count(CampKind.Gate) == 1 && draft.Cost == 0,
            "replace a single section with gate, cancel pending extra rail");
        Check(draft.Preview(CampKind.Path, point, point) && draft.Apply(),
            "path can meet the gate beside a perpendicular return rail");
        Check(draft.Preview(CampKind.Path, point - Vector2.right, point - Vector2.right),
            "trail may run under a solid section");
        draft.Undo();
        point = new Vector2(1.04f, -.52f);
        Check(draft.Preview(CampKind.Fence, point, point, 1) && draft.preview[0].pos == new Vector2(1, -.5f),
            "join post to existing fence");
        Check(draft.Preview(CampKind.Fence, new Vector2(3.2f, -.91f), new Vector2(1.05f, -1.1f))
            && draft.preview.Count == 2 && draft.preview[1].pos == new Vector2(1.5f, -1), "join last post");
        draft = new CampDraft(new CampLayout(), Plain(), 0);
        Check(draft.Preview(CampKind.Path, default, default) && draft.Apply(), "single path tile");
        Check(draft.Preview(CampKind.Path, new Vector2(3.15f, -.13f), new Vector2(1.04f, .04f)) &&
            draft.preview.Count == 3 && draft.preview[2].pos == Vector2.right, "draw back towards a path");
        point = new Vector2(.08f, -.12f);
        Check(draft.Preview(CampKind.Gate, point, point) && draft.preview[0].pos == Vector2.zero
            && draft.Apply() && draft.Plan.Count(CampKind.Path) == 1, "place a gate over path without erasing it");
        draft = new CampDraft(new CampLayout(), Plain(), 1000);
        Check(draft.Preview(CampKind.Path, new Vector2(-3, 0), new Vector2(3, 0)) && draft.Apply(), "first road");
        Check(draft.Preview(CampKind.Path, new Vector2(.42f,-3.18f), new Vector2(.42f,3.04f)) &&
            draft.preview.Count == 6 && draft.Apply() && CampLayout.Sides(draft.Plan.pieces[3], draft.Plan.pieces) == 15,
            "crossing snaps on the middle tile and charges only for new ground");
        draft = new CampDraft(new CampLayout(), Plain(), 0);
        Check(draft.Preview(CampKind.Bed, default, new Vector2(1, -2)) && draft.Apply(), "obstacle on preferred bend");
        Check(draft.Preview(CampKind.Path, new Vector2(-2,-2), new Vector2(2,1)) &&
            draft.preview[1].pos == new Vector2(-2,-1) && draft.Apply(), "take free elbow around bed");
        draft = new CampDraft(new CampLayout(), Plain(), 100);
        Check(draft.Preview(CampKind.Bed, default, default) && draft.Apply(), "bed beside a path");
        Check(draft.Preview(CampKind.Path, new Vector2(-2,.93f), new Vector2(2,.93f)), "trail touches bed with clear pixels only");
        Check(!draft.Preview(CampKind.Path, new Vector2(-2,.81f), new Vector2(2,.81f)), "painted road cannot cover the bed");
    }

    static void TouchJoins()
    {
        // One metre is about 40 px at the opening Android editor zoom.
        // Both ends can look coincident while independently placed by finger.
        var road = new Vector2(2, -2);
        var gate = new Vector2(0, -2);
        foreach (var drift in new[] { new Vector2(.01f, -.024f), new Vector2(-.09f, .14f) })
        {
            var draft = new CampDraft(new CampLayout(), Plain(), 500);
            Check(draft.Preview(CampKind.Path, road, road) && draft.Apply(), "road for touch join");
            var post = new Vector2(-3, -.5f) + drift;
            Check(draft.Preview(CampKind.Fence, post, new Vector2(.03f, -2.52f)) && draft.Apply(), "drag corner by finger");
            var end = draft.Plan.pieces[draft.Plan.pieces.Count - 1].pos;
            Check(draft.Preview(CampKind.Gate, end, end) && draft.Replacing && draft.Apply(), "gate at dragged corner");
            Check(draft.Preview(CampKind.Path, road, gate) && draft.preview.Count == 2, "join path to gate from road");
            Check(draft.Preview(CampKind.Path, gate, road) && draft.preview.Count == 2 && draft.Apply(),
                "same join from gate to road");
            Check(draft.Plan.Count(CampKind.Path) == 3 && draft.Cost == 0, "two added tiles, no extra cost");
            Check(draft.Preview(CampKind.Path, road + Vector2.up, gate + Vector2.up),
                "adjoining fence keeps its collider above the trail");
        }
    }

    static void Routes()
    {
        var ground = Plain();
        var left = new Vector2(-5, 0);
        var right = new Vector2(5, 0);
        var fence = new CampLayout();
        var cover = new System.Collections.Generic.List<Rect> { new Rect(-.7f, -1.3f, 1.4f, 2.6f) };
        var detour = ground.Route(fence, left, right, cover);
        Check(detour != null && detour.Exists(p => Mathf.Abs(p.y) > 1.3f) && detour[detour.Count - 1] == right,
            "use an open lane around tall artwork");
        Check(!ground.Route(fence, left, right).Exists(p => Mathf.Abs(p.y) > .2f),
            "visual clearance does not change physical routes");
        for (int i = 0; i < 12; i++)
            fence.pieces.Add(new CampPiece { kind = CampKind.Fence, turn = 1, pos = new Vector2(0, i - 5.5f), id = i + 1 });
        Check(ground.Route(fence, left, right) == null && ground.Validate(fence) != null, "unreachable trader");
        Check(ground.Route(fence, left, right, cover) == null, "visual fallback cannot cross a wall");
        fence.pieces[6].kind = CampKind.Gate;
        var path = ground.Route(fence, left, right);
        Check(ground.Validate(fence) == null && path != null && path.Count != 0 && path[path.Count - 1] == right,
            "open route through gate");
        detour = ground.Route(fence, left, right, cover);
        Check(detour != null && detour[detour.Count - 1] == right && detour.Count == path.Count,
            "overhanging artwork does not seal the only gate");
        Check(!ground.CanRoam(fence, new Vector2(-1, .5f), new Vector2(1, .5f)), "gate blocks chickens");
        Check(ground.CanRoam(fence, left, left + Vector2.up), "free roaming");
        var draft = new CampDraft(fence, ground, 1200);
        Check(!draft.Preview(CampKind.Fence, Vector2.up * .5f, Vector2.up * .5f) && !draft.Apply(),
            "cannot replace only exit");
        var gate = fence.pieces[6];
        Check(!draft.Preview(CampKind.Bench, default, gate.pos + Vector2.right * .65f, 1), "gate clearance");
        Check(ground.Route(fence, Vector2.down, Vector2.right) == null, "cannot snap through a blocked start");
        Check(ground.Route(fence, left, left)?.Count == 1, "stationary path");
        var corner = new CampLayout();
        corner.pieces.Add(new CampPiece { id = 1, kind = CampKind.Fence, pos = new Vector2(.14f, .27f) });
        var near = new Vector2(.945f, .605f);
        var join = new Vector2(.945f, .7f);
        path = ground.Route(corner, near, right);
        Check(path != null && path[0] == join, "first segment clears fence corner");
        path = ground.Route(corner, right, near);
        Check(path != null && path.Count >= 2 && path[path.Count - 2] == join, "last segment clears fence corner");
        var occupied = new CampGround(new Rect(-6, -6, 12, 12), null, new[] { left, right, Vector2.zero }, p => true);
        draft = new CampDraft(new CampLayout(), occupied, 100);
        Check(!draft.Preview(CampKind.Bench, default, Vector2.zero), "current hero position");
    }

    static void Pen()
    {
        var compact = new CampLayout();
        compact.pieces.Add(new CampPiece { id = 1, kind = CampKind.Gate, pos = Vector2.up * .5f });
        compact.pieces.Add(new CampPiece { id = 2, kind = CampKind.Fence, pos = Vector2.down * .5f });
        compact.pieces.Add(new CampPiece { id = 3, kind = CampKind.Fence, turn = 1, pos = Vector2.left * .5f });
        compact.pieces.Add(new CampPiece { id = 4, kind = CampKind.Fence, turn = 1, pos = Vector2.right * .5f });
        compact.pieces.Add(new CampPiece { id = 5, kind = CampKind.Chicken });
        Check(Plain().Validate(compact) == null, "starter pen fits even between clearance grid cells");
        var draft = new CampDraft(new CampLayout(), Plain(), 5000);
        Vector2[] corners = { new Vector2(-1.5f, -1.5f), new Vector2(1.5f, -1.5f),
            new Vector2(1.5f, 1.5f), new Vector2(-1.5f, 1.5f) };
        for (int i = 0; i < 4; i++)
            Check(draft.Preview(CampKind.Fence, corners[i], corners[(i + 1) % 4]) && draft.Apply(), "close pen " + i);
        Check(!draft.Preview(CampKind.Bed, default, Vector2.zero) && draft.Error.Contains("подход"), "sealed bed");
        Check(draft.Preview(CampKind.Chicken, default, Vector2.zero) && draft.Apply(), "add chicken");
        var duplicate = draft.Plan.Copy();
        duplicate.pieces.Add(duplicate.pieces[duplicate.pieces.Count - 1].Copy());
        duplicate.pieces[duplicate.pieces.Count - 1].pos = new Vector2(-3, 3);
        Check(Plain().Validate(duplicate) != null, "duplicate chicken id");
        int section = draft.Plan.pieces[1].id;
        Check(!draft.Remove(section) && draft.Error.Contains("Загон"), "occupied pen");
        var post = draft.Plan.pieces[1].pos;
        Check(draft.Preview(CampKind.Gate, post, post) && draft.Apply() && !draft.Remove(section), "gate keeps pen closed");
        var bird = draft.Plan.pieces.Find(p => p.kind == CampKind.Chicken);
        Check(draft.Preview(bird.kind, bird.pos, new Vector2(3, 3), moving: bird) && draft.Apply()
            && draft.Remove(section), "move bird, then open pen");
        Check(draft.Remove(bird.id) && draft.Plan.Free(CampKind.Chicken) == 1, "return bird");
        Check(!draft.Remove(bird.id) && draft.Plan.Free(CampKind.Chicken) == 1, "cannot return twice");
        Check(!draft.Preview(CampKind.Chicken, default, Vector2.zero, moving: bird) && !draft.Apply(),
            "cannot duplicate a removed chicken");
        draft = new CampDraft(new CampLayout(), Plain(), 5000);
        for (int i = 0; i < CampLayout.Limit(CampKind.Chicken); i++)
        {
            Check(draft.Preview(CampKind.Chicken, default, new Vector2(i - 3, 2)) && draft.Apply(), "stocking hen " + i);
            Check(draft.Cost == CampLayout.Price(CampKind.Chicken) * i, "charge beyond free stock " + i);
        }
        Check(!draft.Preview(CampKind.Chicken, default, new Vector2(3, 2)) && !draft.Apply(), "animal limit");
    }

    public static string Run()
    {
        assertions = 0;
        Inventory();
        Beds();
        Lines();
        TouchJoins();
        Routes();
        Pen();
        return "CampLayout PASS (" + assertions + " checks): placement, gates, routes, pen, inventory, undo, crops.";
    }
}
#endif
