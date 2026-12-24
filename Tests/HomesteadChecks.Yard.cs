#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections;
using System.Linq;
using UnityEngine;

public static partial class HomesteadChecks
{
    static readonly Vector2 sapling = new Vector2(-3.72f, 1.32f);
    static readonly Vector2 originTree = new Vector2(-3.56f, 2.65f);
    static void Fence()
    {
        Place(CampKind.Fence, new Vector2(-13.5f, -1.5f), new Vector2(-10.5f, -1.5f));
        Place(CampKind.Fence, new Vector2(-10.5f, -1.5f), new Vector2(-10.5f, -3.5f));
        Place(CampKind.Fence, new Vector2(-10.5f, -3.5f), new Vector2(-13.5f, -3.5f));
        Place(CampKind.Fence, new Vector2(-13.5f, -3.5f), new Vector2(-13.5f, -1.5f));
        Place(CampKind.Gate, gate);
    }

    static IEnumerator Yard()
    {
        hero.TeleportPlayerHome();
        yield return 8;
        int cash = home.Balance;
        int existing = home.Layout.Count(CampKind.Fence);
        Tap("Arrange");
        yield return 2;
        Fence();
        Place(CampKind.Path, gate);
        Expect(editor.QaPlan.Count(CampKind.Fence) == existing + 9 && editor.QaPlan.Count(CampKind.Gate) == 1 &&
            editor.QaCost == 75, "Enclosed 3 x 2 pen. Single segment replaced by gate");
        Place(CampKind.Chicken, bird);
        Choose(new Vector2(-12, -1.5f));
        editor.QaAction("Remove");
        Expect(editor.QaError != null && editor.QaPlan.Count(CampKind.Fence) == existing + 9, "Opening an occupied pen prevented");
        yield return 2;
        Shot("pen-warning");
        editor.QaAction("CancelPreview");
        Move(bird, new Vector2(-12.6f, -2.07f));
        Choose(new Vector2(-12.6f, -2.07f));
        editor.QaAction("Remove");
        Expect(editor.QaPlan.Free(CampKind.Chicken) == 1, "Chicken returned to stock");
        editor.QaAction("Undo");
        editor.QaAction("Redo");
        Place(CampKind.Chicken, bird);
        Place(CampKind.Apple, originTree);
        Move(originTree, sapling, true);
        Place(CampKind.Lamp, new Vector2(-9.4f, -2.15f));
        Move(new Vector2(-9.4f, -2.15f), warm, true);
        Place(CampKind.Lamp, second);
        Choose(second);
        editor.QaAction("Light");
        editor.QaAction("Apply");
        Place(CampKind.Lamp, third);
        yield return 2;
        Shot("plan-b-editor");
        editor.QaAction("Save");
        yield return 14;
        Expect(home.Balance == cash - 75 - 450 && home.Layout.Count(CampKind.Chicken) == 1 &&
            home.Layout.pieces.Any(p => p.kind == CampKind.Lamp && p.pos == second && p.light == 1),
            "Committed three lamps, young tree, bird, gate, single debit " + (cash - home.Balance));
        Expect(home.GroundForTests.Route(home.Layout, bird, door) != null &&
            !home.GroundForTests.CanRoam(home.Layout, bird, gate + Vector2.right), "Walkable gate for people, closed to hen");
        At(new System.DateTimeOffset(now.UtcDateTime.Date.AddDays(1).AddHours(12)));
        yield return 3;
        Shot("plan-b");
        cash = home.Balance;
        Tap("Arrange");
        yield return 2;
        Choose(warm);
        editor.QaAction("Remove");
        editor.QaAction("Save");
        yield return 4;
        Expect(home.Balance == cash && home.Layout.Free(CampKind.Lamp) == 1, "Removing a paid lamp refunds stock, not coins");
        Tap("Arrange");
        yield return 2;
        Place(CampKind.Lamp, warm);
        editor.QaAction("Save");
        yield return 4;
        Expect(home.Balance == cash && home.Layout.Free(CampKind.Lamp) == 0, "No charge for reusing a lamp");
        At(now.AddHours(6));
        yield return 4;
        Shot("dusk");
        At(now.AddHours(6));
        yield return 4;
        Shot("lit-yard");
        var snapshot = JsonUtility.ToJson(home.Layout);
        var reload = ReloadGame();
        while (reload.MoveNext()) yield return reload.Current;
        Expect(home.Balance == cash && JsonUtility.ToJson(home.Layout) == snapshot, "Reloaded animals, pen, objects and light modes");
        var arena = ArenaRoundTrip();
        while (arena.MoveNext()) yield return arena.Current;
        At(now.AddHours(12));
        CampHomestead.BlockRouteForTests = true;
        float until = Time.time + 4.1f;
        while (Time.time < until) yield return 5;
        Expect((home.TraderForTests - door).sqrMagnitude < .002f, "Unavailable route leaves trader by door");
        Warp(door + Vector2.down);
        yield return 8;
        Talk("Биржа");
        Tap("MarketClose");
        CampHomestead.BlockRouteForTests = false;
        Warp(new Vector2(-6, -1.28f));
        until = Time.time + 6.5f;
        while (Time.time < until) yield return 4;
        Expect(Vector2.Distance(home.TraderForTests, door) > .35f, "Trader walks again " + home.TraderForTests);
        Shot("trader-route");
        At(now.AddHours(12));
        until = Time.time + 7;
        while (Time.time < until && Vector2.Distance(home.TraderForTests, door) > .01f) yield return 3;
        Expect(Vector2.Distance(home.TraderForTests, door) < .02f, "Trader came home at night");
        Warp(door + Vector2.down);
        yield return 12;
        Talk("Биржа");
        yield return 2;
        Shot("night-market");
        Tap("MarketTabHistory");
        yield return 3;
        Shot("week-history", 854, 393);
        Tap("MarketClose");
    }
}
#endif
