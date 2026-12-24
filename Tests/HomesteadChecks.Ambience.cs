#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class HomesteadChecks
{
    public static void Ambience() => Begin("ambience");

    static void CheckSound(AudioSource source)
    {
        var clip = source.clip;
        var samples = new float[clip.samples];
        Expect(source.loop && source.enabled && clip.channels == 1 && clip.GetData(samples, 0),
            clip.name + " loop " + clip.frequency + "Hz " + clip.length + "s");
        float peak = samples.Max(x => Mathf.Abs(x));
        double rms = Math.Sqrt(samples.Average(x => (double)x * x));
        float[] buffer = new float[1024];
        source.GetOutputData(buffer, 0);
        notes.Add("Source active " + source.isPlaying + " virtual " + source.isVirtual + " volume " + source.volume +
            " sample " + source.timeSamples + " output " + buffer.Max(x => Mathf.Abs(x)) +
            " listener " + AudioListener.volume + " paused " + AudioListener.pause +
            " listeners " + Object.FindObjectsOfType<AudioListener>().Length + " fps " + Application.targetFrameRate);
        Expect(rms > .005 && peak < .95 && Math.Abs(samples.First() - samples.Last()) < .01,
            clip.name + " RMS " + rms + " peak " + peak + ", no clipping or step at loop");
        using (var f = new BinaryWriter(File.Create(Path.Combine(Root, clip.name + ".wav"))))
        {
            int size = samples.Length * 2;
            f.Write("RIFF".ToCharArray()); f.Write(size + 36);
            f.Write("WAVEfmt ".ToCharArray()); f.Write(16);
            f.Write((short)1); f.Write((short)1);
            f.Write(clip.frequency); f.Write(clip.frequency * 2); f.Write((short)2); f.Write((short)16);
            f.Write("data".ToCharArray()); f.Write(size);
            foreach (float sample in samples) f.Write((short)Math.Round(sample * 32767));
        }
    }

    static IEnumerator EnvironmentCheck()
    {
        Time.captureFramerate = 30;
        var world = GameObject.Find("Homestead");
        var birds = Member<AudioSource>(home, "birds");
        var bugs = Member<AudioSource>(home, "crickets");
        ui.SetSFXVolume(.56f);
        yield return 9;
        CheckSound(birds);
        Expect(Mathf.Abs(birds.volume - .28f) < .001f && bugs.volume == 0 && !AudioListener.pause,
            "Day mix follows effects slider");
        Warp(new Vector2(-5, 9));
        yield return 4;
        Expect(Key("Arrange") != null && home.AtHome, "Editor extends into the northern pasture");
        Tap("Arrange");
        yield return 2;
        Expect(editor != null && editor.QaPlan.Count(CampKind.Fence) > 0, "Original pasture is editable from inside");
        editor.QaAction("Cancel");
        yield return 3;
        hero.TeleportPlayerHome();
        yield return 8;
        Tap("Arrange");
        yield return 3;
        Place(CampKind.Lamp, warm);
        Place(CampKind.Lamp, second);
        Place(CampKind.Lamp, third);
        Choose(second);
        editor.QaAction("Light");
        editor.QaAction("Apply");
        Choose(third);
        editor.QaAction("Light");
        editor.QaAction("Light");
        editor.QaAction("Apply");
        Place(CampKind.Bed, plot);
        editor.QaAction("Save");
        yield return 15;
        int Lamps() => world.GetComponentsInChildren<SpriteRenderer>()
            .Count(s => s.name == "Warm light" && s.transform.parent.name == "Camp item" && s.enabled);
        Expect(Lamps() == 1 && world.GetComponentsInChildren<Light>().Length == 0,
            "One constant light at noon, no extra real-time lights");
        foreach (var a in Object.FindObjectsOfType<Animals>())
            if (a.TryGetComponent(out SpriteRenderer sprite))
                Expect(!sprite.forceRenderingOff, "Unhidden " + a.name);
        var day = market.Day;
        var originalZone = market.ZoneId;
        CampHomestead.TestZone = TimeZoneInfo.CreateCustomTimeZone("Away", TimeSpan.FromHours(11), "Away", "Away");
        At(now);
        yield return 8;
        CheckSound(bugs);
        Expect(Lamps() == 2 && market.Day == day && market.ZoneId == originalZone && birds.volume == 0 &&
            Mathf.Abs(bugs.volume - .56f * .47f) < .001f, "Zone moves sunset and audio, not price, deadline or light settings");
        Shot("lamp-modes");
        ui.SetSFXVolume(0);
        yield return 3;
        Expect(birds.volume == 0 && bugs.volume == 0, "Both soundscapes mute with effects");
        ui.SetSFXVolume(.5f);
        CampHomestead.TestZone = TimeZoneInfo.Utc;
        At(now);
        WinterFestival.ToggleWeather();
        float timeout = Time.unscaledTime + 2;
        while (Member<bool>(home, "snow") && Time.unscaledTime < timeout) yield return 3;
        yield return 9;
        Expect(!WinterFestival.Winter && !Member<bool>(home, "snow") && Lamps() == 1 &&
            Member<SpriteRenderer>(home, "cabin").sprite == CampArt.House(false, false),
            "Roof and path edges follow existing summer weather and day auto lamps");
        Shot("summer");
        At(noon.AddHours(12));
        float end = Time.time + 10;
        while (Vector2.Distance(home.TraderForTests, door) > .02f && Time.time < end) yield return 5;
        yield return 6;
        Expect(Vector2.Distance(home.TraderForTests, door) < .02f, "Summer night arrival");
        Shot("summer-night");
        Expect(Lamps() == 2 && home.Layout.pieces.Single(p => p.pos == third).light == 2,
            "Manual off survives a change of weather and night");
        Warp(door + Vector2.down);
        yield return 8;
        hero.AddCoin(5000);
        Talk("Биржа");
        BuyDaily();
        long expires = market.Batches.Single().ExpiresUtc;
        At(DateTimeOffset.FromUnixTimeSeconds(expires - 1));
        Tap("MarketTabDinner");
        Tap("MarketDash");
        var stale = Key("MarketConfirm");
        Expect(stale != null && market.Fresh == 12, "Valid dinner at 71:59:59");
        int money = home.Balance;
        At(now.AddSeconds(1));
        stale.onClick.Invoke();
        yield return 3;
        Expect(market.Fresh == 0 && market.DashLevel == 0 && home.Balance == money &&
            Key("MarketConfirm") == null, "Spoiled while confirming, old offer rejected");
        Shot("expired-dinner", 854, 393);
        Tap("MarketClose");
        GameLocalization.SetSelection("en");
        yield return 6;
        Talk("Market");
        Tap("MarketTabDinner");
        yield return 6;
        Shot("dinner-en", 854, 393);
        Tap("MarketClose");
        yield return 4;
        Tap("Arrange");
        yield return 3;
        editor.QaPick(CampKind.Fence);
        editor.QaDrag(new Vector2(-13.5f,-1.5f), new Vector2(-10.5f,-1.5f));
        yield return 3;
        Shot("editor-en", 854, 393);
        editor.QaAction("Cancel");
        Time.captureFramerate = 0;
    }
}
#endif
