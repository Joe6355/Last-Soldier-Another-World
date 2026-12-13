using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Prefs = RedefineYG.PlayerPrefs;

public partial class WaveSpawner
{
    // The order also identifies the last unlocked mission in existing saves.
    public enum Sortie { None, Breach, Convoy, Beacon, Veteran, Weekly, Gifts, Embers, Ice, Siege }
    private static readonly int FirstContractWeek = WeekAt(new System.DateTime(2026, 12, 7));
    private const string WeeklyRunKey = "ArenaWeeklyContract", WeeklyTimeKey = "ArenaWeeklyTimeMs";
    private const string BestWeekKey = "GarrisonWeekly.BestWeek", BestTimeKey = "GarrisonWeekly.BestMs";
    private int weeklyContract, weeklyResultMs;
    private float weeklyElapsed;

    // A positive calendar-week key also works offline and across year boundaries.
    public static int WeekAt(System.DateTime utc) => 1 + (int)(utc.Date.Ticks / (7L * System.TimeSpan.TicksPerDay));
    public static int CurrentWeek => WeekAt(System.DateTime.UtcNow);
    public static TipsManager.GuideAction WeeklyRestriction(int week)
    {
        int rule = ((week - FirstContractWeek) % 3 + 3) % 3;
        return rule == 0 ? TipsManager.GuideAction.Heal : rule == 1 ? TipsManager.GuideAction.Shield : TipsManager.GuideAction.Dash;
    }

    public static string WeeklyRule(int week) => WeeklyRestriction(week) switch
    {
        TipsManager.GuideAction.Heal => "Без зелий",
        TipsManager.GuideAction.Shield => "Без щита",
        _ => "Без рывка"
    };

    public static bool WeeklyBlocks(TipsManager.GuideAction action) => ActiveArena != null && ActiveArena.sortie == Sortie.Weekly
        && ActiveArena.isWaveActive && WeeklyRestriction(ActiveArena.weeklyContract) == action;
    public static int WeeklyBest(int week) => Prefs.GetInt(BestWeekKey, 0) == week ? Prefs.GetInt(BestTimeKey, 0) : 0;
    public static string FormatRaceTime(int ms) => $"{ms / 60000}:{ms / 1000 % 60:D2}.{ms / 100 % 10}";
    private const string ClearedSortiesKey = "GarrisonSorties.Cleared";
    internal const string SortieClearCoinsKey = "ArenaSortieFirstClearCoins";
    private const float SignalDuration = 25f;
    private const float CrystalArrowSize = 84f, CrystalArrowPulse = .65f;
    private Sortie sortie;
    private Vector3 sortieEntry;
    private readonly List<Transform> sortieTargets = new List<Transform>(3);
    private Transform sortiePost, sortieWorld, pointedCrystal;
    private TMP_Text sortieHint;
    private Image sortieBanner, sortiePointer;
    private Camera sortieCamera;
    private float signalTime, nextReinforcement, nextHint, crystalArrowPulseUntil;
    private int delivered;
    private int sortieClearCoins = -1; // A replay or an older checkpoint has no first-clear result.
    private bool carrying;
    public bool IsVeteranSortie => sortie == Sortie.Veteran || sortie == Sortie.Weekly;
    public static Sortie CurrentSortie => ActiveArena != null ? ActiveArena.sortie : SavedSortie();
    public static int ClearedSorties => GameProgress.IsReady ? Mathf.Clamp(Prefs.GetInt(ClearedSortiesKey, 0), 0, (int)Sortie.Veteran) : 0;
    public static bool IsWinter(Sortie stage) => stage >= Sortie.Gifts && stage <= Sortie.Siege;
    private bool Delivery => sortie == Sortie.Convoy || sortie == Sortie.Gifts;
    private bool Campfire => sortie == Sortie.Beacon || sortie == Sortie.Embers;
    private bool Rift => sortie == Sortie.Breach || sortie == Sortie.Ice;
    public static bool SortieUnlocked(Sortie stage) => IsWinter(stage) || stage == Sortie.Weekly || stage >= Sortie.Breach && stage <= Sortie.Veteran && (int)stage <= ClearedSorties + 1;

