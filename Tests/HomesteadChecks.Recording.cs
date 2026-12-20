#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

// Record only the cameras and HUD of the isolated Play Mode fixture. No desktop,
// phone input, production save, or capture/time controls in the built player.
public static partial class HomesteadChecks
{
    const int Fps = 24;
    const int Rate = 48000;
    public static void Movie() => Begin("movie");

    // Batch-mode AudioRenderer can return silence even with active sources.
    // Export just the two actual ambience loops at the in-scene gains. This
    // is not a recording of system sound, the full mixer or the Android device.
    sealed class AmbienceTrack
    {
        readonly AudioSource source;
        readonly float[] pcm;
        readonly double increment;
        double position;

        public AmbienceTrack(string field)
        {
            source = Member<AudioSource>(home, field);
            var clip = source.clip;
            pcm = new float[clip.samples];
            if (clip.channels != 1 || !clip.GetData(pcm, 0)) throw new IOException(clip.name);
            increment = clip.frequency / (double)Rate;
        }

        public void Add(NativeArray<float> stereo)
        {
            if (!source.isActiveAndEnabled || !source.isPlaying || source.mute || AudioListener.pause) return;
            float gain = source.volume * AudioListener.volume;
            for (int k = 0; k < stereo.Length; k += 2)
            {
                int a = (int)position;
                float sample = gain * Mathf.Lerp(pcm[a], pcm[(a + 1) % pcm.Length], (float)(position - a));
                stereo[k] += sample;
                stereo[k + 1] += sample;
                position += increment;
                if (position >= pcm.Length) position -= pcm.Length;
            }
        }
    }

    static IEnumerator Film()
    {
        Time.captureFramerate = Fps;
        var birds = new AmbienceTrack("birds");
        var insects = new AmbienceTrack("crickets");
        Warp(new Vector2(13.58f, .69f));
        yield return 15;
        Expect(WaveSpawner.ActiveArena != null && !home.AtHome, "Start recording on arena");
        var picture = new VideoTrackAttributes
        {
            width = 1280, height = 720, frameRate = new MediaRational(Fps),
            bitRateMode = VideoBitrateMode.High, includeAlpha = false
        };
        string file = Path.Combine(Root, "camp-cycle.mp4");
        var stereo = new AudioTrackAttributes
        {
            sampleRate = new MediaRational(Rate), channelCount = 2, language = "rus"
        };
        int n = 0, samples = 0;
        float peak = 0;
        try
        {
            using (var encoder = new MediaEncoder(file, picture, stereo))
            {
                Action<Texture2D> send = texture =>
                {
                    if (!encoder.AddFrame(texture)) throw new IOException("Encoder rejected frame " + n);
                };
                var steps = Tour();
                while (steps.MoveNext())
                {
                    for (int i = 0; i < (int)steps.Current; i++)
                    {
                        yield return 1;
                        LocalizationChecks.CaptureView(null, 1280, 720, null, send);
                        n++;
                        using (var buffer = new NativeArray<float>(2 * Rate / Fps, Allocator.Temp))
                        {
                            birds.Add(buffer);
                            insects.Add(buffer);
                            if (!encoder.AddSamples(buffer)) throw new IOException("Audio encoding failed at frame " + n);
                            for (int k = 0; k < buffer.Length; k++) peak = Mathf.Max(peak, Mathf.Abs(buffer[k]));
                            samples += Rate / Fps;
                        }
                        if (n % 96 == 0) notes.Add(n + " frames, audio " + samples + " peak " + peak);
                    }
                }
            }
        }
        finally
        {
            Time.captureFramerate = 0;
        }
        Expect(n >= 24 * Fps && new FileInfo(file).Length > 250000, n + " frames at " + Fps + " fps");
        Expect(peak > .001f && peak < 1 && samples == n * Rate / Fps,
            "In-scene ambience stems " + Rate + " Hz " + samples + " samples, peak " + peak);
    }

    static IEnumerator WalkTo(Func<Vector2> target, float within)
    {
        var pad = Member<TouchControl>(touch, "movement");
        pad.OnPointerDown(Pointer(pad, 7, Vector2.zero));
        for (int i = 0; i < Fps * 5; i++)
        {
            Vector2 delta = target() - (Vector2)hero.transform.position;
            if (delta.magnitude <= within) break;
            pad.OnDrag(Pointer(pad, 7, delta.normalized * 90));
            yield return 1;
        }
        pad.OnPointerUp(Pointer(pad, 7, Vector2.zero));
        yield return 12;
        Expect(Vector2.Distance(target(), hero.transform.position) < within + .22f,
            "Walked to " + hero.transform.position + " near " + target());
    }

