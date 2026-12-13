using UnityEngine;
using Prefs = RedefineYG.PlayerPrefs;

public partial class WaveSpawner
{
    public const int SiegeFinal = 15;
    WaveConfig SiegeEnemies(int wave) => waves[Mathf.Min(waves.Count - 1, (wave - 1) / 2)];
    const string ChestWave = "ArenaWinterChest", SiegeCheckpoint = "ArenaWinterWave";
    float FireDuration => sortie == Sortie.Embers ? 15 : SignalDuration;
    int siegeWave, siegeRemaining;
    bool siegeBreak;
    FrostGiant siegeBoss;
    public bool Blizzard => siegeBoss != null && siegeBoss.Fraction <= 1f / 3;
    Transform snowChest;
    float chestNotice;

#if LAST_SOLDIER_RUSTORE
    // The siege counter doubles as the giant's HP bar. Return it to its
    // original position on victory, teleport or a switch to another arena.
    (Vector2 anchor, Vector2 pivot, Vector2 position)? waveHudHome;
    void SetGiantHud(bool fighting)
    {
        if (waveHudPanel == null) return;
        var panel = (RectTransform)waveHudPanel.transform;
        if (fighting)
        {
            waveHudHome ??= (panel.anchorMin, panel.pivot, panel.anchoredPosition);
            RuStoreMenu.PlaceBossHud(panel, 0, safeParent: true);
        }
        else if (waveHudHome.HasValue)
        {
            var home = waveHudHome.Value;
            panel.anchorMin = panel.anchorMax = home.anchor;
            panel.pivot = home.pivot;
            panel.anchoredPosition = home.position;
            waveHudHome = null;
        }
    }
#endif

    void BeginWinter(Vector2 center)
    {
        switch (sortie)
        {
            case Sortie.Gifts:
                sortiePost = PlaceSortieProp("Fir", center);
                WinterWorld.TrimTree(sortiePost);
                foreach (var p in new[] { new Vector2(-12, 6), new Vector2(11, 9), new Vector2(3, -12) })
                    sortieTargets.Add(PlaceSortieProp("Present", center + p));
                break;
            case Sortie.Embers:
                foreach (var p in new[] { new Vector2(-10, -5), new Vector2(9, 8) })
                    sortieTargets.Add(PlaceSortieProp("Beacon", center + p));
                sortiePost = sortieTargets[0];
                break;
            case Sortie.Ice:
                foreach (var p in new[] { new Vector2(-11, 8), new Vector2(10, 9), new Vector2(10, -9), new Vector2(-10, -8) })
                {
                    var stone = CreateRiftCrystal(sortieWorld, center + p, arenaPlayer, this);
                    stone.GetComponent<SpriteRenderer>().sprite = WinterWorld.Art("Ice");
                    sortieTargets.Add(stone.transform);
                }
                break;
            case Sortie.Siege:
                siegeBreak = false;
                siegeWave = Mathf.Clamp(Prefs.GetInt(SiegeCheckpoint, 1), 1, SiegeFinal);
                siegeRemaining = 3 + siegeWave / 3;
                spawnBag.Clear();
                break;
        }
    }

    void UpdateSiege()
    {
        activeEnemies.RemoveAll(e => e == null || !e.activeInHierarchy);
        if (siegeBoss != null)
        {
            if (siegeBoss.Health <= 0) { FinishSortie(); return; }
            siegeBoss.Tick();
        }
        else if (!siegeBreak && siegeWave < SiegeFinal && siegeRemaining == 0 && activeEnemies.Count == 0)
        {
            siegeWave++;
            Prefs.SetInt(SiegeCheckpoint, siegeWave);
            GameProgress.RequestSave();
            spawnBag.Clear();
            siegeRemaining = 3 + siegeWave / 3;
            siegeBreak = true;
            nextReinforcement = Time.time + WaveConfig.DefaultBreakDuration;
            nextHint = 0;
        }
        else if (Time.time >= nextReinforcement)
        {
            if (siegeBreak) { siegeBreak = false; nextHint = 0; }
            if (siegeWave == SiegeFinal)
            {
                Vector3 center = GetComponent<Collider2D>().bounds.center;
                center.z = sortieEntry.z;
                if (TrySafeSpawn(center, out var pos))
                {
                    var giant = PlaceSortieProp("Giant", pos);
                    siegeBoss = giant.gameObject.AddComponent<FrostGiant>();
                    siegeBoss.Init(arenaPlayer, SummonSnowman);
                    activeEnemies.Add(giant.gameObject);
                    nextHint = 0;
                }
            }
            else if (siegeRemaining > 0)
            {
                if (SpawnEnemy(SiegeEnemies(siegeWave))) siegeRemaining--;
                nextReinforcement = Time.time + .55f;
            }
        }
        if (Time.unscaledTime >= nextHint)
        {
            RefreshSortieHud();
            nextHint = Time.unscaledTime + .1f;
        }
    }

    void SummonSnowman(Vector3 pos)
    {
        if (activeEnemies.Count >= 6 || slimeBossEscortPrefab == null) return;
        var minion = Instantiate(slimeBossEscortPrefab, pos, Quaternion.identity);
        if (!RegisterSpawnedEnemy(minion)) { Destroy(minion); return; }
        var image = minion.GetComponentInChildren<SpriteRenderer>();
        if (image == null) return;
        var animator = minion.GetComponentInChildren<Animator>();
        if (animator != null) animator.enabled = false;
        image.sprite = WinterWorld.Art("Snowling");
    }

    void SpawnWinterChest(int waveIndex)
    {
        RemoveWinterChest();
        if (!crimsonArena && waveIndex == 0) Prefs.DeleteKey(ChestWave);
        if (crimsonArena || tutorialWave || !WinterFestival.Winter || waveIndex % 3 != 2
            || Prefs.GetInt(ChestWave, 0) == waveIndex + 1) return;
        if (arenaPlayer == null) arenaPlayer = FindObjectOfType<PlayerController>();
        Vector3 point = GetComponent<Collider2D>().bounds.center;
        point.x += waveIndex % 2 == 0 ? 3f : -3f;
        point.z = transform.position.z;
        snowChest = PlaceProp("WinterChest", transform, point, arenaPlayerSprite);
        snowChest.localScale = Vector3.one * .55f;
    }

    void UpdateWinterChest()
    {
        if (snowChest == null) return;
        if (chestNotice > 0)
        {
            if (Time.time >= chestNotice) RemoveWinterChest();
            else snowChest.position += Vector3.up * Time.deltaTime;
            return;
        }
        if (arenaPlayer == null || arenaPlayer.hp <= 0 || !WinterFestival.Ready ||
            Vector2.Distance(arenaPlayer.transform.position, snowChest.position) > 1.35f) return;
        Prefs.SetInt(ChestWave, currentWaveIndex + 1);
        WinterFestival.OpenChest();
        snowChest.GetComponent<SpriteRenderer>().sprite = WinterWorld.Art("Flake");
        chestNotice = Time.time + .85f;
        GameProgress.SaveNow();
    }
    void RemoveWinterChest()
    {
        if (snowChest != null) Destroy(snowChest.gameObject);
        snowChest = null;
        chestNotice = 0;
    }
}
