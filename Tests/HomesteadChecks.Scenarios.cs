#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using Object = UnityEngine.Object;
using Prefs = RedefineYG.PlayerPrefs;
using KeyButton = UnityEngine.UI.Button;

public static partial class HomesteadChecks
{
    static CampHomestead home => CampHomestead.Current;
    static CabbageMarket market => home.Market;
    static RuStoreMenu.CampEditor editor => home.EditorForTests;
    static DateTimeOffset now;
    static readonly DateTimeOffset noon = new DateTimeOffset(2028, 2, 14, 12, 0, 0, TimeSpan.Zero);
    static readonly Vector2 plot = new Vector2(-6.1f, -3.05f);

    static void SetClock()
    {
        now = Task == "week" || Task == "again" ? noon.AddDays(16) : noon;
        CampHomestead.TestClock = () => now;
        CampHomestead.TestZone = TimeZoneInfo.Utc;
    }

    static void At(DateTimeOffset stamp)
    {
        now = stamp;
        home.ReadClockForTests();
    }

    static void Warp(Vector2 position)
    {
        Vector3 next = new Vector3(position.x, position.y, hero.transform.position.z);
        Vector3 delta = next - hero.transform.position;
        var body = hero.GetComponent<Rigidbody2D>();
        body.position = position;
        body.velocity = Vector2.zero;
        hero.transform.position = next;
        foreach (var v in Object.FindObjectsOfType<Cinemachine.CinemachineVirtualCamera>())
        { v.OnTargetObjectWarped(hero.transform, delta); v.PreviousStateIsValid = false; }
        Physics2D.SyncTransforms();
    }

    static KeyButton Key(string name) => Object.FindObjectsOfType<KeyButton>().FirstOrDefault(b => b.name == name && b.isActiveAndEnabled);

    static KeyButton Tap(string name)
    {
        var b = Key(name);
        Expect(b != null && b.interactable, "Tap " + name);
        b.onClick.Invoke();
        return b;
    }

    static void Place(CampKind kind, Vector2 from, Vector2? to = null)
    {
        editor.QaPick(kind);
        editor.QaDrag(from, to ?? from);
        Expect(editor.QaError == null, kind + " " + from + " " + editor.QaError);
        editor.QaAction("Apply");
    }

    public static void Run() => Begin("acceptance");
    public static void Smoke() => Begin("smoke");

    static partial void Configure(ref IEnumerator steps)
    {
        switch (Task)
        {
            case "acceptance": steps = Cycle(); break;
            case "skills": steps = Learn(); break;
            case "dash": steps = CombatSkill(); break;
            case "movie": steps = Film(); break;
            case "playback": steps = MoviePlayback(); break;
            case "arena": steps = NoTrading(); break;
            case "traversal": steps = FieldTrip(); break;
            case "sorties": steps = Patrols(); break;
            case "portals": steps = Shortcuts(); break;
            case "brush": steps = Brush(); break;
            case "fields": steps = FieldEditor(); break;
            case "ambience": steps = EnvironmentCheck(); break;
            case "week": case "again": steps = Reopen(); break;
#if LAST_SOLDIER_RUSTORE_QA
            case "admin": case "admin-again": steps = CheckAdmin(); break;
#endif
            default: steps = SmokeSteps(); break;
        }
    }

    static IEnumerator SmokeSteps()
    {
        notes.Add(CabbageMarketChecks.Run());
        notes.Add(CampLayoutChecks.Run());
        Expect(home != null && home.AtHome && home.Balance == 2040 && market.Seeds == 3 &&
            market.DashLevel == 0 && market.InstinctLevel == 0 && Key("LastDash") == null, "Old save, skills locked");
        Shot("welcome");
        Expect(GameObject.Find("CampNotice") != null, "Intro actually visible");
        Tap("Arrange");
        yield return 2;
        editor.QaAction("Cancel");
        yield return 4;
        Shot("day");
        At(noon.AddHours(12));
        yield return 4;
        Shot("midnight");
        At(noon.AddDays(1));
        yield return 4;
        string problem = home.GroundForTests.Validate(home.Layout);
        Expect(problem == null, "Starter valid " + problem);
        Tap("Arrange");
        yield return 4;
        var gestures = ScreenGestures(editor);
        while (gestures.MoveNext()) yield return gestures.Current;
        editor.QaPick(CampKind.Bed);
        editor.QaDrag(new Vector2(-5.39f, -.99f), new Vector2(-5.39f, -.99f));
        Expect(editor.QaError != null, "Spawn protected");
        Shot("spawn-invalid");
        editor.QaAction("CancelPreview");
        Place(CampKind.Bed, plot);
        editor.QaAction("Save");
        yield return 5;
        Expect(home.Layout.Count(CampKind.Bed) == 1 && !home.HasDialog && home.Balance == 2040, "First bed saved");
        Warp(plot + Vector2.up * 1.15f);
        yield return 12;
        Expect(home.Interaction == "Грядка", "Approach a bed, actual interaction " + home.Interaction);
        Shot("bed-action");
        home.Interact(home.Interaction);
        yield return 3;
        Shot("bed");
        Tap("SowAll");
        yield return 3;
        Shot("sown");
        RuStoreMenu.Close();
        Warp(home.TraderForTests + Vector2.down);
        yield return 8;
        Expect(home.Interaction == "Биржа", "Approach trader " + home.Interaction);
        home.Interact(home.Interaction);
        yield return 3;
        Shot("exchange", 854, 393);
        Tap("MarketBuyAll");
        int maximum = Mathf.Min(home.Balance / market.BuyPrice, market.BuyRemaining);
        Expect(GameObject.Find("MarketBuyQuantity").GetComponentInChildren<TMP_Text>().text == maximum.ToString(),
            "Maximum purchase fits the wallet");
        Shot("maximum", 854, 393);
        Tap("MarketTabDinner");
        yield return 3;
        Shot("dinner", 854, 393);
        Tap("MarketTabTrade");
        Tap("MarketSeeds");
        ConfirmTwice();
        Tap("MarketClose");
        At(now.AddHours(24));
        Warp(plot + Vector2.up * 1.15f);
        yield return 8;
        Talk("Грядка");
        yield return 2;
        var slot = Key("PlotAction0");
        var position = Area((RectTransform)slot.transform).center;
        Expect(market.Seeds == 1 && FirstButtonAt(position) == slot, "Ripe slot with a spare seed");
        Tap("PlotAction0");
        yield return 1;
        Expect(market.Fresh == 1 && market.Seeds == 1 && FirstButtonAt(position) == null,
            "A second tap on Harvest cannot plant without intent");
        double unguarded = Time.realtimeSinceStartupAsDouble + .50;
        while (Time.realtimeSinceStartupAsDouble < unguarded) yield return 1;
        Expect(FirstButtonAt(position) == slot, "Can intentionally sow again");
        Tap("PlotAction0");
        Expect(market.Seeds == 0 && market.Fresh == 1, "Only a fresh tap spends the seed");
        Tap("BedClose");
    }
}
#endif
