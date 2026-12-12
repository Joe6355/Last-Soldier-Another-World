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
        var wallet = Text(Node(panel, "Coins", .28f, .872f, .73f, .97f), "Balance", "", 30);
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
        void Mark(UnityEngine.UI.Button button, bool active)
        {
            button.image.color = active ? Brass : Ink;
            button.GetComponentInChildren<TMP_Text>(true).color = active ? Ink : Paper;
        }
        void Select(bool winterMode, int number)
        {
            siege = winterMode;
            selected = number;
            Mark(normal, !siege);
            Mark(winter, siege);
            for (int i = 0; i < numbers.Length; i++)
            {
                numbers[i].gameObject.SetActive(!siege || i < WaveSpawner.SiegeFinal);
                Mark(numbers[i], i + 1 == selected);
            }
            wave.text = "Волна " + selected;
            lineup.text = arena.QaLineup(selected, siege);
        }
        Mark(launch, true);
        Select(siege, 1);
    }
}
#endif
