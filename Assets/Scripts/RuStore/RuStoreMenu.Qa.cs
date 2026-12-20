#if LAST_SOLDIER_RUSTORE && LAST_SOLDIER_RUSTORE_QA
using TMPro;
using UnityEngine;

public sealed partial class RuStoreMenu
{
    static void OpenQaAdmin()
    {
        var hero = FindObjectOfType<PlayerController>();
        var arena = WaveSpawner.FindArena(false);
        var ui = FindObjectOfType<Ui>();
        if (hero == null || arena == null || ui == null || !GameProgress.IsReady || GameProgress.IsArenaDemo) return;
        var panel = Open("Админка");
        if (panel == null) return;
        Button(panel, "QaClose", "Назад", .775f, .877f, .944f, .97f, Close);
#if UNITY_ANDROID
        var wallet = Text(Node(panel, "Coins", .236f, .872f, .527f, .97f), "Balance", "", 28);
        var camp = CampHomestead.Current;
        var tools = Button(panel, "QaCamp", "База и время", .543f, .877f, .761f, .97f, () => OpenQaCamp(camp, ui));
        tools.interactable = camp != null && camp.QaAvailable;
        QaMark(tools, tools.interactable);
#else
        var wallet = Text(Node(panel, "Coins", .28f, .872f, .73f, .97f), "Balance", "", 30);
#endif
        wallet.color = Brass;
        void RefreshBalance() => wallet.text = "Монеты   " + hero.totalCoins.ToString("N0");
        RefreshBalance();
        int[] amounts = { 1000, 10000, 100000 };
        for (int i = 0; i < amounts.Length; i++)
        {
            int amount = amounts[i];
            float x = .055f + i * .30f;
            Button(panel, "QaCoins" + amount, "+ " + amount.ToString("N0"), x, .721f, x + .289f, .826f, () =>
            {
                if (hero == null || !GameProgress.IsReady || GameProgress.IsArenaDemo) return;
                hero.AddCoin(amount);
                GameProgress.SaveNow();
                RefreshBalance();
            });
        }

        bool siege = WaveSpawner.CurrentSortie == WaveSpawner.Sortie.Siege;
        int selected = 1;
        var numbers = new UnityEngine.UI.Button[WaveSpawner.NormalWaveLimit];
        UnityEngine.UI.Button normal = null, winter = null;
        var wave = Text(Node(panel, "Wave", .61f, .568f, .945f, .68f), "Number", "", 35);
        wave.color = Brass;
        var lineup = Text(Node(panel, "Lineup", .615f, .32f, .94f, .56f), "Enemies", "", 25);
        normal = Button(panel, "QaArena", "Арена", .055f, .575f, .312f, .685f, () => Select(false, 1));
        winter = Button(panel, "QaSiege", "Снежная осада", .324f, .575f, .583f, .685f, () => Select(true, 1));
        var note = Text(Node(panel, "Hint", .615f, .195f, .94f, .31f), "Status",
            TipsManager.IsGuideActive || TipsManager.HasUnfinishedTraining ? "Сначала закончи обучение" :
            WaveSpawner.ActiveArena != null ? "Текущий бой будет заменён" : "Монеты сохраняются сразу", 23);
        var launch = Button(panel, "QaStart", "Начать волну", .61f, .061f, .945f, .178f, () =>
        {
            if (!arena.QaLaunch(selected, siege, hero)) { note.text = "Сейчас нельзя начать бой"; return; }
            Close();
            FindObjectOfType<MobileControls>()?.ResetInput();
            ui.StartGame();
        });
        launch.interactable = !TipsManager.IsGuideActive && !TipsManager.HasUnfinishedTraining;
        for (int i = 0; i < numbers.Length; i++)
        {
            int number = i + 1;
            float x = .055f + .108f * (i % 5), y = .546f - .098f * (i / 5);
            numbers[i] = Button(panel, "QaWave" + number, number.ToString(), x, y - .085f, x + .096f, y, () => Select(siege, number));
        }
        void Select(bool winterMode, int number)
        {
            siege = winterMode;
            selected = number;
            QaMark(normal, !siege);
            QaMark(winter, siege);
            for (int i = 0; i < numbers.Length; i++)
            {
                numbers[i].gameObject.SetActive(!siege || i < WaveSpawner.SiegeFinal);
                QaMark(numbers[i], i + 1 == selected);
            }
            wave.text = "Волна " + selected;
            lineup.text = arena.QaLineup(selected, siege);
        }
        QaMark(launch, true);
        Select(siege, 1);
    }

