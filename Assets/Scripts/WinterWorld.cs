using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;

// One instance on the player, with decoration only. No extra physics or scene cameras.
public sealed class WinterWorld : MonoBehaviour
{
    static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
    public static Sprite Art(string name)
    {
        if (!art.TryGetValue(name, out var sprite) || sprite == null)
            art[name] = sprite = Resources.Load<Sprite>("Sorties/" + name);
        return sprite;
    }

    public static SpriteRenderer Attach(Transform host, string key, float width, float x, float y)
    {
        var obj = new GameObject(key, typeof(SpriteRenderer));
        var s = obj.GetComponent<SpriteRenderer>();
        s.sprite = Art(key);
        obj.transform.SetParent(host, false);
        var source = host.GetComponentInChildren<SpriteRenderer>();
        s.sortingLayerID = source != null ? source.sortingLayerID : 0;
        s.sortingOrder = source != null ? source.sortingOrder + 2 : 5;
        var scale = host.lossyScale;
        float ratio = width / Mathf.Max(.01f, s.sprite.bounds.size.x);
        obj.transform.localScale = new Vector3(ratio / Mathf.Max(.001f, Mathf.Abs(scale.x)), ratio / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1);
        obj.transform.localPosition = new Vector3(x / scale.x, y / scale.y, 0);
        return s;
    }

    public static void TrimTree(Transform fir)
    {
        var tree = fir.GetComponent<SpriteRenderer>();
        void Layer(string name)
        {
            var layer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            layer.transform.SetParent(fir, false);
            layer.sprite = Art(name);
            layer.sortingLayerID = tree.sortingLayerID;
            layer.sortingOrder = tree.sortingOrder + (name == "Lights" ? 1 : 2);
        }
        if (WinterFestival.Own(WinterFestival.Item.Lanterns)) Layer("Lights");
        for (int i = 0; i < 4; i++) if ((WinterFestival.Decorations & 1 << i) != 0) Layer("Toy" + i);
    }

    readonly List<TilemapRenderer> tiles = new List<TilemapRenderer>();
    readonly List<Material> defaults = new List<Material>();
    Material snow;
    Transform camp, tree;
    SpriteRenderer hero, hat;
    Animals[] animals;
    Camera view;
    Transform[] flakes;
    bool winter;
    int decoration = -1, skin = -1;
    float refresh;

    void Start()
    {
        hero = GetComponent<SpriteRenderer>();
        animals = FindObjectsOfType<Animals>();
        view = Camera.main;
        foreach (var tile in FindObjectsOfType<TilemapRenderer>(true))
        {
            if (tile.name.StartsWith("Crimson")) continue;
            tiles.Add(tile);
            defaults.Add(tile.sharedMaterial);
        }
        var shader = Resources.Load<Shader>("WinterGround");
        if (shader != null) snow = new Material(shader);
        camp = new GameObject("WinterCamp").transform;
        var trader = GameObject.Find("Shoper");
        if (trader != null) camp.position = trader.transform.position;
        else camp.position = new Vector3(-.9f, -.4f, -1);
        // The tent drawing is slightly left of the shop interaction point.
        var lights = Attach(camp, "Garland", 1.86f, -.14f, 1.61f);
        lights.sortingOrder = 6;
        camp.gameObject.SetActive(false);
    }

