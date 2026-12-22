#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Deal = CabbageMarket.Action;
using TapButton = UnityEngine.UI.Button;

public sealed partial class RuStoreMenu
{
    static MarketWindow marketWindow;

    internal static void OpenMarket(CampHomestead home)
    {
        if (home == null || home.Market == null || home.MarketVisible) return;
        var panel = Open(CampHomestead.L("Капустная биржа", "Cabbage market"));
        if (panel == null) return;
        home.MarketVisible = true;
        marketWindow = new MarketWindow(home, panel);
        marketWindow.Refresh(true);
    }

    internal static void RefreshMarket(CampHomestead home, bool changed)
    {
        if (home != null && home.MarketVisible && marketWindow?.Home == home) marketWindow.Refresh(changed);
    }

    sealed class MarketWindow
    {
        enum Tab { Trade, Dinner, History }
        public readonly CampHomestead Home;
        CabbageMarket Market => Home.Market;
        readonly RectTransform panel;
        readonly TMP_Text balance, fresh, hint, reset;
        readonly TapButton[] tabs = new TapButton[3];
        readonly int[] quantities = { 1, 1, 1 };
        RectTransform body;
        Tab tab;
        Deal? offer;
        int amount, page, day, wallet, stock;
        long revision;
        TimeZoneInfo displayZone;
        double messageUntil;
        bool busy;

        static readonly Color32 Card = new Color32(28, 52, 46, 255);
        static readonly Color32 Face = new Color32(34, 68, 58, 255);
        static readonly Color32 Muted = new Color32(192, 207, 193, 255);
        static string L(string ru, string en) => CampHomestead.L(ru, en);

        public MarketWindow(CampHomestead home, RectTransform panel)
        {
            Home = home;
            this.panel = panel;
            Place(panel.Find("Title"), .042f, .872f, .405f, .975f);
            Place(panel.Find("TitleRule"), .042f, .858f, .958f, .862f);
            Icon(panel, CampArt.Crop(2), .42f, .888f, .474f, .968f);
            fresh = Label(panel, "MarketFresh", "", .482f, .876f, .621f, .973f, 25);
            balance = Label(panel, "MarketBalance", "", .622f, .876f, .792f, .973f, 26, TextAlignmentOptions.MidlineRight);
            balance.color = Brass;
            Tap(panel, "MarketClose", L("Закрыть", "Close"), .811f, .876f, .958f, .975f, Close);
            for (int i = 0; i < tabs.Length; i++)
            {
                var next = (Tab)i;
                float x = .042f + i * .309f;
                string name = i == 0 ? L("Биржа", "Trade") : i == 1 ? L("Ужин и обучение", "Dinner & training") : L("История", "History");
                tabs[i] = Tap(panel, "MarketTab" + next, name, x, .744f, x + .298f, .84f, () =>
                {
                    if (tab == next && !offer.HasValue) return;
                    tab = next;
                    offer = null;
                    page = 0;
                    Draw();
                });
            }
            Icon(panel, CampArt.Trader(0), .042f, .638f, .096f, .735f);
            hint = Label(panel, "MarketHint", "", .102f, .639f, .696f, .735f, 24, TextAlignmentOptions.MidlineLeft);
            reset = Label(panel, "MarketReset", "", .703f, .639f, .958f, .735f, 24, TextAlignmentOptions.MidlineRight);
            reset.color = Brass;
        }

        static RectTransform Plate(Transform parent, string name, float x, float y, float right, float top)
        {
            var node = Node(parent, name, x, y, right, top);
            node.gameObject.AddComponent<Image>().color = Card;
            Frame(node);
            return node;
        }