    public static string SortieTitle(Sortie stage) => stage switch
    {
        Sortie.Breach => "Прорыв",
        Sortie.Convoy => "Пропавший обоз",
        Sortie.Beacon => "Последний огонь",
        Sortie.Veteran => "Испытание Шаулы",
        Sortie.Weekly => "Босс недели",
        Sortie.Gifts => "Спасти праздник",
        Sortie.Embers => "Последнее тепло",
        Sortie.Ice => "Ледяной разлом",
        Sortie.Siege => "Снежная осада",
        _ => ""
    };

    public static string SortieBrief(Sortie stage) => stage switch
    {
        Sortie.Gifts => "Верни три подарка под ёлку.",
        Sortie.Embers => "Зажги два костра. Защищай каждый по 15 секунд.",
        Sortie.Ice => "Разбей четыре ледяных кристалла в метели.",
        Sortie.Siege => "Пройди 15 волн и победи Морозного исполина.",
        Sortie.Breach => "Разбей три кристалла, из которых выходят монстры.",
        Sortie.Convoy => "Найди два ящика и доставь их по одному к знамени аванпоста.",
        Sortie.Beacon => "Дай костру прогореть 25 секунд. Враги рядом гасят огонь.",
        Sortie.Veteran => "Заведи луч Шаулы в кристалл. Пока она оглушена, бей по панцирю.",
        _ => ""
    };

    public static int SortieCoins(Sortie stage) => stage == Sortie.Breach ? 100 : stage == Sortie.Convoy ? 150 : stage == Sortie.Beacon ? 200 : 0;

    private static Sortie SavedSortie()
    {
        int kind = Prefs.GetInt("ArenaRunKind", 0);
        return Prefs.GetInt("ArenaRunActive", 0) == 1 && kind >= 2 && kind <= (int)Sortie.Siege + 1 ? (Sortie)(kind - 1) : Sortie.None;
    }

    private Portal ArenaEntrance()
    {
        var exit = breakIndicator != null ? breakIndicator.GetComponent<Portal>() : null;
        return exit != null && exit.linkedPortal != null ? exit.linkedPortal.GetComponent<Portal>() : null;
    }

    public bool LaunchSortie(Sortie stage, PlayerController player)
    {
        if (!GameProgress.IsReady || GameProgress.IsArenaDemo || YG.YG2.isPauseGame || YG.YG2.nowAdsShow
            || TipsManager.IsGuideActive || TipsManager.HasUnfinishedTraining || ActiveArena != null || crimsonArena || !SortieUnlocked(stage)
            || player == null || player.hp <= 0 || player.IsAwaitingRevive) return false;
        var entrance = ArenaEntrance();
        if (entrance == null || entrance.linkedPortal == null) return false;
        entrance.MoveTraveller(player.transform);
        arenaPlayer = player;
        if (stage == Sortie.Weekly)
        {
            Prefs.SetInt(WeeklyRunKey, CurrentWeek);
            Prefs.DeleteKey(WeeklyTimeKey);
        }
        if (stage == Sortie.Siege) Prefs.DeleteKey(SiegeCheckpoint);
        StartSortie(stage, false);
        GameProgress.SaveNow();
        return true;
    }

