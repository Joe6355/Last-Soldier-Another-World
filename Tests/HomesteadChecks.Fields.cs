#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Prefs = RedefineYG.PlayerPrefs;

public static partial class HomesteadChecks
{
    static void SwipeShelf(bool right)
    {
        var row = Key("Eraser").transform.parent.parent.Find("Inventory/Viewport");
        var scroll = row.GetComponent<ScrollRect>();
        var rect = scroll.viewport;
        var bounds = Area(rect);
        var pos = bounds.center;
        float dx = bounds.width * (right ? .4f : -.4f);
        for (int i = 0; i < 2; i++)
        {
            var drag = new PointerEventData(EventSystem.current) { position = pos - Vector2.right * dx };
            scroll.OnInitializePotentialDrag(drag);
            scroll.OnBeginDrag(drag);
            drag.position = pos + Vector2.right * dx;
            scroll.OnDrag(drag);
            scroll.OnEndDrag(drag);
        }
        Expect(scroll.content.childCount == CampLayout.Kinds &&
            Mathf.Abs(scroll.horizontalNormalizedPosition - (right ? 0 : 1)) < .01f, "Shelf swipe " + right);
    }

    // Wait for Unity to lay out and unmask newly visible cards before the next touch.
    static void CheckShelfTap(bool right)
    {
        var bounds = Area((RectTransform)Key("Eraser").transform.parent.parent.Find("Inventory/Viewport"));
        var edge = Key(right ? "Bed" : "Portal");
        var screen = Area((RectTransform)edge.transform).center;
        Expect(bounds.Contains(screen) && FirstButtonAt(screen) == edge, "Tap reaches " + edge.name);
    }

