#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections.Generic;

// One part of the saved base. The owner commits it and the existing Coins value together.
[Serializable]
public sealed class CabbageMarket
{
    const int PriceShift = 200;
    public const int Slots = 3, SeedPrice = 60 + PriceShift;
    public const long GrowSeconds = 24 * 60 * 60, LifeSeconds = 3 * GrowSeconds;
    const int Spread = 25, DefaultDailyLimit = 12;

    public enum Action { Sell, Buy, Seeds, Dash, Instinct }

    [Serializable]
    public sealed class Batch
    {
        public int Count;
        public long ExpiresUtc;
    }

    [Serializable]
    public struct Quote
    {
        public int Day, SellPrice, BuyPrice, Bought, Sold;
    }

    public long Now, Revision, ResetUtc;
    public string ZoneId;
    public int ZoneBaseMinutes, ZoneOffsetMinutes, ScenarioSeed, Signal;
    public int Seeds = Slots, DailyLimit = DefaultDailyLimit, DashLevel, InstinctLevel, SpoiledPending;
    public Quote Today;
    public List<Quote> History = new List<Quote>();
    public List<Batch> Batches = new List<Batch>();
    [NonSerialized] TimeZoneInfo marketZone;

    public int Day => Today.Day;
    public int SellPrice => Today.SellPrice;
    public int BuyPrice => Today.BuyPrice;
    public int BuyRemaining => Math.Max(0, DailyLimit - Today.Bought);
    public int Fresh
    {
        get
        {
            int count = 0;
            foreach (Batch batch in Batches) count += batch.Count;
            return count;
        }
    }

    public string Hint => TradeTalk(false);

    public string TradeTalk(bool english)
    {
        if (InstinctLevel == 0) return (Day % 3) switch
        {
            0 => english ? "I keep the crispest ones under the counter." : "Самые хрустящие я под прилавком держу.",
            1 => english ? "A hare was here before you. Paid in clover." : "Заходил тут заяц. Расплатился клевером.",
            _ => english ? "The cook still owes me a bowl of soup." : "Кашевар мне ещё с прошлой зимы тарелку щей должен."
        };
        // The same story all day, including after a reload. Never disclose a quote or a trade instruction.
        bool alternate = (Day & 1) == 0;
        if (Signal < 0)
            return english ? (alternate ? "Three more carts crossed the bridge at dawn." : "My cellar's full. I'll need another key.")
                : (alternate ? "На рассвете по мосту ещё три телеги прошли." : "В погребе тесно. Придётся соседский открывать.");
        if (InstinctLevel >= 2 && Signal > 0)
            return english ? (alternate ? "The quartermaster took measurements for a bigger pot." : "The miller came by twice with an empty basket.")
                : (alternate ? "Кашевар заказал котёл побольше." : "Мельник уже дважды с пустой корзиной приходил.");
        return english ? (alternate ? "I spent the morning fixing my scales." : "The baker still owes me a loaf.")
            : (alternate ? "Всё утро с весами провозился." : "Пекарь мне до сих пор каравай должен.");
    }

    // Call on entering/resuming the base, while its UI is open, and before confirming.
    // Ordinary ticks advance Now without invalidating a pending confirmation or forcing a disk write.
    public bool Advance(long utc, TimeZoneInfo zone)
    {
        Now = Math.Max(1L, Math.Max(Now, utc));
        if (marketZone == null)
        {
            if (Batches == null) Batches = new List<Batch>();
            if (History == null) History = new List<Quote>();
            Batches.Sort((a, b) => a.ExpiresUtc.CompareTo(b.ExpiresUtc));
            marketZone = ResolveZone(zone ?? TimeZoneInfo.Utc);
        }

        bool changed = false;
        // Update an open pre-33 market once, retaining today's purchases and the actual history.
        if (DailyLimit == 3) { DailyLimit = DefaultDailyLimit; changed = true; }
        if (Day == 0 || Now >= ResetUtc)
        {
            DateTimeOffset local = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(Now), marketZone);
            ZoneOffsetMinutes = (int)local.Offset.TotalMinutes;
            ResetUtc = NextMidnight(local.Date);
            if (DateKey(local.Date) > Day)
            {
                OpenDay(local.Date);
                changed = true;
            }
        }

