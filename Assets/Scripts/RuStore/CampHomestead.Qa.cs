#if LAST_SOLDIER_RUSTORE && LAST_SOLDIER_RUSTORE_QA && UNITY_ANDROID
using System;
using UnityEngine;

// The disposable QA clock only drives the homestead. Do not change device
// settings, timeScale, the arena timers or the date of the winter event.
public sealed partial class CampHomestead
{
    internal bool QaAvailable => ready && GameProgress.IsReady && !GameProgress.IsArenaDemo &&
        !HasDialog && hero != null && !hero.IsAwaitingRevive && hero.hp > 0;
    internal int QaLight => data.qaLight - 1;
    internal bool QaShifted => data.qaOffset != 0;
    internal DateTimeOffset QaLocal(long stamp) =>
        TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(stamp), zone);

    internal void QaSetLight(int minutes)
    {
        if (!QaAvailable || minutes < -1 || minutes >= 1440) return;
        data.qaLight = minutes + 1;
        ReadClock(true);
        Save();
    }

    internal void QaCallTrader()
    {
        if (QaAvailable && AtHome) ReturnToDoor();
    }

    internal long QaReadyAt(out int planted, out int ripe)
    {
        planted = ripe = 0;
        long last = 0;
        foreach (var p in Layout.pieces)
        {
            if (p.kind != CampKind.Bed) continue;
            foreach (long stamp in p.planted)
            {
                if (stamp == 0) continue;
                planted++;
                if (Market.Remaining(stamp) == 0) ripe++;
                else last = Math.Max(last, stamp + CabbageMarket.GrowSeconds);
            }
        }
        return last;
    }

    // Positive stamps are absolute UTC targets from a preview. Zero means
    // return to the wall clock without undoing any actions or restoring spoiled lots.
    internal bool QaSetClock(long target)
    {
        if (!QaAvailable) return false;
        var wall = QaWallClock().ToUnixTimeSeconds();
        long now = wall + data.qaOffset;
        if (target == 0)
        {
            if (!QaShifted) return false;
            Market.Advance(now, zone);
            foreach (var p in Layout.pieces)
                if (p.kind == CampKind.Bed)
                    for (int i = 0; i < p.planted.Length; i++)
                        if (p.planted[i] > 0) p.planted[i] += wall - Market.Now;
            Market.QaReturnToClock(wall);
            data.qaOffset = 0;
        }
        else
        {
            if (target <= Math.Max(now, Market.Now) || target - now > 7 * CabbageMarket.GrowSeconds)
                return false;
            data.qaOffset = target - wall;
        }
        ReadClock(true);
        Save();
        return true;
    }

    internal bool QaGive(int amount, bool seeds)
    {
        if (!QaAvailable || (amount != 3 && amount != 6 && amount != 18)) return false;
        ReadClock(false);
        if (!Market.QaSupply(amount, seeds)) return false;
        Save();
        return true;
    }

    internal void QaSkill(bool dash, int level)
    {
        if (!QaAvailable || level < 0 || level > 2) return;
        if (dash)
        {
            remaining = data.dashWait = 0;
            seconds = -1;
            Market.DashLevel = level;
            if (skillButton != null) skillButton.gameObject.SetActive(false);
        }
        else Market.InstinctLevel = level;
        Market.Revision++;
        Save();
    }
}
#endif