    private void StartSortie(Sortie stage, bool alreadyCleared)
    {
        if (arenaPlayer == null) arenaPlayer = FindObjectOfType<PlayerController>();
        sortie = stage;
        if (stage == Sortie.Weekly)
        {
            weeklyContract = Prefs.GetInt(WeeklyRunKey, CurrentWeek);
            weeklyResultMs = alreadyCleared ? Prefs.GetInt(WeeklyTimeKey, 0) : 0;
            weeklyElapsed = 0f; // An interrupted fight restarts with a full-health boss.
        }
        sortieEntry = arenaPlayer.transform.position;
        ActiveArena = this;
        playerInsideZone = true;
        currentWaveIndex = crimsonCycle = 0;
        isWaveActive = true;
        isBreakActive = arenaCleared = overtime = false;
        delivered = 0;
        carrying = false;
        sortieClearCoins = alreadyCleared ? Mathf.Clamp(Prefs.GetInt(SortieClearCoinsKey, -1), -1, SortieCoins(stage)) : -1;
        signalTime = nextReinforcement = nextHint = 0;
        sortieCamera = Camera.main;
        ShowArenaPlayer();
        ShowSpawnerUI();
        BuildSortieHud();
        if (alreadyCleared)
        {
            FinishNormalArena();
            RefreshSortieHud();
            return;
        }
        foreach (var feature in arenaFeatures) if (feature != null) feature.BeginWave(false, false);
        breakIndicator.SetActive(true); // Players can return for supplies at any time.
        sortieWorld = new GameObject("GarrisonSortie").transform;
        sortieWorld.SetParent(transform, false);
        Vector2 center = GetComponent<Collider2D>().bounds.center;
        switch (stage)
        {
            case Sortie.Gifts:
            case Sortie.Embers:
            case Sortie.Ice:
            case Sortie.Siege:
                BeginWinter(center);
                break;
            case Sortie.Breach:
                foreach (var offset in new[] { new Vector2(-9, -6), new Vector2(1, 12), new Vector2(13, -6) })
                {
                    var crystal = CreateRiftCrystal(sortieWorld, center + offset, arenaPlayer, this);
                    sortieTargets.Add(crystal.transform);
                }
                break;
            case Sortie.Convoy:
                sortieTargets.Add(PlaceSortieProp("Supplies", center + new Vector2(-11, 4)));
                sortieTargets.Add(PlaceSortieProp("Supplies", center + new Vector2(8, -11)));
                var outpost = System.Array.Find(arenaFeatures, f => f != null && f.Kind == ArenaFeature.FeatureKind.Outpost);
                sortiePost = PlaceSortieProp("Standard", outpost != null ? (Vector2)outpost.transform.position : center);
                break;
            case Sortie.Beacon:
                sortiePost = PlaceSortieProp("Beacon", center + new Vector2(2, -11));
                break;
            case Sortie.Weekly:
            case Sortie.Veteran:
                // Both crystals are within laser range from Shaula's starting position.
                sortieTargets.Add(PlaceSortieProp("Crystal", center + new Vector2(-7, -4)));
                sortieTargets.Add(PlaceSortieProp("Crystal", center + new Vector2(7, 4)));
                SpawnShaula();
                break;
        }
        RefreshSortieHud();
        SaveCheckpoint();
    }

    private Transform PlaceSortieProp(string spriteName, Vector2 position)
    {
        return PlaceProp(spriteName, sortieWorld, new Vector3(position.x, position.y, sortieEntry.z), arenaPlayerSprite);
    }

    internal static ArenaFeature CreateRiftCrystal(Transform parent, Vector2 position, PlayerController hero,
        WaveSpawner arena, System.Action trainingHit = null)
    {
        var prop = PlaceProp("Crystal", parent, new Vector3(position.x, position.y, hero.transform.position.z), hero.GetComponent<SpriteRenderer>());
        prop.gameObject.AddComponent<CircleCollider2D>().radius = .46f;
        var crystal = prop.gameObject.AddComponent<ArenaFeature>();
        crystal.ConfigureRiftCrystal(arena, hero, trainingHit);
        return crystal;
    }

    private static Transform PlaceProp(string spriteName, Transform parent, Vector3 position, SpriteRenderer heroSprite)
    {
        var prop = new GameObject(spriteName, typeof(SpriteRenderer));
        prop.transform.SetParent(parent, false);
        prop.transform.position = position;
        var renderer = prop.GetComponent<SpriteRenderer>();
        renderer.sprite = Resources.Load<Sprite>("Sorties/" + spriteName);
        renderer.sortingLayerID = heroSprite != null ? heroSprite.sortingLayerID : 0;
        // Camp terrain and the resting hero both use order zero.
        renderer.sortingOrder = heroSprite != null ? Mathf.Max(1, heroSprite.sortingOrder - 1) : 7;
        return prop.transform;
    }

