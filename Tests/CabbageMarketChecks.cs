#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID && (UNITY_EDITOR || CABBAGE_MARKET_CHECKS)
using System;
using Deal = CabbageMarket.Action;

// Editor entry point. No scene, profile, PlayerPrefs, system clock or network access.
public static class CabbageMarketChecks
{
    const long Day = 86400;
    static readonly long Start = new DateTimeOffset(2026, 12, 14, 10, 15, 0, TimeSpan.Zero).ToUnixTimeSeconds();

#if UNITY_EDITOR
    static string Save(CabbageMarket m) => UnityEngine.JsonUtility.ToJson(m);
    static CabbageMarket Load(string json) => UnityEngine.JsonUtility.FromJson<CabbageMarket>(json);
#else
    // Standalone checks on the host's .NET runtime. The Editor path uses the game's serializer.
    static readonly System.Text.Json.JsonSerializerOptions Fields =
        new System.Text.Json.JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true };
    static string Save(CabbageMarket m) => System.Text.Json.JsonSerializer.Serialize(m, Fields);
    static CabbageMarket Load(string json) => System.Text.Json.JsonSerializer.Deserialize<CabbageMarket>(json, Fields);
#endif

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("CabbageMarket: " + message);
    }

    static CabbageMarket Open()
    {
        var m = Load("{}");
        Check(m.Advance(Start, TimeZoneInfo.Utc) && m.Seeds == 3 && m.Fresh == 0 && m.BuyRemaining == 12 &&
            m.DashLevel == 0 && m.InstinctLevel == 0 && m.History.Count == 0, "old save defaults");
        return m;
    }

    static CabbageMarket Reload(CabbageMarket m)
    {
        string json = Save(m);
        var loaded = Load(json);
        Check(!loaded.Advance(m.Now, TimeZoneInfo.Utc) && Save(loaded) == json, "restart changed market");
        return loaded;
    }

    static int Trade(CabbageMarket m, Deal deal, int amount, int wallet = 10000)
    {
        long revision = m.Revision;
        string error = m.Apply(deal, amount, wallet, revision, out int delta);
        Check(error == null && m.Revision == revision + 1, deal + " rejected: " + error);
        return delta;
    }

    static void Reject(CabbageMarket m, Deal deal, int amount, int wallet = 10000, long revision = -1)
    {
        string before = Save(m);
        string error = m.Apply(deal, amount, wallet, revision < 0 ? m.Revision : revision, out int delta);
        Check(!string.IsNullOrEmpty(error) && delta == 0 && before == Save(m), deal + " invalid or duplicate transaction");
    }

    static void CropAndTrade()
    {
        var m = Open();
        long a = 0, b = 0, c = 0, extra = 0;
        Check(m.Stage(a) == 0 && m.TryPlant(ref a) && !m.TryPlant(ref a) && m.TryPlant(ref b) &&
            m.TryPlant(ref c) && !m.TryPlant(ref extra) && m.Seeds == 0, "seed / slot accounting");
        Check(m.Stage(a) == 1 && m.Remaining(a) == Day && !m.TryHarvest(ref a), "new seed");
        m.Advance(Start + Day / 2, TimeZoneInfo.Utc);
        Check(m.Stage(a) == 2 && m.Remaining(a) == Day / 2, "growing");
        m.Advance(Start + Day - 1, TimeZoneInfo.Utc);
        Check(m.Remaining(a) == 1 && !m.TryHarvest(ref a), "early harvest");
        m = Reload(m);
        m.Advance(Start + Day, TimeZoneInfo.Utc);
        Check(m.Stage(a) == 3 && m.TryHarvest(ref a) && m.TryHarvest(ref b) && !m.TryHarvest(ref a) &&
            m.Fresh == 2 && m.Batches.Count == 1, "24h harvest");
        long firstExpiry = m.Batches[0].ExpiresUtc;
        Check(firstExpiry == Start + 4 * Day, "shelf life starts on harvest");
        Reject(m, Deal.Sell, 2, int.MaxValue);
        Reject(m, Deal.Sell, 3);
        Reject(m, Deal.Buy, -1);
        Reject(m, Deal.Buy, 0);
        Reject(m, Deal.Buy, 13);
        Reject(m, Deal.Buy, 1, m.BuyPrice - 1);
        Reject(m, Deal.Seeds, int.MaxValue, int.MaxValue);
        Reject(m, (Deal)999, 1);
        Check(Trade(m, Deal.Sell, 1) == m.SellPrice && m.Fresh == 1, "partial sale");
        long offer = m.Revision;
        Check(!m.Advance(m.Now + 123, TimeZoneInfo.Utc) && m.Revision == offer, "valid offer expired on ordinary tick");
        Check(Trade(m, Deal.Buy, 2, 2 * m.BuyPrice) == -2 * m.BuyPrice && m.BuyRemaining == 10, "exact wallet purchase");
        Reject(m, Deal.Buy, 1, revision: offer);
        Reject(m, Deal.Buy, 11);
        Check(m.Batches.Count == 2 && m.Batches[0].ExpiresUtc == firstExpiry, "batch age refreshed");
        long secondExpiry = m.Now + 3 * Day;
        m = Reload(m);
        Check(Trade(m, Deal.Seeds, 5) == -1300 && m.Seeds == 5 && m.BuyRemaining == 10, "seed limit or price");
        offer = m.Revision;
        m.Advance(m.ResetUtc, TimeZoneInfo.Utc);
        Reject(m, Deal.Sell, 2, revision: offer);
        Check(m.BuyRemaining == 12 && m.History.Count == 2 && m.History[1].Bought == 2 &&
            m.History[1].Sold == 1, "daily counters / trade history");
        Check(Trade(m, Deal.Sell, 2) == 2 * m.SellPrice && m.Fresh == 1 && m.Batches.Count == 1 &&
            m.Batches[0].ExpiresUtc == secondExpiry, "oldest stock first");
        m.Advance(secondExpiry - 1, TimeZoneInfo.Utc);
        Check(m.Fresh == 1 && m.SpoiledPending == 0, "spoiled a second too soon");
        offer = m.Revision;
        Check(m.Advance(secondExpiry, TimeZoneInfo.Utc) && m.Fresh == 0 && m.SpoiledPending == 1, "exact expiry");
        Reject(m, Deal.Sell, 1, revision: offer);
        Reject(m, Deal.Sell, 1);
        Reject(m, Deal.Dash, 1);
        m = Reload(m);
        m.Advance(Start, TimeZoneInfo.Utc);
        Check(m.Now == secondExpiry && m.Fresh == 0 && m.TakeSpoiled() == 1, "rollback resurrected expired crop");
        Check(Reload(m).TakeSpoiled() == 0, "summary repeated");
        Trade(m, Deal.Buy, 2);
        m.Advance(m.Now + Day, TimeZoneInfo.Utc);
        Trade(m, Deal.Buy, 3);
        m = Load(Save(m));
        m.Advance(m.Now + 7 * Day, TimeZoneInfo.Utc);
        Check(m.Fresh == 0 && m.TakeSpoiled() == 5 && m.Stage(c) == 3 && m.TryHarvest(ref c) &&
            m.Batches[0].ExpiresUtc == m.Now + 3 * Day, "week away / unpicked head");
        Check(Reload(m).TakeSpoiled() == 0, "offline summary repeated");
    }

    static void Training()
    {
        var m = Open();
        long[] soil = new long[CabbageMarket.Slots];
        for (int i = 0; i < soil.Length; i++) Check(m.TryPlant(ref soil[i]), "first planting");
        m.Advance(Start + Day, TimeZoneInfo.Utc);
        for (int i = 0; i < soil.Length; i++) Check(m.TryHarvest(ref soil[i]), "first harvest");
        Reject(m, Deal.Dash, 2);
        long offer = m.Revision;
        Check(Trade(m, Deal.Dash, 1, 0) == 0 && m.DashLevel == 1 && m.Fresh == 0, "first dinner");
        m = Reload(m);
        Reject(m, Deal.Dash, 1, revision: offer);
        Reject(m, Deal.Dash, 1);
        Reject(m, Deal.Dash, 2);
        Trade(m, Deal.Buy, 2);
        m.Advance(m.Now + Day, TimeZoneInfo.Utc);
        Trade(m, Deal.Buy, 9);
        Reject(m, Deal.Instinct, 1);
        Trade(m, Deal.Buy, 3);
        int price = m.SellPrice;
        Check(Trade(m, Deal.Instinct, 1) == 0 && m.Fresh == 2 && m.InstinctLevel == 1 &&
            m.Batches[0].ExpiresUtc == m.Now + 3 * Day && m.SellPrice == price, "training stock order / price");
        Reject(m, Deal.Sell, 3);
        Trade(m, Deal.Sell, m.Fresh);
        foreach (Deal skill in new[] { Deal.Dash, Deal.Instinct })
        {
            for (int i = 0; i < 2; i++)
            {
                m.Advance(m.Now + Day, TimeZoneInfo.Utc);
                Trade(m, Deal.Buy, skill == Deal.Dash ? 3 : 12);
                if (i == 0) Reject(m, skill, 2);
            }
            offer = m.Revision;
            Check(Trade(m, skill, 2) == 0 && m.Fresh == 0, "second dinner");
            m = Reload(m);
            Reject(m, skill, 2, revision: offer);
            Reject(m, skill, 2);
            Reject(m, skill, 3);
        }
        Check(m.DashLevel == 2 && m.InstinctLevel == 2 && m.TakeSpoiled() == 0, "permanent levels");
    }

    static void Calendar()
    {
        var east = TimeZoneInfo.CreateCustomTimeZone("CabbageEast", TimeSpan.FromMinutes(345), "East", "East");
        var west = TimeZoneInfo.CreateCustomTimeZone("CabbageWest", TimeSpan.FromHours(-11), "West", "West");
        long midnight = new DateTimeOffset(2028, 2, 29, 0, 0, 0, east.BaseUtcOffset).ToUnixTimeSeconds();
        var m = new CabbageMarket { DailyLimit = 2 };
        m.Advance(midnight - 60, east);
        Trade(m, Deal.Buy, 2);
        long revision = m.Revision;
        m = Load(Save(m));
        Check(!m.Advance(midnight - 1, west) && m.Day == 20280228 && m.ResetUtc == midnight &&
            m.ZoneId == east.Id && m.BuyRemaining == 0, "zone switch");
        Check(m.Advance(midnight, west) && m.Day == 20280229 && m.BuyRemaining == 2, "leap day");
        Reject(m, Deal.Buy, 2, revision: revision);
        Trade(m, Deal.Buy, 2);
        m.Advance(midnight - 3600, east);
        Check(m.Day == 20280229 && m.BuyRemaining == 0 && m.Now == midnight, "clock rollback");
        m = Load(Save(m));
        var alias = TimeZoneInfo.CreateCustomTimeZone(east.Id, west.BaseUtcOffset, "West", "West");
        m.Advance(midnight + Day, alias);
        Check(m.Day == 20280301 && m.ResetUtc == midnight + 2 * Day, "reused timezone ID changed calendar");
        revision = m.Revision;
        Trade(m, Deal.Buy, 1);
        m = Load(Save(m));
        m.Advance(m.Now, east);
        Reject(m, Deal.Buy, 1, revision: revision);
        Check(m.BuyRemaining == 1 && m.Fresh == 5, "double purchase after restart");

        var atTwo = new DateTime(1, 1, 1, 2, 0, 0);
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(atTwo, 3, 29),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(atTwo, 10, 25));
        var dst = TimeZoneInfo.CreateCustomTimeZone("CabbageDST", TimeSpan.Zero, "DST", "winter", "summer", new[] { rule });
        m = new CabbageMarket();
        m.Advance(new DateTimeOffset(2026, 3, 29, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(), dst);
        long planted = 0;
        Check(m.ResetUtc - m.Now == 23 * 3600 && m.TryPlant(ref planted), "short day");
        m.Advance(m.ResetUtc, dst);
        Check(m.Remaining(planted) == 3600 && !m.TryHarvest(ref planted), "midnight changed growth");
        m.Advance(new DateTimeOffset(2026, 10, 24, 23, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(), dst);
        Check(m.ResetUtc - m.Now == 25 * 3600 && m.TryHarvest(ref planted), "long day");
    }

    static void Hints()
    {
        var m = Open();
        m.DailyLimit = 3;
        m.Today.Bought = 2;
        m.Today.BuyPrice -= 200;
        m.Today.SellPrice -= 200;
        var legacy = Load(Save(m));
        Check(legacy.Advance(m.Now, TimeZoneInfo.Utc) && legacy.BuyRemaining == 10 &&
            legacy.BuyPrice == m.BuyPrice + 200 && Reload(legacy).BuyRemaining == 10, "pre-33 quote and quota migrate once");
        m = legacy;
        var ambient = new System.Collections.Generic.HashSet<string>();
        bool fall = false, rise = false;
        for (int i = 0; i < 28; i++)
        {
            m.Advance(Start + i * Day, TimeZoneInfo.Utc);
            int bid = m.SellPrice, ask = m.BuyPrice;
            m.InstinctLevel = 0;
            string basic = m.Hint;
            int signal = m.Signal;
            m.Signal = signal < 0 ? 1 : -1;
            Check(m.Hint == basic, "basic quote reveals tomorrow");
            m.Signal = signal;
            m.InstinctLevel = 1;
            string warning = m.Hint;
            m.InstinctLevel = 2;
            Check(m.Hint == Reload(m).Hint && m.BuyPrice == ask && m.SellPrice == bid, "hint drift");
            Check(!Array.Exists(m.Hint.ToCharArray(), char.IsDigit), "numeric prediction");
            if (m.Signal < 0)
            {
                Check(warning != basic && warning == m.Hint && !ambient.Contains(warning), "missing warning");
                fall = true;
            }
            else
            {
                ambient.Add(warning);
                Check(!warning.Contains("завтра") && (m.Hint != warning) == (m.Signal > 0), "second level rise signal");
                if (m.Signal > 0) rise = true;
            }
        }
        Check(rise && fall && ambient.Count > 1, "missing market scenarios");
    }

    static string Simulate()
    {
        const int days = 26 * 7;
        var m = Open();
        var offline = Load(Save(m));
        m.InstinctLevel = 2;
        long[] soil = new long[3];
        int wallet = 10000, crop = 0, trading = 0, wins = 0, losses = 0, weakRises = 0;
        int low = 350, high = 250, losingHarvests = 0;
        for (int i = 1; i <= days; i++)
        {
            int bid = m.SellPrice, ask = m.BuyPrice, signal = m.Signal;
            Check(ask == bid + 25 && bid >= 250 && bid <= 350, "price bounds or same-day arbitrage");
            int purchase = Trade(m, Deal.Buy, 1, wallet);
            wallet += purchase;
            if (i > 1) wallet += Trade(m, Deal.Seeds, 3, wallet);
            for (int j = 0; j < soil.Length; j++) Check(m.TryPlant(ref soil[j]), "planting simulation");
            m.Advance(Start + i * Day, TimeZoneInfo.Utc);
            int sale = Trade(m, Deal.Sell, 1, wallet);
            int result = sale + purchase;
            wallet += sale;
            trading += result;
            if (result > 0) wins++;
            if (result < 0) losses++;
            Check(sale != bid && (signal == 0 || signal == Math.Sign(sale - bid)), "daily price or hint");
            if (signal > 0 && result < 0) weakRises++;
            low = Math.Min(low, sale);
            high = Math.Max(high, sale);
            for (int j = 0; j < soil.Length; j++) Check(m.TryHarvest(ref soil[j]), "harvest simulation");
            int harvest = Trade(m, Deal.Sell, 3, wallet);
            wallet += harvest;
            crop += harvest - 3 * CabbageMarket.SeedPrice;
            if (harvest < 3 * CabbageMarket.SeedPrice) losingHarvests++;
            Check(m.Fresh == 0 && m.History.Count == Math.Min(i, 7), "weekly history cap");
        }
        Check(wallet == 10000 + trading + crop + 3 * CabbageMarket.SeedPrice, "wallet accounting");
        Check(wins > 0 && losses > 0 && trading < 0 && weakRises > 0 && losingHarvests > 0, "risk simulation");
        Check(crop > 0 && crop < 150 * days, "one bed average vs arena rewards");
        offline.Advance(m.Now, TimeZoneInfo.Utc);
        Check(offline.History.Count == 7 && offline.SellPrice == m.SellPrice && offline.Signal == m.Signal,
            "offline current quote");
        for (int i = 0; i < 7; i++)
        {
            var a = m.History[i];
            var b = offline.History[i];
            Check(a.Day == b.Day && a.SellPrice == b.SellPrice && a.BuyPrice == b.BuyPrice &&
                a.Bought == 1 && a.Sold == 4 && b.Bought == 0 && b.Sold == 0, "offline history");
        }
        m = Reload(m);
        return FormattableString.Invariant($"days={days} price={low}..{high} bedNet={crop} mean={crop / (double)days:F2} lossHarvests={losingHarvests} resaleNet={trading} wins={wins} losses={losses} even={days - wins - losses} riseAtLoss={weakRises}");
    }

    public static string Run()
    {
        CropAndTrade();
        Training();
        Calendar();
        Hints();
        return "CabbageMarket OK " + Simulate();
    }
}
#endif
