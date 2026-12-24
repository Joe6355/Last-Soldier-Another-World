#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections.Generic;
using UnityEngine;
using Prefs = RedefineYG.PlayerPrefs;

// Lives exactly as long as the existing player. Nothing here is added to a shared
// prefab, Resources folder, scene or save schema used by the other builds.
[DisallowMultipleComponent]
public sealed partial class CampHomestead : MonoBehaviour
{
    [Serializable]
    sealed class Record
    {
        public CampLayout layout;
        public CabbageMarket market;
        public bool shownSeeds;
#if LAST_SOLDIER_RUSTORE_QA
        public long qaOffset;
        public int qaLight; // Zero follows the running clock. Other values are minutes + 1.
#endif
    }

#if LAST_SOLDIER_RUSTORE_QA
    const string Key = "RuStore.Homestead.QA.v1";
#else
    const string Key = "RuStore.Homestead.v1";
#endif
    public static CampHomestead Current { get; private set; }
    public static string L(string ru, string en) => GameLocalization.Language == "en" ? en : ru;
    public CabbageMarket Market => data?.market;
    public int Balance => hero.totalCoins;
    public bool MarketVisible { get; set; }
    public bool HasDialog => MarketVisible || bedDialog != null || editor != null;
    public bool AtHome { get; private set; }
    public CampLayout Layout => data?.layout;

    Record data;
    PlayerController hero;
    MobileControls touch;
    Camera view;
    GameObject world;
    float nextSecond;
    long lastSaved;
    bool broken, ready;
    TimeZoneInfo zone;
    float hour;

#if UNITY_EDITOR
    // Not compiled into a player. Gameplay, production UI and Android saves never select a clock.
    public static Func<DateTimeOffset> TestClock;
    public static TimeZoneInfo TestZone;
    public void ReadClockForTests() => ReadClock(true);
    public void SaveForTests() => Save();
    public RuStoreMenu.CampEditor EditorForTests => editor;
    public CampGround GroundForTests => ground;
    public Vector2 TraderForTests => trader.transform.position;
    public static bool BlockRouteForTests;
#endif

#if LAST_SOLDIER_RUSTORE_QA
    DateTimeOffset Utc() => QaWallClock().AddSeconds(data?.qaOffset ?? 0);
    static DateTimeOffset QaWallClock()
#else
    static DateTimeOffset Utc()
#endif
    {
#if UNITY_EDITOR
        if (TestClock != null) return TestClock();
#endif
        return DateTimeOffset.UtcNow;
    }

    internal static TimeZoneInfo LocalZone()
    {
#if UNITY_EDITOR
        if (TestZone != null) return TestZone;
#endif
        return TimeZoneInfo.Local;
    }

    void Awake()
    {
        Current = this;
        hero = GetComponent<PlayerController>();
    }

    void Load()
    {
        touch = FindObjectOfType<MobileControls>();
        view = Camera.main;
        if (touch == null || view == null) return;
        zone = LocalZone();
        string raw = Prefs.GetString(Key, "");
#if LAST_SOLDIER_RUSTORE_QA
        // Start with a copy. Simulated dates must never move the ordinary camp's
        // high-water mark forward, even on an in-place change back to release.
        if (string.IsNullOrEmpty(raw)) raw = Prefs.GetString("RuStore.Homestead.v1", "");
#endif
        if (string.IsNullOrEmpty(raw))
            data = new Record { layout = Starter(), market = new CabbageMarket() };
        else
        {
            try { data = JsonUtility.FromJson<Record>(raw); }
            catch (ArgumentException) { data = null; }
            // Preserve the original record on a malformed load. Never silently replace a harvest.
            if (data?.market == null || data.layout?.pieces == null ||
                data.layout.owned == null || data.layout.owned.Length < (int)CampKind.Chicken + 1 ||
                data.layout.owned.Length > CampLayout.Kinds)
            {
                Debug.LogWarning("Cannot read the saved homestead. Leaving the original record intact.");
                broken = true;
                return;
            }
            if (data.layout.owned.Length < CampLayout.Kinds)
                Array.Resize(ref data.layout.owned, CampLayout.Kinds);
            data.layout.picked ??= new List<int>();
        }
        ready = true;
        BindDash();
        BuildHud();
        ReadClock(true);
    }

    void Update()
    {
        if (broken || !GameProgress.IsReady || GameProgress.IsArenaDemo) return;
        if (!ready) Load();
        if (!ready) return;
        bool home = OnIsland(transform.position);
        if (home != AtHome)
        {
            if (home) EnterCamp();
            else LeaveCamp();
        }
        if (Time.unscaledTime >= nextSecond) ReadClock(false);
        if (AtHome)
        {
            editor?.Tick();
            if (Time.timeScale > 0f && !YG.YG2.isPauseGame)
            {
                WalkTrader();
                WalkBirds();
            }
            UpdateAtmosphere();
            UpdateHud();
        }
    }