    private Transform NearestSortieTarget()
    {
        Transform nearest = null;
        float distance = float.PositiveInfinity;
        foreach (var target in sortieTargets)
        {
            if (!target.gameObject.activeSelf) continue;
            float d = ((Vector2)(target.position - arenaPlayer.transform.position)).sqrMagnitude;
            if (d < distance) { distance = d; nearest = target; }
        }
        return nearest;
    }

    private Transform SortieDestination()
    {
        if (arenaCleared) return breakIndicator.transform;
        if (Campfire || carrying) return sortiePost;
        return NearestSortieTarget();
    }

    private bool CanUpdateSortie => GameProgress.IsReady && Time.timeScale > 0 && !YG.YG2.isPauseGame && !YG.YG2.nowAdsShow
        && arenaPlayer != null && !arenaPlayer.IsAwaitingRevive && arenaPlayer.hp > 0;

    private void UpdateSortie()
    {
        if (!CanUpdateSortie) return;
        if (sortie == Sortie.Weekly && isWaveActive) weeklyElapsed += Time.deltaTime;
        if (sortie == Sortie.Siege && isWaveActive) { UpdateSiege(); return; }
        Transform target = SortieDestination();
        if (isWaveActive && !IsVeteranSortie)
        {
            activeEnemies.RemoveAll(enemy => enemy == null);
            if (Rift && target == null) { FinishSortie(); return; }
            if (Delivery && target != null
                && Vector2.Distance(arenaPlayer.transform.position, target.position) <= 1.3f)
            {
                if (carrying) delivered++;
                else target.gameObject.SetActive(false);
                carrying = !carrying;
                if (delivered == sortieTargets.Count) { FinishSortie(); return; }
                target = SortieDestination();
            }
            if (Campfire)
            {
                bool contested = false;
                foreach (var enemy in activeEnemies)
                    if (enemy.activeInHierarchy && Vector2.Distance(enemy.transform.position, target.position) < 2.6f) { contested = true; break; }
                if (contested) signalTime = Mathf.Max(0, signalTime - Time.deltaTime);
                else if (Vector2.Distance(arenaPlayer.transform.position, target.position) < 4f) signalTime += Time.deltaTime;
                if (signalTime >= FireDuration)
                {
                    if (sortie == Sortie.Embers && delivered == 0)
                    {
                        delivered++;
                        signalTime = 0;
                        sortiePost = sortieTargets[1];
                    }
                    else { FinishSortie(); return; }
                }
            }
            if (Time.time >= nextReinforcement && activeEnemies.Count < 5)
            {
                var wave = waves[Mathf.Min(IsWinter(sortie) ? 2 : (int)sortie - 1, waves.Count - 1)];
                if (Rift) SpawnEnemyAt(wave, target.position + Vector3.up * 1.5f);
                else SpawnEnemy(wave);
                nextReinforcement = Time.time + 3.5f;
            }
        }
        if (Time.unscaledTime >= nextHint)
        {
            RefreshSortieHud();
            nextHint = Time.unscaledTime + .1f;
        }
    }

    private void LateUpdate()
    {
        if (sortiePointer != null)
            PointToSortieTarget(sortie != Sortie.None && CanUpdateSortie ? SortieDestination() : null);
    }

    public bool TryReflectSortieLaser(Vector2 from, Vector2 to, out Vector2 impact)
    {
        impact = to;
        if (!IsVeteranSortie || !isWaveActive) return false;
        Vector2 beam = to - from;
        float length = beam.magnitude;
        if (length < .01f) return false;
        Vector2 direction = beam / length;
        float nearest = float.PositiveInfinity;
        foreach (var crystal in sortieTargets)
        {
            Vector2 offset = (Vector2)crystal.position - from;
            float along = Vector2.Dot(offset, direction);
            if (along <= 0 || along > length || along >= nearest || (offset - direction * along).sqrMagnitude > .75f * .75f) continue;
            nearest = along;
            impact = from + direction * along;
        }
        return !float.IsPositiveInfinity(nearest);
    }

