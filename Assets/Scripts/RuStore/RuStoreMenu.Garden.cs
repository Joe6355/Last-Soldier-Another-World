#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using KeyButton = UnityEngine.UI.Button;
using static CampHomestead;

public sealed partial class RuStoreMenu
{
    // Market confirmations and harvested plots can change action directly under a finger.
    // Intercept a repeated touch only over the old button, even while game time is paused.
    static System.Collections.IEnumerator GuardPreviousButton(RectTransform surface, RectTransform source)
    {
        var guard = Node(surface, "CampTouchGuard", .5f, .5f, .5f, .5f);
        guard.offsetMin = surface.InverseTransformPoint(source.TransformPoint(source.rect.min));
        guard.offsetMax = surface.InverseTransformPoint(source.TransformPoint(source.rect.max));
        var hit = guard.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        hit.raycastTarget = true;
        yield return new WaitForSecondsRealtime(.34f);
        if (guard != null) Destroy(guard.gameObject);
    }

    static Image GardenIcon(Transform parent, Sprite sprite, float left, float bottom, float right, float top)
    {
        var icon = Node(parent, "Icon", left, bottom, right, top).gameObject.AddComponent<Image>();
        icon.sprite = sprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        return icon;
    }

    internal static RectTransform BuildGardenHud(Transform parent, CampHomestead home,
        out TMP_Text build, out TMP_Text status, out RectTransform compass, out RectTransform needle)
    {
        var root = Node(parent, "HomesteadHud", 0, 0, 1, 1);
        var edit = Button(root, "Arrange", "", .392f, .898f, .608f, .982f, home.Arrange);
        edit.image.color = Ink;
        GardenIcon(edit.transform, CampArt.Item(CampKind.Bed), .038f, .14f, .21f, .86f);
        build = edit.GetComponentInChildren<TMP_Text>();
        Place(build.transform, .23f, .06f, .954f, .94f);
        build.fontSizeMax = 24;
        build.enableWordWrapping = false;
        var notice = Node(root, "CampNotice", .255f, .785f, .745f, .882f);
        var bg = notice.gameObject.AddComponent<Image>();
        bg.raycastTarget = false;
        bg.color = Ink;
        Frame(notice);
        status = Text(notice, "Message", "", 23);
        Place(status.transform, .03f, .05f, .97f, .95f);
        notice.gameObject.SetActive(false);
        compass = Node(root, "TraderDirection", .5f, .5f, .5f, .5f);
        compass.sizeDelta = new Vector2(72, 72);
        GardenIcon(compass, CampArt.Sign, .15f, .15f, .85f, .85f);
        needle = Node(compass, "Bearing", 0, 0, 1, 1);
        GardenIcon(needle, Resources.Load<Sprite>("Sorties/Pointer"), .77f, .285f, 1.2f, .715f);
        compass.gameObject.SetActive(false);
        return root;
    }

    internal static RectTransform EditorSurface()
    {
        var panel = Open("");
        if (panel == null) return null;
        panel.gameObject.SetActive(false);
        overlay.GetComponent<Image>().color = Color.clear;
        return Node(overlay.transform, "EditorSafeArea", 0, 0, 1, 1);
    }

    internal static GardenWindow OpenBed(CampHomestead home, CampPiece bed)
    {
        var panel = Open(L("Грядка", "Cabbage bed"));
        return panel != null ? new GardenWindow(home, panel, bed) : null;
    }

    internal sealed class GardenWindow
    {
        readonly CampHomestead home;
        readonly CampPiece bed;
        readonly TMP_Text stock;
        readonly TMP_Text[] states = new TMP_Text[CabbageMarket.Slots];
        readonly Image[] icons = new Image[CabbageMarket.Slots];
        readonly KeyButton[] actions = new KeyButton[CabbageMarket.Slots];
        readonly KeyButton sowAll, gatherAll;
        readonly TMP_Text help;

