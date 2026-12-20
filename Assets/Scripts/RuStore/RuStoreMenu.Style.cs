#if LAST_SOLDIER_RUSTORE
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RuStoreMenu
{
    private static Sprite panelTrim, roundTrim, piercingBolt;
    private static TMP_FontAsset headingFont;
    private static Texture2D menuShade;
    private static readonly Sprite[] statusIcons = new Sprite[3];
    private static readonly string[] statusPatterns = {
        "0110110/1221221/1232221/1222221/0122210/0012100/0001000",
        "0111110/1233321/1222221/1222221/0122210/0012100/0001000",
        "0000110/0001210/0012100/0122210/0012100/0121000/0110000"
    };
    private static readonly Color32[] statusColours = {
        new Color32(231, 107, 88, 255), new Color32(117, 197, 209, 255), new Color32(234, 194, 98, 255)
    };

    // Double barbs keep the piercing bolt distinct even on a selected gold slot.
    internal static Sprite PiercingBolt => piercingBolt != null ? piercingBolt : piercingBolt = PixelIcon(
        "0001000/0013100/0132210/1321221/1211121/0101010/0013100/0132210/1211121/0101010/" +
        "0012100/0012100/0012100/0012100/0012100/0112110/0123210/1221221/1210121/0100010", Brass);

    private static Sprite PixelIcon(string pattern, Color32 shade)
    {
        var rows = pattern.Split('/');
        int width = rows[0].Length, height = rows.Length;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] palette = { Color.clear, new Color32(17, 27, 28, 255), shade, Paper };
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++) texture.SetPixel(x, height - y - 1, palette[rows[y][x] - '0']);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
    }

    internal static void PlaceBossHud(RectTransform panel, float rowOffset, float xOffset = 0, bool safeParent = false)
    {
        var safe = Screen.safeArea;
        float x = !safeParent && Screen.width > 0 ? safe.center.x / Screen.width : .5f;
        float bottom = MobileControls.BossHudBottom;
        if (!safeParent && Screen.height > 0) bottom = (safe.yMin + bottom * safe.height) / Screen.height;
        panel.anchorMin = panel.anchorMax = new Vector2(x, bottom);
        panel.pivot = new Vector2(.5f, 0f);
        panel.anchoredPosition = new Vector2(xOffset, 10f + rowOffset);
        Frame(panel);
    }

    internal static void StyleCombatStatus(RectTransform status)
    {
        if (status == null) return;
        Frame(status);
        for (int i = 0; i < statusIcons.Length; i++)
        {
            var mark = status.Find("StatusMark" + i);
            if (mark == null) continue;
            if (statusIcons[i] == null) statusIcons[i] = PixelIcon(statusPatterns[i], statusColours[i]);
            var icon = Node(mark, "ResourceIcon", .08f, .12f, .92f, .88f).gameObject.AddComponent<Image>();
            icon.sprite = statusIcons[i]; icon.preserveAspect = true; icon.raycastTarget = false;
            mark.GetComponent<TMP_Text>().enabled = false;
        }
    }

    internal static void StyleFieldActions(UnityEngine.UI.Button pause, UnityEngine.UI.Button supplies)
    {
        pause.GetComponentInChildren<TMP_Text>(true).enabled = false;
        foreach (float left in new[] { .32f, .55f })
        {
            var bar = Node(pause.transform, "PauseBar", left, .25f, left + .14f, .75f).gameObject.AddComponent<Image>();
            bar.color = Paper; bar.raycastTarget = false;
        }
        var bag = Node(supplies.transform, "Bag", .22f, .36f, .78f, .90f).gameObject.AddComponent<Image>();
        bag.sprite = Resources.Load<Sprite>("Sorties/Supplies");
        bag.preserveAspect = true; bag.raycastTarget = false;
        var label = supplies.GetComponentInChildren<TMP_Text>(true);
        Place(label.transform, .025f, .03f, .975f, .36f);
        label.text = "Сумка"; label.enableAutoSizing = true; label.fontSizeMin = 12; label.fontSizeMax = 25;
    }

    private static void StyleSliderGrip(RectTransform handle)
    {
        if (handle.Find("BrassGrip") != null) return;
        var original = handle.GetComponent<Image>();
        if (original != null) original.color = Color.clear;
        var grip = Node(handle, "BrassGrip", .5f, .5f, .5f, .5f);
        grip.sizeDelta = new Vector2(28, 28);
        grip.localRotation = Quaternion.Euler(0, 0, 45f);
        var edge = grip.gameObject.AddComponent<Image>();
        edge.color = new Color32(62, 51, 34, 255); edge.raycastTarget = false;
        var face = Node(grip, "Face", .10f, .10f, .90f, .90f).gameObject.AddComponent<Image>();
        face.color = Brass; face.raycastTarget = false;
        var highlight = Node(grip, "Glint", .16f, .71f, .84f, .83f).gameObject.AddComponent<Image>();
        highlight.color = Paper; highlight.raycastTarget = false;
    }

    private static void ShadeMenuArt(Transform artwork)
    {
        if (menuShade == null)
        {
            menuShade = new Texture2D(4, 1, TextureFormat.RGBA32, false);
            menuShade.name = "Garrison title shade";
            menuShade.wrapMode = TextureWrapMode.Clamp;
            menuShade.SetPixels32(new[] { new Color32(10, 23, 23, 229), new Color32(10, 23, 23, 180),
                new Color32(10, 23, 23, 51), new Color32(10, 23, 23, 14) });
            menuShade.Apply(false, true);
        }
        var scrim = Node(artwork.parent, "TitleShade", 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
        scrim.texture = menuShade;
        scrim.raycastTarget = false;
        scrim.transform.SetSiblingIndex(artwork.GetSiblingIndex() + 1);
    }

    // One nine-sliced pixel frame for windows and buttons. The transparent centre
    // preserves the underlying selection, disabled state and gameplay colours.
    internal static void Frame(Transform host, bool round = false)
    {
        if (host == null || host.Find("GarrisonTrim") != null) return;
        var trim = Node(host, "GarrisonTrim", 0, 0, 1, 1).gameObject.AddComponent<Image>();
        trim.transform.SetAsFirstSibling();
        trim.raycastTarget = false;
        if (round)
        {
            if (roundTrim == null) roundTrim = DrawFrame(true);
            trim.sprite = roundTrim;
            trim.preserveAspect = true;
        }
        else
        {
            if (panelTrim == null) panelTrim = DrawFrame(false);
            trim.sprite = panelTrim;
            trim.type = Image.Type.Sliced;
        }
    }

    private static Sprite DrawFrame(bool round)
    {
        const int size = 48;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = round ? "Garrison brass rim" : "Garrison brass corners";
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        Color32 shadow = new Color32(26, 28, 23, 245), metal = new Color32(118, 110, 79, 255);
        Color32 brass = new Color32(200, 163, 95, 255), light = new Color32(251, 219, 151, 255);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int dx = Mathf.Min(x, size - x - 1), dy = Mathf.Min(y, size - y - 1);
            int edge = Mathf.Min(dx, dy);
            Color32 c = Color.clear;
            if (round)
            {
                float r = new Vector2(x - 23.5f, y - 23.5f).magnitude;
                if (r < 23.7f && r >= 20.8f)
                    c = r > 22.7f || r < 21.4f ? shadow : y > x ? brass : metal;
            }
            else if (dx + dy >= 3)
            {
                if (edge == 0) c = shadow;
                else if (edge == 1) c = y > size / 2 || x < 2 ? metal : shadow;
                if (edge == 2 && Mathf.Max(dx, dy) < 11) c = brass;
                if (dx + dy == 8 && edge > 1 || dx == 4 && dy == 4) c = light;
            }
            pixels[y * size + x] = c;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100, 0,
            SpriteMeshType.FullRect, round ? Vector4.zero : Vector4.one * 12);
    }

    internal static void StyleWindow(Transform root)
    {
        if (root == null) return;
        foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            if (button.targetGraphic is Image plate && plate.transform == button.transform && !plate.preserveAspect)
                Frame(plate.transform);
        }
        foreach (var plate in root.GetComponentsInChildren<Image>(true))
        {
            string id = plate.name;
            bool item = id.StartsWith("ForestItem", System.StringComparison.Ordinal);
            if (id.EndsWith("Dialog", System.StringComparison.Ordinal) || item
                || id == "CoinsVideoCard" || id == "ForestWallet" || id == "LayoutToolbar")
                Frame(plate.transform);
            // Match window auto-sizing on the shallow two-line weapon cards at 120% scale.
            if (item)
                foreach (var label in plate.GetComponentsInChildren<TMP_Text>(true))
                    if (label.enableAutoSizing)
                        label.fontSizeMin = Mathf.Min(label.fontSizeMin, label.fontSizeMax * .58f);
        }
    }

    private static void SetHeading(TMP_Text label)
    {
        if (headingFont != null) label.font = headingFont;
        label.color = Paper;
    }
}
#endif