    private void FinishSortie()
    {
        if (sortie == Sortie.None || !isWaveActive) return;
        if (IsVeteranSortie) FindObjectOfType<Stats>()?.AddBossDead();
        if (sortie == Sortie.Weekly)
        {
            weeklyResultMs = Mathf.Max(1, Mathf.RoundToInt(weeklyElapsed * 1000f));
            Prefs.SetInt(WeeklyTimeKey, weeklyResultMs);
            int best = WeeklyBest(weeklyContract);
            if (weeklyContract >= Prefs.GetInt(BestWeekKey, 0) && (best == 0 || weeklyResultMs < best))
            {
                Prefs.SetInt(BestWeekKey, weeklyContract);
                Prefs.SetInt(BestTimeKey, weeklyResultMs);
            }
            FindObjectOfType<Stats>()?.RecordAchievementEvent(Stats.AchievementMetric.WeeklyWins);
        }
        else if (IsWinter(sortie))
        {
            WinterFestival.Finish(sortie);
            if (sortie == Sortie.Siege) FindObjectOfType<Stats>()?.AddBossDead();
        }
        else if ((int)sortie == ClearedSorties + 1)
        {
            Prefs.SetInt(ClearedSortiesKey, (int)sortie);
            int reward = SortieCoins(sortie);
            int previousCoins = arenaPlayer.totalCoins;
            if (reward > 0) arenaPlayer.AddCoin(reward);
            sortieClearCoins = Mathf.Clamp(arenaPlayer.totalCoins - Mathf.Max(0, previousCoins), 0, reward);
#if LAST_SOLDIER_RUSTORE
            if (IsVeteranSortie) RuStoreMenu.RefreshGarrisonPatch();
#endif
        }
        FinishNormalArena();
        if (sortieWorld != null) sortieWorld.gameObject.SetActive(false);
        RefreshSortieHud();
        SaveCheckpoint();
        GameProgress.SaveNow();
    }

    private void ClearSortie()
    {
        if (sortie == Sortie.None) return;
        if (sortie == Sortie.Weekly)
        {
            Prefs.DeleteKey(WeeklyRunKey);
            Prefs.DeleteKey(WeeklyTimeKey);
        }
        if (sortie == Sortie.Siege) Prefs.DeleteKey(SiegeCheckpoint);
#if LAST_SOLDIER_RUSTORE
        SetGiantHud(false);
#endif
        siegeBoss = null;
        sortie = Sortie.None;
        Prefs.DeleteKey(SortieClearCoinsKey);
        if (sortieWorld != null) { sortieWorld.gameObject.SetActive(false); Destroy(sortieWorld.gameObject); }
        if (sortieBanner != null) Destroy(sortieBanner.gameObject);
        if (sortiePointer != null) Destroy(sortiePointer.gameObject);
        sortieWorld = sortiePost = pointedCrystal = null;
        sortieTargets.Clear();
    }