        internal GardenWindow(CampHomestead home, Transform panel, CampPiece bed)
        {
            this.home = home;
            this.bed = bed;
            Button(panel, "BedClose", L("Закрыть", "Close"), .775f, .879f, .946f, .968f, Close);
            stock = Text(Node(panel, "SeedStock", .258f, .873f, .76f, .973f), "Text", "", 25);
            stock.color = Brass;
            for (int i = 0; i < states.Length; i++)
            {
                float left = .055f + .302f * i;
                var plot = Node(panel, "Plot" + i, left, .35f, left + .286f, .816f);
                plot.gameObject.AddComponent<Image>().color = Ink;
                Frame(plot);
                icons[i] = GardenIcon(plot, null, .28f, .65f, .72f, .927f);
                states[i] = Text(Node(plot, "Growth", .04f, .365f, .96f, .624f), "Text", "", 27);
                int slot = i;
                actions[i] = Button(plot, "PlotAction" + i, "", .06f, .079f, .94f, .311f, () =>
                {
                    int stage = home.Market.Stage(bed.planted[slot]);
                    if (stage == 0 || stage == 3) home.Tend(bed, slot, stage == 0);
                    if (stage == 3 && bed.planted[slot] == 0 && home.Market.Seeds > 0)
                        home.StartCoroutine(GuardPreviousButton(plot, (RectTransform)actions[slot].transform));
                });
            }
            sowAll = Button(panel, "SowAll", L("Засеять грядку", "Sow empty plots"), .055f, .18f, .491f, .301f,
                () => home.Tend(bed, -1, true));
            gatherAll = Button(panel, "HarvestAll", L("Собрать урожай", "Harvest ripe heads"), .509f, .18f, .945f, .301f,
                () => home.Tend(bed, -1, false));
            help = Text(Node(panel, "Storage", .055f, .035f, .945f, .153f), "Text", "", 23);
            Refresh();
        }

        static void Active(KeyButton button, bool enabled)
        {
            button.interactable = enabled;
            button.image.color = enabled ? Brass : new Color32(39, 67, 57, 255);
            button.GetComponentInChildren<TMP_Text>().color = enabled ? Ink : new Color32(189, 197, 184, 255);
        }

        internal void Refresh()
        {
            var market = home.Market;
            stock.text = L("Семена  ", "Seeds  ") + market.Seeds + L("     Капуста  ", "     Cabbage  ") + market.Fresh;
            bool sow = false, gather = false;
            for (int i = 0; i < states.Length; i++)
            {
                int stage = market.Stage(bed.planted[i]);
                bool empty = stage == 0, ripe = stage == 3;
                icons[i].sprite = empty ? CampArt.Seeds : CampArt.Crop(stage - 1);
                long left = market.Remaining(bed.planted[i]);
                string remaining = $"{left / 3600:00}:{left / 60 % 60:00}:{left % 60:00}";
                states[i].text = empty ? L("Свободно", "Empty") : ripe ? L("Можно собирать", "Ripe") :
                    stage == 1 ? L("Посажено", "Sown") : L("Растёт", "Growing");
                actions[i].GetComponentInChildren<TMP_Text>().text = empty ? L("Посадить", "Plant") :
                    ripe ? L("Собрать", "Pick") : L("До сбора  ", "Time left  ") + remaining;
                Active(actions[i], ripe || empty && market.Seeds > 0);
                if (!empty && !ripe)
                {
                    actions[i].image.color = Color.clear;
                    actions[i].GetComponentInChildren<TMP_Text>().color = Brass;
                }
                sow |= empty;
                gather |= ripe;
            }
            Active(sowAll, sow && market.Seeds > 0);
            Active(gatherAll, gather);
            help.text = sow && market.Seeds == 0 ?
                L("Семена продаёт торговец с капустой. Ищи его по зелёному значку.", "Buy seeds from the trader with the green cabbage sign.") :
                L("Капуста растёт 24 часа. На грядке не портится. После сбора хранится 72 часа.",
                    "Cabbage grows in 24 hours. It keeps on the plant and lasts 72 hours after harvest.");
        }
    }
}
#endif
