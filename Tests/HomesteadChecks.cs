#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using YG;
using Prefs = RedefineYG.PlayerPrefs;
using Object = UnityEngine.Object;

// Stage with LocalizationChecks.cs in an isolated Android copy's Assets/Editor folder.
// Never invoke the fixture against the working Editor save.
[InitializeOnLoad]
public static partial class HomesteadChecks
{
    const string Flag = "LastSoldier.Homestead.Play";
    static string Root => Environment.GetEnvironmentVariable("HOMESTEAD_ARTIFACTS");
    static string Task => SessionState.GetString(Flag, "");
    static readonly List<string> notes = new List<string>();
    static IEnumerator routine;
    static int afterFrame, warnings;
    static double deadline, heartbeat;
    static bool ending;
    static string runtimeError;
    static PlayerController hero;
    static MobileControls touch;
    static Ui ui;
    static Camera view;
    static HomesteadChecks() { if (!string.IsNullOrEmpty(Task)) Attach(); }
    public static void Baseline() => Begin("before");
    static void Begin(string mode)
    {
        if (!Application.isBatchMode || !Directory.Exists(Root) ||
            !File.Exists("Builds/.homestead-disposable") ||
            EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android ||
            PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android) != "com.joe6355.lastsoldier.rustore")
            throw new InvalidOperationException("Use an isolated RuStore Android test project");
        SessionState.SetString(Flag + ".org", PlayerSettings.companyName);
        SessionState.SetString(Flag + ".app", PlayerSettings.productName);
        PlayerSettings.companyName = "LastSoldierCampQA";
        var profile = Path.Combine(Root, "log/week-profile.txt");
        bool restore = mode == "week" || mode == "again";
#if LAST_SOLDIER_RUSTORE_QA
        if (mode == "admin" || mode == "admin-again")
        {
            profile = Path.Combine(Root, "log/admin-profile.txt");
            restore = mode == "admin-again";
        }
#endif
        string name = restore ? File.ReadAllText(profile) : "Disposable" + Guid.NewGuid().ToString("N");
        if (!name.StartsWith("Disposable") || !Guid.TryParseExact(name.Substring(10), "N", out _))
            throw new InvalidOperationException("Invalid disposable profile");
        PlayerSettings.productName = name;
        if (mode == "skills") File.WriteAllText(profile, name);
#if LAST_SOLDIER_RUSTORE_QA
        if (mode == "admin") File.WriteAllText(profile, name);
#endif
        var info = YG2.infoYG;
        info.Authorization.authorized = false;
        info.Simulation.pauseOnFocusGame = false;
        info.Storage.saveLocal = false;
        info.Storage.saveCloud = true;
        File.WriteAllText("Assets/PluginYourGames/Editor/SavesEditorYG2.guest.json", "{}");
        EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity");
        SessionState.SetString(Flag, mode);
        Attach();
        EditorApplication.EnterPlaymode();
    }

    static void Attach()
    {
        deadline = EditorApplication.timeSinceStartup + 540;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        Application.logMessageReceived -= Log;
        Application.logMessageReceived += Log;
    }

    static void Log(string text, string stack, LogType type)
    {
        if (type == LogType.Error && stack.Contains("YG.EditorScr.Server/<ReadFileFromURL>") &&
            (text.StartsWith("Server info request") || text.StartsWith("The information for the PluginYG2 was not uploaded")))
        { warnings++; return; }
        // Exiting from inside a physics or a video callback can deadlock the editor.
        if (runtimeError == null && (type == LogType.Assert || type == LogType.Exception || type == LogType.Error))
            runtimeError = text + "\n" + stack;
    }

    static void Tick()
    {
        if (ending) return;
        if (runtimeError != null) { End(false, runtimeError); return; }
        if (EditorApplication.timeSinceStartup > deadline) { End(false, "Timeout"); return; }
        if (EditorApplication.isPaused && warnings > 0) EditorApplication.isPaused = false;
        if (EditorApplication.timeSinceStartup >= heartbeat)
        {
            heartbeat = EditorApplication.timeSinceStartup + 5;
            File.WriteAllText(Path.Combine(Root, "log/current.txt"), Task + " " + SceneManager.GetActiveScene().name +
                " frame=" + Time.frameCount + " ready=" + GameProgress.IsReady + " " + notes.LastOrDefault());
        }
        if (!EditorApplication.isPlaying) return;
        Application.runInBackground = true;
        if (!GameProgress.IsReady || Time.frameCount < afterFrame) return;
        try
        {
            if (routine == null) routine = Steps();
            if (!routine.MoveNext()) { End(true, "Complete"); return; }
            afterFrame = Time.frameCount + Math.Max(1, Convert.ToInt32(routine.Current));
        }
        catch (Exception e) { End(false, e.ToString()); }
    }

    static void End(bool pass, string text)
    {
        if (ending) return;
        ending = true;
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Log;
        string id = Task;
        SessionState.EraseString(Flag);
        File.WriteAllText(Path.Combine(Root, id + ".txt"), (pass ? "PASS" : "FAIL") + "\n" + text +
            "\nVendor update warnings " + warnings + "\n" + string.Join("\n", notes));
        PlayerSettings.companyName = SessionState.GetString(Flag + ".org", "");
        PlayerSettings.productName = SessionState.GetString(Flag + ".app", "");
        EditorApplication.Exit(pass ? 0 : 1);
    }

    static void Expect(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
        notes.Add(message);
    }

    static void Shot(string name, int width = 1280, int height = 720, Action verify = null)
    {
        Directory.CreateDirectory(Path.Combine(Root, "screens"));
        LocalizationChecks.CaptureView(Path.Combine(Root, "screens", name + ".png"), width, height, verify);
        notes.Add(name + " " + width + "x" + height + " hero=" + hero.transform.position +
            " camera=" + view.transform.position + " zoom=" + view.orthographicSize + " coins=" + hero.totalCoins);
    }

    static partial void Configure(ref IEnumerator steps);
    static IEnumerator Steps()
    {
        YG2.envir.isMobile = true;
        RuStoreMenu.SetInterfaceScale(1f);
        bool restore = Task == "week" || Task == "again";
#if LAST_SOLDIER_RUSTORE_QA
        restore |= Task == "admin-again";
#endif
        if (!restore)
        {
            Prefs.SetFloat("PlayerHP", 100);
            Prefs.SetInt("PlayerDeathPending", 0);
            Prefs.SetInt("ArenaRunActive", 0);
            Prefs.SetInt("GuidedTutorial.v1.Done", 1);
            Prefs.SetInt("GuidedTutorial.v1.ArenaDone", 1);
            Prefs.SetInt("Coins", 2040);
            if (Task == "arena") Prefs.SetInt("potionCount", 600);
            Prefs.SetInt("Winter2027.Weather", 1);
            Prefs.SetString("ArrowCounts", "30,17,30,5");
            GameProgress.SaveNow();
        }
        if (Task != "before") SetClock();
        yield return 6;
        Object.FindObjectOfType<MainMenuController>().Play();
        while (SceneManager.GetActiveScene().name != "SampleScene") yield return 1;
        yield return 8;
        BindGame();
        foreach (var guide in Object.FindObjectsOfType<TipsManager>()) guide.SkipGuide();
        ui.StartGame();
        hero.TeleportPlayerHome();
        yield return 75;
        Expect(touch.UseTouch && ui != null && view != null && (restore || hero.totalCoins == 2040),
            "Loaded existing camp, " + hero.totalCoins + " coins, mobile controls");
        if (Task == "before")
        {
            Shot("before");
            Probe();
            var trader = Object.FindObjectOfType<Shop>();
            hero.transform.position = trader.transform.position + Vector3.down * .6f;
            yield return 60;
            trader.OpenShop();
            yield return 6;
            Shot("before-shop");
            yield break;
        }
        IEnumerator extra = null;
        Configure(ref extra);
        Expect(extra != null, "Scenario registered");
        while (extra.MoveNext()) yield return extra.Current;
    }

    static void BindGame()
    {
        hero = Object.FindObjectOfType<PlayerController>();
        ui = Object.FindObjectOfType<Ui>();
        touch = Object.FindObjectOfType<MobileControls>();
        view = Camera.main;
    }

    static void Probe()
    {
        var items = new List<string>();
        items.Add("Gameplay " + hero.transform.position + " " + view.transform.position + " cameraSize=" + view.orthographicSize);
        foreach (var p in Object.FindObjectsOfType<Portal>())
            items.Add("Portal " + p.name + " at " + p.transform.position + " to " + p.linkedPortal.position + " + " + p.offset);
        foreach (var map in Object.FindObjectsOfType<Tilemap>())
        {
            var r = map.GetComponent<TilemapRenderer>();
            items.Add("Map " + map.name + " " + map.cellBounds + " " + map.localBounds + " @ " + map.transform.position
                + " cell=" + map.layoutGrid.cellSize + " scale=" + map.transform.lossyScale +
                " spriteHome=" + map.GetSprite(map.WorldToCell(hero.transform.position))?.name +
                " origin=" + map.GetSprite(map.WorldToCell(Vector3.zero))?.name +
                " layer=" + r.sortingLayerName + "," + r.sortingOrder + " material=" + r.sharedMaterial.name);
        }
        foreach (var col in Object.FindObjectsOfType<Collider2D>().OrderBy(c=>c.name))
            if (col.bounds.min.x < 31 && col.bounds.max.x > -31)
                items.Add("Collider " + col.name + " " + col.GetType().Name + " layer=" + LayerMask.LayerToName(col.gameObject.layer)
                    + " tag=" + col.tag + " trigger=" + col.isTrigger + " " + col.bounds);
        foreach (var sr in Object.FindObjectsOfType<SpriteRenderer>().OrderBy(c=>c.name))
            if (Mathf.Abs(sr.transform.position.x)<29 && !sr.name.Contains("Snow"))
                items.Add("Sprite " + sr.name + " " + sr.sprite?.name + " " + sr.bounds + " z=" + sr.transform.position.z
                    + " sort=" + sr.sortingLayerName + "," + sr.sortingOrder + " mat=" + sr.sharedMaterial?.name);
        foreach (var c in Object.FindObjectsOfType<Canvas>().Where(c=>c.isRootCanvas))
            items.Add("Canvas " + c.name + " sort=" + c.sortingOrder + " mode=" + c.renderMode);
        File.WriteAllLines(Path.Combine(Root, "probe/scene.txt"),items);
        var target = view.GetComponent<Cinemachine.CinemachineBrain>();
        var position = view.transform.position;
        float zoom = view.orthographicSize;
        target.enabled = false;
        view.transform.position = new Vector3(0,0,view.transform.position.z);
        view.orthographicSize = 22;
        Shot("before-overview",2160,1620);
        view.transform.position = position;
        view.orthographicSize = zoom;
        target.enabled = true;
    }
}
#endif