    static void QaMark(UnityEngine.UI.Button button, bool active)
    {
        button.image.color = active ? Brass : Ink;
        button.GetComponentInChildren<TMP_Text>(true).color = active ? Ink : Paper;
    }

#if UNITY_ANDROID
    static void OpenQaCamp(CampHomestead home, Ui ui)
    {
        if (home == null || !home.QaAvailable || ui == null) return;
        var panel = Open("База и время");
        if (panel == null) return;
        var m = home.Market;
        var pages = new RectTransform[3];
        var tabs = new UnityEngine.UI.Button[3];
        int tab = 0, choice = -1;
        long target = -1, previewRevision = -1;
        float nextGrant = 0;
        string result = "";
        System.Action refresh = null; // Bind after the three pages and their controls are built.

        bool Active() => panel != null && panel.gameObject.activeInHierarchy &&
            home != null && home.QaAvailable && ui != null;
        void Play()
        {
            if (!Active()) return;
            Close();
            FindObjectOfType<MobileControls>()?.ResetInput();
            ui.StartGame();
        }
        TMP_Text Caption(Transform root, string name, float bottom, float top, int size) =>
            Text(Node(root, name, .055f, bottom, .945f, top), "Value", "", size);
        var clock = Text(Node(panel, "QaDate", .327f, .874f, .609f, .969f), "Clock", "", 26);
        clock.color = Brass;
        Button(panel, "QaToAdmin", "Админка", .622f, .879f, .769f, .966f, OpenQaAdmin);
        Button(panel, "QaPlay", "В игру", .781f, .879f, .945f, .966f, Play);
        var names = new[] { "Время суток", "Календарь", "Запасы и навыки" };
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            float x = .055f + .30f * k;
            tabs[k] = Button(panel, "QaTab" + k, names[k], x, .735f, x + .289f, .829f,
                () => { if (Active()) Select(k); });
            pages[k] = Node(panel, "QaPage" + k, 0, 0, 1, 1);
        }

        var sky = pages[0];
        var skyTitle = Caption(sky, "QaSky", .622f, .717f, 30);
        skyTitle.color = Brass;
        int[] minutes = { 360, 720, 1110, 0 };
        string[] times = { "Рассвет\n06:00", "День\n12:00", "Сумерки\n18:30", "Ночь\n00:00" };
        var sun = new UnityEngine.UI.Button[minutes.Length];
        for (int i = 0; i < minutes.Length; i++)
        {
            int k = i;
            float x = .055f + .225f * i;
            sun[i] = Button(sky, "QaLight" + minutes[i], times[i], x, .464f, x + .214f, .606f, () => Light(minutes[k]));
        }
        Button(sky, "QaEarlier", "− 1 час", .055f, .324f, .256f, .433f, () => Shift(-60));
        var auto = Button(sky, "QaAuto", "По часам лагеря", .269f, .324f, .731f, .433f, () => Light(-1));
        Button(sky, "QaLater", "+ 1 час", .744f, .324f, .945f, .433f, () => Shift(60));
        var skyHelp = Caption(sky, "QaLightHelp", .175f, .304f, 24);
        Button(sky, "QaDoor", "Позвать торговца к дому", .055f, .049f, .51f, .157f, () =>
        {
            if (!Active() || !home.AtHome) return;
            home.QaCallTrader();
            Play();
        }).interactable = home.AtHome;
        Button(sky, "QaTrade", "Открыть биржу", .525f, .049f, .945f, .157f, Trade).interactable = home.AtHome;
        void Trade()
        {
            if (!Active() || !home.AtHome) return;
            Play();
            if (!ui.IsMenuOpen) OpenMarket(home);
        }
        void Light(int minute)
        {
            if (!Active()) return;
            home.QaSetLight(minute);
            refresh();
        }
        int DisplayMinutes() => home.QaLight >= 0 ? home.QaLight : (int)home.QaLocal(m.Now).TimeOfDay.TotalMinutes;
        void Shift(int count) => Light((DisplayMinutes() + 1440 + count) % 1440);

