using UnityEngine;

public partial class Ui
{
    AudioClip standardMenuTheme, winterTheme;
    bool winterMusic;
    float nextSeasonCheck;

    void UpdateWinterMusic()
    {
#if LAST_SOLDIER_RUSTORE
        if (!GameProgress.IsReady || Time.unscaledTime < nextSeasonCheck) return;
        nextSeasonCheck = Time.unscaledTime + .5f;
        bool active = WinterFestival.Winter;
        // Use the existing crossfade so the weekly boss can always take priority.
        if (playerController != null && !isMenuOpen && Time.timeScale > 0 && winterTheme != null)
        {
            bool playBells = active && (WaveSpawner.ActiveArena == null || WaveSpawner.IsWinter(WaveSpawner.CurrentSortie));
            if (playBells && encounterClip == null) SetBossMusic(winterTheme);
            else if (!playBells && encounterClip == winterTheme) SetBossMusic(null);
        }
        if (active == winterMusic) return;
        winterMusic = active;
        if (active && winterTheme == null) winterTheme = Resources.Load<AudioClip>("WinterBells");
        if (winterTheme == null || menuMusic == null) return;
        if (active) standardMenuTheme = menuMusic.clip;
        bool playing = menuMusic.isPlaying;
        menuMusic.clip = active ? winterTheme : standardMenuTheme;
        if (playing) menuMusic.Play();
#endif
    }
}
