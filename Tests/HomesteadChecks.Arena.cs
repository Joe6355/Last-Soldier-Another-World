#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class HomesteadChecks
{
    public static void Arena() => Begin("arena");

    // Progression check, not a balance test. Use the game's hit dispatcher on
    // spawned enemies. Never set a wave, skip a break or call CompleteWave.
    static IEnumerator NoTrading()
    {
        int skills = market.DashLevel + market.InstinctLevel;
        long revision = market.Revision;
        var original = JsonUtility.ToJson(home.Layout);
        var stats = Object.FindObjectOfType<Stats>();
        int completed = stats.completedWaves;
        Expect(skills == 0 && market.Fresh == 0 && Key("LastDash") == null, "No camp purchases or learned skills");
        Warp(new Vector2(13.58f, .69f));
        yield return 7;
        var arena = WaveSpawner.ActiveArena;
        Expect(arena != null && !arena.IsCrimson && arena.CurrentWaveNumber == 1, "Started via standard portal");
        var targets = new List<MonoBehaviour>();
        var seen = new HashSet<int>();
        var guard = Member<TouchControl>(touch, "shield");
        var stick = Member<TouchControl>(touch, "movement");
        Vector2 centre = arena.GetComponent<Collider2D>().bounds.center;
        stick.OnPointerDown(Pointer(stick, 6, Vector2.zero));
        int wave = 0, potions = hero.PotionCount;
        float began = Time.time;
        try
        {
            Time.captureFramerate = 24;
            Time.timeScale = 2;
            while (!arena.IsArenaCleared)
            {
                if (hero.hp <= 0 || WaveSpawner.ActiveArena != arena || home.AtHome ||
                    market.Revision != revision || Time.timeScale == 0 || Time.time - began > 4500)
                    throw new InvalidOperationException("Progress stopped " + wave + " HP " + hero.hp + " time " + Time.time +
                        " hero " + hero.transform.position + " potions " + hero.PotionCount +
                        " pause " + Time.timeScale + " targets " + targets.Count + " first " + (targets.Count > 0 ? targets[0]?.name : ""));
                if (arena.IsCombatActive ? !touch.ShieldHeld && hero.ShieldValue > hero.ShieldMaxValue * .7f : touch.ShieldHeld)
                {
                    guard.OnPointerDown(Pointer(guard, 4, Vector2.zero));
                    guard.OnPointerUp(Pointer(guard, 4, Vector2.zero));
                }
                float phase = (Time.time - began) * .65f;
                Vector2 aim = centre + new Vector2(Mathf.Cos(phase), Mathf.Sin(phase)) * 4f;
                stick.OnDrag(Pointer(stick, 6, (aim - (Vector2)hero.transform.position).normalized * 90));
                if (hero.hp <= hero.maxHp - hero.PotionHealAmount) hero.UseHealingPotion();
                if (arena.CurrentWaveNumber != wave)
                {
                    Expect(arena.CurrentWaveNumber == wave + 1 && Key("Arrange") == null && Key("LastDash") == null &&
                        !home.HasDialog && !home.IsDashing && market.DashLevel + market.InstinctLevel == 0,
                        "Entered wave " + arena.CurrentWaveNumber + " HP " + hero.hp + " potions " +
                        hero.PotionCount + " elapsed " + (Time.time - began));
                    wave = arena.CurrentWaveNumber;
                }
                if (arena.IsCombatActive)
                {
                    arena.FillArenaTargets(targets, hero.transform.position, 250);
                    if (arena.IsFinalBossWave)
                    {
                        foreach (var field in new[] { "bossWave10", "bossWave15" })
                        {
                            var obj = Member<GameObject>(arena, field);
                            if (obj == null || !obj.activeInHierarchy) continue;
                            var boss = ArrowDef.FindEnemy(obj.transform);
                            if (boss != null && !targets.Contains(boss)) targets.Add(boss);
                        }
                    }
                    foreach (var enemy in targets)
                    {
                        if (enemy == null || !enemy.isActiveAndEnabled) continue;
                        int id = enemy.GetInstanceID();
                        if (!seen.Add(id) || Time.frameCount % 8 == 0)
                            ArrowDef.DamageEnemy(enemy, 100000, enemy.CompareTag("HolyEnemy"));
                    }
                }
                yield return 1;
            }
        }
        finally
        {
            stick.OnPointerUp(Pointer(stick, 6, Vector2.zero));
            Time.timeScale = 1;
            Time.captureFramerate = 0;
        }
        yield return 6;
        Expect(wave == WaveSpawner.NormalWaveLimit && stats.completedWaves == completed + wave &&
            market.Revision == revision && !home.HasDialog, "Victory and counter after " + wave + " waves. Spawned targets " +
            seen.Count + ", potions used " + (potions - hero.PotionCount));
        Shot("arena-cleared");
        hero.TeleportPlayerHome();
        yield return 12;
        Expect(home.AtHome && Key("Arrange") != null && market.Revision == revision && market.Seeds == 3 &&
            market.Fresh == 0 && JsonUtility.ToJson(home.Layout) == original && Key("LastDash") == null,
            "Still no market progress on return");
    }
}
#endif