        var calendar = pages[1];
        var report = Caption(calendar, "QaReport", .621f, .724f, 24);
        string[] options = { "+ 8 часов", "+ 24 часа", "+ 7 дней", "До сбора", "До порчи", "+ 72 часа",
            "За 30 с до смены", "Следующая цена", "Вернуть дату" };
        var jumps = new UnityEngine.UI.Button[options.Length];
        for (int i = 0; i < options.Length; i++)
        {
            int k = i;
            float x = .055f + .30f * (i % 3), y = .603f - .114f * (i / 3);
            jumps[i] = Button(calendar, "QaJump" + i, options[i], x, y - .099f, x + .289f, y, () => Preview(k));
        }
        var preview = Caption(calendar, "QaPreview", .159f, .275f, 24);
        preview.color = Brass;
        var apply = Button(calendar, "QaApplyClock", "Применить", .055f, .043f, .49f, .147f, () =>
        {
            if (!Active() || choice < 0) return;
            bool ok = m.Revision == previewRevision && home.QaSetClock(target);
            result = !ok ? "Данные изменились. Выбери время ещё раз." :
                target == 0 ? "В лагере снова текущая дата. Остаток времени сохранён." :
                "Время в лагере изменено. Выкуп — " + m.SellPrice + " мон.";
            choice = -1;
            refresh();
        });
        var market = Button(calendar, "QaExchange", "Открыть биржу", .509f, .043f, .945f, .147f, Trade);
        long Jump(int k)
        {
            switch (k)
            {
                case 0: return m.Now + 8 * 3600;
                case 1: return m.Now + CabbageMarket.GrowSeconds;
                case 2: return m.Now + 7 * 86400L;
                case 3: return home.QaReadyAt(out _, out _);
                case 4: return m.Batches.Count == 0 ? -1 : m.Batches[0].ExpiresUtc;
                case 5: return m.Now + CabbageMarket.LifeSeconds;
                case 6: return m.ResetUtc - 30;
                case 7: return m.ResetUtc;
                default: return 0;
            }
        }
        void Preview(int k)
        {
            if (!Active()) return;
            choice = choice == k ? -1 : k;
            target = Jump(k);
            previewRevision = m.Revision;
            result = "";
            refresh();
        }

        var supply = pages[2];
        var stock = Caption(supply, "QaStock", .617f, .718f, 26);
        stock.color = Brass;
        int[] amounts = { 6, 3, 6, 18 };
        for (int i = 0; i < amounts.Length; i++)
        {
            bool seeds = i == 0;
            int amount = amounts[i];
            float x = .055f + .225f * i;
            string label = seeds ? "+ 6 семян" : "+ " + amount + (amount == 3 ? " кочана" : " кочанов");
            Button(supply, seeds ? "QaSeeds" : "QaFresh" + amount, label, x, .484f, x + .214f, .601f, () =>
            {
                if (!Active() || Time.unscaledTime < nextGrant) return;
                nextGrant = Time.unscaledTime + .35f;
                result = home.QaGive(amount, seeds) ?
                    (seeds ? "Семена добавлены." : "Свежая партия в рюкзаке. Хранится 72 часа.") : "Нет места.";
                refresh();
            });
        }
        var levels = new UnityEngine.UI.Button[2, 3];
        for (int row = 0; row < 2; row++)
        {
            bool dash = row == 0;
            float y = row == 0 ? .307f : .159f;
            var name = Text(Node(supply, "QaName" + row, .055f, y, .426f, y + .116f),
                "Skill", dash ? "Последний рывок" : "Чутьё на торг", 29);
            name.alignment = TextAlignmentOptions.MidlineLeft;
            for (int i = 0; i < 3; i++)
            {
                int level = i;
                float x = .438f + .173f * i;
                levels[row, i] = Button(supply, (dash ? "QaDash" : "QaInstinct") + i, i == 0 ? "Выкл." : "Ур. " + i,
                    x, y, x + .161f, y + .116f, () =>
                {
                    if (!Active()) return;
                    home.QaSkill(dash, level);
                    result = "Уровень изменён без списания капусты.";
                    refresh();
                });
            }
        }
        var tip = Text(Node(supply, "QaGrantHelp", .055f, .041f, .675f, .143f), "Hint", "", 23);
        Button(supply, "QaDinner", "К торговцу", .688f, .041f, .945f, .143f, Trade).interactable = home.AtHome;
        void Select(int i)
        {
            tab = i;
            choice = -1;
            result = "";
            for (int k = 0; k < tabs.Length; k++)
            {
                QaMark(tabs[k], k == i);
                pages[k].gameObject.SetActive(k == i);
            }
            refresh();
        }

