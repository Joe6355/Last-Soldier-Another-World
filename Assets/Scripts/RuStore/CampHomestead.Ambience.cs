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
    WinterWorld winterWorld;
    Transform decoratedFir;
    SpriteRenderer shopkeeper, reflectedLight;
    MaterialPropertyBlock shopDay, shopWarm;
    readonly List<(SpriteRenderer halo, SpriteRenderer core, Color hue, float phase)> bulbs =
        new List<(SpriteRenderer, SpriteRenderer, Color, float)>(24);
    SpriteRenderer star;
    float nextFlicker;

    void PrepareLight()
    {
        winterWorld = FindObjectOfType<WinterWorld>();
        var shop = GameObject.Find("Shoper");
        if (shop != null && shop.TryGetComponent(out shopkeeper))
        {
            shopDay = new MaterialPropertyBlock();
            shopWarm = new MaterialPropertyBlock();
            shopkeeper.GetPropertyBlock(shopDay);
            shopkeeper.GetPropertyBlock(shopWarm);
            reflectedLight = SpriteAt("Warm reflection", CampArt.Glow, shopkeeper.bounds.center + Vector3.down * .14f, shop.transform.position.z - .09f);
            reflectedLight.transform.localScale = Vector3.one * 1.48f;
            reflectedLight.sortingOrder = shopkeeper.sortingOrder + 1;
        }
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
        // Keep the lights alive while decorating, even with gameplay paused.
        if (Time.unscaledTime >= nextFlicker)
        {
            nextFlicker = Time.unscaledTime + .065f;
            AnimateLights(Time.unscaledTime);
        }
    }

    // Pixel centres on the native sheets from WinterSprites.cjs. Only attach
    // halos to the decorations the player actually owns, after WinterWorld
    // has rebuilt the tree. Never modify the preview in the seasonal shop.
    void PrepareLights()
    {
        foreach (var b in bulbs) if (b.halo != null) Destroy(b.halo.gameObject);
        bulbs.Clear();
        if (star != null) Destroy(star.gameObject);
        decoratedFir = winterWorld.CampFir;
        void Lamp(Transform host, float x, float y, int index, bool topper = false)
        {
            var sprite = host.GetComponent<SpriteRenderer>();
            var b = sprite.sprite.bounds;
            var centre = new Vector2(b.min.x + (x + .5f) / sprite.sprite.pixelsPerUnit,
                b.max.y - (y + .5f) / sprite.sprite.pixelsPerUnit);
            var halo = Glow(host, centre, (topper ? 1.29f : .45f) / Mathf.Abs(host.lossyScale.x));
            halo.sortingLayerID = sprite.sortingLayerID;
            halo.sortingOrder = sprite.sortingOrder + 1;
            if (topper) { star = halo; return; }
            var core = SpriteAt("Bulb", CampArt.Bulb, Vector2.zero, -.01f, halo.transform);
            core.transform.localScale = Vector3.one * .23f;
            core.sortingLayerID = halo.sortingLayerID;
            core.sortingOrder = halo.sortingOrder + 1;
            Color hue = index % 3 == 0 ? new Color32(255, 88, 52, 255) :
                index % 3 == 1 ? new Color32(255, 210, 78, 255) : new Color32(75, 235, 248, 255);
            bulbs.Add((halo, core, hue, index * 2.4f));
        }

        int n = 0;
        var tent = winterWorld.CampTrim.Find("Garland");
        if (tent != null)
            for (int i = -21; i <= 21; i += 6)
            {
                float t = Mathf.Abs(i) / 24f;
                Lamp(tent, 24 + i, 3.5f + Mathf.Round(19 * t + 3 * Mathf.Sin(Mathf.PI * t)), n++);
            }
        var strand = decoratedFir.Find("Lights");
        if (strand != null)
            for (int row = 1; row <= 3; row++)
            for (int i = -row; i <= row; i++)
            {
                float t = i / (float)row;
                Lamp(strand, 22 + i * 5, (row == 1 ? 15 : row == 2 ? 25 : 36) + Mathf.Round(3 * (1 - t * t)) + .5f, n++);
            }
        var tip = decoratedFir.Find("Toy3");
        if (tip != null) Lamp(tip, 22, 5, 0, true);
    }

    void AnimateLights(float time)
    {
        for (int i = 0; i < activeProps; i++)
        {
            Prop prop = props[i];
            if (prop.piece.kind == CampKind.Firepit && Lit(prop.piece))
                prop.art.sprite = CampArt.Flame(prop.piece.turn, time + i * .17f);
        }
        if (!snow || winterWorld == null || winterWorld.CampFir == null) return;
        if (decoratedFir != winterWorld.CampFir) PrepareLights();
        float strength = Mathf.Lerp(.24f, 1, darkness);
        foreach (var bulb in bulbs)
        {
            if (bulb.halo == null) continue;
            float pulse = Mathf.SmoothStep(0, 1, .5f + .62f * Mathf.Cos(time * 3.8f + bulb.phase));
            Color light = bulb.hue;
            light.a = strength * (.08f + .87f * pulse);
            bulb.halo.color = light;
            light = Color.Lerp(bulb.hue, Color.white, .4f * pulse);
            light.a = strength * (.16f + .84f * pulse);
            bulb.core.color = light;
        }
        if (star != null) star.color = new Color(1f, .8f, .26f, strength * (.76f + .18f * Mathf.Sin(2.6f * time)));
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
        if (shopkeeper != null)
        {
            // Lift the coat on every animation frame, keeping the shared material intact.
            shopkeeper.color = Color.Lerp(sunlight, Color.white, darkness);
            shopWarm.SetVector("_Color", new Vector4(1 + 1.2f * darkness, 1 + .85f * darkness, 1 + .45f * darkness, 1));
            shopkeeper.SetPropertyBlock(evening ? shopWarm : shopDay);
            reflectedLight.enabled = evening;
            reflectedLight.color = new Color(1f, .74f, .36f, .11f + .11f * darkness);
        }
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
        if (editor == null)
            for (int i = 0; i < activeSeams; i++) seams[i].color = sunlight;
        for (int i = 0; i < activeProps; i++) Shade(props[i]);
        RefreshCrops();
        MixSounds();
    }

    bool Lit(CampPiece p) => CampLayout.LightSource(p.kind) && (p.light == 1 || p.light == 0 && evening);

    void Shade(Prop prop)
    {
        bool lit = Lit(prop.piece);
        if (CampLayout.LightSource(prop.piece.kind))
            prop.art.sprite = lit && prop.piece.kind == CampKind.Firepit
                ? CampArt.Flame(prop.piece.turn, Time.unscaledTime)
                : CampArt.Item(prop.piece.kind, prop.piece.turn, lit);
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
        if (shopkeeper != null) shopkeeper.SetPropertyBlock(shopDay);
        foreach (var b in bulbs)
            if (b.halo != null) { b.halo.color = Color.clear; b.core.color = Color.clear; }
        if (star != null) star.color = Color.clear;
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
