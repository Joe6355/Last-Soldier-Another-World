#if LAST_SOLDIER_RUSTORE
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using W = WinterFestival;

public sealed partial class RuStoreMenu
{
    static bool winterOnArrival;
    public static bool TakeWinterRequest()
    {
        bool request = winterOnArrival;
        winterOnArrival = false;
        return request;
    }

    static Image WinterIcon(Transform parent, string art, float x, float y, float right, float top)
    {
        var image = Node(parent, art, x, y, right, top).gameObject.AddComponent<Image>();
        image.sprite = WinterWorld.Art(art);
        image.raycastTarget = false;
        image.preserveAspect = true;
        return image;
    }
    static void AddWinterCard(Transform profile, MainMenuController main)
    {
        var card = Button(profile, "Winter2027", "Снежная осада", 0, 1.72f, 1, 2.22f, () =>
        {
            if (main == null) OpenWinter();
            else if (W.Ready && !YG.YG2.nowAdsShow && !IsOverlayOpen)
            {
                winterOnArrival = true;
                RequestSorties(main);
            }
        });
        card.image.color = new Color32(32, 63, 67, 250);
        WinterIcon(card.transform, "Fir", .04f, .05f, .24f, .95f);
        var label = card.transform.Find("Label").GetComponent<TMP_Text>();
        Place(label.transform, .255f, .37f, .986f, .94f);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.fontSizeMax = 39;
        SetHeading(label);
        var hint = Text(Node(card.transform, "Season", .26f, .08f, .94f, .39f), "Name", "Новый год 2027", 25);
        hint.color = Brass;
        hint.alignment = TextAlignmentOptions.MidlineLeft;
        GameLocalization.Register(card.gameObject);
    }

    enum SnowTab { Missions, Calendar, Shop, Skins }
    static readonly string[] SnowLabels = { "Вылазки", "Подарки", "Лавка", "Облики" };
    public static void OpenWinter() => ShowSnowTab(SnowTab.Missions);
    static void ShowSnowTab(SnowTab tab)
    {
        if (!W.Ready) return;
        var panel = Open("Снежная осада");
        if (panel == null) return;
        Place(panel.Find("Title"), .055f, .87f, .61f, .97f);
        WinterIcon(panel, "Flake", .627f, .895f, .67f, .955f);
        Text(Node(panel, "Wallet", .675f, .88f, .775f, .97f), "Amount", W.Balance.ToString(), 30).color = Brass;
        Button(panel, "CloseWinter", "Закрыть", .79f, .875f, .95f, .978f, Close);
        for (int i = 0; i < SnowLabels.Length; i++)
        {
            var next = (SnowTab)i;
            float x = .05f + .228f * i;
            var b = Button(panel, "Snow" + next, SnowLabels[i], x, .72f, x + .216f, .836f, () => ShowSnowTab(next));
            if (tab == next) { b.image.color = Brass; b.GetComponentInChildren<TMP_Text>().color = Ink; }
        }
        var tree = WinterIcon(panel, "Fir", .067f, .285f, .297f, .69f);
        for (int i = 0; i < 4; i++)
            if ((W.Decorations & 1 << i) != 0) WinterIcon(tree.transform, "Toy" + i, 0, 0, 1, 1);
        if (W.Own(W.Item.Lanterns)) WinterIcon(tree.transform, "Lights", 0, 0, 1, 1);
        Text(Node(panel, "Toys", .04f, .19f, .325f, .28f), "Count",
            string.Format(GameLocalization.Text("Игрушки {0}/4"), W.Toys), 27).color = Brass;
        var weather = Button(panel, "Weather", W.Winter ? "Зима включена" : "Включить зиму", .05f, .048f, .311f, .165f, () =>
        {
            W.ToggleWeather();
            ShowSnowTab(tab);
        });
        weather.interactable = !WaveSpawner.IsWinter(WaveSpawner.CurrentSortie);
        if (tab == SnowTab.Missions) SnowJobs(panel);
        if (tab == SnowTab.Calendar) SnowCalendar(panel);
        if (tab == SnowTab.Shop || tab == SnowTab.Skins) SnowGoods(panel, tab);
        GameLocalization.Register(panel.gameObject);
    }