    private void BuildSortieHud()
    {
        if (arenaHint == null) return;
        var parent = arenaHint.transform.parent;
        sortieBanner = new GameObject("SortieObjectivePanel", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var panel = sortieBanner.rectTransform;
        panel.SetParent(parent, false);
        panel.anchorMin = new Vector2(.30f, .853f); panel.anchorMax = new Vector2(.70f, .91f);
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        sortieBanner.color = new Color32(19, 39, 32, 232);
        sortieBanner.raycastTarget = false;
#if LAST_SOLDIER_RUSTORE
        RuStoreMenu.Frame(panel);
#endif
        sortieHint = Instantiate(arenaHint, panel);
        sortieHint.name = "SortieObjective";
        var rect = sortieHint.rectTransform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(12, 1); rect.offsetMax = new Vector2(-12, -1);
        sortieHint.alignment = TextAlignmentOptions.Center;
        sortieHint.margin = Vector4.zero;
        sortieHint.color = new Color32(252, 246, 224, 255);
        sortieHint.raycastTarget = false;
        sortieHint.enableAutoSizing = true;
        sortieHint.fontSizeMin = 17; sortieHint.fontSizeMax = 30;
        sortieHint.gameObject.SetActive(true);
        GameLocalization.Protect(sortieHint);
        sortiePointer = new GameObject("SortieDirection", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        sortiePointer.rectTransform.SetParent(parent, false);
        sortiePointer.rectTransform.sizeDelta = new Vector2(42, 42);
        sortiePointer.sprite = Resources.Load<Sprite>("Sorties/Pointer");
        sortiePointer.preserveAspect = true; sortiePointer.raycastTarget = false; sortiePointer.enabled = false;
        if (sortie == Sortie.Breach)
        {
            var outline = sortiePointer.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(12, 25, 21, 245);
            outline.effectDistance = new Vector2(3, -3);
        }
    }

    private void RefreshSortieHud()
    {
#if LAST_SOLDIER_RUSTORE
        if (sortie == Sortie.Siege) SetGiantHud(!arenaCleared && siegeBoss != null);
#endif
        string objective;
        string counter;
        float progress;
        if (arenaCleared)
        {
            objective = SortieCompletionText();
            if (sortieBanner != null)
            {
                sortieBanner.rectTransform.anchorMin = new Vector2(.24f, .795f);
                sortieBanner.rectTransform.anchorMax = new Vector2(.76f, .89f);
            }
            counter = GameLocalization.Text("В лагерь"); progress = 1;
        }
        else if (sortie == Sortie.Siege && siegeBreak)
        {
            float left = Mathf.Max(0, nextReinforcement - Time.time);
            objective = "Перерыв";
            counter = $"0:{Mathf.CeilToInt(left):00}";
            progress = 1 - left / WaveConfig.DefaultBreakDuration;
        }
        else if (sortie == Sortie.Siege)
        {
            objective = siegeBoss != null ? siegeBoss.Hint : "Уничтожь всех врагов";
            counter = siegeBoss != null ? siegeBoss.Health + " HP" : siegeWave + "/15";
            progress = siegeBoss != null ? siegeBoss.Fraction : siegeWave / 15f;
        }
        else if (Rift)
        {
            objective = sortie == Sortie.Ice ? "Разбей ледяные кристаллы" : "Разбей кристаллы разлома";
            int broken = 0;
            foreach (var crystal in sortieTargets) if (!crystal.gameObject.activeSelf) broken++;
            counter = broken + "/" + sortieTargets.Count; progress = (float)broken / sortieTargets.Count;
        }
        else if (Delivery)
        {
            objective = carrying ? "Отнеси ящик к знамени" : "Подбери ящик с припасами";
            if (sortie == Sortie.Gifts) objective = carrying ? "Отнеси подарок под ёлку" : "Подбери подарок";
            counter = delivered + "/" + sortieTargets.Count; progress = (float)delivered / sortieTargets.Count;
        }
        else if (Campfire)
        {
            objective = "Держись у костра и отгоняй врагов";
            if (sortie == Sortie.Embers) objective = delivered == 0 ? "Защити первый костёр" : "Защити второй костёр";
            counter = Mathf.FloorToInt(signalTime) + "/" + FireDuration; progress = signalTime / FireDuration;
        }
        else
        {
            objective = shaula != null && shaula.IsMirrorStunned ? "Шаула оглушена! Бей по панцирю" : "Направь луч Шаулы в кристалл";
            counter = sortie == Sortie.Weekly ? FormatRaceTime(Mathf.FloorToInt(weeklyElapsed * 1000f)) : GameLocalization.Text("Босс");
            if (sortie == Sortie.Weekly) objective = GameLocalization.Text(WeeklyRule(weeklyContract)) + " · " + GameLocalization.Text(objective);
            progress = 0;
        }
        if (waveNumberText != null) waveNumberText.text = GameLocalization.Text(SortieTitle(sortie));
        if (waveTimerText != null) waveTimerText.text = counter;
        if (waveTimerImage != null) { waveTimerImage.fillAmount = Mathf.Clamp01(progress); waveTimerImage.color = new Color32(112, 211, 182, 255); }
        if (sortieHint != null) sortieHint.text = arenaCleared ? objective : GameLocalization.Text(objective);
    }

    private string SortieCompletionText()
    {
        if (sortie == Sortie.Weekly)
        {
            string time = string.Format(GameLocalization.Text("Победа за {0}"), FormatRaceTime(weeklyResultMs));
            int best = WeeklyBest(weeklyContract);
            return time + "\n" + (best > 0 ? string.Format(GameLocalization.Text("Личный рекорд: {0}"), FormatRaceTime(best))
                : GameLocalization.Text("Возвращайся в лагерь через портал"));
        }
        if (IsWinter(sortie))
            return string.Format(GameLocalization.Text("+{0} снежинок"), WinterFestival.Reward(sortie)) + "\n" +
                GameLocalization.Text(WinterFestival.Toys == 4 ? "Открыт облик «Полярная звезда»" : "Возвращайся в лагерь через портал");
        string completed = GameLocalization.Text("Вылазка завершена");
        if (sortieClearCoins < 0 || IsVeteranSortie)
        {
            string title = sortieClearCoins >= 0 ? GameLocalization.Text("Получена нашивка «Страж разлома»") : completed;
            return title + "\n" + GameLocalization.Text("Возвращайся в лагерь через портал");
        }

        string reward = sortieClearCoins > 0 ? string.Format(GameLocalization.Text("+{0} монет"), sortieClearCoins) : completed;
        string next = GameLocalization.Text(SortieTitle((Sortie)((int)sortie + 1)));
        return reward + "\n" + string.Format(GameLocalization.Text("Открыта вылазка «{0}»"), next);
    }

    private void PointToSortieTarget(Transform target)
    {
        if (sortieCamera == null || target == null)
        {
            sortiePointer.enabled = false;
            return;
        }
        bool crystal = (Rift || IsWinter(sortie) && sortie != Sortie.Siege) && !arenaCleared;
        Vector3 projected = sortieCamera.WorldToScreenPoint(target.position);
        Vector2 point = projected;
        Rect safe = Screen.safeArea;
        float inset = Mathf.Min(safe.width, safe.height) * .06f;
        // Keep the larger marker in the playfield, away from the status counters and touch controls.
        Rect area = crystal
            ? new Rect(safe.xMin + safe.width * .2f, safe.yMin + safe.height * .30f, safe.width * .60f, safe.height * .43f)
            : new Rect(safe.position + Vector2.one * inset, safe.size - Vector2.one * (2f * inset));
        Vector2 half = area.size * .5f;
        Vector2 delta = point - area.center;
        float ratio = Mathf.Max(Mathf.Abs(delta.x) / Mathf.Max(1, half.x), Mathf.Abs(delta.y) / Mathf.Max(1, half.y));
        sortiePointer.enabled = projected.z > 0f && (crystal || ratio > 1f);
        if (!sortiePointer.enabled) return;

        var canvas = sortiePointer.canvas;
        var rect = sortiePointer.rectTransform;
        Vector2 marker = area.center + delta / Mathf.Max(1f, ratio);
        float size = 42f;
        if (crystal)
        {
            float gap = CrystalArrowSize * canvas.scaleFactor * .58f + safe.height * .035f;
            Vector2 above = point + Vector2.up * gap, below = point - Vector2.up * gap;
            if (area.Contains(above)) marker = above;
            else if (area.Contains(below)) marker = below;
            else marker = area.center + Vector2.ClampMagnitude(marker - area.center, Mathf.Max(0f, delta.magnitude - gap));

            if (pointedCrystal != target)
            {
                crystalArrowPulseUntil = pointedCrystal == null ? 0f : Time.unscaledTime + CrystalArrowPulse;
                pointedCrystal = target;
            }
            size = CrystalArrowSize * Mathf.SmoothStep(1f, 1.24f, (crystalArrowPulseUntil - Time.unscaledTime) / CrystalArrowPulse);
        }
        rect.sizeDelta = Vector2.one * size;
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)rect.parent, marker,
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var position))
            rect.position = position;
        Vector2 direction = point - marker;
        rect.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }
}