        if (Day != 0 && Today.BuyPrice <= 175 && Today.BuyPrice > 0)
        {
            Today.BuyPrice += PriceShift;
            Today.SellPrice += PriceShift;
            changed = true;
        }
        while (Batches.Count > 0 && Batches[0].ExpiresUtc <= Now)
        {
            SpoiledPending += Batches[0].Count;
            Batches.RemoveAt(0);
            changed = true;
        }
        if (changed) Revision++;
        return changed;
    }

    TimeZoneInfo ResolveZone(TimeZoneInfo local)
    {
        if (string.IsNullOrEmpty(ZoneId))
        {
            ZoneId = local.Id;
            ZoneBaseMinutes = (int)local.BaseUtcOffset.TotalMinutes;
            return local;
        }
        // Some platforms reuse a generic local ID across zone changes.
        if (ZoneId == local.Id && ZoneBaseMinutes == local.BaseUtcOffset.TotalMinutes) return local;
        if (ZoneId != local.Id)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(ZoneId); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        // If rules aren't available, retain the last observed offset, including daylight saving.
        return TimeZoneInfo.CreateCustomTimeZone(ZoneId, TimeSpan.FromMinutes(ZoneOffsetMinutes), ZoneId, ZoneId);
    }

    long NextMidnight(DateTime date)
    {
        DateTime next = date.AddDays(1);
        // Some regions move their clocks at midnight. Use the first valid occurrence.
        while (marketZone.IsInvalidTime(next)) next = next.AddMinutes(1);
        TimeSpan offset = marketZone.GetUtcOffset(next);
        if (marketZone.IsAmbiguousTime(next))
            foreach (TimeSpan possible in marketZone.GetAmbiguousTimeOffsets(next))
                if (possible > offset) offset = possible;
        return new DateTimeOffset(next, offset).ToUnixTimeSeconds();
    }

    static int DateKey(DateTime date) => date.Year * 10000 + date.Month * 100 + date.Day;

    void OpenDay(DateTime date)
    {
        if (Day == 0)
        {
            // JsonUtility can create a blank nested object when loading a pre-market save.
            Seeds = Slots;
            if (DailyLimit <= 0) DailyLimit = DefaultDailyLimit;
            ScenarioSeed = unchecked((int)Now);
        }
        else
        {
            DateTime previous = new DateTime(Day / 10000, Day / 100 % 100, Day % 100);
            int gap = (date - previous).Days;
            if (gap > 7) History.Clear();
            else History.Add(Today);
            for (int i = Math.Min(7, gap - 1); i > 0; i--) History.Add(QuoteFor(date.AddDays(-i)));
            if (History.Count > 7) History.RemoveRange(0, History.Count - 7);
        }
        Today = QuoteFor(date);
        int change = QuoteFor(date.AddDays(1)).SellPrice - SellPrice;
        // A modest rise can still be less than the spread. The hint is not a profit signal.
        Signal = change <= -12 ? -1 : change >= 12 ? 1 : 0;
    }

    // Monday through Sunday. A week has a shared shape and price adjustment.
    static readonly int[][] Patterns =
    {
        new[] { 129, 113, 96, 82, 69, 61, 55 },
        new[] { 69, 61, 73, 76, 93, 139, 104 },
        new[] { 92, 115, 95, 108, 68, 121, 86 }
    };

    Quote QuoteFor(DateTime date)
    {
        int day = (int)(date.Ticks / TimeSpan.TicksPerDay);
        uint week = Sample(unchecked((uint)(ScenarioSeed + day / 7)));
        int centre = Patterns[week % 3][day % 7] + (int)(week / 3 % 41) - 20;
        int price = centre + (int)(Sample(week ^ (uint)day) % 25) - 12;
        price = Math.Max(50, Math.Min(150, price));
        // Alternating rounding avoids identical quotes on successive days, even at the bounds.
        if ((price & 1) != (day & 1)) price += price == 150 ? -1 : 1;
        // Move both quotes and the seed cost together to keep farm margins and resale risk.
        price += PriceShift;
        return new Quote { Day = DateKey(date), SellPrice = price, BuyPrice = price + Spread };
    }

    // Stable across editor/player versions. Never consume the arena's random sequence.
    static uint Sample(uint value)
    {
        unchecked
        {
            value = (value ^ (value >> 16)) * 0x45d9f3bu;
            value = (value ^ (value >> 16)) * 0x45d9f3bu;
            return value ^ (value >> 16);
        }
    }

    public int TakeSpoiled()
    {
        int count = SpoiledPending;
        SpoiledPending = 0;
        return count;
    }

    public long Remaining(long plantedUtc) => plantedUtc <= 0 ? 0 :
        Math.Max(0L, GrowSeconds - Math.Max(0L, Now - plantedUtc));

    public int Stage(long plantedUtc)
    {
        if (plantedUtc <= 0) return 0;
        long left = Remaining(plantedUtc);
        return left == 0 ? 3 : left > GrowSeconds * 2 / 3 ? 1 : 2;
    }

    public bool TryPlant(ref long plantedUtc)
    {
        if (Day == 0 || plantedUtc != 0 || Seeds <= 0) return false;
        plantedUtc = Now;
        Seeds--;
        Revision++;
        return true;
    }

    public bool TryHarvest(ref long plantedUtc)
    {
        if (Stage(plantedUtc) != 3 || Fresh == int.MaxValue) return false;
        AddFresh(1);
        plantedUtc = 0;
        Revision++;
        return true;
    }

    void AddFresh(int count)
    {
        long expires = Now + LifeSeconds;
        // Now never decreases, so appending keeps the earliest expiry first.
        if (Batches.Count == 0 || Batches[Batches.Count - 1].ExpiresUtc != expires)
            Batches.Add(new Batch { ExpiresUtc = expires });
        Batches[Batches.Count - 1].Count += count;
    }

    void Consume(int count)
    {
        while (count > 0)
        {
            Batch batch = Batches[0];
            int used = Math.Min(count, batch.Count);
            count -= used;
            batch.Count -= used;
            if (batch.Count == 0) Batches.RemoveAt(0);
        }
    }

    public static int SkillCost(Action skill, int level)
    {
        if (level != 1 && level != 2) return 0;
        return skill == Action.Instinct ? 12 * level : skill == Action.Dash ? 3 * level : 0;
    }

