#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

public static partial class HomesteadChecks
{
    public static void Portals() => Begin("portals");

    static bool DryTile(Tilemap map, Vector2 point)
    {
        var tile = map.GetTile(map.WorldToCell(point));
        return tile != null && (tile.name == "sheet_45" || tile.name == "sheet_46");
    }

    static void CheckCoast(bool red)
    {
        var arena = WaveSpawner.FindArena(red);
        var map = GameObject.Find(red ? "CrimsonGround" : "Ground").GetComponent<Tilemap>();
        var getSpawn = typeof(WaveSpawner).GetMethod("TrySafeSpawn", Private);
        var zone = arena.GetComponent<Collider2D>().bounds;
        int wet = 0;
        for (int i = 0; i < 32; i++)
        {
            var point = zone.center + new Vector3(Mathf.Cos(i * Mathf.PI / 16) * zone.extents.x,
                Mathf.Sin(i * Mathf.PI / 16) * zone.extents.y);
            if (!DryTile(map, point)) wet++;
            object[] args = { point, Vector3.zero };
            if (!(bool)getSpawn.Invoke(arena, args)) throw new System.Exception("No spawn " + map.name + " " + point);
            Vector2 result = (Vector3)args[1];
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (!DryTile(map, result + new Vector2(x, y) * .5f))
                    throw new System.Exception("Unsafe footprint " + map.name + " " + result);
        }
        Expect(wet > 0, map.name + ": 32 landings, including " + wet + " in water before correction");
    }

    static IEnumerator Shortcuts()
    {
        Time.captureFramerate = 30;
        Tap("Arrange");
        yield return 2;
        editor.QaAction("Cancel");
        yield return 5;
        CheckCoast(false);
        CheckCoast(true);
        var pair = home.Layout.pieces.Where(p => p.kind == CampKind.Portal).OrderBy(p => p.pos.x).ToArray();
        Expect(pair.Length == 2 && home.Layout.Free(CampKind.Portal) == 0, "Imported two linked portals");
        var from = pair[0].pos;
        var pen = pair[1].pos;
        var portal = Object.FindObjectsOfType<Portal>().Single(p => Vector2.Distance(p.transform.position, pen) < .1f);
        var sprite = portal.GetComponent<SpriteRenderer>();
        Warp(from);
        yield return 9;
        var end = (Vector2)hero.transform.position;
        Expect(Vector2.Distance(end, pen) >= 2.7f && Vector2.Distance(end, pen) < 3.1f &&
            WaveSpawner.ActiveArena == null, "Arrival inside the pen " + end);
        At(noon.AddHours(11));
        var frames = new HashSet<Sprite>();
        for (int i = 0; i < 45; i++)
        {
            if (i == 36) Shot("pen", 1600, 720);
            if (i > 12) frames.Add(sprite.sprite);
            yield return 1;
        }
        Expect(frames.Count == 8 && frames.All(s => s.name.StartsWith("Camp portal ")),
            "All eight orange frames on approach and after the original Open clip");
        Tap("Arrange");
        yield return 3;
        editor.QaDrag(pen, pen);
        editor.QaAction("Remove");
        Expect(editor.QaPlan.Free(CampKind.Portal) == 1, "Pack the portal inside the pen");
        editor.QaAction("Undo");
        Expect(editor.QaPlan.Free(CampKind.Portal) == 0, "Portal undo");
        editor.QaAction("Redo");
        editor.QaAction("Save");
        yield return 7;
        Expect(!home.HasDialog && !portal.gameObject.activeSelf && hero.transform.position.x < 0,
            "No orphan trigger, no trapped player " + hero.transform.position);
        var reload = ReloadGame();
        while (reload.MoveNext()) yield return reload.Current;
        yield return 9;
        Expect(home.Layout.Free(CampKind.Portal) == 1, "Portal stays in storage after reload");
        Tap("Arrange");
        yield return 3;
        var left = new Vector2(-4.4f, -3.1f);
        var right = new Vector2(6.7f, 1.5f);
        editor.QaDrag(from, from);
        editor.QaDrag(left, left);
        editor.QaAction("Apply");
        Place(CampKind.Portal, right);
        Expect(editor.QaCost == 0, "Move and restore the pair for free");
        Shot("portal-editor", 1600, 720);
        editor.QaAction("Save");
        yield return 5;
        reload = ReloadGame();
        while (reload.MoveNext()) yield return reload.Current;
        yield return 9;
        Warp(left);
        yield return 8;
        Expect(Vector2.Distance(hero.transform.position, right + 3 * Vector2.down) < .2f,
            "Moved shortcut works after reload " + hero.transform.position);
        Shot("orange", 1600, 720);
        Warp(new Vector2(13.58f, .78f));
        yield return 9;
        var regular = WaveSpawner.ActiveArena;
        Expect(regular != null && !regular.IsCrimson, "Green entrance still starts the normal arena");
    }
}
#endif
