#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && LAST_SOLDIER_RUSTORE_QA && UNITY_ANDROID
using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Prefs = RedefineYG.PlayerPrefs;

public static partial class HomesteadChecks
{
    public static void Admin() => Begin("admin");
    public static void AdminAgain() => Begin("admin-again");

    static void CheckAdminBounds()
    {
        var dialog = GameObject.Find("RuStoreDialog");
        Canvas.ForceUpdateCanvases();
        var rects = dialog.GetComponentsInChildren<Button>().Select(button => Area((RectTransform)button.transform)).ToArray();
        var bounds = Area((RectTransform)dialog.transform);
        for (int i = 0; i < rects.Length; i++)
        {
            Rect r = rects[i];
            if (r.xMin < bounds.xMin || r.yMin < bounds.yMin || r.xMax > bounds.xMax || r.yMax > bounds.yMax ||
                rects.Skip(i + 1).Any(other => r.Overlaps(other)))
                throw new InvalidOperationException("Overlapping QA control: " + r);
        }
        foreach (var label in dialog.GetComponentsInChildren<TMP_Text>())
        {
            label.ForceMeshUpdate();
            if (label.isTextTruncated || label.isTextOverflowing)
                throw new InvalidOperationException("Clipped QA text: " + label.text);
        }
        Expect(rects.Length > 5, "QA labels fit and buttons are separate: " + rects.Length);
    }

    static void AdminJump(int index)
    {
        long old = market.Now;
        Tap("QaJump" + index);
        Expect(market.Now == old, "Preview leaves calendar alone");
        var apply = Tap("QaApplyClock");
        long after = market.Now;
        apply.onClick.Invoke();
        Expect(after == market.Now && after != old && !apply.interactable, "QA advance applied only once");
    }