#if LAST_SOLDIER_RUSTORE_QA
    internal bool QaSupply(int amount, bool seeds)
    {
        if (amount <= 0 || amount > int.MaxValue - (seeds ? Seeds : Fresh)) return false;
        if (seeds) Seeds += amount;
        else AddFresh(amount);
        Revision++;
        return true;
    }

    // Only the QA camp can be rebased. Preserve relative ages and the price seed.
    // Advance has already discarded expired batches, which stay discarded.
    internal void QaReturnToClock(long utc)
    {
        foreach (var batch in Batches) batch.ExpiresUtc += utc - Now;
        Now = utc;
        var local = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(utc), marketZone);
        ZoneOffsetMinutes = (int)local.Offset.TotalMinutes;
        ResetUtc = NextMidnight(local.Date);
        OpenDay(local.Date);
        History.Clear();
        Revision++;
    }
#endif

    // amount is the requested target level for training. Capture revision when showing the offer.
    // Return null on success; no error path changes the wallet, stock, skill or revision.
    public string Apply(Action action, int amount, int balance, long revision, out int delta)
    {
        delta = 0;
        if (Day == 0 || revision != Revision) return "Цена или запасы изменились. Подтверди ещё раз.";
        if (amount <= 0 || balance < 0) return "Проверь количество и баланс.";
        switch (action)
        {
            case Action.Sell:
                if (amount > Fresh) return "Не хватает свежей капусты.";
                long income = (long)SellPrice * amount;
                if (income + balance > int.MaxValue) return "Кошелёк полон.";
                Consume(amount);
                Today.Sold += amount;
                delta = (int)income;
                break;
            case Action.Buy:
            case Action.Seeds:
                bool seeds = action == Action.Seeds;
                if (!seeds && amount > BuyRemaining) return "Столько капусты сегодня не осталось.";
                long cost = (long)(seeds ? SeedPrice : BuyPrice) * amount;
                if (cost > balance) return "Не хватает монет.";
                if (amount > int.MaxValue - (seeds ? Seeds : Fresh)) return "Нет места в запасах.";
                if (seeds) Seeds += amount;
                else
                {
                    AddFresh(amount);
                    Today.Bought += amount;
                }
                delta = -(int)cost;
                break;
            case Action.Dash:
            case Action.Instinct:
                int level = action == Action.Dash ? DashLevel : InstinctLevel;
                int required = SkillCost(action, amount);
                if (amount != level + 1 || required == 0) return "Можно выбрать только следующий уровень.";
                if (Fresh < required) return "Не хватает свежей капусты для ужина.";
                Consume(required);
                if (action == Action.Dash) DashLevel = amount;
                else InstinctLevel = amount;
                break;
            default: return "Неизвестная сделка.";
        }
        Revision++;
        return null;
    }
}
#endif
