#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Prefs = RedefineYG.PlayerPrefs;
using Deal = CabbageMarket.Action;

public static partial class HomesteadChecks
{
    public static void Skills() => Begin("skills");
    public static void Week() => Begin("week");
    public static void Again() => Begin("again");

    static void BuyDaily()
    {
        int balance = home.Balance, stock = market.Fresh, limit = market.BuyRemaining;
        Tap("MarketTabTrade");
        Tap("MarketBuyAll");
        Tap("MarketBuy");
        ConfirmTwice();
        Expect(limit == 12 && market.Fresh == stock + limit && home.Balance == balance - market.BuyPrice * limit &&
            market.BuyRemaining == 0, "Today's stock purchased only once");
    }

    static IEnumerator Learn()
    {
        Expect(Key("LastDash") == null && market.Seeds == 3 && market.Fresh == 0, "No skill or stock in old profile");
        Tap("Arrange");
        yield return 2;
        Place(CampKind.Bed, plot);
        Place(CampKind.Lamp, warm);
        Place(CampKind.Chicken, bird);
        editor.QaAction("Save");
        yield return 5;
        Warp(plot + Vector2.up * 1.1f);
        yield return 7;
        Talk("Грядка");
        Tap("SowAll");
        Tap("BedClose");
        int money = home.Balance;
        hero.AddCoin(-money);
        Warp(door + Vector2.down);
        yield return 8;
        Talk("Биржа");
        Tap("MarketBuy");
        Expect(Key("MarketConfirm") == null && market.Fresh == 0 && home.Balance == 0, "No coins, no debt");
        Shot("poor", 854, 393);
        Tap("MarketTabDinner");
        Tap("MarketDash");
        Expect(Key("MarketConfirm") == null && market.DashLevel == 0, "No heads, no level");
        Tap("MarketClose");
        hero.AddCoin(money + 25000); // spendable test fixture only
        At(noon.AddDays(1));
        Warp(plot + Vector2.up * 1.1f);
        yield return 8;
        Talk("Грядка");
        Tap("HarvestAll");
        Tap("BedClose");
        // Stand on the path so the merchant, lamp and soldier are visible separately.
        Warp(home.TraderForTests + new Vector2(.96f, -.32f));
        yield return 8;
        Talk("Биржа");
        Expect(market.Fresh == 3 && market.Seeds == 0, "First harvest pays for exactly one first level");
        int original = home.Balance;
        Tap("MarketTabDinner");
        yield return 3;
        Shot("first-dinner");
        Tap("MarketDash");
        yield return 3;
        Shot("train-dash");
        ConfirmTwice();
        Expect(market.DashLevel == 1 && market.Fresh == 0 && home.Balance == original, "Dash I paid in fresh heads");
        home.SendMessage("OnApplicationPause", true);
        yield return 2;
        home.SendMessage("OnApplicationPause", false);
        Tap("MarketClose");
        yield return 6;
        Expect(Key("LastDash") == null && home.DashCost(25) == 20 && market.DashLevel == 1, "Single dash after training and resume");
        Shot("dash-level-one");
        Talk("Биржа");
        BuyDaily();
        var day = market.Day;
        var today = market.SellPrice;
        CampHomestead.TestZone = TimeZoneInfo.CreateCustomTimeZone("QA+14", TimeSpan.FromHours(14), "QA+14", "QA+14");
        At(now);
        Expect(market.Day == day && market.SellPrice == today && market.BuyRemaining == 0,
            "Device timezone moved into tomorrow without resetting quota");
        CampHomestead.TestZone = TimeZoneInfo.Utc;
        At(now);
        Tap("MarketTabDinner");
        Tap("MarketInstinct");
        yield return 3;
        Shot("train-instinct");
        ConfirmTwice();
        Expect(market.InstinctLevel == 1 && market.Fresh == 0 && market.DashLevel == 1, "Both level ones permanent");
        int quote = market.SellPrice;
        string tip = market.Hint;
        Tap("MarketClose");
        yield return 3;
        Talk("Биржа");
        Expect(market.Hint == tip && market.SellPrice == quote && market.BuyRemaining == 0, "Same hint and quota after reopening");
        At(noon.AddDays(2));
        Tap("MarketTabTrade");
        for (int i = 1; i < 6; i++) Tap("MarketBuyPlus");
        Tap("MarketBuy");
        ConfirmTwice();
        Tap("MarketTabDinner");
        Tap("MarketDash");
        yield return 3;
        Shot("dash-second", 854, 393);
        ConfirmTwice();
        Expect(market.Fresh == 0 && market.DashLevel == 2, "Six heads upgrade the original dash");
        for (int i = 4; i <= 5; i++)
        {
            At(noon.AddDays(i));
            BuyDaily();
            Tap("MarketTabDinner");
            Tap("MarketInstinct");
            if (i == 4)
            {
                Expect(Key("MarketConfirm") == null && market.Fresh == 12, "One daily load cannot pay for rank two");
                continue;
            }
            yield return 3;
            Shot("instinct-second", 854, 393);
            ConfirmTwice();
            Expect(market.Fresh == 0 && market.Batches.Count == 0 && market.DashLevel == 2 && market.InstinctLevel == 2,
                "Second level consumes 24 heads from two batches once");
        }
        yield return 3;
        Shot("dinner-complete", 854, 393);
        Expect(!Key("MarketDash").interactable && !Key("MarketInstinct").interactable, "No repeat payment for completed skills");
        Tap("MarketTabTrade");
        Tap("MarketSeedsPlus");
        Tap("MarketSeedsPlus");
        Tap("MarketSeeds");
        ConfirmTwice();
        At(noon.AddDays(6));
        Tap("MarketBuy");
        int cash = home.Balance;
        now = noon.AddDays(7);
        Tap("MarketConfirm"); // time passes between the last Refresh and Confirm
        Expect(home.Balance == cash && market.BuyRemaining == 12 && market.Fresh == 0 &&
            Key("MarketConfirm") == null, "Confirm rechecks date even before the UI tick");
        Tap("MarketBuy");
        ConfirmTwice();
        At(noon.AddDays(8));
        Tap("MarketBuy");
        ConfirmTwice();
        Expect(market.Batches.Count == 2 && market.Fresh == 2 && market.Seeds == 3, "Two independent batches before closing game");
        Tap("MarketClose");
        Warp(plot + Vector2.up * 1.1f);
        yield return 6;
        Talk("Грядка");
        Tap("SowAll");
        Tap("BedClose");
        yield return 5;
        home.SaveForTests();
        var backup = UnityEngine.PlayerPrefs.GetString("LastSoldier.Progress.v1.guest", "");
        Expect(backup.Contains("RuStore.Homestead.v1") && backup.Contains("Coins"), "Same on-disk game snapshot contains base and wallet");
        string path = Path.Combine(Root, "log");
        File.WriteAllText(Path.Combine(path, "week-wallet.txt"), home.Balance.ToString());
        File.WriteAllText(Path.Combine(path, "week-layout.json"), JsonUtility.ToJson(home.Layout));
        File.WriteAllText(Path.Combine(path, "week-before.json"), Prefs.GetString("RuStore.Homestead.v1"));
    }

