#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Prefs = RedefineYG.PlayerPrefs;

public static partial class HomesteadChecks
{
    static readonly Vector2 alternate = new Vector2(-4.1f, -3.05f);
    static readonly Vector2 bird = new Vector2(-12.1f, -2.53f);
    static readonly Vector2 gate = new Vector2(-10.5f, -3f);
    static readonly Vector2 warm = new Vector2(-9.3f, -1.57f);
    static readonly Vector2 second = new Vector2(-4.83f, 1.26f);
    static readonly Vector2 third = new Vector2(-2.76f, -3.59f);
    static readonly Vector2 door = new Vector2(-9.5f, .04f);

    static void Choose(Vector2 position) => editor.QaDrag(position, position);

    static void Move(Vector2 position, Vector2 next, bool rotate = false)
    {
        Choose(position);
        if (rotate) editor.QaAction("Rotate");
        Choose(next);
        Expect(editor.QaError == null, "Move " + position + " to " + next + " " + editor.QaError);
        editor.QaAction("Apply");
    }

    static void PreviewInvalid(Vector2 position, string title)
    {
        editor.QaPick(CampKind.Bed);
        Choose(position);
        Expect(editor.QaError != null, title + " " + editor.QaError);
        editor.QaAction("CancelPreview");
    }

    static void Talk(string action)
    {
        Expect(home.Interaction == action, "Approach " + action + " actually " + home.Interaction);
        var button = Object.FindObjectsOfType<UnityEngine.UI.Button>()
            .FirstOrDefault(b => b.interactable && b.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text == action));
        Expect(button != null, "Context button " + action);
        button.onClick.Invoke();
        Expect(home.HasDialog && Time.timeScale == 0, "Game suspended for " + action);
    }

    static void ConfirmTwice()
    {
        var b = Tap("MarketConfirm");
        var revision = market.Revision;
        int coins = home.Balance;
        b.onClick.Invoke();
        Expect(coins == home.Balance && revision == market.Revision, "Delayed second press ignored");
    }

    // A second physical tap is raycast against the replacement UI, unlike invoking a stale listener.
    static Button FirstButtonAt(Vector2 position)
    {
        Canvas.ForceUpdateCanvases();
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);
        notes.Add("Touch " + position + " -> " + string.Join(", ", hits.Take(3).Select(x => x.gameObject.name)));
        return hits.Count == 0 ? null : hits[0].gameObject.GetComponentInParent<Button>();
    }

    static IEnumerator TradeTouchCheck()
    {
        // The right side of Buy becomes Confirm. Its right side in turn covers Seeds.
        var buy = Key("MarketBuy");
        var trade = Area((RectTransform)buy.transform);
        var enter = new Vector2(Mathf.Lerp(trade.xMin, trade.xMax, .83f), trade.center.y);
        var seeds = Area((RectTransform)Key("MarketSeeds").transform).center;
        Expect(FirstButtonAt(enter) == buy, "Trade accepts the first physical tap");
        buy.onClick.Invoke();
        yield return 1;
        var confirm = Key("MarketConfirm");
        Expect(confirm != null && FirstButtonAt(enter) == null, "A second tap on Buy cannot accept its own offer");
        Expect(FirstButtonAt(seeds) == confirm, "The rest of the confirmation stays responsive");
        double until = Time.realtimeSinceStartupAsDouble + .50;
        while (Time.realtimeSinceStartupAsDouble < until) yield return 1;
        Expect(Time.timeScale == 0 && FirstButtonAt(enter) == confirm, "Confirmation accepts a fresh tap while paused");
        ConfirmTwice();
        yield return 1;
        string feedback = GameObject.Find("MarketHint").GetComponent<TMPro.TMP_Text>().text;
        Expect(FirstButtonAt(seeds) == null && feedback.Contains("Куплено кочанов"), "Receipt protected from tap-through to Seeds");
        Expect(FirstButtonAt(Area((RectTransform)Key("MarketSell").transform).center) == Key("MarketSell"),
            "Unrelated actions stay responsive");
        until = Time.realtimeSinceStartupAsDouble + .50;
        while (Time.realtimeSinceStartupAsDouble < until) yield return 1;
        Expect(FirstButtonAt(seeds) == Key("MarketSeeds"), "Seed purchase available after double tap");
    }

    static IEnumerator ReloadGame()
    {
        var previous = hero;
        GameProgress.SaveNow();
        SceneManager.LoadScene("SampleScene");
        while (hero == previous && hero != null) yield return 1;
        yield return 12;
        BindGame();
        ui.StartGame();
        yield return 10;
    }

    static IEnumerator ArenaRoundTrip()
    {
        var layout = JsonUtility.ToJson(home.Layout);
        int price = market.SellPrice, limit = market.BuyRemaining;
        Warp(new Vector2(13.58f, .69f));
        yield return 24;
        Expect(!home.AtHome && WaveSpawner.ActiveArena != null &&
            WaveSpawner.ActiveArena.IsRunning && !WaveSpawner.ActiveArena.IsCrimson, "Normal arena via actual portal, position " + hero.transform.position);
        Expect(Key("Arrange") == null && GameObject.Find("Homestead") == null &&
            Object.FindObjectsOfType<Tilemap>().First(x => x.name == "Ground").color == Color.white, "No camp controls, colliders or light in arena");
        Shot(market.DashLevel == 0 ? "arena-original" : "arena-dash");
        hero.TeleportPlayerHome();
        yield return 18;
        Expect(home.AtHome && WaveSpawner.ActiveArena == null && layout == JsonUtility.ToJson(home.Layout) &&
            market.SellPrice == price && market.BuyRemaining == limit, "Return kept layout, harvest, light, prices and daily limit");
    }

    static IEnumerator Cycle()
    {
        Expect(Key("LastDash") == null && market.InstinctLevel == 0 && market.DashLevel == 0,
            "First arena can be entered with neither skill");
        var trip = ArenaRoundTrip();
        while (trip.MoveNext()) yield return trip.Current;

        var shop = Object.FindObjectOfType<Shop>();
        var bow = Object.FindObjectOfType<CrossbowController>();
        Warp(new Vector2(1, .25f));
        yield return 12;
        int arrows = bow.GetArrowCount(0), money = home.Balance;
        Expect(shop.IsPlayerInRange, "Original merchant still in range");
        shop.OpenShop();
        yield return 3;
        shop.BuyItem(0);
        yield return 3;
        Expect(shop.IsQuantityOpen, "Original quantity dialog");
        shop.ConfirmPurchase();
        shop.CloseShop();
        yield return 6;
        Expect(bow.GetArrowCount(0) == arrows + 5 && home.Balance == money - 10, "Original weapon shop debits 10 for 5 arrows");
        hero.TeleportPlayerHome();
        yield return 12;

        string starter = JsonUtility.ToJson(home.Layout);
        int opening = home.Balance;
        Tap("Arrange");
        yield return 2;
        PreviewInvalid(new Vector2(-9.3f, 1.5f), "House");
        PreviewInvalid(new Vector2(13.58f, .61f), "Arena");
        PreviewInvalid(new Vector2(-8.5f, -4.55f), "Slope");
        PreviewInvalid(new Vector2(-5.39f, -.99f), "Spawn");
        PreviewInvalid(new Vector2(25.7f, -7), "Water");
        Place(CampKind.Lamp, warm);
        Place(CampKind.Apple, new Vector2(-3.61f, 1.45f));
        Expect(editor.QaCost == 150, "Only charged for lantern in draft");
        editor.QaAction("Undo");
        editor.QaAction("Redo");
        editor.QaAction("Cancel");
        yield return 3;
        Expect(home.Balance == opening && JsonUtility.ToJson(home.Layout) == starter, "Explicit cancel restores stock, layout and coins");
        Tap("Arrange");
        yield return 2;
        Place(CampKind.Lamp, warm);
        RuStoreMenu.Close();
        yield return 3;
        Expect(home.Balance == opening && !home.HasDialog && view.GetComponent<Cinemachine.CinemachineBrain>().enabled &&
            Time.timeScale == 1 && JsonUtility.ToJson(home.Layout) == starter, "System back restores player camera and state");

        Tap("Arrange");
        yield return 2;
        Place(CampKind.Bed, plot);
        Place(CampKind.Path, new Vector2(-8.5f, -3), new Vector2(-9.5f, -3));
        Place(CampKind.Bed, alternate);
        Expect(editor.QaCost == 300 && editor.QaPlan.Free(CampKind.Path) == 7, "Starter path + second bed costs 300");
        Place(CampKind.Bed, new Vector2(5.04f, 2.6f));
        Expect(editor.QaCost == 600, "Additional beds keep the existing price");
        editor.QaAction("Undo");
        Place(CampKind.Bench, new Vector2(-13.9f, .74f));
        Move(new Vector2(-13.9f, .74f), new Vector2(-14.25f, .76f), true);
        editor.QaAction("Save");
        yield return 10;
        Expect(home.Balance == opening - 300 && home.Layout.Count(CampKind.Bed) == 2, "Single real wallet debit");
        Shot("plan-a");

        Warp(home.TraderForTests + Vector2.down);
        yield return 6;
        Talk("Биржа");
        yield return 2;
        Tap("MarketSeedsPlus");
        Tap("MarketSeedsPlus");
        Tap("MarketSeeds");
        ConfirmTwice();
        Expect(home.Balance == opening - 300 - 3 * CabbageMarket.SeedPrice && market.Seeds == 6, "Bought 3 seeds");
        Tap("MarketClose");
        Warp(plot + Vector2.up * 1.2f);
        yield return 10;
        Talk("Грядка");
        Tap("PlotAction0");
        Tap("BedClose");
        Warp(alternate + Vector2.up * 1.2f);
        yield return 10;
        Talk("Грядка");
        Tap("SowAll");
        Tap("BedClose");
        Warp(plot + Vector2.up * 1.2f);
        yield return 10;
        At(noon.AddHours(12));
        Talk("Грядка");
        Tap("PlotAction1");
        At(noon.AddHours(23));
        Tap("PlotAction2");
        Tap("BedClose");
        hero.TeleportPlayerHome();
        yield return 12;
        At(noon.AddDays(1).AddSeconds(-1));
        var first = home.Layout.pieces.First(p => p.kind == CampKind.Bed);
        Expect(market.Remaining(first.planted[0]) == 1 && market.Stage(first.planted[0]) == 2, "Not ripe at 23:59:59");
        At(noon.AddDays(1));
        Expect(first.planted.Select(market.Stage).SequenceEqual(new[] {3,2,1}) && market.Seeds == 0, "Three growth stages exactly at 24 h");
        yield return 4;
        Shot("stages");
        Tap("Arrange");
        yield return 2;
        Choose(plot);
        editor.QaAction("Remove");
        Expect(editor.QaError != null, "No silent destruction of planted bed");
        editor.QaAction("CancelPreview");
        var moved = plot + Vector2.down * .20f;
        Move(plot, moved, true);
        editor.QaAction("Save");
        yield return 3;
        var bed = home.Layout.pieces.First(p => p.id == first.id);
        Expect(bed.pos == moved && bed.turn == 1 && first.planted.SequenceEqual(bed.planted), "Rotation and move kept the original timestamps");
        string saved = JsonUtility.ToJson(home.Layout);
        var reload = ReloadGame();
        while (reload.MoveNext()) yield return reload.Current;
        Expect(JsonUtility.ToJson(home.Layout) == saved && home.Balance == opening - 300 - 3 * CabbageMarket.SeedPrice && market.Seeds == 0, "Reloaded both occupied beds and balance");
        At(noon.AddDays(2));
        foreach (var point in new[] {moved, alternate})
        {
            Warp(point + Vector2.up * 1.28f);
            yield return 10;
            Talk("Грядка");
            Tap("HarvestAll").onClick.Invoke();
            Tap("BedClose");
            yield return 4;
        }
        Expect(market.Fresh == 6 && market.Batches.Count == 1, "Six heads, same-second batch");
        Warp(home.TraderForTests + Vector2.down);
        yield return 8;
        Talk("Биржа");
        int coins = home.Balance, sale = market.SellPrice;
        Tap("MarketSellPlus");
        Tap("MarketSellPlus");
        Tap("MarketSell");
        yield return 3;
        Shot("sell-half");
        ConfirmTwice();
        Expect(home.Balance == coins + 3 * sale && market.Fresh == 3, "Sold 3 of 6 at " + sale);
        At(now.AddMinutes(5));
        int price = market.BuyPrice;
        Tap("MarketBuyPlus");
        double rest = Time.realtimeSinceStartupAsDouble + .5;
        while (Time.realtimeSinceStartupAsDouble < rest) yield return 1;
        var touches = TradeTouchCheck();
        while (touches.MoveNext()) yield return touches.Current;
        Expect(home.Balance == coins + 3 * sale - 2 * price && market.Fresh == 5 && market.Batches.Count == 2 &&
            market.BuyRemaining == 10, "Bought 2 at " + price + " with separate expiry");
        long secondExpiry = market.Batches[1].ExpiresUtc;
        int untouched = home.Balance, day = market.Day;
        Tap("MarketBuy");
        var pending = Key("MarketConfirm");
        Expect(pending != null, "Purchase waiting for confirmation at midnight");
        At(noon.AddDays(2).AddHours(12));
        yield return 3;
        Expect(market.Day > day && market.BuyRemaining == 12 && Key("MarketConfirm") == null &&
            home.Balance == untouched, "Midnight invalidated pending purchase");
        Shot("midnight-offer", 854, 393);
        Tap("MarketSellAll");
        Tap("MarketSellMinus");
        Tap("MarketSell");
        yield return 2;
        Shot("sell-batches", 854, 393);
        ConfirmTwice();
        Expect(market.Fresh == 1 && home.Balance == untouched + 4 * market.SellPrice &&
            market.Batches.Single().ExpiresUtc == secondExpiry, "Next-day sale used older 3 and newer 1 first");
        Tap("MarketClose");
        yield return 3;
        At(DateTimeOffset.FromUnixTimeSeconds(secondExpiry - 1));
        Expect(market.Fresh == 1 && market.SpoiledPending == 0, "Still fresh at 71:59:59");
        At(DateTimeOffset.FromUnixTimeSeconds(secondExpiry));
        Expect(market.Fresh == 0 && market.SpoiledPending == 1, "Spoiled at 72 hours exactly");
        At(noon);
        Expect(market.Now == secondExpiry && market.Fresh == 0, "Rollback never restores expired stock");
        yield return 4;
        At(DateTimeOffset.FromUnixTimeSeconds(secondExpiry + 1));
        var decoration = Yard();
        while (decoration.MoveNext()) yield return decoration.Current;
    }
}
#endif