    public static void Paths() => Begin("brush");
    static IEnumerator Brush()
    {
        Time.captureFramerate = 30;
        Tap("Arrange");
        yield return 2;
        editor.QaAction("Cancel");
        yield return 4;
        Prefs.SetInt("Winter2027.Tree", 15);
        Prefs.SetInt("Winter2027.Items", 4);
        Warp(new Vector2(1.7f, -.99f));
        At(noon.AddHours(12));
        yield return 30;
        var fir = GameObject.Find("Fir");
        var trim = GameObject.Find("Garland");
        var tip = Member<SpriteRenderer>(home, "star");
        var lights = fir.GetComponentsInChildren<SpriteRenderer>().Where(s=>s.name == "Bulb").ToArray();
        var tent = trim.GetComponentsInChildren<SpriteRenderer>().Where(s=>s.name == "Bulb").ToArray();
        Expect(lights.Length == 15 && tent.Length == 8 && tip != null && tip.color.a > .45f, "Tree, tent and star lit");
        Expect(Member<SpriteRenderer>(home, "shopkeeper").color.r > .98f &&
            Member<SpriteRenderer>(home, "reflectedLight").enabled, "Shopkeeper facing the warm light");
        var animate = typeof(CampHomestead).GetMethod("AnimateLights", Private);
        animate.Invoke(home, new object[] { 0f });
        float gold = tip.color.a;
        var alpha = lights.Concat(tent).Select(b => b.color.a).ToArray();
        Shot("garlands-a");
        yield return 22;
        Expect(lights.Concat(tent).Where((b,i) => Mathf.Abs(b.color.a - alpha[i]) > .1f).Any(),
            "Bulbs change automatically in Play Mode");
        animate.Invoke(home, new object[] { .69f });
        var delta = lights.Concat(tent).Select((b,i) => Mathf.Abs(b.color.a - alpha[i])).ToArray();
        Expect(delta.Take(15).Max() > .35f && delta.Skip(15).Max() > .35f &&
            Mathf.Abs(gold-tip.color.a) > .005f, "Both strings blink and the star pulses");
        Shot("garlands-b");
        At(noon.AddDays(1));
        Warp(new Vector2(1.7f, -1.7f));
        yield return 6;
        Expect(!Member<SpriteRenderer>(home, "reflectedLight").enabled, "Reflection off at noon");
        Tap("Arrange");
        yield return 4;
        // Old saves can contain a vertical road started half a tile out of phase.
        Place(CampKind.Path, new Vector2(6.04f,1.37f), new Vector2(6.04f,3.37f));
        editor.QaAction("Path");
        editor.QaStroke(new Vector2(.5f,0), new Vector2(3.5f,0), new Vector2(3.5f,-1),
            new Vector2(6.5f,-1), new Vector2(6.35f,.2f));
        Expect(editor.QaError == null && editor.QaPreviewCount == 8, "Offset road joins without extra tile " + editor.QaPreviewCount);
        yield return 2;
        Shot("offset-preview",1600,720);
        editor.QaAction("Apply");
        var rightAngle = editor.QaPlan.pieces.Single(p => p.kind == CampKind.Path && p.pos == new Vector2(6.5f, 0));
        Expect(CampLayout.Sides(rightAngle, editor.QaPlan.pieces) == 10 &&
            editor.QaPlan.pieces.Where(p => p.kind == CampKind.Path).All(p => p.pos.x % 1 != 0 && p.pos.y % 1 == 0),
            "Offset stroke aligned with north and south tiles");
        yield return 2;
        Shot("offset-join",1600,720);
        editor.QaAction("Undo");
        editor.QaAction("Undo");
        Expect(!editor.QaPlan.pieces.Contains(rightAngle), "Undo restores original ground");
        Place(CampKind.Fence, new Vector2(6.1f, .14f));
        Place(CampKind.Lamp, new Vector2(8.7f, -.34f));
        Place(CampKind.Path, new Vector2(8.5f, -1), new Vector2(8.5f, 4));
        int before = editor.QaPlan.Count(CampKind.Path);
        editor.QaAction("Path");
        editor.QaStroke(new Vector2(.51f,.01f), new Vector2(2.6f,.06f), new Vector2(6.04f,.05f), new Vector2(8.54f,.01f));
        Expect(editor.QaError == null && editor.QaPreviewCount == 7, "Through shop approach, guide, rail and existing junction " + editor.QaError);
        yield return 3;
        Shot("shop-road");
        editor.QaAction("Apply");
        Expect(editor.QaPlan.Count(CampKind.Path)==before+7,"Charge new road only");
        editor.QaAction("Path");
        editor.QaStroke(new Vector2(4.5f,0), new Vector2(4.5f,-3), new Vector2(7.5f,-3),
            new Vector2(7.5f,-5), new Vector2(2.5f,-5), new Vector2(2.5f,-4), new Vector2(2.5f,-5));
        Expect(editor.QaError == null && editor.QaPreviewCount == 14, "Four corners, retraced last tile once " +
            editor.QaPreviewCount + " " + editor.QaError);
        yield return 3;
        Shot("finger-trail");
        editor.QaAction("Apply");
        editor.QaAction("Undo");
        Expect(editor.QaPlan.Count(CampKind.Path) == before + 7, "Undo one complete stroke");
        editor.QaAction("Redo");
        Expect(editor.QaPlan.Count(CampKind.Path) == before + 21, "Redo without duplicate tiles");
        SwipeShelf(false);
        yield return 2;
        CheckShelfTap(false);
        Shot("shelf", 854,393);
        var scroll = Key("Eraser").transform.parent.parent.Find("Inventory/Viewport").GetComponent<ScrollRect>();
        scroll.horizontalNormalizedPosition = .39f;
        yield return 12;
        Expect(Mathf.Abs(scroll.horizontalNormalizedPosition * (CampLayout.Kinds - 8) - 4f) < .005f,
            "Flick settles on a whole card");
        Shot("shelf-middle", 1280, 576, () =>
        {
            var bars = Key("Eraser").transform.parent.parent;
            var layout = editor.GetType().GetMethod("LayoutBars", Private);
            foreach (float left in new[] { .04f, 0 })
            {
                layout.Invoke(editor, new object[] { new Rect(left, 0, .96f, 1) });
                var head = Area((RectTransform)bars.Find("Header"));
                Expect(Mathf.Abs(head.xMin - 1280 * left) < 1, "Header respects cutout " + left);
                foreach (var name in new[] { "Inventory", "Hint", "Placement" })
                {
                    var bounds = Area((RectTransform)bars.Find(name));
                    Expect(Mathf.Abs(bounds.xMin) < 1 && Mathf.Abs(bounds.xMax - 1280) < 1,
                        name + " stretches edge to edge with cutout " + left);
                }
            }
        });
        SwipeShelf(true);
        yield return 2;
        CheckShelfTap(true);
        var unchanged = JsonUtility.ToJson(editor.QaPlan);
        int price = editor.QaCost;
        editor.QaAction("Eraser");
        editor.QaStroke(new Vector2(3.5f,0), new Vector2(5.5f,0), new Vector2(3.5f,-50));
        Expect(JsonUtility.ToJson(editor.QaPlan) == unchanged && editor.QaCost == price,
            "Interrupted eraser stroke releases all pending removals");
        editor.QaStroke(new Vector2(3.5f,0), new Vector2(8.5f,0));
        Expect(editor.QaPlan.Count(CampKind.Path) == before + 15 && editor.QaCost == price - 48 &&
            editor.QaPlan.Count(CampKind.Lamp) > 0 && editor.QaPlan.pieces.Any(p=>p.kind == CampKind.Fence &&
                Mathf.Abs(p.pos.x-6.1f)<.2f), "One swipe erases 6 tiles, leaves lamp and fence");
        yield return 2;
        Shot("eraser",1600,720);
        editor.QaAction("Undo");
        Expect(JsonUtility.ToJson(editor.QaPlan) == unchanged && editor.QaCost == price, "Undo full eraser stroke");
        editor.QaAction("Redo");
        Expect(editor.QaPlan.Count(CampKind.Path) == before + 15, "Redo full eraser stroke");
        editor.QaAction("Undo");
        editor.QaAction("Eraser");
        editor.QaAction("Path");
        editor.QaStroke(new Vector2(3.5f,-3), new Vector2(3.5f,-4), new Vector2(7.5f,-4));
        Expect(editor.QaError == null, "Fill centre lane " + editor.QaError);
        yield return 3;
        Shot("double-path",1600,720);
        editor.QaAction("Apply");
        var tile = editor.QaPlan.pieces.First(p=>p.kind == CampKind.Path && p.pos == new Vector2(5.5f,-4));
        Expect(CampLayout.Sides(tile, editor.QaPlan.pieces) == 255, "All four inner corners filled");
        editor.QaAction("Undo");
        SwipeShelf(false);
        yield return 2;
        CheckShelfTap(false);
        int due = editor.QaCost;
        var points = new[] {new Vector2(4.8f,1.9f), new Vector2(6.2f,1.9f), new Vector2(3.5f,1.9f),
            new Vector2(7.45f,1.9f),new Vector2(-1.6f,-2.35f),new Vector2(.3f,-2.35f),new Vector2(2.1f,-2.35f)};
        for(int i=0; i<points.Length; i++)
        {
            var kind = (CampKind)((int)CampKind.Barrel+i);
            editor.QaAction(kind.ToString());
            editor.QaDrag(points[i],points[i]);
            Expect(editor.QaError==null, kind + " " + editor.QaError);
            editor.QaAction("Rotate");
            editor.QaAction("Apply");
            due += CampLayout.Price(kind);
        }
        Expect(due == editor.QaCost,"Decor prices");
        yield return 4;
        Shot("decor");
        int cash = home.Balance;
        editor.QaAction("Save");
        yield return 5;
        Expect(!home.HasDialog && home.Balance == cash - due, "Single debit for trail and decorations");
        var saved = JsonUtility.ToJson(home.Layout);
        var reload = ReloadGame();
        while (reload.MoveNext()) yield return reload.Current;
        yield return 12;
        Expect(saved == JsonUtility.ToJson(home.Layout), "Saved trail, decor and fence persist");
        Warp(new Vector2(1.7f, -.99f));
        At(noon.AddDays(1).AddHours(12));
        yield return 16;
        Shot("finished-night");
        Time.captureFramerate = 0;
    }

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
        SwipeShelf(false);
        yield return 2;
        CheckShelfTap(false);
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
        legacy.pieces.RemoveAll(item => item.kind == CampKind.Fence || item.kind == CampKind.Portal);
        legacy.owned[(int)CampKind.Fence] = 4;
        legacy.importedRails = false;
        System.Array.Resize(ref legacy.owned, 8);
        long seed = market.Now - 1234;
        legacy.pieces.Add(new CampPiece { id=95, kind=CampKind.Bed, pos=plot, planted = new long[]{seed,0,0} });
        int stock = legacy.Free(CampKind.Path);
        int[] oldIds = { 96, 97, 98, 99 };
        var oldRoad = new[] { new Vector2(6.5f, 0), new Vector2(6.04f, 1.37f),
            new Vector2(6.04f, 2.37f), new Vector2(6.94f, 1.13f) };
        for (int i = 0; i < oldRoad.Length; i++)
            legacy.pieces.Add(new CampPiece { id=oldIds[i], kind=CampKind.Path, pos=oldRoad[i] });
        legacy.owned[(int)CampKind.Path] += oldRoad.Length;
        var old = JsonUtility.ToJson(legacy).Replace(",\"picked\":[],\"importedRails\":false", "");
        Expect(!old.Contains("importedRails") && !old.Contains("picked"), "Legacy record contains only old fields");
        Prefs.SetString("RuStore.Homestead.v1", "{\"layout\":" + old + ",\"market\":" + JsonUtility.ToJson(market) + "}");
        var load = ReloadGame();
        while (load.MoveNext()) yield return load.Current;
        yield return 10;
        Expect(home.Layout.owned.Length==CampLayout.Kinds && home.Layout.Count(CampKind.Fence)==79 &&
            home.Layout.pieces.Single(x => x.id==95).planted[0]==seed && home.Layout.Free(CampKind.Fence)==4,
            "Original sowing time preserved when importing the old layout");
        var middle = home.Layout.pieces.Single(p => p.kind == CampKind.Path && p.pos == new Vector2(6.5f, 1));
        Expect(home.Layout.Free(CampKind.Path) == stock + 1 && CampLayout.Sides(middle, home.Layout.pieces) == 10 &&
            home.Layout.Count(CampKind.Portal) == 2, "Old roads snapped, surplus returned, portals imported");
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
        Expect(editor.QaCost == 0 && editor.QaPlan.Free(CampKind.Path) == 0, "Nine paths use eight free tiles plus the old duplicate");
        Place(CampKind.Path, new Vector2(5.5f,0));
        Expect(editor.QaCost == 8, "Charge only for the tenth tile");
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
