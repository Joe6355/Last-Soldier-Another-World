#if LAST_SOLDIER_RUSTORE && LAST_SOLDIER_RUSTORE_QA
using System.Collections.Generic;
using UnityEngine;
using Prefs = RedefineYG.PlayerPrefs;

public partial class WaveSpawner
{
    public string QaLineup(int number, bool siege)
    {
        if (siege && number == SiegeFinal) return "Морозный исполин и снеговики";
        if (!siege)
        {
            switch (number)
            {
                case 10: return "Король слизней и свита";
                case 15: return "Ассасин";
                case 20: return "Шаула";
                case NormalWaveLimit: return "Король слизней, Ассасин и Шаула";
            }
        }
        var config = siege ? SiegeEnemies(number) : waves[number - 1];
        var names = new List<string>();
        void Add(int index)
        {
            if (index < 0 || index >= enemyPrefabs.Count || enemyPrefabs[index] == null) return;
            string name = enemyPrefabs[index].name switch
            {
                "SlimeMini" => "Малый слизень", "SlimeTrue" => "Слизень", "HolySlime" => "Красный слизень",
                "Bomber" => "Подрывник", "SceletSheld" => "Щитоносец", "SceletMag" => "Маг",
                "HealerEnemy" => "Лекарь", "HolyOrc" => "Орк", "HolyGhost" => "Призрак",
                _ => enemyPrefabs[index].name
            };
            if (!names.Contains(name)) names.Add(name);
        }
        if (!siege && number >= 5 && config.enemyTypes != null && config.enemyTypes.Length > 0)
            foreach (int i in config.enemyTypes) Add(i);
        else
            for (int i = config.minDifficulty; i <= config.maxDifficulty; i++) Add(i);
        if (!siege && number >= regularBossFirstWave) names.Add("Мини-боссы");
        return string.Join(" · ", names);
    }

    public bool QaLaunch(int number, bool siege, PlayerController hero)
    {
        if (crimsonArena || !GameProgress.IsReady || GameProgress.IsArenaDemo || YG.YG2.isPauseGame || YG.YG2.nowAdsShow
            || TipsManager.IsGuideActive || TipsManager.HasUnfinishedTraining || hero == null || hero.IsAwaitingRevive
            || hero.hp <= 0 || waves.Count == 0 || number < 1 || number > (siege ? SiegeFinal : Mathf.Min(waves.Count, NormalWaveLimit)))
            return false;
        var entrance = ArenaEntrance();
        if (entrance == null || entrance.linkedPortal == null) return false;

        // Leave the previous fight without awarding completion or keeping its attack timers.
        if (ActiveArena != null) ActiveArena.AbandonRun();
        entrance.MoveTraveller(hero.transform);
        arenaPlayer = hero;
        if (siege)
        {
            Prefs.SetInt(SiegeCheckpoint, number);
            StartSortie(Sortie.Siege, false);
        }
        else
        {
            ActiveArena = this;
            playerInsideZone = true;
            crimsonCycle = 0;
            currentWaveIndex = number - 1;
            ShowSpawnerUI();
            StartWave(currentWaveIndex);
        }
        GameProgress.SaveNow();
        return true;
    }
}
#endif