    void ReadClock(bool resumed)
    {
        if (!ready) return;
        nextSecond = Time.unscaledTime + 1;
        if (resumed) zone = LocalZone();
        DateTimeOffset now = Utc();
        hour = (float)TimeZoneInfo.ConvertTime(now, zone).TimeOfDay.TotalHours;
#if LAST_SOLDIER_RUSTORE_QA
        if (data.qaLight > 0) hour = (data.qaLight - 1) / 60f;
#endif
        bool changed = Market.Advance(now.ToUnixTimeSeconds(), zone);
        if (changed || resumed && Market.Now > lastSaved) Save();
        if (!AtHome) return;
        if (MarketVisible) RuStoreMenu.RefreshMarket(this, changed);
        bedDialog?.Refresh();
        if (editor == null) RefreshCrops();
        CheckSun(resumed);
    }

    void Save(int coins = 0)
    {
        if (!ready || !GameProgress.IsReady || GameProgress.IsArenaDemo) return;
        // Both entries enter the same GameProgress snapshot in one main-thread callback.
        // Do not also credit coins on load, or use a second balance in the base.
        Prefs.SetString(Key, JsonUtility.ToJson(data));
        if (coins != 0) hero.AddCoin(coins);
        GameProgress.RequestSave();
        GameProgress.SaveNow();
        lastSaved = Market.Now;
    }

    public string Deal(CabbageMarket.Action action, int amount, long revision)
    {
        if (!ready || !AtHome || !MarketVisible || !GameProgress.IsReady || GameProgress.IsArenaDemo)
            return L("Биржа закрыта.", "The market is closed.");
        bool changed = Market.Advance(Utc().ToUnixTimeSeconds(), zone);
        string reason = Market.Apply(action, amount, Balance, revision, out int delta);
        if (reason == null || changed) Save(delta);
        return reason;
    }

    bool CommitLayout(CampLayout next, int cost)
    {
        if (editor == null || !AtHome || !GameProgress.IsReady || GameProgress.IsArenaDemo ||
            cost < 0 || cost > Balance || ground.Validate(next, Layout, L) != null) return false;
        int expected = 0;
        for (int i = 0; i < Layout.owned.Length; i++)
        {
            var kind = (CampKind)i;
            if (kind == CampKind.Flowers) continue; // Only lifted native plants count, checked in Validate.
            int added = Mathf.Max(0, next.Count(kind) - Layout.owned[i]);
            if (next.owned[i] != Layout.owned[i] + added) return false;
            expected += added * CampLayout.Price(kind);
        }
        if (cost != expected) return false;
        // The chest enclosure has no exit when the shortcut is packed away.
        // Never leave the player sealed inside it after saving.
        Vector2 centre = bodyCollider.bounds.center;
        if (Layout.Count(CampKind.Portal) == 2 && ground.Route(next, Spawn, centre) == null &&
            (next.Count(CampKind.Portal) != 2 || !next.pieces.Exists(p => p.kind == CampKind.Portal &&
                ground.Route(next, centre, p.pos) != null)))
            hero.TeleportPlayerHome();
        data.layout = next.Copy();
        Save(-cost);
        return true;
    }

    internal void Tend(CampPiece bed, int slot, bool plant)
    {
        if (bedDialog == null || !AtHome || Layout.Find(bed.id) != bed ||
            !GameProgress.IsReady || GameProgress.IsArenaDemo) return;
        bool change = Market.Advance(Utc().ToUnixTimeSeconds(), zone);
        for (int i = 0; i < bed.planted.Length; i++)
            if (slot == -1 || i == slot)
                change |= plant ? Market.TryPlant(ref bed.planted[i]) : Market.TryHarvest(ref bed.planted[i]);
        if (change) Save();
        RefreshCrops();
        bedDialog.Refresh();
    }

    void OnApplicationPause(bool pause)
    {
        if (!ready || !GameProgress.IsReady || GameProgress.IsArenaDemo) return;
        if (pause) Save();
        else
        {
            TimeZoneInfo.ClearCachedData();
            ReadClock(true);
        }
    }

    void OnApplicationQuit() => Save();

    void OnDestroy()
    {
        if (Current != this) return;
        if (HasDialog) RuStoreMenu.Close();
        Current = null;
        if (world != null)
        {
            RestoreLight();
            Destroy(world);
        }
        if (sea != null) Destroy(sea.gameObject);
        DisposeAmbience();
        if (hud != null) Destroy(hud.gameObject);
    }
}
#endif