    static IEnumerator Reopen()
    {
        string path = Path.Combine(Root, "log");
        string layout = File.ReadAllText(Path.Combine(path, "week-layout.json"));
        Expect(home.Balance.ToString() == File.ReadAllText(Path.Combine(path, "week-wallet.txt")) &&
            JsonUtility.ToJson(home.Layout) == layout, "Restored wallet, lamp, hen and planted timestamps from prior Unity process");
        Expect(market.DashLevel == 2 && market.InstinctLevel == 2 && Key("LastDash") == null && home.DashCost(25) == 20,
            "Both level twos permanent after cold restart");
        Expect(market.Fresh == 0 && market.History.Count == 7 &&
            home.Layout.pieces.Single(p => p.kind == CampKind.Bed).planted.All(stamp => market.Stage(stamp) == 3),
            "Eight days offline kept the bed intact, seven historical quotes, spoiled stock removed");
        var summary = GameObject.Find("CampNotice");
        Expect(Task == "week" ? summary != null && summary.GetComponentInChildren<TMPro.TMP_Text>().text.Contains("× 2") :
            summary == null, Task == "week" ? "One summary for two spoiled batches" : "Cold restart did not repeat spoilage");
        Shot(Task == "week" ? "week-return" : "week-restart");
        Warp(home.TraderForTests + Vector2.down);
        yield return 6;
        Talk("Биржа");
        int balance = home.Balance;
        Expect(!Key("MarketSell").interactable && home.Deal(Deal.Sell, 1, market.Revision) != null &&
            home.Balance == balance, "No sale of expired heads");
        Tap("MarketTabDinner");
        yield return 3;
        Shot(Task == "week" ? "week-skills" : "reopened-skills");
        Tap("MarketClose");
        yield return 2;
        home.SaveForTests();
    }
}
#endif