        refresh = () =>
        {
            if (!Active()) return;
            clock.text = (home.QaShifted ? "Тест  " : "") + home.QaLocal(m.Now).ToString("dd.MM  HH:mm:ss");
            if (tab == 0)
            {
                skyTitle.text = (home.QaLight < 0 ? "По часам лагеря   " : "Свет зафиксирован   ") +
                    System.TimeSpan.FromMinutes(DisplayMinutes()).ToString(@"hh\:mm");
                for (int k = 0; k < sun.Length; k++) QaMark(sun[k], home.QaLight == minutes[k]);
                QaMark(auto, home.QaLight < 0);
                skyHelp.text = "Меняются свет, звуки и маршрут торговца. Урожай и цены идут своим ходом." +
                    (home.AtHome ? "" : "\nИзменения будут видны при возвращении на базу.");
            }
            else if (tab == 1)
            {
                home.QaReadyAt(out int total, out int ready);
                var tick = System.TimeSpan.FromSeconds(System.Math.Max(0, m.ResetUtc - m.Now));
                report.text = "К сбору  " + ready + "/" + total + "      В рюкзаке  " + m.Fresh +
                    "      Выкуп  " + m.SellPrice + " мон.      Смена через  " + (int)tick.TotalHours + tick.ToString(@"\:mm\:ss");
                for (int k = 0; k < jumps.Length; k++)
                {
                    jumps[k].interactable = k == 8 ? home.QaShifted : Jump(k) > m.Now;
                    QaMark(jumps[k], choice == k);
                }
                if (choice >= 0 && (previewRevision != m.Revision || target != 0 && target <= m.Now))
                {
                    result = "Данные изменились. Выбери время ещё раз.";
                    choice = -1;
                }
                apply.interactable = choice >= 0;
                market.interactable = home.AtHome;
                QaMark(apply, choice >= 0);
                if (choice < 0)
                    preview.text = result != "" ? result : "Выбери срок. Перемотка затронет только тестовый лагерь.";
                else if (target == 0)
                    preview.text = "Вернуть текущую дату и сбросить историю цен и дневные покупки?\nВозраст посевов и партий сохранится. Испорченное не вернётся.";
                else
                {
                    int lost = 0;
                    foreach (var b in m.Batches) if (b.ExpiresUtc <= target) lost += b.Count;
                    preview.text = "Будет " + home.QaLocal(target).ToString("dd.MM.yyyy  HH:mm:ss") +
                        "     •     Испортится в рюкзаке  " + lost + " шт.\n" +
                        (home.QaLight < 0 ? "Свет зависит от времени лагеря." : "Свет зафиксирован во вкладке «Время суток».");
                }
            }
            else
            {
                stock.text = "Семена  " + m.Seeds + "      Свежая капуста  " + m.Fresh + "      Монеты  " + home.Balance.ToString("N0");
                for (int k = 0; k < 3; k++)
                {
                    QaMark(levels[0, k], m.DashLevel == k);
                    QaMark(levels[1, k], m.InstinctLevel == k);
                }
                tip.text = result != "" ? result : "18 кочанов хватит на оба навыка у торговца.\nЗдесь уровень можно выставить сразу.";
            }
        };
        System.Collections.IEnumerator TickPanel()
        {
            var wait = new WaitForSecondsRealtime(.5f);
            while (Active())
            {
                yield return wait;
                if (Active()) refresh();
            }
        }
        Select(0);
        home.StartCoroutine(TickPanel());
    }
#endif
}
#endif
