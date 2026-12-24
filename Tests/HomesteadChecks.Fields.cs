#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using Prefs = RedefineYG.PlayerPrefs;

public static partial class HomesteadChecks
{
    public static void Fields() => Begin("fields");

    static IEnumerator FieldEditor()
    {
        Time.captureFramerate = 30;
        var tiles = GameObject.Find("Barear (1)").GetComponent<Tilemap>();
        Expect(!tiles.HasTile(new Vector3Int(-12, 8, 0)) && !tiles.HasTile(new Vector3Int(17, 13, 0)) &&
            home.Layout.Count(CampKind.Fence) == 79 && home.Layout.Free(CampKind.Fence) == 4,
            "Both native fence runs converted once. Four spare rails");
        var plants = home.GroundForTests.flowers.Values.ToArray();
        Expect(plants.Length == 460 && plants.Select(x=>x.turn).Distinct().Count() == 11 &&
            plants.All(x => CampArt.Item(x.kind, x.turn) != null),
            "Original flowers registered " + plants.Length);
        var flower = plants.Where(f => f.pos.x < -5.8f && f.pos.y < -1f)
            .OrderBy(f => Vector2.Distance(f.pos, new Vector2(-6.5f,-2))).First();
        var section = new Vector2(-12, 8.5f);
        var destination = new Vector2(-7.6f, 1.5f);
        var original = JsonUtility.ToJson(home.Layout);
        Tap("Arrange");
        yield return 4;
        Shot("tools",854,393);
        for (int i = 0; i < 7; i++) editor.QaAction("ZoomOut");
        yield return 4;
        var water = GameObject.Find("Camp water").GetComponent<Tilemap>();
        Expect(water.HasTile(new Vector3Int(-70, -49, 0)) && water.HasTile(new Vector3Int(76,38,0)) &&
            !water.HasTile(Vector3Int.zero) && water.GetComponent<Collider2D>() == null, "Water outside the camp only");
        Shot("island",1600,720);
        editor.QaAction("ZoomIn");
        editor.QaAction("ZoomIn");
        editor.QaDrag(new Vector2(30, 30), Vector2.zero);
        yield return 3;
        Shot("island-ne",1600,720);
        editor.QaDrag(new Vector2(-65, -50), Vector2.zero);
        yield return 3;
        Shot("island-sw",1600,720);
        Choose(section);
        editor.QaAction("Remove");
        editor.QaAction("Flowers");
        Choose(flower.pos);
        editor.QaAction("Remove");
        Expect(editor.QaPlan.Free(CampKind.Fence) == 5 && editor.QaPlan.Free(CampKind.Flowers) == 1, "Two returns");
        editor.QaAction("Undo");
        Expect(editor.QaPlan.picked.Count == 0, "Undo native flower removal");
        editor.QaAction("Redo");
        editor.QaAction("Cancel");
        yield return 4;
        Expect(!water.gameObject.activeSelf && JsonUtility.ToJson(home.Layout) == original, "Cancel restores map");

        // Build an old eight-slot save within the disposable player profile.
        var legacy = home.Layout.Copy();
        legacy.pieces.RemoveAll(item => item.kind == CampKind.Fence);
        legacy.owned[(int)CampKind.Fence] = 4;
        legacy.importedRails = false;
        System.Array.Resize(ref legacy.owned, 8);
        long seed = market.Now - 1234;
        legacy.pieces.Add(new CampPiece { id=95, kind=CampKind.Bed, pos=plot, planted = new long[]{seed,0,0} });
        var old = JsonUtility.ToJson(legacy).Replace(",\"picked\":[],\"importedRails\":false", "");
        Expect(!old.Contains("importedRails") && !old.Contains("picked"), "Legacy record contains only old fields");
        Prefs.SetString("RuStore.Homestead.v1", "{\"layout\":" + old + ",\"market\":" + JsonUtility.ToJson(market) + "}");
        var load = ReloadGame();
        while (load.MoveNext()) yield return load.Current;
        yield return 10;
        Expect(home.Layout.owned.Length==9 && home.Layout.Count(CampKind.Fence)==79 &&
            home.Layout.pieces.Single(x => x.id==95).planted[0]==seed && home.Layout.Free(CampKind.Fence)==4,
            "Original sowing time preserved when importing the old layout");
        hero.AddCoin(2000);
        int funds = home.Balance;
        Tap("Arrange");
        yield return 4;
        Move(flower.pos, destination);
        Expect(editor.QaPlan.pieces.Single(p => p.kind == CampKind.Flowers).turn == flower.turn, "Same variety after moving");
        Choose(destination);
        editor.QaAction("Remove");
        editor.QaPick(CampKind.Flowers);
        editor.QaAction("Rotate");
        Choose(new Vector2(-5.6f,1.2f));
        yield return 2;
        Shot("moving-flower", 1280, 720);
        editor.QaAction("Apply");
        editor.QaDrag(Vector2.up * 10, Vector2.zero);
        yield return 3;
        Choose(section);
        editor.QaAction("Remove");
        Expect(editor.QaPlan.Count(CampKind.Fence) == 78, "Lift one segment of the original pen");
        Move(section + Vector2.right, new Vector2(-9.5f, 6.5f), true);
        int due = editor.QaCost;
        Place(CampKind.Path, new Vector2(-12,6.5f), new Vector2(-12,10.5f));
        Expect(due == 0 && editor.QaCost == 0, "Path across the opened native fence");
        yield return 4;
        Shot("open-fence");
        editor.QaDrag(Vector2.down * 10, Vector2.zero);
        Place(CampKind.Path, new Vector2(-5.5f, 0), new Vector2(-5.5f,-2));
        Place(CampKind.Path, new Vector2(-8.5f,-3), new Vector2(-8.5f,-5));
        Expect(editor.QaCost == 8, "Nine path tiles, eight free");
        for (int i=0; i<9; i++) Place(CampKind.Bed, new Vector2(-14+i%5*2, -6.5f - i/5*2));
        Expect(editor.QaPlan.Count(CampKind.Bed)==10 && editor.QaCost==2708, "Ten beds, nine new ones and one paid path tile");
        PreviewInvalid(new Vector2(5,2), "Eleventh bed");
        editor.QaDrag(Vector2.down*4,Vector2.zero);
        yield return 4;
        Shot("ten-beds");
        editor.QaAction("Save");
        yield return 8;
        Expect(home.Balance == funds-2708 && home.GroundForTests.Route(home.Layout, new Vector2(-12,7),new Vector2(-12,11)) != null,
            "One debit and an open route");
        Expect(!Physics2D.OverlapPointAll(section).Any(c => !c.isTrigger), "Original fence collider also removed");
        string layout = JsonUtility.ToJson(home.Layout);
        load = ReloadGame();
        while (load.MoveNext()) yield return load.Current;
        yield return 10;
        Expect(layout == JsonUtility.ToJson(home.Layout) && home.Balance == funds - 2708, "No imported duplicates on reload");
        var decor = GameObject.Find("Decor").GetComponent<Tilemap>();
        Expect(!decor.HasTile(decor.WorldToCell(new Vector3(flower.pos.x,flower.pos.y,-2))), "Original tile still removed");
        At(noon.AddHours(12));
        yield return 10;
        Expect(Member<SpriteRenderer>(home,"tentEntry").enabled && Member<SpriteRenderer>(home,"tentLight").enabled, "Lit tent");
        Shot("tent");
        Warp(new Vector2(-6.25f, -1.85f));
        At(noon.AddDays(1));
        yield return 4;
        Expect(!Member<SpriteRenderer>(home,"tentEntry").enabled && !Member<SpriteRenderer>(home,"tentLight").enabled, "Tent off at noon");
        var merchant = GameObject.Find("Cabbage trader").GetComponent<SpriteRenderer>();
        bool right = false, left = false;
        float until = Time.time + 35;
        while (Time.time < until && !left)
        {
            if (merchant.sprite.name.StartsWith("Grocer side"))
            {
                if (!merchant.flipX && !right) { Shot("walking-east"); right = true; }
                if (merchant.flipX && right) { Shot("walking-west"); left = true; }
            }
            yield return 1;
        }
        Expect(right && left, "Distinct side walk in both directions");
        Time.captureFramerate = 0;
    }
}
#endif
