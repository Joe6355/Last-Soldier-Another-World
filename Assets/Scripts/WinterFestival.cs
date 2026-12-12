using System;
using UnityEngine;
using Prefs = RedefineYG.PlayerPrefs;

// Permanent rewards. Only the default landscape is seasonal.
public static class WinterFestival
{
    const string Prefix = "Winter2027.";
    public enum Item { Frost, Scout, Lanterns }
    public const int Days = 14;
    public static int Today => (int)(DateTime.UtcNow.Ticks / TimeSpan.TicksPerDay);
    static int Read(string key) => Mathf.Max(0, Prefs.GetInt(Prefix + key, 0));
    static void Write(string key, int value) => Prefs.SetInt(Prefix + key, value);
    public static int Balance => Read("Snow");
    public static int Earned => Read("Earned");
    public static int Chests => Read("Chests");
    public static int Visits => Mathf.Min(Days, Read("Visits"));
    public static int Skin => Read("Skin");
    public static int Decorations => Read("Tree") & 15;
    public static int Toys => CountBits(Decorations);
    public static bool Medal => (Decorations & 8) != 0;
    public static bool Ready => GameProgress.IsReady && !GameProgress.IsArenaDemo;
    public static bool Winter => Ready && (WaveSpawner.IsWinter(WaveSpawner.CurrentSortie)
        || Prefs.GetInt(Prefix + "Weather", DateTime.Now.Month == 12 || DateTime.Now.Month == 1 ? 1 : 0) == 1);
    public static int Price(Item i) => i == Item.Frost ? 45 : i == Item.Scout ? 60 : 25;
    public static bool Own(Item i) => (Read("Items") & (1 << (int)i)) != 0;
    public static bool CanWear(int id) => id == 0 || (id == 1 && Own(Item.Scout)) || (id == 2 && Decorations == 15);
    public static int Daily(int day) => day == Days ? 60 : day % 7 == 0 ? 30 : 10;
    public static bool CanClaim => Ready && Visits < Days && Today > Read("LastDay");
    public static int Bit(WaveSpawner.Sortie stage) => WaveSpawner.IsWinter(stage) ? 1 << (stage - WaveSpawner.Sortie.Gifts) : 0;
    public static int Reward(WaveSpawner.Sortie stage) => stage == WaveSpawner.Sortie.Siege ? 45 : 20;
    static int CountBits(int value)
    {
        int n = 0;
        for (; value != 0; value &= value - 1) n++;
        return n;
    }
    static void Credit(int n)
    {
        Write("Snow", Math.Min(9999999, Balance + n));
        Write("Earned", Math.Min(9999999, Earned + n));
    }
    public static void Finish(WaveSpawner.Sortie stage)
    {
        if (!Ready || !WaveSpawner.IsWinter(stage)) return;
        Write("Tree", Decorations | Bit(stage));
        Credit(Reward(stage));
        GameProgress.RequestSave();
    }
    public static void OpenChest()
    {
        if (!Ready) return;
        Write("Chests", Mathf.Min(999999, Chests + 1));
        Credit(5);
        GameProgress.RequestSave();
    }
    public static bool Claim()
    {
        if (!CanClaim) return false;
        int n = Visits + 1;
        Write("LastDay", Today);
        Write("Visits", n);
        Credit(Daily(n));
        GameProgress.SaveNow();
        return true;
    }
    public static bool Buy(Item item)
    {
        if (!Ready || (uint)item > 2 || Own(item) || Balance < Price(item)) return false;
        Write("Snow", Balance - Price(item));
        Write("Items", Read("Items") | (1 << (int)item));
        GameProgress.SaveNow();
        return true;
    }
    public static void Wear(int id)
    {
        if (!Ready || !CanWear(id)) return;
        Write("Skin", id);
        GameProgress.SaveNow();
    }
    public static void ToggleWeather()
    {
        if (!Ready || WaveSpawner.IsWinter(WaveSpawner.CurrentSortie)) return;
        Write("Weather", Winter ? 0 : 1);
        GameProgress.SaveNow();
    }
}