    static void SnowJobs(RectTransform panel)
    {
        var arena = WaveSpawner.FindArena(false);
        var hero = FindObjectOfType<PlayerController>();
        var ui = FindObjectOfType<Ui>();
        bool ready = CanLaunch(arena, hero, ui);
        string[] icons = { "Present", "Beacon", "Ice", "Giant" };
        for (int i = 0; i < 4; i++)
        {
            var stage = (WaveSpawner.Sortie)((int)WaveSpawner.Sortie.Gifts + i);
            float top = .695f - i * .14f;
            var b = Button(panel, "Launch" + stage, "", .33f, top - .128f, .95f, top, () =>
            {
                if (CanLaunch(arena, hero, ui)) Launch(arena, hero, ui, stage);
            });
            b.interactable = ready;
            var row = b.transform;
            WinterIcon(row, icons[i], .012f, .12f, .113f, .88f);
            Text(Node(row, "Job", .13f, .46f, .815f, .95f), "Name", WaveSpawner.SortieTitle(stage), 28).alignment = TextAlignmentOptions.MidlineLeft;
            var brief = Text(Node(row, "Brief", .13f, .045f, .835f, .48f), "Info", WaveSpawner.SortieBrief(stage), 21);
            brief.alignment = TextAlignmentOptions.MidlineLeft;
            brief.color = new Color32(202, 220, 207, 255);
            WinterIcon(row, (W.Decorations & W.Bit(stage)) != 0 ? "Flake" : "Bauble", .865f, .5f, .953f, .94f);
            Text(Node(row, "Prize", .83f, .07f, .992f, .51f), "Gain", "+" + W.Reward(stage), 24).color = Brass;
        }
        Text(Node(panel, "Explain", .33f, .027f, .95f, .126f), "Hint", !ready ? "Начать вылазку можно из лагеря после обучения" :
            W.Toys == 4 ? "Открыт облик «Полярная звезда»" : "За каждую первую победу — игрушка. Собери четыре и получи облик.", 22);
    }

    static void SnowCalendar(RectTransform panel)
    {
        for (int i = 0; i < W.Days; i++)
        {
            float x = .333f + .089f * (i % 7), top = .68f - .198f * (i / 7);
            var cell = Node(panel, "Day" + (i + 1), x, top - .183f, x + .082f, top);
            bool taken = i < W.Visits;
            cell.gameObject.AddComponent<Image>().color = taken ? new Color32(54, 91, 67, 255) :
                i == W.Visits ? new Color32(109, 84, 48, 255) : Ink;
            Frame(cell);
            Text(Node(cell, "Day", .05f, .66f, .95f, .98f), "Number", (i + 1).ToString(), 20);
            WinterIcon(cell, taken ? "Bauble" : "Present", .15f, .31f, .85f, .68f);
            Text(Node(cell, "Gain", .03f, .02f, .97f, .32f), "Value", taken ? "Взято" : "+" + W.Daily(i + 1), 21).color = Brass;
        }
        Text(Node(panel, "Schedule", .33f, .17f, .95f, .286f), "Tip", "Новый подарок в 00:00 UTC. Если пропустишь день, награда сохранится.", 22);
        var claim = Button(panel, "DailyGift", W.CanClaim ? "Забрать снежинки" : W.Visits == W.Days ? "Все подарки получены" : "Приходи завтра",
            .38f, .041f, .9f, .164f, () => { W.Claim(); ShowSnowTab(SnowTab.Calendar); });
        claim.interactable = W.CanClaim;
    }

    static void SnowGoods(RectTransform panel, SnowTab tab)
    {
        bool shop = tab == SnowTab.Shop;
        string[] names = shop ? new[] { "Морозные стрелы", "Рождество", "Гирлянда" } : new[] { "Солдат", "Рождество", "Полярная звезда" };
        string[] details = shop ? new[] { "Замедляют обычных врагов на 2 секунды.", "Красный колпак для солдата.", "Огоньки на ёлке в лагере." } :
            new[] { "Походная форма", "Доступен в зимней лавке", "Собери четыре игрушки" };
        string[] icons = shop ? new[] { "Ice", "Cap", "Bauble" } : new[] { "Patch", "Cap", "Crown" };
        for (int i = 0; i < 3; i++)
        {
            int id = i;
            var item = (W.Item)i;
            float y = .692f - .175f * i;
            var row = Node(panel, "Offer" + id, .33f, y - .161f, .95f, y);
            row.gameObject.AddComponent<Image>().color = Ink;
            Frame(row);
            WinterIcon(row, icons[i], .02f, .14f, .13f, .86f);
            Text(Node(row, "Name", .15f, .48f, .716f, .94f), "Item", names[i], 28).alignment = TextAlignmentOptions.MidlineLeft;
            Text(Node(row, "Info", .15f, .08f, .716f, .47f), "Detail", details[i], 21).alignment = TextAlignmentOptions.MidlineLeft;
            bool available = shop ? !W.Own(item) && W.Balance >= W.Price(item) : W.CanWear(i) && W.Skin != i;
            string label = shop ? (W.Own(item) ? "Куплено" : W.Price(item).ToString()) : W.Skin == i ? "Надето" : available ? "Надеть" : "Закрыто";
            var b = Button(row, "Select", label, .734f, .13f, .98f, .87f, () =>
            {
                if (shop) W.Buy(item); else W.Wear(id);
                ShowSnowTab(tab);
            });
            b.interactable = available;
            if (shop && !W.Own(item)) WinterIcon(b.transform, "Flake", .08f, .25f, .30f, .75f);
        }
        if (W.Medal) WinterIcon(panel, "Medal", .34f, .028f, .46f, .16f);
        Text(Node(panel, "Info", W.Medal ? .46f : .33f, .024f, .95f, .162f), "Hint",
            W.Medal ? "Медаль «Новый год 2027»" : "Победи исполина и получи медаль «Новый год 2027».", 24);
    }
}
#endif