        static void Icon(Transform parent, Sprite sprite, float x, float y, float right, float top)
        {
            var image = Node(parent, "Art", x, y, right, top).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        static TMP_Text Label(RectTransform parent, string id, string value, float x, float y, float right, float top,
            int size, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var text = Text(parent, id, value, size);
            Place(text.transform, x, y, right, top);
            text.alignment = alignment;
            text.color = Paper;
            return text;
        }

        bool Active => marketWindow == this && Home != null && Home.MarketVisible && panel != null &&
            overlay != null && panel.parent == overlay.transform && !busy;

        TapButton Tap(Transform parent, string id, string title, float x, float y, float right, float top, Action action)
        {
            // An old pointer-up or delayed listener must not affect the next page, dialog or save.
            TapButton button = null;
            button = Button(parent, id, title, x, y, right, top, () =>
            {
                if (!Active || button == null || !button.isActiveAndEnabled || !button.interactable) return;
                bool confirming = offer.HasValue;
                action();
                // The row was replaced under the finger. A second tap there would otherwise
                // confirm a new offer, reopen a different one or overwrite the receipt.
                if (Active && confirming != offer.HasValue && !button.gameObject.activeInHierarchy)
                    Home.StartCoroutine(GuardPreviousButton(body, (RectTransform)button.transform));
            });
            button.image.color = Face;
            var caption = button.GetComponentInChildren<TMP_Text>();
            caption.enableWordWrapping = false;
            Place(caption.transform, .045f, .05f, .955f, .95f);
            return button;
        }

        static string Coins(long n, bool accusative = false)
        {
            long last = n % 10;
            string suffix = n % 100 >= 11 && n % 100 <= 14 ? "монет" :
                last == 1 ? (accusative ? "монету" : "монета") : last >= 2 && last <= 4 ? "монеты" : "монет";
            return n.ToString("N0") + " " + L(suffix, n == 1 ? "coin" : "coins");
        }

        int Spend => offer == Deal.Sell ? amount :
            offer == Deal.Dash || offer == Deal.Instinct ? CabbageMarket.SkillCost(amount) : 0;

        void Message(string value = null)
        {
            // On Android the resume callback can still see the pre-suspend frame time.
            // Start the reading interval when the message is actually created.
            messageUntil = value == null ? 0 : Time.realtimeSinceStartupAsDouble + 8;
            hint.color = value == null ? Paper : Brass;
            if (value != null) hint.text = value;
            else if (Spend > 0) hint.text = L("Сначала возьму кочаны с ближайшим сроком годности.", "I'll take the heads that expire first.");
            else hint.text = L(Market.Hint, Market.InstinctLevel == 0 ? "Let's trade today. Tomorrow? Who knows…"
                : Market.Signal < 0 ? "Cabbage might fetch less tomorrow."
                : Market.InstinctLevel == 2 && Market.Signal > 0 ? "Demand seems to be rising. Maybe wait a day?"
                : "No clear signs for tomorrow.");
        }

        string NewPrices(bool expired) => (expired ? L("Часть капусты испортилась. ", "Some cabbage spoiled. ") : "") +
            L($"Новый день. Продажа за {Market.SellPrice}, покупка за {Market.BuyPrice}. Нужно новое подтверждение.",
              $"New day. Sell for {Market.SellPrice}, buy for {Market.BuyPrice}. The offer needs confirmation again.");

        bool Stale => revision != Market.Revision || day != Market.Day || wallet != Home.Balance;
        static string Expired => L("Часть капусты испортилась. Запасы обновлены.", "Some cabbage spoiled. Stock updated.");

        public void Refresh(bool changed)
        {
            if (!Active) return;
            long seconds = Math.Max(0L, Market.ResetUtc - Market.Now);
            reset.text = L("Смена цен через ", "Prices change in ") + $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";
            if (messageUntil > 0 && Time.realtimeSinceStartupAsDouble >= messageUntil) Message();
            if (!changed && !Stale && displayZone.Equals(CampHomestead.LocalZone())) return;
            bool newDay = day != 0 && day != Market.Day;
            bool invalid = offer.HasValue && Stale;
            bool expired = stock > Market.Fresh;
            if (invalid) offer = null;
            Draw();
            if (newDay && invalid) Message(NewPrices(expired));
            else if (expired) Message(Expired);
            else if (invalid) Message(L("Запасы или баланс изменились. Нужно новое подтверждение.", "Stock or balance changed. The offer needs confirmation again."));
        }

        void Draw()
        {
            if (body != null)
            {
                body.gameObject.SetActive(false);
                Destroy(body.gameObject);
            }
            day = Market.Day;
            // Expiries follow the device. The countdown above follows the save's pinned market zone.
            displayZone = CampHomestead.LocalZone();
            revision = Market.Revision;
            wallet = Home.Balance;
            stock = Market.Fresh;
            balance.text = Coins(wallet);
            fresh.text = L("Свежих  ", "Fresh  ") + stock;
            Message();
            for (int i = 0; i < tabs.Length; i++)
            {
                bool selected = i == (int)tab;
                tabs[i].image.color = selected ? Brass : Face;
                tabs[i].GetComponentInChildren<TMP_Text>().color = selected ? Ink : Paper;
            }
            body = Node(panel, "MarketBody", .042f, .034f, .958f, .631f);
            if (tab == Tab.History) { History(); return; }
            var top = Node(body, "MarketChoices", 0, .305f, 1, 1);
            if (offer.HasValue) Confirmation(top, offer.Value);
            else if (tab == Tab.Trade)
            {
                TradeCard(top, Deal.Sell, L("Вы продаёте", "You sell"), Market.SellPrice, stock, CampArt.Crop(2));
                TradeCard(top, Deal.Buy, L("Вы покупаете", "You buy"), Market.BuyPrice, Market.BuyRemaining, CampArt.Crop(2));
                int seeds = Math.Min(wallet / CabbageMarket.SeedPrice, int.MaxValue - Market.Seeds);
                TradeCard(top, Deal.Seeds, L("Семена", "Seeds"), CabbageMarket.SeedPrice, seeds, CampArt.Seeds);
            }
            else
            {
                Training(top, Deal.Dash, Market.DashLevel, CampArt.Dash, .0f);
                Training(top, Deal.Instinct, Market.InstinctLevel, CampArt.Trader(0), .506f);
            }
            Batches();
        }

        void TradeCard(RectTransform parent, Deal action, string title, int price, int limit, Sprite art)
        {
            int i = (int)action;
            float x = i * .337f;
            string id = "Market" + action;
            var row = Plate(parent, id + "Card", x, 0, x + .326f, 1);
            Icon(row, art, .044f, .647f, .246f, .929f);
            Label(row, id + "Title", title, .268f, .782f, .962f, .957f, 29, TextAlignmentOptions.MidlineLeft);
            Label(row, id + "Price", Coins(price) + L(" за шт.", " each"), .268f, .635f, .962f, .789f,
                24, TextAlignmentOptions.MidlineLeft).color = Brass;
            string available = action == Deal.Sell ? L("В рюкзаке  ", "In bag  ") + stock :
                action == Deal.Buy ? L("Осталось сегодня  ", "Left today  ") + limit + " / " + Market.DailyLimit :
                L("В запасе  ", "In stock  ") + Market.Seeds;
            Label(row, id + "Stock", available, .044f, .501f, .956f, .635f, 23).color = Muted;
            var count = Label(row, id + "Quantity", "", .22f, .288f, .43f, .49f, 30);
            var submit = Tap(row, id, "", .045f, .048f, .955f, .252f, () => Preview(action, quantities[i]));
            var caption = submit.GetComponentInChildren<TMP_Text>();
            TapButton minus = null, plus = null, all = null;
            minus = Tap(row, id + "Minus", "−", .045f, .286f, .215f, .492f, () => Select(quantities[i] - 1));
            plus = Tap(row, id + "Plus", "+", .436f, .286f, .606f, .492f, () => Select(quantities[i] + 1));
            all = Tap(row, id + "All", L("Все", "All"), .63f, .286f, .955f, .492f, () => Select(limit));
            void Select(int requested)
            {
                int n = quantities[i] = Mathf.Clamp(requested, 1, Math.Max(1, limit));
                count.text = limit == 0 && action != Deal.Seeds ? "0" : n.ToString();
                minus.interactable = n > 1;
                plus.interactable = all.interactable = n < limit;
                caption.text = (action == Deal.Sell ? L("Продать за ", "Sell for ") : L("Купить за ", "Buy for ")) +
                    Coins((long)n * price, accusative: true);
                if (limit == 0 && action != Deal.Seeds)
                {
                    submit.interactable = false;
                    caption.text = action == Deal.Sell ? L("Нет капусты", "No cabbage") : L("Лимит исчерпан", "Sold out today");
                }
            }
            Select(quantities[i]);
        }

        static string SkillName(Deal action) => action == Deal.Dash ?
            L("Последний рывок", "Last dash") : L("Чутьё на торг", "Market instinct");

        static string Effect(Deal action, int level)
        {
            if (action == Deal.Dash)
                return level == 1
                    ? L("Рывок на 2 м по ходу движения или взгляда. Перезарядка 8 с. Без неуязвимости.",
                        "Dash 2 m in your movement or facing direction. 8 s cooldown. No invulnerability.")
                    : L("Во время рывка герой подбирает бонусы, которых коснулся по пути.",
                        "Pick up bonuses you touch during a dash.");
            return level == 1
                ? L("Торговец предупредит, если завтра капуста может сильно подешеветь.",
                    "The trader warns you if prices may fall sharply tomorrow.")
                : L("Торговец намекнёт на возможный рост или скажет, что ясных примет нет.",
                    "The trader will hint at a possible rise or tell you when there's no clear sign.");
        }

        void Training(RectTransform parent, Deal action, int level, Sprite sprite, float x)
        {
            string id = "Market" + action;
            var card = Plate(parent, id + "Card", x, 0, x + .494f, 1);
            Icon(card, sprite, .035f, .645f, .192f, .925f);
            Label(card, id + "Title", SkillName(action), .212f, .776f, .96f, .943f, 30, TextAlignmentOptions.MidlineLeft);
            Label(card, id + "Level", L("Уровень  ", "Level  ") + level + " / 2", .212f, .624f, .96f, .772f,
                24, TextAlignmentOptions.MidlineLeft).color = Brass;
            int target = Math.Min(2, level + 1);
            Label(card, id + "Effect", Effect(action, target), .043f, .292f, .957f, .61f, 24, TextAlignmentOptions.MidlineLeft);
            string caption = level == 2 ? L("Навык изучен", "Fully trained") :
                L("Уровень ", "Level ") + target + " · " + DinnerCost(target);
            var learn = Tap(card, id, caption, .041f, .053f, .959f, .257f, () => Preview(action, target));
            learn.interactable = level < 2;
        }

        static string DinnerCost(int level) => CabbageMarket.SkillCost(level) +
            L(level == 1 ? " кочана" : " кочанов", " heads");

        int UnitPrice(Deal action) => action == Deal.Sell ? Market.SellPrice :
            action == Deal.Buy ? Market.BuyPrice : CabbageMarket.SeedPrice;

        void Preview(Deal action, int quantity)
        {
            if (Stale) { Refresh(true); return; }
            bool skill = action == Deal.Dash || action == Deal.Instinct;
            if (skill && stock < CabbageMarket.SkillCost(quantity))
            {
                Message(L("На ужин нужно ", "Dinner needs ") + DinnerCost(quantity) + L(". Свежих  ", ". Fresh  ") + stock);
                return;
            }
            if (!skill)
            {
                long total = (long)quantity * UnitPrice(action);
                if (action == Deal.Sell && wallet + total > int.MaxValue)
                { Message(L("Кошелёк полон.", "Your wallet is full.")); return; }
                if (action != Deal.Sell && wallet < total)
                { Message(L("Не хватает монет.", "Not enough coins.")); return; }
                if (action != Deal.Sell && quantity > int.MaxValue - (action == Deal.Seeds ? Market.Seeds : stock))
                { Message(L("Нет места в запасах.", "No more room in storage.")); return; }
            }
            offer = action;
            amount = quantity;
            page = 0;
            Draw();
        }

        void Confirmation(RectTransform parent, Deal action)
        {
            var card = Plate(parent, "MarketOffer", 0, 0, 1, 1);
            string title, details, total, caption;
            Sprite art;
            if (action == Deal.Dash || action == Deal.Instinct)
            {
                art = action == Deal.Dash ? CampArt.Dash : CampArt.Trader(0);
                title = SkillName(action) + L(" · Уровень ", " · Level ") + amount;
                details = Effect(action, amount);
                total = L("На ужин  ", "For dinner  ") + DinnerCost(amount) + L(" · Свежих  ", " · Fresh  ") + stock + " → " + (stock - Spend);
                caption = L("Изучить навык", "Train skill");
            }
            else
            {
                bool sell = action == Deal.Sell, seeds = action == Deal.Seeds;
                int price = UnitPrice(action), cost = price * amount;
                title = sell ? L("Продажа капусты", "Sell cabbage") :
                    seeds ? L("Покупка семян", "Buy seeds") : L("Покупка капусты", "Buy cabbage");
                art = seeds ? CampArt.Seeds : CampArt.Crop(2);
                details = $"{amount} × {price} = " + Coins(cost) + " · " +
                    (sell ? L("Фонарь для базы стоит ", "A camp lantern costs ") + Coins(CampLayout.Price(CampKind.Lamp)) :
                    seeds ? L("Урожай через 24 ч после посева", "Harvest 24 h after planting") :
                    L("Срок хранения 72 ч с покупки", "Keeps for 72 h after purchase"));
                int before = seeds ? Market.Seeds : stock;
                total = (seeds ? L("Семена  ", "Seeds  ") : L("Свежих  ", "Fresh  ")) +
                    before + " → " + (before + (sell ? -amount : amount)) + L(" · Монеты  ", " · Coins  ") +
                    wallet.ToString("N0") + " → " + (wallet + (sell ? cost : -cost)).ToString("N0");
                caption = sell ? L("Продать", "Sell") : L("Купить", "Buy");
            }
            Icon(card, art, .035f, .335f, .165f, .92f);
            Label(card, "MarketOfferTitle", title, .19f, .718f, .965f, .94f, 32, TextAlignmentOptions.MidlineLeft);
            Label(card, "MarketOfferDetails", details, .19f, .491f, .965f, .724f, 24, TextAlignmentOptions.MidlineLeft);
            Label(card, "MarketOfferTotal", total, .19f, .299f, .965f, .49f, 27, TextAlignmentOptions.MidlineLeft).color = Brass;
            Tap(card, "MarketCancel", L("Отмена", "Cancel"), .035f, .055f, .477f, .27f, () => { offer = null; Draw(); });
            long expected = revision;
            int selected = amount;
            var confirm = Tap(card, "MarketConfirm", caption, .499f, .055f, .965f, .27f, () => Commit(action, selected, expected));
            confirm.image.color = Brass;
            confirm.GetComponentInChildren<TMP_Text>().color = Ink;
        }

        void Commit(Deal action, int selected, long expected)
        {
            if (offer != action || amount != selected || expected != revision) return;
            if (Stale) { Refresh(true); return; }
            offer = null;
            busy = true;
            string error;
            try { error = Home.Deal(action, selected, expected); }
            finally { busy = false; }
            if (!Active) return;
            bool newDay = day != Market.Day;
            bool expired = Market.Fresh < stock && error != null;
            page = 0;
            Draw();
            if (newDay) Message(NewPrices(expired));
            else if (expired) Message(Expired);
            else if (error != null) Message(L(error, "Trade cancelled. Check your balance and fresh stock."));
            else if (action == Deal.Dash || action == Deal.Instinct)
                Message(SkillName(action) + L(" · Изучен уровень ", " · Learned level ") + selected);
            else Message((action == Deal.Sell ? L("Продано  ", "Sold  ") : action == Deal.Seeds ?
                L("Куплено семян  ", "Seeds bought  ") : L("Куплено кочанов  ", "Heads bought  ")) + selected);
        }

        void Batches()
        {
            var strip = Plate(body, "MarketBatches", 0, 0, 1, .273f);
            var batches = Market.Batches;
            if (batches.Count == 0)
            {
                Icon(strip, CampArt.Item(CampKind.Lamp, 0, true), .023f, .117f, .115f, .89f);
                Label(strip, "MarketNoStock", L("В рюкзаке пока пусто. Капуста хранится 72 ч после сбора или покупки.",
                    "Your bag is empty. Cabbage keeps for 72 h after harvest or purchase."),
                    .133f, .482f, .975f, .91f, 24, TextAlignmentOptions.MidlineLeft);
                Label(strip, "MarketGoal", L("Фонарь стоит ", "A lantern costs ") +
                    Coins(CampLayout.Price(CampKind.Lamp)) + L(". Первый уровень навыка — ", ". First skill level — ") + DinnerCost(1) + ".",
                    .133f, .079f, .975f, .48f, 22, TextAlignmentOptions.MidlineLeft).color = Muted;
                return;
            }
            int spend = Spend, shown = 0, lastUsed = 0;
            if (spend == 0) shown = batches.Count;
            // Only the last batch in the offer can be partially consumed.
            for (int remaining = spend; remaining > 0 && shown < batches.Count; shown++)
            {
                lastUsed = Math.Min(remaining, batches[shown].Count);
                remaining -= lastUsed;
            }
            int pages = (shown + 2) / 3;
            string title = spend > 0 ? L("Спишем", "To use") : L("Партии", "Batches");
            var heading = Label(strip, "MarketBatchTitle", title, .017f, .488f, .217f, .91f, 25);
            heading.color = Brass;
            Label(strip, "MarketBatchClock", L("Местное время", "Local time"), .017f, .089f, .217f, .49f, 20).color = Muted;
            float width = pages > 1 ? .195f : .75f / shown;
            var rows = new TMP_Text[Math.Min(3, shown)];
            for (int i = 0; i < rows.Length; i++)
            {
                float x = (pages > 1 ? .314f : .232f) + width * i;
                var cell = Node(strip, "Batch", x, .124f, x + width - .009f, .876f);
                cell.gameObject.AddComponent<Image>().color = Ink;
                rows[i] = Label(cell, "MarketBatch" + i, "", .025f, .03f, .975f, .97f, 22);
            }
            TapButton prev = null, next = null;
            if (pages > 1)
            {
                prev = Tap(strip, "MarketPrev", "<", .23f, .162f, .302f, .838f, () => Show(page - 1));
                next = Tap(strip, "MarketNext", ">", .91f, .162f, .982f, .838f, () => Show(page + 1));
            }
            void Show(int requested)
            {
                if (Stale) { Refresh(true); return; }
                page = Mathf.Clamp(requested, 0, pages - 1);
                if (pages > 1)
                {
                    heading.text = title + "  " + (page + 1) + "/" + pages;
                    prev.interactable = page > 0;
                    next.interactable = page + 1 < pages;
                }
                for (int i = 0; i < rows.Length; i++)
                {
                    int index = page * 3 + i;
                    var text = rows[i];
                    text.transform.parent.gameObject.SetActive(index < shown);
                    if (index >= shown) continue;
                    var batch = batches[index];
                    int used = index == shown - 1 ? lastUsed : batch.Count;
                    string qty = spend > 0 ? used + L(" из ", " of ") + batch.Count : batch.Count.ToString();
                    var expiry = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(batch.ExpiresUtc), displayZone);
                    text.text = qty + L(" шт.\nдо ", " pcs\nby ") + expiry.ToString("dd.MM  HH:mm:ss");
                    text.color = index == 0 ? Brass : Paper;
                }
            }
            Show(page);
        }