    static IEnumerator PreviewItem(CampKind kind, Vector2 point, Vector2? finish = null, int hold = 15)
    {
        editor.QaPick(kind);
        if (finish.HasValue)
        {
            for (int i = 1; i <= 10; i++)
            {
                editor.QaDrag(point, Vector2.Lerp(point, finish.Value, i * .1f));
                yield return 1;
            }
        }
        else Choose(point);
        Expect(editor.QaError == null, "Preview " + kind + " at " + point + " " + editor.QaError);
        yield return hold;
        editor.QaAction("Apply");
        yield return 6;
    }

    static IEnumerator Tour()
    {
        yield return 36;
        hero.TeleportPlayerHome();
        yield return 46;
        Tap("Arrange");
        yield return 18;
        editor.QaAction("ZoomIn");
        yield return 9;
        var bed = PreviewItem(CampKind.Bed, plot, hold: 26);
        while (bed.MoveNext()) yield return bed.Current;
        editor.QaAction("Save");
        yield return 12;
        var walk = WalkTo(() => plot, 1.19f);
        while (walk.MoveNext()) yield return walk.Current;
        Talk("Грядка");
        yield return 27;
        Tap("SowAll");
        yield return 30;
        Tap("BedClose");
        yield return 16;
        // Show one complete grow interval under the very same production rules.
        for (int frame = 1; frame <= 96; frame++)
        {
            At(noon.AddSeconds(frame * 900));
            yield return 1;
        }
        yield return 24;
        Talk("Грядка");
        yield return 24;
        Tap("HarvestAll");
        yield return 22;
        Tap("BedClose");
        yield return 10;
        walk = WalkTo(() => home.TraderForTests, 1.09f);
        while (walk.MoveNext()) yield return walk.Current;
        Talk("Биржа");
        yield return 34;
        int cash = home.Balance, value = market.SellPrice;
        Tap("MarketSellAll");
        yield return 20;
        Tap("MarketSell");
        yield return 41;
        Tap("MarketConfirm");
        yield return 32;
        Expect(home.Balance == cash + 3 * value && market.Fresh == 0, "Three harvested heads sold at " + value);
        Tap("MarketClose");
        yield return 12;
        walk = WalkTo(() => new Vector2(-6.65f, -1.1f), .19f);
        while (walk.MoveNext()) yield return walk.Current;
        Tap("Arrange");
        yield return 18;
        editor.QaAction("ZoomIn");
        yield return 15;
        foreach (var build in new[]
        {
            PreviewItem(CampKind.Lamp, warm, hold: 30),
            PreviewItem(CampKind.Path, new Vector2(-8.5f, -3), new Vector2(-9.5f, -3), 19),
            PreviewItem(CampKind.Fence, new Vector2(-13.5f, -1.5f), new Vector2(-10.5f, -1.5f)),
            PreviewItem(CampKind.Fence, new Vector2(-10.5f, -1.5f), new Vector2(-10.5f, -3.5f), 7),
            PreviewItem(CampKind.Fence, new Vector2(-10.5f, -3.5f), new Vector2(-13.5f, -3.5f), 7),
            PreviewItem(CampKind.Fence, new Vector2(-13.5f, -3.5f), new Vector2(-13.5f, -1.5f), 7),
            PreviewItem(CampKind.Gate, gate, hold: 20),
            PreviewItem(CampKind.Path, gate),
            PreviewItem(CampKind.Apple, sapling, hold: 21),
            PreviewItem(CampKind.Chicken, bird, hold: 21),
            PreviewItem(CampKind.Lamp, second),
            PreviewItem(CampKind.Lamp, third)
        }) while (build.MoveNext()) yield return build.Current;
        yield return 16;
        int due = editor.QaCost, balance = home.Balance;
        editor.QaAction("Save");
        yield return 25;
        Expect(home.Balance == balance - due && due >= 450 && home.Layout.Count(CampKind.Lamp) == 3,
            "Paid " + due + " for the new yard");
        for (int frame = 1; frame <= 66; frame++)
        {
            At(noon.AddDays(1).AddHours(4 + frame / 9d));
            yield return 1;
        }
        yield return 88;
        Shot("movie-end");
    }
}
#endif