    void Refresh()
    {
        if (!WinterFestival.Ready) return;
        bool active = WinterFestival.Winter;
        if (active != winter)
        {
            winter = active;
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i] != null) tiles[i].sharedMaterial = winter && snow != null ? snow : defaults[i];
            camp.gameObject.SetActive(winter);
            foreach (var animal in animals)
            {
                if (animal == null) continue;
                if (winter) WinterCap.Dress(animal.gameObject);
                else if (animal.TryGetComponent<WinterCap>(out var cap)) cap.enabled = false;
            }
            if (winter && flakes == null) BuildSnow();
            if (flakes != null) flakes[0].parent.gameObject.SetActive(winter);
        }
        int next = WinterFestival.Decorations | (WinterFestival.Own(WinterFestival.Item.Lanterns) ? 16 : 0);
        if (next != decoration)
        {
            decoration = next;
            if (tree != null) Destroy(tree.gameObject);
            var fir = Attach(camp, "Fir", 1.9f, -2.95f, .84f);
            tree = fir.transform;
            // Sort the entire decorated tree between the terrain and the player.
            tree.localPosition += Vector3.back * 1.5f;
            tree.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingLayerID = hero.sortingLayerID;
            TrimTree(tree);
            Attach(tree, "Present", .47f, -.43f, -.97f);
        }
        if (skin == WinterFestival.Skin) return;
        skin = WinterFestival.Skin;
        if (hat != null) Destroy(hat.gameObject);
        if (skin > 0 && WinterFestival.CanWear(skin))
        {
            if (skin == 1)
            {
                // ScoutCap shares the 22 x 31 player frame, including its pivot.
                hat = Attach(transform, "ScoutCap", .55f, 0, 0);
                hat.transform.localScale = Vector3.one;
            }
            else
            {
                // Place the 19 x 14 crown at (2, 5) in the same 22 x 31 frame.
                hat = Attach(transform, "Crown", .52f, 0, 0);
                float ppu = hero.sprite.pixelsPerUnit;
                hat.transform.localScale = Vector3.one * (hat.sprite.pixelsPerUnit / ppu);
                hat.transform.localPosition = new Vector3(.5f, 3.5f, 0) / ppu;
            }
        }
    }

#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
    internal Transform CampTrim => camp;
    internal Transform CampFir => tree;
#endif

    void BuildSnow()
    {
        var root = new GameObject("Flurries").transform;
        flakes = new Transform[88];
        for (int i = 0; i < flakes.Length; i++)
        {
            var dot = Attach(root, "Snow", .041f + i % 4 * .013f, 0, 0);
            dot.sortingOrder = 22;
            dot.color = new Color(1, 1, 1, .58f + .1f * (i % 4));
            flakes[i] = dot.transform;
        }
    }

    void LateUpdate()
    {
        if (Time.unscaledTime >= refresh)
        {
            Refresh();
            refresh = Time.unscaledTime + .2f;
        }
        if (hat != null && hero != null)
        {
            hat.enabled = hero.enabled;
            hat.sortingOrder = hero.sortingOrder + 2;
            hat.color = new Color(1, 1, 1, hero.color.a);
        }
        if (!winter || view == null || flakes == null) return;
        var job = WaveSpawner.CurrentSortie;
        bool storm = job == WaveSpawner.Sortie.Ice || job == WaveSpawner.Sortie.Embers ||
            (job == WaveSpawner.Sortie.Siege && WaveSpawner.ActiveArena != null && WaveSpawner.ActiveArena.Blizzard);
        float h = view.orthographicSize * 2, w = h * view.aspect;
        for (int i = 0; i < flakes.Length; i++)
        {
            float t = Time.time * (.8f + i % 7 * .09f);
            float x = Mathf.Repeat(i * 5.217f + Mathf.Sin(t + i) * .5f - t * (storm ? 4.3f : .45f), w) - w / 2;
            float y = Mathf.Repeat(i * 3.883f - t * (storm ? 3f : 1.65f), h) - h / 2;
            flakes[i].position = new Vector3(view.transform.position.x + x, view.transform.position.y + y, transform.position.z);
        }
    }

    void OnDestroy()
    {
        for (int i = 0; i < tiles.Count; i++)
            if (tiles[i] != null && tiles[i].sharedMaterial == snow) tiles[i].sharedMaterial = defaults[i];
        if (snow != null) Destroy(snow);
        if (camp != null) Destroy(camp.gameObject);
        if (flakes != null && flakes[0] != null) Destroy(flakes[0].parent.gameObject);
    }
}