        void History()
        {
            var table = Plate(body, "MarketHistory", 0, 0, 1, 1);
            var history = Market.History;
            if (history.Count == 0)
            {
                Icon(table, CampArt.Trader(0), .11f, .21f, .32f, .79f);
                Label(table, "MarketHistoryEmpty", L("Первая запись появится завтра.", "The first entry will appear tomorrow."),
                    .342f, .508f, .96f, .75f, 29, TextAlignmentOptions.MidlineLeft).color = Brass;
                Label(table, "MarketHistoryTip", L("Здесь будут цены и сделки за семь прошедших дней.",
                    "You’ll see prices and trades for the past seven days."),
                    .342f, .258f, .96f, .508f, 25, TextAlignmentOptions.MidlineLeft);
                return;
            }
            void Cells(RectTransform row, string date, string bid, string ask, string sold, string bought)
            {
                Label(row, "Day", date, .014f, .04f, .195f, .96f, 23);
                Label(row, "SellPrice", bid, .195f, .04f, .398f, .96f, 24).color = Brass;
                Label(row, "BuyPrice", ask, .398f, .04f, .602f, .96f, 24);
                Label(row, "Sold", sold, .602f, .04f, .797f, .96f, 23).color = Muted;
                Label(row, "Bought", bought, .797f, .04f, .986f, .96f, 23).color = Muted;
            }
            Cells(Node(table, "Columns", .012f, .853f, .988f, .98f), L("Дата", "Date"), L("Вы продаёте", "You sell"),
                L("Вы покупаете", "You buy"), L("Продано, шт.", "Heads sold"), L("Куплено, шт.", "Heads bought"));
            for (int i = 0; i < history.Count; i++)
            {
                var quote = history[history.Count - 1 - i];
                int date = quote.Day;
                float top = .848f - .117f * i;
                var row = Node(table, "MarketDay" + i, .012f, top - .114f, .988f, top);
                if (i % 2 == 0) row.gameObject.AddComponent<Image>().color = Ink;
                Cells(row, $"{date % 100:00}.{date / 100 % 100:00}.{date / 10000}", quote.SellPrice.ToString(),
                    quote.BuyPrice.ToString(), quote.Sold.ToString(), quote.Bought.ToString());
            }
        }
    }
}
#endif
