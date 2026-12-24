#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class CampHomestead
{
    static readonly Color Night = new Color32(87, 118, 174, 255);
    static readonly Color Dusk = new Color32(255, 196, 154, 255);
    static readonly Color Gold = new Color32(255, 191, 86, 255);
    Color[] daylight;
    readonly List<(SpriteRenderer art, Color normal)> scenery = new List<(SpriteRenderer, Color)>();
    Color groundTint, sunlight;
    float darkness, targetDark, sunset, targetDusk, volume = -1;
    bool evening, snow;
    AudioSource birds, crickets;

    void PrepareLight()
    {
        daylight = new Color[maps.Count];
        for (int i = 0; i < maps.Count; i++) daylight[i] = maps[i].color;
        birds = Soundscape(false);
        crickets = Soundscape(true);
    }

    void RememberScenery()
    {
        scenery.Clear();
        foreach (var art in FindObjectsOfType<SpriteRenderer>(true))
        {
            if (!OnIsland(art.transform.position) || art.transform.IsChildOf(world.transform)) continue;
            switch (art.name)
            {
                case "Camping": case "Kolodec": case "Gorshok": case "Fir":
                case "Present": case "Babka": case "Shoper":
                case "Sheep": case "Cow": case "chicken":
                    scenery.Add((art, art.color));
                    break;
                default:
                    if (art.GetComponentInParent<Animals>() != null) scenery.Add((art, art.color));
                    break;
            }
        }
    }

    void CheckSun(bool immediate)
    {
        // Golden hour leads into blue night. Device time drives the scene,
        // independently from the market's monotonic calendar.
        float fromNoon = Mathf.Abs(hour - 12);
        targetDark = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(5.3f, 8.65f, fromNoon));
        targetDusk = Mathf.SmoothStep(0, 1, Mathf.Clamp01(1 - Mathf.Abs(fromNoon - 6) * .52f));
        bool lit = fromNoon >= 6.3f;
        bool changed = lit != evening || snow != WinterFestival.Winter;
        evening = lit;
        snow = WinterFestival.Winter;
        if (immediate) { darkness = targetDark; sunset = targetDusk; }
        if (immediate || changed) TintWorld();
    }

    void UpdateAtmosphere()
    {
        if (targetDark != darkness || targetDusk != sunset)
        {
            darkness = Mathf.MoveTowards(darkness, targetDark, Time.unscaledDeltaTime * .65f);
            sunset = Mathf.MoveTowards(sunset, targetDusk, Time.unscaledDeltaTime * .65f);
            TintWorld();
        }
        else if (volume != Ui.sfxVolume) MixSounds();
    }

    void TintWorld()
    {
        groundTint = Color.Lerp(Color.Lerp(Color.white, Dusk, sunset * .74f), Night, darkness);
        sunlight = Color.Lerp(groundTint, Color.white, .38f);
        for (int i = 0; i < maps.Count; i++)
            if (maps[i] != null) maps[i].color = daylight[i] * groundTint;
        TintSea();
        foreach (var prop in scenery)
            if (prop.art != null) prop.art.color = prop.normal * sunlight;
        for (int i = 0; i < edges.Count; i++)
        {
            edges[i].sprite = CampArt.Verge(edgeKinds[i], snow);
            edges[i].color = groundTint;
        }
        cabin.sprite = CampArt.House(evening, snow);
        cabin.color = sunlight;
        trader.color = Color.Lerp(sunlight, Color.white, .67f);
        houseLight.color = Gold * new Color(1, 1, 1, evening ? .55f : 0);
        doorLight.color = Gold * new Color(1, 1, 1, .16f + .54f * darkness);
        if (tentEntry != null)
        {
            tentEntry.enabled = tentLight.enabled = evening;
            tentLight.color = Gold * new Color(1, 1, 1, .34f + .47f * darkness);
        }
        for (int i = 0; i < activeProps; i++) Shade(props[i]);
        RefreshCrops();
        MixSounds();
    }

    bool Lit(CampPiece p) => p.kind == CampKind.Lamp && (p.light == 1 || p.light == 0 && evening);

    void Shade(Prop prop)
    {
        bool lit = Lit(prop.piece);
        if (prop.piece.kind == CampKind.Lamp)
            prop.art.sprite = CampArt.Item(CampKind.Lamp, prop.piece.turn, lit);
        if (prop.glow != null)
        {
            prop.glow.enabled = lit;
            if (lit) prop.glow.color = Gold * new Color(1, 1, 1, prop.ghost ? .23f : .19f + .51f * darkness);
        }
        Color tint = lit ? Color.white : sunlight;
        if (prop.piece.kind == CampKind.Flowers)
        {
            prop.art.sharedMaterial = decorMap.GetComponent<UnityEngine.Tilemaps.TilemapRenderer>().sharedMaterial;
            tint = groundTint;
        }
        prop.art.color = !prop.ghost ? tint : prop.valid ?
            new Color(.72f, 1, .77f, .69f) : new Color(1, .32f, .28f, .74f);
    }

    void RestoreLight()
    {
        if (daylight == null) return;
        for (int i = 0; i < maps.Count; i++)
            if (maps[i] != null) maps[i].color = daylight[i];
        foreach (var prop in scenery)
            if (prop.art != null) prop.art.color = prop.normal;
    }

    // Two quiet mono loops synthesised once from a seeded breeze and short
    // enveloped calls. No AudioListener override, downloads, or per-frame DSP.
    AudioSource Soundscape(bool night)
    {
        const int rate = 16000;
        int length = (night ? 11 : 13) * rate;
        var pcm = new float[length];
        var random = new System.Random(night ? 380 : 860);
        float wind = 0, breeze = 0;
        for (int i = 0; i < length; i++)
        {
            if ((i & 255) == 0)
                breeze = .0085f + .0025f * Mathf.Sin(i * .00011f) + .0017f * Mathf.Sin(i * .000053f);
            wind = wind * .983f + ((float)random.NextDouble() - .5f) * breeze;
            pcm[i] = wind * Mathf.Clamp01(Mathf.Min(i, length - i) / 1800f);
        }
        void Note(float start, float duration, float first, float last, float strength)
        {
            int n = (int)(duration * rate), index = (int)(start * rate);
            float phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float pitch = Mathf.Lerp(first, last, t) * (1 + (night ? .004f : .028f) * Mathf.Sin(15 * t));
                phase += pitch * (Mathf.PI * 2 / rate);
                float envelope = Mathf.Sin(t * Mathf.PI);
                pcm[index + i] += (Mathf.Sin(phase) + .09f * Mathf.Sin(phase * 2)) * strength * envelope * envelope;
            }
        }
        if (night)
        {
            for (int group = 0; group < 6; group++)
            {
                float start = .39f + group * 1.79f + (float)random.NextDouble() * .65f;
                float tone = 3020 + random.Next(360);
                int chirps = random.Next(3, 6);
                for (int j = 0; j < chirps; j++)
                    Note(start + j * .091f, .056f, tone, tone + 170,
                        (.078f - Mathf.Abs(j - 1) * .009f) * (group % 2 == 0 ? 1 : .64f));
            }
        }
        else
        {
            for (int j = 0; j < 3; j++)
            {
                float start = j == 0 ? 1.07f : j == 1 ? 4.44f : 9.88f;
                Note(start, .111f, 1660 + 140 * j, 2640, j == 1 ? .085f : .15f);
                Note(start + .137f, .13f, 2400, 1550 + 170 * j, .105f);
                if (j != 1) Note(start + .35f, .087f, 1500, 2250, .078f);
            }
        }
        var source = world.AddComponent<AudioSource>();
        source.clip = AudioClip.Create(night ? "Crickets" : "Sparrows", length, 1, rate, false);
        source.clip.SetData(pcm, 0);
        source.loop = source.playOnAwake = true;
        source.volume = 0;
        source.Play();
        return source;
    }

    void MixSounds()
    {
        volume = Ui.sfxVolume;
        birds.volume = (1 - darkness) * volume * .5f;
        crickets.volume = darkness * volume * .47f;
    }

    void DisposeAmbience()
    {
        if (birds != null) Destroy(birds.clip);
        if (crickets != null) Destroy(crickets.clip);
    }
}
#endif