    static IEnumerator CheckAdmin()
    {
        long wall = noon.ToUnixTimeSeconds();
        Expect(!Prefs.HasKey("RuStore.Homestead.v1") && Prefs.HasKey("RuStore.Homestead.QA.v1"), "Separate QA camp key");
        if (Task == "admin-again")
        {
            var batch = market.Batches.Single();
            Expect(market.Now == wall + 86400 + 8 * 3600 && market.Fresh == 18 && market.Seeds == 6 &&
                batch.ExpiresUtc - market.Now == 64 * 3600 && market.DashLevel == 2 && market.InstinctLevel == 1 &&
                Key("LastDash") == null && home.DashCost(25) == 20 && Member<float>(home, "hour") == 0, "Clock, lamp override, inventory and skills survived restart");
            Shot("qa-restart");
            ui.ToggleMenu();
            Tap("QaAdmin"); Tap("QaCamp"); Tap("QaTab1");
            yield return 4;
            var bed = home.Layout.pieces.Single(p => p.kind == CampKind.Bed);
            long plantedAge = market.Now - bed.planted[0];
            AdminJump(8);
            Expect(market.Now == wall && batch.ExpiresUtc - wall == 64 * 3600 && market.History.Count == 0 &&
                market.SellPrice == CabbageQuoteAtStart() && market.Now - bed.planted[0] == plantedAge,
                "Return to real date keeps crop age, stock age and price seed");
            Tap("QaTab0"); Tap("QaAuto");
            Expect(Member<float>(home, "hour") == 12, "Automatic noon restored");
            Tap("QaTab1");
            AdminJump(6);
            Expect(market.ResetUtc - market.Now == 30, "Thirty seconds to a real trading boundary");
            Tap("QaExchange");
            yield return 4;
            Expect(home.MarketVisible && !ui.IsMenuOpen, "QA opens the normal market and dismisses pause");
            Tap("MarketBuy");
            int day = market.Day;
            var pending = Key("MarketConfirm");
            Expect(pending != null, "Open purchase before going into the background");
            home.SendMessage("OnApplicationPause", true);
            now = noon.AddSeconds(31);
            home.SendMessage("OnApplicationPause", false);
            pending.onClick.Invoke();
            yield return 4;
            home.ReadClockForTests();
            Expect(market.Day != day && market.Fresh == 18 && home.Balance == 2040 && Key("MarketConfirm") == null,
                "An old confirmation cannot buy anything after midnight in the background");
            string notice = GameObject.Find("MarketHint").GetComponent<TMP_Text>().text;
            Expect(notice.Contains($"Продажа за {market.SellPrice}, покупка за {market.BuyPrice}") &&
                notice.Contains("Нужно новое подтверждение"), "Resumed offer shows both new prices and asks to confirm again");
            Shot("qa-midnight");
            Tap("MarketBuy");
            Expect(Key("MarketConfirm") != null && home.Balance == 2040 && market.Fresh == 18,
                "The new price needs its own confirmation");
            Tap("MarketCancel");
            Tap("MarketClose");
            yield return 3;
            ui.ToggleMenu();
            Tap("QaAdmin"); Tap("QaCamp"); Tap("QaTab1");
            Tap("QaJump4");
            yield return 3;
            Shot("qa-expiry",854,393, CheckAdminBounds);
            Expect(GameObject.Find("QaPreview").GetComponentInChildren<TMP_Text>().text.Contains("18 шт."),
                "QA shows the number about to spoil before advancing");
            Tap("QaApplyClock");
            Expect(market.Fresh == 0 && market.SpoiledPending == 18 && bed.planted.All(s => market.Stage(s) == 3),
                "Exactly this batch expired, uncollected cabbages remain");
            AdminJump(5);
            AdminJump(2);
            AdminJump(8);
            Expect(market.Fresh == 0 && !Key("QaJump4").interactable && !Key("QaJump8").interactable,
                "No resurrection and no fake expiry action");
            Tap("QaTab2"); Tap("QaDash0"); Tap("QaInstinct0");
            Tap("QaToAdmin"); Tap("QaClose");
            Expect(ui.IsMenuOpen && !RuStoreMenu.IsOverlayOpen, "Back to pause");
            ui.StartGame();
            yield return 12;
            Expect(market.DashLevel == 0 && market.InstinctLevel == 0 && Key("LastDash") == null &&
                market.SpoiledPending == 0 && hero.totalCoins == 2040 && !Prefs.HasKey("RuStore.Homestead.v1"),
                "Skill removal hides the button, wallet intact, single spoilage notice");
            Shot("qa-spoiled");
            yield break;
        }

        Tap("Arrange");
        yield return 4;
        Place(CampKind.Bed, plot);
        editor.QaAction("Save");
        yield return 4;
        Warp(plot + Vector2.up * 1.15f);
        yield return 12;
        Talk("Грядка"); Tap("SowAll"); RuStoreMenu.Close();
        yield return 5;
        var planted = home.Layout.pieces.Single(p => p.kind == CampKind.Bed).planted;
        Expect(planted.All(s => s == wall), "Garden planted at real fixture noon");
        ui.ToggleMenu();
        Tap("QaAdmin");
        yield return 3;
        Shot("qa-start", 1280,720, CheckAdminBounds);
        Tap("QaCamp");
        yield return 4;
        Tap("QaLight360");
        Tap("QaEarlier");
        Expect(Member<float>(home, "hour") == 5, "Hour step without growing food");
        Tap("QaLater");
        Tap("QaLight720");
        Tap("QaLight1110");
        Expect(Member<float>(home, "hour") == 18.5f && Member<bool>(home, "evening"), "Dusk and house light");
        Tap("QaLight0");
        yield return 3;
        Expect(Member<float>(home, "hour") == 0 && market.Now == wall && market.Stage(planted[0]) == 1,
            "Night is independent from calendar and crop time");
        Shot("qa-light",854,393,CheckAdminBounds);
        Tap("QaDoor");
        yield return 3;
        Expect(!ui.IsMenuOpen && !RuStoreMenu.IsOverlayOpen && (home.TraderForTests - door).sqrMagnitude < .05f,
            "Call trader to the house and resume");
        Shot("qa-night");
        ui.ToggleMenu(); Tap("QaAdmin"); Tap("QaCamp"); Tap("QaTab1");
        yield return 3;
        Expect(!Key("QaJump4").interactable && !Key("QaApplyClock").interactable, "No batch, no pending advance");
        AdminJump(0);
        Expect(market.Stage(planted[0]) == 2 && market.Now == wall + 28800, "Seedling after eight hours");
        Tap("QaJump3");
        yield return 3;
        Shot("qa-calendar",1280,720,CheckAdminBounds);
        Shot("qa-calendar-small",854,393,CheckAdminBounds);
        Tap("QaApplyClock");
        Expect(market.Now == wall + 86400 && planted.All(s => market.Stage(s) == 3) &&
            !Key("QaJump3").interactable, "Next harvest skips the remaining sixteen hours");
        AdminJump(7);
        AdminJump(8);
        AdminJump(1);
        Tap("QaTab2");
        var grant = Tap("QaFresh18");
        grant.onClick.Invoke();
        Expect(market.Fresh == 18, "Double tap grants a single bundle");
        double t = Time.realtimeSinceStartupAsDouble + .4;
        while (Time.realtimeSinceStartupAsDouble < t) yield return 2;
        Tap("QaSeeds");
        Tap("QaDash1"); Tap("QaDash2"); Tap("QaInstinct2"); Tap("QaInstinct1");
        Expect(market.DashLevel == 2 && market.InstinctLevel == 1 && market.Seeds == 6 && market.Fresh == 18,
            "QA levels cost no money or cabbage");
        yield return 3;
        Shot("qa-stock",1280,720,CheckAdminBounds);
        Shot("qa-stock-small",854,393,CheckAdminBounds);
        Tap("QaTab1"); AdminJump(0); Tap("QaPlay");
        yield return 6;
        Expect(Key("LastDash") == null && home.DashCost(25) == 20 && touch.CanControl && hero.totalCoins == 2040 && !Prefs.HasKey("RuStore.Homestead.v1"),
            "Resume with learned skill and working mobile controls");
        GameProgress.SaveNow();
    }

    static int CabbageQuoteAtStart()
    {
        var m = new CabbageMarket();
        m.Advance(noon.ToUnixTimeSeconds(), TimeZoneInfo.Utc);
        return m.SellPrice;
    }
}
#endif
