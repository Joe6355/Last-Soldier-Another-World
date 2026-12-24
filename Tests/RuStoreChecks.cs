#if LAST_SOLDIER_RUSTORE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using YandexMobileAds;
using YandexMobileAds.Base;
using YG;

// Runs in the isolated worktree with a disposable Editor save, not on a phone.
[InitializeOnLoad]
public static class RuStoreChecks
{
    const string Flag = "LastSoldier.RuStoreChecks";
    const BindingFlags Fields = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly List<string> checks = new List<string>();
    static int phase, frame, coins, merchantReward;
    static double deadline;
    static PlayerController player;
    static Ui ui;
    static GameMonetization monetization;
    static RewardedAd ad;
    static object client;
    static bool resultCompleted, siegeMarkerChecked;
    static int editorUpdateWarnings, editorAutoResumes;
    static double nextHeartbeat;
    static GameMonetization.CoinsRewardResult result;
    static string previousCompany, previousProduct;
    static string layoutKey;
    static float layoutX, layoutY;
    const string StatusLayoutKey = "MobileControls.v2.CombatStatus";
    static Vector2 statusPositionInMenu;
    static Vector4[] mainNavigationSlots;
    static Vector2 mainNavigationResolution;
    static float mainNavigationMatch;
    static RuStoreChecks() { if (SessionState.GetBool(Flag, false)) Attach(); }
    public static void Run() => Run(false);
    public static void RunHudProfile() => Run(true);
    public static void RunGameplayChecks() => Run(false, true);
    public static void RunCrossbowChecks() => Run(false, sorties: true, crossbow: true);
    public static void RunSortieChecks() => Run(false, sorties: true);
    public static void RunWinterChecks() => Run(false, sorties: true, winter: true);
    private static void Run(bool hudProfile, bool gameplayOnly = false, bool sorties = false, bool winter = false, bool crossbow = false)
    {
        SessionState.SetBool(Flag + ".crossbow", crossbow);
        SessionState.SetBool(Flag + ".winter", winter);
        SessionState.SetBool(Flag + ".hudProfile", hudProfile);
        SessionState.SetBool(Flag + ".gameplayOnly", gameplayOnly);
        SessionState.SetBool(Flag + ".sorties", sorties);
        YandexBuild.PrepareRuStoreControlsPreview();
        previousCompany = PlayerSettings.companyName; previousProduct = PlayerSettings.productName;
        SessionState.SetString(Flag + ".company", previousCompany); SessionState.SetString(Flag + ".product", previousProduct);
        PlayerSettings.companyName = "LastSoldierRuStoreValidation";
        // A prior death or arena checkpoint can otherwise suppress the tutorial under test.
        PlayerSettings.productName = "RuStoreValidation_" + Guid.NewGuid().ToString("N");
        var info = YG2.infoYG;
        info.Authorization.authorized = false; info.Simulation.pauseOnFocusGame = false;
        info.Storage.saveLocal = false; info.Storage.saveCloud = true;
        string editorFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(info));
        string save = Path.Combine("Assets/PluginYourGames/Editor", "SavesEditorYG2.guest.json");
        if (File.Exists(save)) File.WriteAllText(save, "{}");
        EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity");
        SessionState.SetBool(Flag, true); Attach(); EditorApplication.EnterPlaymode();
    }
    static void Attach()
    {
        deadline = EditorApplication.timeSinceStartup + 420;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        Application.logMessageReceived -= Log; Application.logMessageReceived += Log;
    }
    static void Log(string message, string stack, LogType type)
    {
        // The vendor's Editor-only update checker is unrelated to the running game.
        // Keep all runtime errors fatal; only this exact external update check is excluded.
        if (type == LogType.Error && stack.Contains("YG.EditorScr.Server/<ReadFileFromURL>")
            && (message.StartsWith("Server info request failed:") || message.StartsWith("Server info request error:")
                || message == "The information for the PluginYG2 was not uploaded due to a lack of Internet or an incorrect URL."))
        { editorUpdateWarnings++; return; }
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) Finish(false, message + "\n" + stack);
    }
    static void Tick()
    {
        if (EditorApplication.timeSinceStartup >= nextHeartbeat)
        {
            Directory.CreateDirectory("Builds/RuStoreValidation");
            File.WriteAllText("Builds/RuStoreValidation/editor-check-state.txt", "phase=" + phase + "; frame=" + Time.frameCount
                + "; playing=" + EditorApplication.isPlaying + "; paused=" + EditorApplication.isPaused + "; vendorWarnings=" + editorUpdateWarnings
                + "; focused=" + Application.isFocused + "; background=" + Application.runInBackground);
            nextHeartbeat = EditorApplication.timeSinceStartup + 10;
        }
        if (EditorApplication.isPaused && editorUpdateWarnings > 0)
        { editorAutoResumes++; EditorApplication.isPaused = false; }
        // RenderTexture captures must not stop subsequent Play Mode frames when the batch Editor loses focus.
        if (Application.isBatchMode && EditorApplication.isPlaying) Application.runInBackground = true;
        if (EditorApplication.timeSinceStartup > deadline) { Finish(false, "Timeout at phase " + phase); return; }
        if (!EditorApplication.isPlaying || !GameProgress.IsReady || Time.frameCount < frame) return;
        try
        {
            if (phase >= 80) { CheckWinter(); return; }
            if (phase >= 20 && SessionState.GetBool(Flag + ".crossbow", false)) { CheckCrossbow(); return; }
            if (phase >= 20) { CheckSorties(); return; }
            switch (phase)
            {
                case 0:
                    YG2.envir.isMobile = true;
                    RuStoreMenu.SetInterfaceScale(1f);
                    if (SessionState.GetBool(Flag + ".sorties", false))
                    {
                        // Model an existing camp save, even if the previous test ended on the defeat screen.
                        RedefineYG.PlayerPrefs.SetFloat("PlayerHP", 100);
                        RedefineYG.PlayerPrefs.SetInt("PlayerDeathPending", 0);
                        RedefineYG.PlayerPrefs.SetInt("ArenaRunActive", 0);
                        RedefineYG.PlayerPrefs.SetInt("GuidedTutorial.v1.Done", 1);
                        RedefineYG.PlayerPrefs.SetInt("GuidedTutorial.v1.ArenaDone", 1);
                        RedefineYG.PlayerPrefs.DeleteKey("GarrisonSorties.Cleared");
                        RedefineYG.PlayerPrefs.DeleteKey("Achievement.WeeklyWins");
                        RedefineYG.PlayerPrefs.DeleteKey("Achievement.Claims1");
                        RedefineYG.PlayerPrefs.DeleteKey("GarrisonWeekly.BestMs");
                        if (SessionState.GetBool(Flag + ".crossbow", false))
                        {
                            RedefineYG.PlayerPrefs.SetInt("Winter2027.Items", 1 << (int)WinterFestival.Item.Scout);
                            RedefineYG.PlayerPrefs.SetInt("Winter2027.Skin", 1);
                            RedefineYG.PlayerPrefs.SetInt("Winter2027.Weather", 1);
                        }
                        GameProgress.SaveNow();
                    }
                    if (SessionState.GetBool(Flag + ".hudProfile", false) || SessionState.GetBool(Flag + ".gameplayOnly", false)
                        || SessionState.GetBool(Flag + ".sorties", false))
                    {
                        if (SessionState.GetBool(Flag + ".winter",false))
                        {
                            foreach(var k in new[]{"Tree","Skin","Snow","Items","Earned","LastDay","Visits","Chests"})
                                RedefineYG.PlayerPrefs.DeleteKey("Winter2027."+k);
                            RedefineYG.PlayerPrefs.SetInt("Winter2027.Weather",1);
                            GameProgress.SetLocalNickname("Солдат");
                            GameProgress.SaveNow();
                            WinterShot("menu");
                            Click("RuStoreBannerSafeContent","Winter2027");
                        }
                        else if (SessionState.GetBool(Flag + ".sorties", false)) Click("RuStoreBannerSafeContent", "GarrisonSorties");
                        else UnityEngine.Object.FindObjectOfType<MainMenuController>().Play();
                        phase = 11; break;
                    }
                    UnityEngine.PlayerPrefs.DeleteKey("LastSoldier.RuStore.PrivacyNotice.v1");
                    Check(!YG2.player.auth, "Start as guest without requiring sign-in");
                    Check(!RuStoreMenu.IsOverlayOpen, "Startup has no forced document modal");
                    Call(RuStoreAds.Instance, "Update");
                    Check(Get<bool>(RuStoreAds.Instance, "initialized"), "Contextual ads initialize without a removed notice gate");
                    RuStoreMenu.OpenAbout();
                    Check(Time.timeScale == 0 && AudioListener.pause, "About dialog pauses combat and sound");
                    var documents = GameObject.Find("RuStoreDialog/Panel/Scroll/Documents").GetComponent<TMP_Text>();
                    Check(documents.text.Contains("dudin1918@mail.ru") && documents.text.Contains("CC BY") && !documents.richText,
                        "About includes the offline data policy and original attribution as plain text");
                    Capture("about-ru.png");
                    Click("RuStoreDialog", "CloseAbout");
                    Check(!RuStoreMenu.IsOverlayOpen && !UnityEngine.PlayerPrefs.HasKey("LastSoldier.RuStore.PrivacyNotice.v1"),
                        "About closes without inventing a privacy acknowledgement");
                    GameProgress.BeginAuthorization();
                    Check(!GameProgress.AuthPending && GameProgress.IsReady && !YG2.player.auth, "Disabled sign-in leaves the local game ready");
                    var menu = UnityEngine.Object.FindObjectOfType<MainMenuController>();
                    Check(!Get<Button>(menu, "authButton").gameObject.activeSelf && !Get<Button>(menu, "ratingButton").gameObject.activeSelf,
                        "Sign-in and shared leaderboard buttons are absent from the first release");
                    CheckLocalNickname(menu.gameObject.scene);
                    CheckMenuControlsSave();
                    Capture("menu-local.png");
                    CheckMenuLayouts(menu.gameObject.scene, menu.SettingsPanel, menu.ShowSettings, menu.CloseSettings);
                    RuStoreMenu.OpenNickname();
                    var keyboardInput = GameObject.Find("RuStoreDialog/Panel/Nickname").GetComponent<TMP_InputField>();
                    keyboardInput.text = "Проверка клавиатуры";
                    keyboardInput.onSubmit.Invoke(keyboardInput.text);
                    Check(RuStoreMenu.IsOverlayOpen && keyboardInput.isActiveAndEnabled
                        && GameProgress.LocalNickname == keyboardInput.text,
                        "Native keyboard submit saves the name without disabling TMP inside its callback");
                    phase = 10; frame = Time.frameCount + 2; break;
                case 10:
                    Check(!RuStoreMenu.IsOverlayOpen, "Keyboard-submitted name dialog closes on the following frame");
                    UnityEngine.Object.FindObjectOfType<MainMenuController>().Play(); phase = 1; frame = Time.frameCount + 8; break;
                case 11:
                    if (SceneManager.GetActiveScene().name != "SampleScene") return;
                    phase = 1; frame = Time.frameCount + 8; break;
                case 1:
                    if (SceneManager.GetActiveScene().name != "SampleScene") return;
                    player = UnityEngine.Object.FindObjectOfType<PlayerController>();
                    ui = UnityEngine.Object.FindObjectOfType<Ui>();
                    monetization = UnityEngine.Object.FindObjectOfType<GameMonetization>();
                    var gameplayControls = UnityEngine.Object.FindObjectOfType<MobileControls>();
                    if (SessionState.GetBool(Flag + ".winter",false)) { phase=80; break; }
                    if (SessionState.GetBool(Flag + ".sorties", false))
                    {
                        Check(ui.IsMenuOpen && GameObject.Find("RuStoreDialog/Panel/Breach/Launch") != null,
                            "Title menu opens the mission list in the paused gameplay scene");
                        Click("RuStoreDialog", "CloseSorties");
                        ui.StartGame();
                        foreach (var guide in UnityEngine.Object.FindObjectsOfType<TipsManager>()) guide.SkipGuide();
                        ui.StartGame();
                        player.TeleportPlayerHome();
                        coins = player.totalCoins;
                        StartSortieFromMenu(WaveSpawner.Sortie.Breach);
                        if (SessionState.GetBool(Flag + ".crossbow", false))
                            Set(WaveSpawner.ActiveArena, "nextReinforcement", Time.time + 30);
                        phase = 20; frame = Time.frameCount + 8; break;
                    }
                    if (SessionState.GetBool(Flag + ".gameplayOnly", false))
                    {
                        foreach (var guide in UnityEngine.Object.FindObjectsOfType<TipsManager>()) guide.SkipGuide();
                        ui.StartGame();
                        // Tutorial replay requires camp, even after an interrupted combat test.
                        if (WaveSpawner.ActiveArena != null) player.TeleportPlayerHome();
                        CheckGameplayChanges(gameplayControls);
                        Finish(true, "Mob drops, HUD refresh, separate scales, merchant layouts and HUD microbenchmark passed"); break;
                    }
                    if (SessionState.GetBool(Flag + ".hudProfile", false))
                    {
                        foreach (var guide in UnityEngine.Object.FindObjectsOfType<TipsManager>()) guide.SkipGuide();
                        ui.StartGame();
                        MeasureHud(gameplayControls);
                        Finish(true, "HUD allocation and CPU microbenchmark completed in disposable Editor profile"); break;
                    }
                    Check(Mathf.Approximately(Get<Slider>(gameplayControls, "sizeSlider").value, 1.1f)
                        && Mathf.Approximately(Get<Slider>(gameplayControls, "opacitySlider").value, .73f),
                        "Gameplay loads appearance saved by the main-menu controls editor");
                    var movement = Get<RectTransform[]>(gameplayControls, "editableControls")[0];
                    var area = Get<RectTransform>(gameplayControls, "safeArea");
                    Check(Mathf.Abs(movement.anchoredPosition.x / area.rect.width - layoutX) < .001f
                        && Mathf.Abs(movement.anchoredPosition.y / area.rect.height - layoutY) < .001f,
                        "Gameplay uses the exact normalized layout saved in the main menu");
                    var statusBounds = ScreenBounds(Get<RectTransform>(gameplayControls, "combatStatus"));
                    Check(Vector2.Distance(new Vector2(statusBounds.xMin / Screen.width, statusBounds.yMax / Screen.height),
                        statusPositionInMenu) <= .002f, "Gameplay displays the status where it was dragged in the main menu");
                    foreach (var guide in UnityEngine.Object.FindObjectsOfType<TipsManager>()) guide.SkipGuide();
                    ui.StartGame();
                    ui.ToggleMenu();
                    Check(!Get<Button>(ui, "ratingButton").gameObject.activeSelf, "Pause menu hides the shared leaderboard entry");
                    ui.ShowRating();
                    Check(!Get<GameObject>(ui, "ratingPanel").activeSelf, "Pause menu cannot reopen the disabled shared leaderboard");
                    CheckMenuLayouts(ui.gameObject.scene, ui.SettingsPanel, ui.ShowSettings, ui.CloseSettings);
                    ui.StartGame();
                    CheckGameplayChanges(gameplayControls);
                    Check(UnityEngine.Object.FindObjectOfType<MobileControls>().UseTouch, "Native mobile control layout remains available");
                    Capture("camp-mobile.png");
                    var merchant = UnityEngine.Object.FindObjectOfType<Shop>();
                    merchantReward = Get<int>(merchant, "videoCoinsReward");
                    Check(merchantReward == 1500, "Merchant offers 1500 coins for a video");
                    Call(merchant, "RefreshBonuses");
                    Check(Get<TMP_Text>(merchant, "bonusRewardText").text == $"+{merchantReward:N0} монет", "Bonus card shows the configured reward");
                    coins = player.totalCoins;
                    Set(RuStoreAds.Instance, "rewarded", null);
                    resultCompleted = false;
                    Check(monetization.RequestCoinsForVideo(player, merchantReward, (value, amount) => { result = value; resultCompleted = true; }), "Reward request enters the existing game callback path");
                    Check(resultCompleted && result == GameMonetization.CoinsRewardResult.Unavailable && !YG2.nowAdsShow && !YG2.isPauseGame,
                        "Unavailable ad releases SDK pause and reports failure without a fake video");
                    Check(player.totalCoins == coins, "Unavailable ad grants no coins");
                    Call(RuStoreAds.Instance, "LoadRewarded"); Next(); break;
                case 2:
                    ad = Get<RewardedAd>(RuStoreAds.Instance, "rewarded"); if (ad == null) return;
                    client = Get<object>(ad, "_client");
                    resultCompleted = false;
                    Check(monetization.RequestCoinsForVideo(player, merchantReward, (value, amount) => { result = value; resultCompleted = true; }), "Loaded rewarded ad is requested once");
                    // Native AdActivity can suspend Unity before its queued OnAdShown runs.
                    Set(RuStoreAds.Instance, "showDeadline", Time.unscaledTime - 1f);
                    Emit("OnAdShown", EventArgs.Empty);
                    Call(RuStoreAds.Instance, "Update");
                    Check(Get<RewardedAd>(RuStoreAds.Instance, "activeRewarded") == ad,
                        "Expired show deadline waits for queued SDK callbacks before cancelling a native ad");
                    Next(); break;
                case 3:
                    Check(Get<bool>(RuStoreAds.Instance, "adShown"), "Queued SDK shown callback survives an expired deadline on resume");
                    Check(YG2.isPauseGame && YG2.nowRewardAdv && AudioListener.pause, "Real adapter pauses gameplay while an ad is shown");
                    Emit("OnRewarded", new Reward(1, "reward")); Emit("OnRewarded", new Reward(1, "reward")); Next(); break;
                case 4:
                    Check(player.totalCoins == coins + 1500, "Duplicate vendor reward callbacks grant exactly one coin reward");
                    Emit("OnAdDismissed", EventArgs.Empty); Next(); break;
                case 5:
                    Check(resultCompleted && result == GameMonetization.CoinsRewardResult.Granted, "Dismissal completes the granted game reward");
                    Check(!YG2.nowAdsShow && !YG2.isPauseGame && !AudioListener.pause, "Ad dismissal restores normal gameplay and audio");
                    GameProgress.SaveNow();
                    Check(YG2.saves.intKeys.Contains("Coins") && YG2.saves.intValues[YG2.saves.intKeys.IndexOf("Coins")] == player.totalCoins, "Granted reward is in the saved progress");
                    Call(RuStoreAds.Instance, "LoadRewarded"); Next(); break;
                case 6:
                    ad = Get<RewardedAd>(RuStoreAds.Instance, "rewarded"); if (ad == null) return;
                    client = Get<object>(ad, "_client"); coins = player.totalCoins; resultCompleted = false;
                    monetization.RequestCoinsForVideo(player, merchantReward, (value, amount) => { result = value; resultCompleted = true; });
                    Emit("OnAdShown", EventArgs.Empty); Emit("OnAdDismissed", EventArgs.Empty); Next(); break;
                case 7:
                    Check(resultCompleted && result == GameMonetization.CoinsRewardResult.Cancelled && player.totalCoins == coins, "Closing before reward grants nothing and remains playable");
                    Call(RuStoreAds.Instance, "LoadRewarded"); Next(); break;
                case 8:
                    ad = Get<RewardedAd>(RuStoreAds.Instance, "rewarded"); if (ad == null) return;
                    resultCompleted = false;
                    monetization.RequestCoinsForVideo(player, merchantReward, (value, amount) => { result = value; resultCompleted = true; });
                    Call(RuStoreAds.Instance, "OnApplicationFocus", false);
                    Call(RuStoreAds.Instance, "OnApplicationPause", true);
                    Set(RuStoreAds.Instance, "showDeadline", Time.unscaledTime - 1f);
                    Call(RuStoreAds.Instance, "LateUpdate");
                    Check(Get<RewardedAd>(RuStoreAds.Instance, "activeRewarded") == ad,
                        "Native activity suspension does not consume the show timeout");
                    Call(RuStoreAds.Instance, "OnApplicationPause", false);
                    Call(RuStoreAds.Instance, "OnApplicationFocus", true);
                    Check(Get<float>(RuStoreAds.Instance, "showDeadline") > Time.unscaledTime,
                        "Returning from the native activity gives queued callbacks time to arrive");
                    Set(RuStoreAds.Instance, "showDeadline", Time.unscaledTime - 1f);
                    Call(RuStoreAds.Instance, "LateUpdate");
                    Check(resultCompleted && result == GameMonetization.CoinsRewardResult.Unavailable && player.totalCoins == coins
                        && !YG2.nowAdsShow && !YG2.isPauseGame, "Missing SDK response still times out without granting coins or leaving the game paused");
                    ui.ShowSettings();
                    GameLocalization.SetSelection("en");
                    RuStoreMenu.OpenAbout(); Capture("about-en.png"); RuStoreMenu.Close();
                    Check(ui.SettingsPanel.GetComponentsInChildren<Button>(true).All(button => button.name != "Privacy"
                        && button.name != "Support" && button.name != "AssetCredits"), "Separate privacy, support and credits buttons are absent");
                    GameLocalization.SetSelection("ru");
                    var demoSettings = UnityEngine.Object.Instantiate(RuStoreSettings.Load());
                    demoSettings.useTestAds = true;
                    bool rejected = false;
                    try { YandexBuild.ValidateRuStoreRelease(demoSettings); } catch (InvalidOperationException) { rejected = true; }
                    UnityEngine.Object.Destroy(demoSettings);
                    Check(rejected, "Production guard rejects vendor demo IDs");
                    Check(ui.SettingsPanel.GetComponentsInChildren<Button>(true).Count(button => button.name == "About") == 1,
                        "Settings have one compact document entry point");
                    Finish(true, "Local startup without forced documents, full-screen menus, profile controls, coin persistence and queued native ad callbacks passed with vendor Editor stubs; device results are recorded separately."); break;
            }
        }
        catch (Exception error) { Finish(false, "Phase " + phase + ": " + error); }
    }
    static void MeasureHud(MobileControls controls)
    {
        const int iterations = 10000;
        var rows = new List<string> { "method\titerations\tallocatedBytes\telapsedMs" };
        long allocationProbe = GC.GetAllocatedBytesForCurrentThread();
        var probe = new byte[1024]; GC.KeepAlive(probe);
        bool allocationsAvailable = GC.GetAllocatedBytesForCurrentThread() > allocationProbe;
        var statistics = UnityEngine.Object.FindObjectOfType<Stats>();
        foreach (var entry in new[] { (owner:(object)player, name:"UpdateHudValues"), (owner:(object)player, name:"UpdateCoinText"),
            (owner:(object)statistics, name:"UpdateUI"), (owner:(object)controls, name:"RefreshLayout") })
        {
            var method = entry.owner.GetType().GetMethod(entry.name, Fields);
            var action = (Action)Delegate.CreateDelegate(typeof(Action), entry.owner, method);
            for (int i = 0; i < 32; i++) action();
            var watch = new System.Diagnostics.Stopwatch();
            long before = GC.GetAllocatedBytesForCurrentThread();
            watch.Start(); for (int i = 0; i < iterations; i++) action(); watch.Stop();
            long allocated = allocationsAvailable ? GC.GetAllocatedBytesForCurrentThread() - before : -1;
            rows.Add(entry.name + "\t" + iterations + "\t" + allocated + "\t"
                + watch.Elapsed.TotalMilliseconds.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
        }
        Directory.CreateDirectory("Builds/RuStoreValidation");
        File.WriteAllLines("Builds/RuStoreValidation/hud-profile.tsv", rows);
    }
    static void StartSortieFromMenu(WaveSpawner.Sortie stage)
    {
        ui.ToggleMenu();
        var panel = Get<GameObject>(ui, "menuPanel");
        var missions = panel.GetComponentsInChildren<Button>().Single(b => b.name == "GarrisonSorties");
        if (stage == WaveSpawner.Sortie.Breach && WaveSpawner.ClearedSorties == 0)
        {
            var settings = panel.GetComponentsInChildren<Button>().Single(b => b.name == "Setings");
            Check(missions.GetComponentInChildren<TMP_Text>().fontSizeMax == settings.GetComponentInChildren<TMP_Text>().fontSizeMax,
                "Camp mission button uses the same readable type size as settings");
        }
        missions.onClick.Invoke();
        var launch = GameObject.Find("RuStoreDialog/Panel/" + stage + "/Launch").GetComponent<Button>();
        Check(launch.interactable, stage + " can be selected from camp");
        if (stage == WaveSpawner.Sortie.Breach && WaveSpawner.ClearedSorties == 0)
            Check(!GameObject.Find("RuStoreDialog/Panel/Veteran/Launch").GetComponent<Button>().interactable, "Veteran encounter is locked on old saves");
        launch.onClick.Invoke();
        Check(WaveSpawner.ActiveArena != null && WaveSpawner.ActiveArena.IsCombatActive && !ui.IsMenuOpen, stage + " enters combat");
    }

    static void MoveHero(Vector3 position)
    {
        position.z = player.transform.position.z;
        player.transform.position = position;
        var body = player.GetComponent<Rigidbody2D>();
        body.position = position; body.velocity = Vector2.zero;
        Physics2D.SyncTransforms();
    }

    static void ReloadSortie()
    {
        GameProgress.SaveNow();
        SceneManager.LoadScene("SampleScene");
        Next(); frame = Time.frameCount + 12;
    }

    static Color32 TileBackground(string name)
    {
        var tile = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Tile/" + name + ".asset");
        var sprite = tile.sprite;
        var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!sheet.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))))
                throw new InvalidDataException("Cannot read source image for " + name);
            var rect = sprite.rect;
            return sheet.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height)
                .GroupBy(pixel => (Color32)pixel).OrderByDescending(group => group.Count()).First().Key;
        }
        finally { UnityEngine.Object.DestroyImmediate(sheet); }
    }

    static void CheckSortieLayout(WaveSpawner arena, params Transform[] props)
    {
        for (int i = 0; i < props.Length; i++)
        {
            var prop = props[i];
            var size = prop.GetComponent<SpriteRenderer>().bounds.size;
            Check(size.x > 0 && size.y > 0 && Mathf.Max(size.x, size.y) <= .81f, prop.name + " uses the smaller world sprite");
            Check(arena.ContainsArenaPoint(prop.position, 4f), prop.name + " leaves room to move on all sides");
            for (int j = 0; j < i; j++)
                Check(Vector2.Distance(prop.position, props[j].position) >= 15f, props[j].name + " and " + prop.name + " are separated");
        }
    }

    static void CheckObjective(WaveSpawner arena, Transform destination, string hint)
    {
        Call(arena, "LateUpdate");
        var marker = Get<Image>(arena, "sortiePointer");
        Check(Get<TMP_Text>(arena, "sortieHint").text == GameLocalization.Text(hint), "Immediate objective: " + hint);
        if (destination == null)
        {
            Check(!marker.enabled, "No arrow covering combat inside the fire circle");
            return;
        }
        var point = (Vector2)Camera.main.WorldToScreenPoint(destination.position);
        var safe = Screen.safeArea;
        float unit = Mathf.Min(safe.width, safe.height);
        float inset = Mathf.Min(Mathf.Min(point.x - safe.xMin, safe.xMax - point.x),
            Mathf.Min(point.y - safe.yMin, safe.yMax - point.y)) / unit;
        Check(Get<Transform>(arena, "pointedObjective") == destination && !marker.raycastTarget &&
            marker.GetComponent<Outline>() == null, "Single unobstructive marker for " + destination.name);
        if (inset > .065f) Check(!marker.enabled, "No duplicate over a visible " + destination.name);
        if (inset < .035f) Check(marker.enabled, "Offscreen marker for " + destination.name);
        if (!marker.enabled) return;
        var toward = (Vector2)(destination.position - player.transform.position);
        float size = marker.rectTransform.rect.width * marker.canvas.scaleFactor / unit;
        Check(size >= .06f && size <= .075f && Vector2.Dot(marker.rectTransform.right, toward.normalized) > .98f,
            $"Compact arrow points to {destination.name}, projected size={size}, actual={marker.rectTransform.right}, expected={toward.normalized}");
    }

    static void CheckObjectiveLayout(WaveSpawner arena, string id)
    {
        Directory.CreateDirectory("Builds/RuStoreValidation/Previews");
        var camera = Camera.main;
        var before = camera.transform.position;
        var text = Get<TMP_Text>(arena, "sortieHint");
        string languageBefore = GameLocalization.Selection;
        try
        {
            camera.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, before.z);
            foreach (var language in new[] { "ru", "en" })
            {
                GameLocalization.SetSelection(language);
                Call(arena, "RefreshSortieHud");
                foreach (var size in new[] { new Vector2Int(854, 393), new Vector2Int(1024, 768) })
                {
                    string path = $"Builds/RuStoreValidation/Previews/objective-{id}-{language}-{size.x}.png";
                    LocalizationChecks.CaptureView(Path.GetFullPath(path), size.x, size.y, () =>
                    {
                        text.ForceMeshUpdate();
                        Check(text.textInfo.lineCount == 1 && !text.isTextOverflowing && text.fontSize >= 23f
                            && (language != "en" || !text.text.Any(c => c >= 'А' && c <= 'я')),
                            $"Readable {id} {language} {size} at {text.fontSize}: {text.text}");
                        var marker = Get<Image>(arena, "sortiePointer");
                        if (!marker.enabled) return;
                        var center = ScreenPoint(marker.rectTransform, Vector2.zero);
                        var soldier = (Vector2)camera.WorldToScreenPoint(player.transform.position);
                        Check(center.x >= size.x * .25f && center.x <= size.x * .75f && center.y >= size.y * .34f
                            && center.y <= size.y * .72f && Vector2.Distance(center, soldier) > size.y * .055f,
                            $"Arrow clears the controls and soldier at {size}: {center} / {soldier}");
                    });
                }
            }
        }
        finally
        {
            camera.transform.position = before;
            GameLocalization.SetSelection(languageBefore);
            Call(arena, "RefreshSortieHud");
            Call(arena, "LateUpdate");
        }
    }

    static void CheckLastEnemy(WaveSpawner arena, bool siege)
    {
        var enemies = Get<List<GameObject>>(arena, "activeEnemies");
        var enemy = enemies.First(e => e != null && e.activeInHierarchy);
        var position = enemy.transform.position;
        var camera = Camera.main;
        float depth = camera.WorldToScreenPoint(position).z;
        var heroStart = player.transform.position;
        var cameraStart = camera.transform.position;
        string counter = siege ? "siegeRemaining" : "enemiesSpawnedInWave";
        int saved = Get<int>(arena, counter);
        bool Visible()
        {
            Call(arena, "LateUpdate");
            var arrow = Get<Image>(arena, "sortiePointer");
            return arrow != null && arrow.enabled;
        }
        try
        {
            Set(arena, "activeEnemies", new List<GameObject> { enemy });
            // The western shore is already visible at the entrance. Put the
            // observer on the east side so a real land target can be offscreen.
            var middle = arena.GetComponent<Collider2D>().bounds.center;
            MoveHero(middle + Vector3.right * 10);
            camera.transform.position = new Vector3(middle.x + 10, middle.y, cameraStart.z);
            var opposite = new Vector3(middle.x - 10, middle.y, position.z);
            enemy.transform.position = opposite;
            Set(arena, counter, siege ? 1 : arena.EffectiveEnemyLimit - 1);
            Check(!Visible(), "No premature last-enemy marker between spawns");
            Set(arena, counter, siege ? 0 : arena.EffectiveEnemyLimit);
            Check(Visible() && enemy.transform.position == opposite,
                "Last enemy on the opposite bank marked, siege=" + siege + ", enemy=" + enemy.transform.position);
            var marker = Get<Image>(arena, "sortiePointer");
            Check(marker.rectTransform.right.x < -.98f && !marker.raycastTarget, "Last enemy indicated on the left");
            if (!siege)
            {
                string path = Path.GetFullPath("Builds/RuStoreValidation/Previews/objective-last-enemy-854.png");
                LocalizationChecks.CaptureView(path, 854, 393, () =>
                {
                    var hud = Get<RectTransform>(UnityEngine.Object.FindObjectOfType<MobileControls>(), "combatStatus");
                    var center = ScreenPoint(marker.rectTransform, Vector2.zero);
                    Check(marker.enabled && center.x - marker.rectTransform.rect.width * marker.canvas.scaleFactor * .5f
                        > ScreenBounds(hud).xMax, "Last enemy arrow clears the health bars on narrow phones");
                });
            }
            enemy.transform.position = camera.ViewportToWorldPoint(new Vector3(.3f, .4f, depth));
            Check(!Visible(), "Arrow disappears as soon as the last enemy is on screen");
        }
        finally
        {
            enemy.transform.position = position;
            camera.transform.position = cameraStart;
            MoveHero(heroStart);
            Set(arena, counter, saved);
            Set(arena, "activeEnemies", enemies);
            Call(arena, "LateUpdate");
        }
    }

    static void CheckSortieResultLayout(WaveSpawner arena, string russian, string english)
    {
        Directory.CreateDirectory("Builds/RuStoreValidation/Previews");
        var text = Get<TMP_Text>(arena, "sortieHint");
        var banner = (RectTransform)text.transform.parent;
        var waveHud = Get<GameObject>(arena, "waveHudPanel").GetComponent<RectTransform>();
        string languageBefore = GameLocalization.Selection;
        try
        {
            foreach (string language in new[] { "ru", "en" })
            {
                GameLocalization.SetSelection(language);
                Call(arena, "RefreshSortieHud");
                Check(text.text == (language == "ru" ? russian : english), "First-clear result is localized in " + language);
                foreach (var size in new[] { new Vector2Int(854, 393), new Vector2Int(2400, 1080) })
                {
                    string path = "Builds/RuStoreValidation/Previews/sortie-result-" + WaveSpawner.CurrentSortie + "-" + language + "-" + size.x + ".png";
                    LocalizationChecks.CaptureView(Path.GetFullPath(path), size.x, size.y, () =>
                    {
                        text.ForceMeshUpdate();
                        Check(text.textInfo.lineCount == 2 && !text.isTextOverflowing && text.fontSize >= 24f,
                            "Both result lines are readable at " + size + " in " + language);
                        var bannerBounds = ScreenBounds(banner);
                        var waveBounds = ScreenBounds(waveHud);
                        Check(!bannerBounds.Overlaps(waveBounds) && !text.raycastTarget && !banner.GetComponent<Image>().raycastTarget,
                            "The result leaves counters and touch input clear at " + size + ": " + bannerBounds + " / " + waveBounds);
                    });
                }
            }
        }
        finally
        {
            GameLocalization.SetSelection(languageBefore);
            Call(arena, "RefreshSortieHud");
        }
    }

    static void CheckSortieBackupMigration()
    {
        const string owner = "sortie-backup-check";
        const string backupKey = "LastSoldier.Progress.v1." + owner;
        var backup = new SavesYG { ownerId = owner, progressVersion = 1, idSave = 7 };
        backup.intKeys.Add("Coins"); backup.intValues.Add(120);
        backup.intKeys.Add("ArenaSortieFirstClearCoins"); backup.intValues.Add(-1);
        var readBackup = typeof(GameProgress).GetMethod("ReadBackup", BindingFlags.Static | BindingFlags.NonPublic);
        try
        {
            UnityEngine.PlayerPrefs.SetString(backupKey, JsonUtility.ToJson(backup));
            var restored = (SavesYG)readBackup.Invoke(null, new object[] { owner });
            Check(restored != null && restored.idSave == 7 && restored.intKeys.SequenceEqual(new[] { "Coins" })
                && restored.intValues.SequenceEqual(new[] { 120 }), "A cold read recovers a 1.1.5 backup with an empty sortie result");
            backup.intValues[0] = -1;
            UnityEngine.PlayerPrefs.SetString(backupKey, JsonUtility.ToJson(backup));
            Check(readBackup.Invoke(null, new object[] { owner }) == null, "Backup migration still rejects invalid wallet data");
        }
        finally { UnityEngine.PlayerPrefs.DeleteKey(backupKey); }
    }

    static void WinterShot(string id)
    {
        const string folder = "Builds/RuStoreValidation/Winter";
        Directory.CreateDirectory(folder);
        foreach (var size in new[] {new Vector2Int(1920,1080),new Vector2Int(1024,768)})
            LocalizationChecks.CaptureView(Path.GetFullPath(folder + "/" + id + "-" + size.x + ".png"),size.x,size.y,() =>
            {
                var dialog = GameObject.Find("RuStoreDialog");
                if (dialog == null) return;
                foreach (var text in dialog.GetComponentsInChildren<TMP_Text>())
                    Check(!text.isTextOverflowing, id + " fits " + text.text);
            });
    }
    static void CheckWinterCaps(WaveSpawner arena)
    {
        var root = new GameObject("WinterCostumeChecks");
        var prefabs = Get<List<GameObject>>(arena, "enemyPrefabs");
        var cam = Camera.main;
        var center = cam.transform.position;
        center.z = player.transform.position.z;
        int count = 0;
        for (int i = 0; i < prefabs.Count; i++)
        {
            var prefab = prefabs[i];
            var source = prefab.GetComponent<SpriteRenderer>();
            var sample = new GameObject(prefab.name, typeof(SpriteRenderer));
            sample.transform.SetParent(root.transform, false);
            sample.transform.position = center + new Vector3((i - 4) * 2.4f, 3f);
            var sr = sample.GetComponent<SpriteRenderer>();
            sr.sprite = source.sprite;
            sr.sortingOrder = 20;
            sr.sortingLayerID = player.GetComponent<SpriteRenderer>().sortingLayerID;
            sample.transform.localScale = Vector3.one * (1.45f / sr.sprite.bounds.size.y);
            WinterCap.Dress(sample);
            bool eligible = prefab.name == "SlimeTrue" || prefab.name == "SlimeMini" || prefab.name == "SceletSheld"
                || prefab.name == "HolySlime" || prefab.name == "HolyOrc";
            var cap = sample.GetComponent<WinterCap>();
            Check((cap != null) == eligible, "Cap eligibility " + sample.name);
            if (!eligible) continue;
            var hat = sample.transform.Find("Cap").GetComponent<SpriteRenderer>();
            var animator = prefab.GetComponent<Animator>();
            foreach (var clip in animator.runtimeAnimatorController.animationClips.Distinct())
            {
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip).Where(b => b.propertyName == "m_Sprite"))
                foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                {
                    sr.sprite = key.value as Sprite;
                    if (sr.sprite == null || sr.sprite.name.Contains("Defeat")) continue;
                    sr.flipX = false; Call(cap, "LateUpdate");
                    float x = hat.transform.localPosition.x;
                    Check(hat.enabled && hat.transform.localPosition.y > 0 && (!sample.name.Contains("Sheld") || x < 0),
                        "Cap on head " + sr.sprite.name + " " + sr.sprite.rect + " " + hat.transform.localPosition);
                    sr.flipX = true; Call(cap, "LateUpdate");
                    Check(hat.flipX && Mathf.Approximately(x, -hat.transform.localPosition.x), "Cap mirrored " + sr.sprite.name);
                    count++;
                }
            }
            sr.sprite = source.sprite;
            sr.flipX = false; Call(cap, "LateUpdate");
        }
        Check(count >= 30, "Checked animated cap frames " + count);
        WinterShot("qa-heads");
        UnityEngine.Object.Destroy(root);
    }

    static void CheckWinterCamp()
    {
        var animals = UnityEngine.Object.FindObjectsOfType<Animals>();
        Check(animals.Length > 0 && animals.All(a => a.GetComponents<Collider2D>().All(c => !c.enabled || c.isTrigger)),
            "Camp animals only have proximity triggers");
        Check(animals.Any(a => Vector2.Distance(Get<Vector2>(a,"home"), a.transform.position) > .05f), "Pasture movement");
        var world = player.GetComponent<WinterWorld>();
        Call(world, "Refresh");
        WinterFestival.Wear(1);
        Call(world, "Refresh");
        var hatSprite = Get<SpriteRenderer>(world, "hat");
        var soldier = player.GetComponent<SpriteRenderer>().sprite;
        Check(hatSprite.sprite.name == "ScoutCap" && hatSprite.transform.localPosition == Vector3.zero
            && hatSprite.sprite.rect.size == soldier.rect.size && hatSprite.sprite.pivot == soldier.pivot
            && hatSprite.sprite.pixelsPerUnit == soldier.pixelsPerUnit,
            "Soldier cap shares the top-down sprite frame");
        WinterFestival.Wear(2);
        Call(world, "Refresh");
        Check(animals.All(a => a.GetComponent<WinterCap>() != null), "All farm animals have caps");
        var samples = new GameObject("AnimalFrameTest");
        int row = 0;
        foreach (var group in animals.GroupBy(a => a.GetComponent<Animator>().runtimeAnimatorController))
        {
            int column = 0;
            foreach (var clip in group.Key.animationClips.Distinct().OrderBy(c => c.name))
            foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip).Where(b => b.propertyName == "m_Sprite"))
            foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
            {
                var sample = new GameObject(clip.name, typeof(SpriteRenderer));
                sample.transform.SetParent(samples.transform);
                var sr = sample.GetComponent<SpriteRenderer>();
                sr.sprite = (Sprite)key.value;
                sr.sortingOrder = 20;
                sr.flipX = column % 2 == 1;
                sample.transform.position = Camera.main.transform.position + new Vector3((column++ - 4) * 2.1f, 3f - row * 2.6f, 6);
                sample.transform.localScale = Vector3.one * (1.7f / sr.sprite.bounds.size.x);
                WinterCap.Dress(sample);
                var hat = sample.transform.Find("Cap")?.GetComponent<SpriteRenderer>();
                Check(hat != null && hat.enabled && hat.flipX == sr.flipX &&
                    (hat.transform.localPosition.x > 0) == sr.flipX, "Animal head and mirror " + sr.sprite.name);
            }
            row++;
        }
        Check(row == 3, "Sheep, cattle and chickens");
        WinterShot("qa-farm");
        samples.SetActive(false);
        UnityEngine.Object.Destroy(samples);
        WinterFestival.ToggleWeather();
        Call(world, "Refresh");
        Check(animals.All(a => !a.transform.Find("Cap").GetComponent<SpriteRenderer>().enabled), "Summer hides animal caps");
        WinterFestival.ToggleWeather();
        Call(world, "Refresh");
        Check(animals.All(a => a.GetComponents<WinterCap>().Length == 1), "No duplicate hats after weather change");
    }

    static void CheckShore()
    {
        var zones = UnityEngine.Object.FindObjectsOfType<DeadZone>().Where(z => Get<WaveSpawner>(z,"arenaOwner") == null).ToArray();
        var barriers = zones.Select(z => z.GetComponent<BoxCollider2D>()).Where(b => b != null).ToArray();
        Check(barriers.Length == 8 && barriers.All(b => b.enabled && !b.isTrigger && b.attachedRigidbody != null
            && b.attachedRigidbody.simulated && b.attachedRigidbody.bodyType == RigidbodyType2D.Static),
            "All eight immovable shore barriers are solid, simulated and static");
        var water = zones.Single(z => z.GetComponent<Tilemap>() != null);
        var map = GameObject.Find("Barear (1)").GetComponent<Tilemap>();
        var deep = water.GetComponent<Tilemap>();
        var land = GameObject.Find("Ground").GetComponent<Tilemap>();
        var trigger = player.GetComponents<Collider2D>().First(c => c.isTrigger);
        var body = player.GetComponent<Rigidbody2D>();
        var start = player.transform.position;
        var originalHp = player.hp;
        void Place(Vector3 point)
        {
            player.transform.position = new Vector3(point.x, point.y, start.z);
            body.position = point;
            Physics2D.SyncTransforms();
        }
        var stay = typeof(DeadZone).GetMethod("OnTriggerStay2D", Fields);
        void Contact(DeadZone zone) => stay.Invoke(zone, new object[] {trigger});
        Set(player, "invulnerableUntil", 0f);
        Set(player, "shieldActive", false);
        Set(water, "nextDamage", 0f);
        int tested = 0;
        var poison = typeof(PlayerController).GetMethod("OnTriggerEnter2D", Fields);
        foreach (var zone in zones.Where(z => z.CompareTag("Poison")))
            poison.Invoke(player, new object[] {zone.GetComponent<Collider2D>()});
        Check(player.hp == originalHp, "Water boxes never apply poison");
        // Test the playable shore, not the out-of-bounds boxes behind the solid camp walls.
        var originalMode = Physics2D.simulationMode;
        float originalRotation = body.rotation;
        var oldVelocity = body.velocity;
        var shore = map.GetComponent<Collider2D>();
        var solid = player.GetComponents<Collider2D>().First(c => !c.isTrigger);
        int pickupOnly = 0;
        try
        {
            Physics2D.simulationMode = SimulationMode2D.Script;
            foreach (var cell in map.cellBounds.allPositionsWithin)
            {
                if (cell.x < 70 || cell.x > 112 || cell.y < -3 || cell.y > 27 || !map.HasTile(cell)) continue;
                foreach (var step in new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right })
                {
                    if (!land.HasTile(cell + step) || map.HasTile(cell + step)) continue;
                    var center = map.GetCellCenterWorld(cell);
                    Place(center + (Vector3)step * .56f);
                    foreach (var zone in zones) Contact(zone);
                    tested++;

                    // The pickup box extends further than the body toward the water.
                    body.velocity = Vector2.zero;
                    body.rotation = Vector2.SignedAngle(Vector2.up, (Vector3)step);
                    Place(center + (Vector3)step * .80f);
                    Physics2D.Simulate(.02f);
                    Physics2D.Simulate(.02f);
                    if (trigger.IsTouching(shore) && !solid.IsTouching(shore)) pickupOnly++;
                    Check(player.hp == originalHp, "Dry player took no damage at " + cell + " towards " + step);
                }
            }
        }
        finally
        {
            Physics2D.simulationMode = originalMode;
            body.rotation = originalRotation;
            body.velocity = oldVelocity;
            Place(start);
        }
        Check(tested > 60 && pickupOnly > 60 && player.hp == originalHp,
            $"Dry shoreline contacts {tested}, pickup only {pickupOnly}, HP {player.hp}");
        Vector3? submerged = null;
        foreach (var c in deep.cellBounds.allPositionsWithin)
        {
            if (c.x <= 75 || c.x >= 105 || c.y <= -6 || c.y >= 35 || !deep.HasTile(c)) continue;
            if (!water.GetComponent<Collider2D>().OverlapPoint(deep.GetCellCenterWorld(c))) continue;
            submerged = deep.GetCellCenterWorld(c);
            break;
        }
        Check(submerged.HasValue, "Found a deep water contact");
        Place(submerged.Value);
        Contact(water); Contact(water);
        Check(player.hp == originalHp - water.damage, "Actual water damages only once per contact interval, HP " + player.hp);
        player.hp = originalHp;
        var red = WaveSpawner.FindArena(true);
        var sea = red.transform.root.GetComponentInChildren<DeadZone>();
        var island = GameObject.Find("CrimsonGround").GetComponent<Tilemap>();
        Set(red, "playerInsideZone", true);
        Set(red, "isWaveActive", true);
        int corners = 0;
        foreach (var cell in island.cellBounds.allPositionsWithin)
        {
            if (!island.HasTile(cell)) continue;
            Vector3 point = island.GetCellCenterWorld(cell) + new Vector3(.43f, .43f);
            if (red.ContainsArenaPoint(point)) continue;
            Place(point);
            Call(sea, "LateUpdate");
            corners++;
            Check(player.hp == originalHp && Vector2.Distance(player.transform.position, point) < .02f,
                "Dry tile outside red polygon " + cell);
        }
        Check(corners > 0, "Exercised visible red arena corners");
        Place(red.GetComponent<Collider2D>().bounds.center + Vector3.right * 29);
        Call(sea, "LateUpdate");
        Check(player.hp == originalHp - sea.damage && red.ContainsArenaPoint(player.transform.position),
            "Beyond red shoreline: one hit and return to land");
        Set(red, "playerInsideZone", false);
        Set(red, "isWaveActive", false);
        Place(start);
        player.hp = originalHp;
        Set(player, "invulnerableUntil", Time.time + 300f);
    }

    static void CheckWinter()
    {
        var arena = WaveSpawner.FindArena(false);
        var targets = Get<List<Transform>>(arena, "sortieTargets");
        void Focus(string name, Vector3 position)
        {
            var camera = Camera.main;
            Vector3 old = camera.transform.position;
            position.z = old.z;
            camera.transform.position = position;
            Call(arena, "LateUpdate");
            WinterShot(name);
            camera.transform.position = old;
        }
        void LaunchJob(WaveSpawner.Sortie type)
        {
            player.TeleportPlayerHome();
            Check(arena.LaunchSortie(type, player), "Launch " + type);
            Set(player, "invulnerableUntil", Time.time + 300f);
        }
        void Move(Transform target)
        {
            player.transform.position = target.position;
            player.GetComponent<Rigidbody2D>().position = target.position;
            Physics2D.SyncTransforms();
        }
        void CheckAttack(FrostGiant giant, int stage, float impact, int count)
        {
            void Advance(float dt) => typeof(FrostGiant).GetMethod("AdvanceCast",Fields).Invoke(giant, new object[] {dt});
            Advance(3f);
            var center = arena.GetComponent<Collider2D>().bounds.center;
            center.z = player.transform.position.z;
            giant.transform.position = center - 3 * Vector3.right;
            player.transform.position = center + 2 * Vector3.right;
            player.GetComponent<Rigidbody2D>().position = player.transform.position;
            var aim = player.transform.position;
            var hp = player.hp;
            Set(player, "invulnerableUntil", 0f);
            Call(giant, "BeginCast");
            Call(arena, "RefreshSortieHud");
            Check(Get<int>(giant,"strikeCount") == count, "Giant phase " + stage + " pattern " + Get<int>(giant,"strikeCount"));
            Advance(impact - .16f);
            Check(player.hp == hp, "No damage during wind-up " + stage);
            Focus("qa-windup-" + stage, center);
            if (stage == 2) player.transform.position = aim - Vector3.right * 1.25f;
            Advance(.21f);
            Focus("qa-impact-" + stage, center);
            Advance(.4f);
            if (stage == 3) Focus("qa-shards", center);
            Advance(1.5f);
            Check(player.hp == hp - (stage == 2 ? 0 : 8 + stage * 2), "Locked strike or dodge " + stage + " hp " + player.hp);
            Check(Get<int>(giant,"strikeCount") == 0, "Ice FX released " + stage);
            player.hp = hp;
            Set(player, "invulnerableUntil", Time.time + 300f);
        }
        switch (phase)
        {
            case 80:
                Check(Stats.Achievements.Count == 66, "56 old and 10 new achievements");
                Check(Resources.Load<AudioClip>("WinterBells") != null && Resources.Load<Shader>("WinterGround") != null, "Winter media");
                Check(GameObject.Find("RuStoreDialog/Panel/LaunchGifts") != null,"Winter hub opens from title");
                WinterShot("jobs");
                Click("RuStoreDialog","SnowCalendar"); WinterShot("calendar");
                Click("RuStoreDialog","DailyGift");
                Check(WinterFestival.Balance == 10 && !WinterFestival.Claim(), "No double daily");
                for (int i=1;i<14;i++)
                {
                    RedefineYG.PlayerPrefs.SetInt("Winter2027.LastDay",WinterFestival.Today-1);
                    Check(WinterFestival.Claim(),"Claim day "+(i+1));
                }
                Check(WinterFestival.Visits==14 && !WinterFestival.Claim(),"Calendar capped");
                Click("RuStoreDialog","SnowShop"); WinterShot("shop");
                foreach (WinterFestival.Item item in Enum.GetValues(typeof(WinterFestival.Item)))
                    Check(WinterFestival.Buy(item) && !WinterFestival.Buy(item),"Single purchase "+item);
                WinterFestival.Wear(1);
                Click("RuStoreDialog","SnowMissions");
                Click("RuStoreDialog","LaunchGifts");
                Check(WaveSpawner.CurrentSortie==WaveSpawner.Sortie.Gifts, "Launch through actual button");
                Next(); break;
            case 81:
                Check(targets.Count==3,"3 presents");
                player.transform.position = targets[0].position + new Vector3(-2,-2,0);
                Focus("presents", targets[0].position + new Vector3(-1,-1,0));
                foreach(var t in targets)
                {
                    Move(t); Call(arena,"UpdateSortie");
                    CheckObjective(arena, Get<Transform>(arena, "sortiePost"), "Отнеси подарок под ёлку");
                    Move(Get<Transform>(arena,"sortiePost")); Call(arena,"UpdateSortie");
                }
                Check(arena.IsArenaCleared && WinterFestival.Toys==1,"Gifts clear");
                LaunchJob(WaveSpawner.Sortie.Embers); Next();break;
            case 82:
                CheckObjective(arena, targets[0], "Войди в круг у первого костра");
                player.transform.position = targets[0].position + new Vector3(-1,-1,0);
                Set(arena, "signalTime", 7f);
                Call(arena, "UpdateSortie");
                CheckObjective(arena, null, "Защити первый костёр");
                Focus("embers", targets[0].position);
                var zone = Get<LineRenderer>(arena, "fireZone");
                foreach(var fire in targets)
                {
                    Move(fire); Set(arena,"signalTime",15f); Call(arena,"UpdateSortie");
                    if (fire == targets[0])
                    {
                        CheckObjective(arena, targets[1], "Войди в круг у второго костра");
                        Check(zone.transform.parent == targets[1] && !Get<LineRenderer>(arena, "fireProgress").enabled
                            && Get<float>(arena, "signalTime") == 0f, "Only the second fire has the reset marker");
                        CheckObjectiveLayout(arena, "second-fire");
                    }
                }
                Check(arena.IsArenaCleared && WinterFestival.Toys==2,"Both fires clear");
                Check(!zone.gameObject.activeInHierarchy, "No remaining fire zone on victory");
                LaunchJob(WaveSpawner.Sortie.Ice);Next();break;
            case 83:
                Check(targets.Count==4,"Four ice crystals");
                player.transform.position = targets[0].position + new Vector3(3,-1,0);
                Focus("ice", targets[0].position + new Vector3(1,-1,0));
                foreach(var t in targets)t.GetComponent<ArenaFeature>().TakeEnvironmentDamage(100);
                Next(); break;
            case 84:
                Check(arena.IsArenaCleared && WinterFestival.Toys==3,"Ice clear");
                foreach (var field in new[]{arena, WaveSpawner.FindArena(true)})
                    Check(Get<List<WaveConfig>>(field, "waves").All(w => w.breakDuration == 10f),
                        "10 seconds between waves, crimson=" + field.IsCrimson);
                siegeMarkerChecked = false;
                LaunchJob(WaveSpawner.Sortie.Siege); Next();break;
            case 85:
                var active = Get<List<GameObject>>(arena,"activeEnemies");
                if (!siegeMarkerChecked)
                {
                    // Exercise both spawn counts with a live enemy before fast-forwarding the waves.
                    if (!active.Any(e => e != null && e.activeInHierarchy)) return;
                    CheckLastEnemy(arena, true);
                    siegeMarkerChecked = true;
                }
                if (Get<FrostGiant>(arena,"siegeBoss")==null)
                {
                    if (Get<bool>(arena, "siegeBreak"))
                    {
                        float remaining = Get<float>(arena, "nextReinforcement") - Time.time;
                        Check(remaining > 9f && remaining <= 10.01f && active.Count == 0,
                            "Siege break before wave " + Get<int>(arena, "siegeWave") + " starts at " + remaining);
                    }
                    foreach(var enemy in active.ToArray()) if(enemy!=null) UnityEngine.Object.Destroy(enemy);
                    Set(arena,"nextReinforcement",0f);
                    frame=Time.frameCount+1;
                    return;
                }
                var giant = Get<FrostGiant>(arena,"siegeBoss");
                Call(arena, "LateUpdate");
                var giantPointer = Get<Image>(arena, "sortiePointer");
                Check(giantPointer == null || !giantPointer.enabled, "No last-enemy marker during the giant fight");
                Check(Get<int>(arena,"siegeWave")==15 && ArrowDef.FindEnemy(giant)==giant,"Wave 15 target");
                Check(arena.TutorialHud.anchorMin.y < .4f, "Giant health moves to bottom");
                CheckAttack(giant, 1, 1.05f, 4);
                ArrowDef.DamageEnemy(giant,70);
                Check(giant.Health==110,"Phase 2");
                Next();break;
            case 86:
                var boss = Get<FrostGiant>(arena,"siegeBoss");
                Check(arena.ActiveEnemyCount>1,"Summoned guards");
                Check(Get<List<GameObject>>(arena, "activeEnemies").Where(e => e != null && e != boss.gameObject)
                    .All(e => Vector2.Distance(e.transform.position, boss.transform.position) > 1.8f), "Guards spawn clear of the giant");
                CheckAttack(boss, 2, 1f, 5);
                ArrowDef.DamageEnemy(boss,65);
                CheckAttack(boss, 3, .88f, 7);
                Check(arena.Blizzard,"Phase 3");Next();frame += 40;break;
            case 87:
                Focus("giant", (player.transform.position + Get<FrostGiant>(arena,"siegeBoss").transform.position) / 2);
                ArrowDef.DamageEnemy(Get<FrostGiant>(arena,"siegeBoss"),100);
                Next();break;
            case 88:
                Check(arena.IsArenaCleared && WinterFestival.Medal && WinterFestival.Toys==4,"All toys and medal");
                Check(arena.TutorialHud.anchorMin.y == 1, "Wave HUD returns to top after the giant");
                Check(WaveSpawner.ClearedSorties==0,"Campaign not overwritten");
                WinterFestival.Wear(2);player.TeleportPlayerHome();Next();frame += 40;break;
            case 89:
                WinterShot("camp");
                CheckWinterCamp();
                CheckShore();
                RuStoreMenu.OpenWinter();Click("RuStoreDialog","SnowSkins");WinterShot("skins");
                Check(WinterFestival.Skin==2 && GameProgress.IsValid(YG2.saves,"guest"),"Valid winter save");
                GameLocalization.SetSelection("en");
                RuStoreMenu.OpenWinter();
                WinterShot("jobs-en");
                RuStoreMenu.Close();
                GameLocalization.SetSelection("ru");
                Check(WinterFestival.Balance == 185, "Correct net snowflakes after calendar, shop and first wins");
                Check(WinterFestival.Toys == 4 && WinterFestival.CanWear(2), "All decorations unlock the permanent skin");
                Set(arena, "currentWaveIndex", 2);
                RedefineYG.PlayerPrefs.DeleteKey("ArenaWinterChest");
                typeof(WaveSpawner).GetMethod("SpawnWinterChest",Fields).Invoke(arena,new object[]{2});
                Check(Get<Transform>(arena,"snowChest").GetComponent<SpriteRenderer>().bounds.size.x < .6f, "Compact chest");
                Move(Get<Transform>(arena,"snowChest"));
                Call(arena,"UpdateWinterChest"); Call(arena,"UpdateWinterChest");
                Check(WinterFestival.Balance == 190 && WinterFestival.Chests == 1, "Chest granted once");
                player.TeleportPlayerHome();
                Call(arena,"RemoveWinterChest");
                Set(arena, "currentWaveIndex", 0);
                LaunchJob(WaveSpawner.Sortie.Ice);Next();break;
            case 90:
                var testEnemy = Get<List<GameObject>>(arena,"activeEnemies").FirstOrDefault();
                if (testEnemy==null) return;
                var component=ArrowDef.FindEnemy(testEnemy.transform);
                WinterFrost.Apply(component);
                Check(WinterFrost.Speed(component)==.6f,"Frost applied");
                Set(testEnemy.GetComponent<WinterFrost>(),"remaining",0f);
                Call(testEnemy.GetComponent<WinterFrost>(),"Update");
                Check(WinterFrost.Speed(component)==1f,"Frost leaves no permanent slowdown");
                player.TeleportPlayerHome();
                GameProgress.SaveNow();
                Check(GameProgress.IsValid(YG2.saves,"guest"),"Wallet and skin remain valid");
#if LAST_SOLDIER_RUSTORE_QA
                CheckWinterCaps(arena);
                ui.ToggleMenu();
                WinterShot("qa-pause");
                Click("RuStorePauseSafeContent", "QaAdmin");
                int coins = player.totalCoins;
                foreach (int amount in new[] { 1000, 10000, 100000 })
                {
                    Click("RuStoreDialog", "QaCoins" + amount);
                    coins += amount;
                    Check(player.totalCoins == coins && RedefineYG.PlayerPrefs.GetInt("Coins") == coins, "QA coins " + amount);
                }
                Check(GameProgress.IsValid(YG2.saves,"guest"), "QA wallet valid");
                foreach (int wave in Enumerable.Range(1, WaveSpawner.NormalWaveLimit))
                {
                    Click("RuStoreDialog", "QaWave" + wave);
                    Check(!string.IsNullOrEmpty(arena.QaLineup(wave, false)), "Arena list " + wave);
                }
                Click("RuStoreDialog", "QaWave8");
                WinterShot("qa-arena");
                Click("RuStoreDialog", "QaStart");
                Check(!ui.IsMenuOpen && arena.CurrentWaveNumber == 8 && WaveSpawner.ActiveArena == arena, "QA wave from camp");
                Next(); break;
            case 91:
                Check(arena.ActiveEnemyCount > 0 && RedefineYG.PlayerPrefs.GetInt("ArenaWaveIndex") == 7, "Wave 8 spawns and saves");
                Call(arena, "CompleteWave", true);
                Check(Get<float>(arena, "breakTimeLeft") == 10 && Get<UnityEngine.UI.Text>(arena, "waveTimerText").text == "0:10",
                    "Arena starts a ten second countdown");
                Set(arena, "breakTimeLeft", -.01f);
                Call(arena, "Update");
                Check(arena.CurrentWaveNumber == 9 && arena.IsCombatActive, "Arena starts wave 9 after countdown");
                Check(!arena.QaLaunch(0, false, player) && !arena.QaLaunch(16, true, player) && arena.CurrentWaveNumber == 9, "Reject invalid jump");
                ui.ToggleMenu();
                Click("RuStorePauseSafeContent", "QaAdmin");
                Click("RuStoreDialog", "QaSiege");
                Click("RuStoreDialog", "QaWave15");
                WinterShot("qa-siege");
                var waveButtons = GameObject.Find("RuStoreDialog").GetComponentsInChildren<Button>()
                    .Where(b => b.name.StartsWith("QaWave")).Select(b => b.name).ToArray();
                Check(waveButtons.SequenceEqual(Enumerable.Range(1,15).Select(n => "QaWave" + n)),
                    "Siege buttons " + string.Join(", ", waveButtons));
                Click("RuStoreDialog", "QaStart");
                Next(); break;
            case 92:
                Check(WaveSpawner.CurrentSortie == WaveSpawner.Sortie.Siege && Get<int>(arena,"siegeWave") == 15
                    && Get<FrostGiant>(arena,"siegeBoss") != null && RedefineYG.PlayerPrefs.GetInt("ArenaWinterWave") == 15, "Jump to giant");
                ui.ToggleMenu();
                Click("RuStorePauseSafeContent", "QaAdmin");
                Click("RuStoreDialog", "QaArena");
                Click("RuStoreDialog", "QaWave10");
                Click("RuStoreDialog", "QaStart");
                Next(); break;
            case 93:
                if (!Get<bool>(arena, "bossActivated")) return;
                Check(WaveSpawner.CurrentSortie == WaveSpawner.Sortie.None && arena.CurrentWaveNumber == 10 &&
                    Get<GameObject>(arena,"bossWave10").activeInHierarchy && UnityEngine.Object.FindObjectOfType<FrostGiant>() == null, "Replace siege with boss wave 10");
                Check(!RedefineYG.PlayerPrefs.HasKey("ArenaWinterWave"), "No stale siege checkpoint");
                Check(arena.TutorialHud.anchorMin.y == 1, "Wave HUD restored after leaving a live giant");
                ui.ToggleMenu();
                Click("RuStorePauseSafeContent", "QaAdmin");
                Click("RuStoreDialog", "QaWave25");
                Click("RuStoreDialog", "QaStart");
                Next(); break;
            case 94:
                if (!Get<bool>(arena, "bossActivated")) return;
                Check(arena.IsFinalBossWave && arena.ActiveEnemyCount >= 2, "Jump to wave 25");
                var panels = new[] { "shaulaHealthPanel", "bossHPBar10", "bossHPBar15" }
                    .Select(key => (RectTransform)Get<GameObject>(arena, key).transform).ToArray();
                var mobile = UnityEngine.Object.FindObjectOfType<MobileControls>();
                foreach (var size in new[] { new Vector2Int(854,393), new Vector2Int(1920,1080), new Vector2Int(1024,768) })
                {
                    string path = Path.GetFullPath("Builds/RuStoreValidation/Winter/qa-final-" + size.x + ".png");
                    LocalizationChecks.CaptureView(path, size.x, size.y, () =>
                    {
                        var bars = panels.Select(ScreenBounds).ToArray();
                        var ammo = ScreenBounds(Get<RectTransform>(mobile, "ammoRow"));
                        var mode = ScreenBounds((RectTransform)Get<Button>(mobile, "modeButton").transform);
                        Check(bars.All(b => b.yMin >= 0 && b.yMax < size.y * .5f && !b.Overlaps(mode) && !b.Overlaps(ammo))
                            && !bars[0].Overlaps(bars[1]) && !bars[0].Overlaps(bars[2]) && !bars[1].Overlaps(bars[2]),
                            "Three boss bars below centre clear mobile controls at " + size + " " + string.Join(", ", bars) + " mode " + mode);
                    });
                }
                ui.ToggleMenu();
                Click("RuStorePauseSafeContent", "QaAdmin");
                Click("RuStoreDialog", "QaClose");
                Check(ui.IsMenuOpen && Time.timeScale == 0 && !RuStoreMenu.IsOverlayOpen, "Admin back stays paused");
                ui.StartGame();
                player.TeleportPlayerHome();
#else
                Check(!ui.GetComponentsInChildren<Button>(true).Any(b => b.name == "QaAdmin"), "Release has no QA menu");
#endif
                Finish(true,"Winter 2027 complete");break;
        }
    }

    static void CheckSorties()
    {
        var arena = WaveSpawner.FindArena(false);
        if (arena == null) return;
        player = UnityEngine.Object.FindObjectOfType<PlayerController>();
        ui = UnityEngine.Object.FindObjectOfType<Ui>();
        var crystals = arena.GetComponentsInChildren<ArenaFeature>().Where(f => f.IsRiftTarget).ToArray();
        switch (phase)
        {
            case 20:
                CheckSortieBackupMigration();
                Check(!RedefineYG.PlayerPrefs.HasKey("ArenaSortieFirstClearCoins") && GameProgress.IsValid(YG2.saves, "guest"),
                    "The in-progress sortie creates a valid cold-start backup");
                // These camp decorations include opaque grass around their silhouettes.
                var grass = TileBackground("sheet_45");
                foreach (var name in new[] { "sheet_46", "sheet_47", "sheet_27" })
                {
                    var background = TileBackground(name);
                    Check(background.a == 0 || background.Equals(grass), name + " blends into the camp grass");
                }
                Check(crystals.Length == 3, "Breach creates three destructible crystals");
                CheckSortieLayout(arena, Get<List<Transform>>(arena, "sortieTargets").ToArray());
                var hint = Get<TMP_Text>(arena, "sortieHint");
                var banner = hint.transform.parent.GetComponent<Image>();
                Check(banner != null && banner.color.a >= .85f && !banner.raycastTarget && !hint.raycastTarget
                    && hint.alignment == TextAlignmentOptions.Center, "Objective has a contrasting background that leaves touch input free");
                var target = crystals[0];
                var guide = Get<Image>(arena, "sortiePointer");
                Check(guide != null && guide.GetComponent<Outline>() == null && !guide.raycastTarget,
                    "Use the native crystal arrow outline and leave touch input free");
                var camera = Camera.main;
                var original = target.transform.position;
                var center = Screen.safeArea.center;
                try
                {
                    target.transform.position = camera.ScreenToWorldPoint(new Vector3(center.x, center.y, camera.WorldToScreenPoint(original).z));
                    Call(arena, "LateUpdate");
                    Check(!guide.enabled && Get<Transform>(arena, "pointedObjective") == target.transform,
                        "A visible crystal is not covered by a second marker");
                }
                finally
                {
                    target.transform.position = original;
                    Call(arena, "LateUpdate");
                }
                Set(arena, "nextHint", float.PositiveInfinity);
                var arrow = UnityEngine.Object.Instantiate(player.crossbowController.arrowPrefabs[0], target.transform.position + new Vector3(-2f, .3f), Quaternion.identity);
                arrow.GetComponent<ArrowDef>().damage = 3;
                arrow.GetComponent<Rigidbody2D>().velocity = Vector2.right * 12;
                Next(); break;
            case 21:
                if (crystals.Length != 2) return;
                Check(WaveSpawner.ClearedSorties == 0, "A physical arrow breaks a crystal without granting the stage reward");
                var retargeted = Get<Transform>(arena, "pointedObjective");
                Check(retargeted != null && crystals.Any(crystal => crystal.transform == retargeted)
                    && retargeted.gameObject.activeSelf, "Immediately select another live crystal without waiting for the HUD timer");
                var pointer = Get<Image>(arena, "sortiePointer");
                var position = ScreenPoint(pointer.rectTransform, Vector2.zero);
                var safe = Screen.safeArea;
                var towards = (Vector2)Camera.main.WorldToScreenPoint(retargeted.position) - position;
                Check(pointer.enabled && Vector2.Dot(pointer.rectTransform.right, towards.normalized) > .98f
                    && position.y < safe.yMin + safe.height * .75f && position.y > safe.yMin + safe.height * .28f,
                    "The off-screen arrow points toward the next crystal from the central playfield");
                Set(arena, "nextHint", 0f);
                ui.ToggleMenu(); Call(arena, "LateUpdate");
                Check(!pointer.enabled, "The crystal marker hides in pause");
                ui.StartGame();
                ReloadSortie(); break;
            case 22:
                Check(WaveSpawner.ActiveArena == arena && crystals.Length == 3 && player.totalCoins == coins, "Reload restarts the active stage and preserves the wallet");
                foreach (var crystal in crystals) crystal.TakeEnvironmentDamage(3);
                Next(); break;
            case 23:
                Check(arena.IsArenaCleared && WaveSpawner.ClearedSorties == 1 && player.totalCoins == coins + 100, "Breach unlock and 100 coins granted together");
                CheckSortieResultLayout(arena, "+100 монет\nОткрыта вылазка «Пропавший обоз»", "+100 coins\nUnlocked “Lost Convoy”");
                ReloadSortie(); break;
            case 24:
                Check(arena.IsArenaCleared && player.totalCoins == coins + 100 && crystals.Length == 0, "Reload of completed stage cannot duplicate its reward");
                Check(Get<TMP_Text>(arena, "sortieHint").text == "+100 монет\nОткрыта вылазка «Пропавший обоз»",
                    "A completed checkpoint retains the original reward summary");
                MoveHero(arena.TutorialExit.position);
                Next(); frame = Time.frameCount + 6; break;
            case 25:
                Check(WaveSpawner.ActiveArena == null && !arena.ContainsArenaPoint(player.transform.position), "Free exit portal returns the player to camp");
                StartSortieFromMenu(WaveSpawner.Sortie.Breach);
                foreach (var crystal in arena.GetComponentsInChildren<ArenaFeature>().Where(f => f.IsRiftTarget)) crystal.TakeEnvironmentDamage(3);
                Call(arena, "UpdateSortie");
                Check(player.totalCoins == coins + 100, "Repeating a cleared sortie grants no second clear reward");
                Check(Get<TMP_Text>(arena, "sortieHint").text == "Вылазка завершена\nВозвращайся в лагерь через портал",
                    "A replay shows completion and the exit without claiming another reward or unlock");
                Check(!RedefineYG.PlayerPrefs.HasKey("ArenaSortieFirstClearCoins") && GameProgress.IsValid(YG2.saves, "guest"),
                    "A completed replay still creates a valid cold-start backup");
                player.TeleportPlayerHome();
                StartSortieFromMenu(WaveSpawner.Sortie.Convoy);
                var boxes = Get<List<Transform>>(arena, "sortieTargets");
                var post = Get<Transform>(arena, "sortiePost");
                CheckSortieLayout(arena, boxes.Append(post).ToArray());
                foreach (var box in boxes)
                {
                    MoveHero(box.position + Vector3.up * 1.4f);
                    Call(arena, "UpdateSortie");
                    CheckObjective(arena, box, "Подбери ящик с припасами");
                    if (box == boxes[0]) CheckObjectiveLayout(arena, "crate");
                    MoveHero(box.position + Vector3.up * 1.1f); Call(arena, "UpdateSortie");
                    Check(!box.gameObject.activeSelf && Get<bool>(arena, "carrying"), "Only one crate is carried");
                    CheckObjective(arena, post, "Отнеси ящик к знамени");
                    if (box == boxes[0]) CheckObjectiveLayout(arena, "return");
                    MoveHero(post.position + Vector3.down * 1.1f); Call(arena, "UpdateSortie");
                }
                Check(WaveSpawner.ClearedSorties == 2 && player.totalCoins == coins + 250, "Both deliveries are required for Convoy");
                Check(Get<TMP_Text>(arena, "sortieHint").text == "+150 монет\nОткрыта вылазка «Последний огонь»",
                    "Convoy shows its actual reward and the newly unlocked sortie");
                CheckObjective(arena, arena.TutorialExit, "+150 монет\nОткрыта вылазка «Последний огонь»");
                player.TeleportPlayerHome();
                StartSortieFromMenu(WaveSpawner.Sortie.Beacon);
                var beacon = Get<Transform>(arena, "sortiePost");
                CheckSortieLayout(arena, beacon);
                Check(Vector2.Distance(beacon.position, player.transform.position) >= 20f, "The fire is away from the entry portal");
                Next(); break;
            case 26:
                var fire = Get<Transform>(arena, "sortiePost");
                var enemies = Get<List<GameObject>>(arena, "activeEnemies");
                if (enemies.Count == 0) return;
                foreach (var enemy in enemies) enemy.transform.position = fire.position + Vector3.right * 9;
                MoveHero(fire.position + Vector3.left * 4.01f);
                Set(arena, "signalTime", 10f);
                Set(arena, "nextHint", 0f); // Render the injected ten seconds on this update.
                Call(arena, "UpdateSortie");
                CheckObjective(arena, fire, "Войди в круг у костра");
                var zone = Get<LineRenderer>(arena, "fireZone");
                var arc = Get<LineRenderer>(arena, "fireProgress");
                Check(zone.enabled && zone.positionCount > 2 && arc.enabled && arc.positionCount > 2,
                    $"Fire circle and partial progress visible: {zone.positionCount} / {arc.positionCount} vertices");
                float radius = Vector2.Distance(zone.transform.TransformPoint(zone.GetPosition(0)), fire.position);
                Check(Mathf.Abs(radius - 4f) < .01f, "The fire circle matches the playable radius: " + radius);
                Check(Get<float>(arena, "signalTime") == 10f, "Fire progress holds outside the circle");
                MoveHero(fire.position + Vector3.left * 3.99f);
                enemies[0].transform.position = fire.position + Vector3.right * 2.61f;
                Call(arena, "UpdateSortie");
                CheckObjective(arena, null, "Держись у костра и отгоняй врагов");
                Check(Get<float>(arena, "signalTime") > 10f && arc.startColor.g > arc.startColor.r, "Safe fire advances just inside the ring");
                MoveHero(fire.position + Vector3.left * 1.5f);
                enemies[0].transform.position = fire.position + Vector3.right * 2.59f;
                Set(arena, "signalTime", 10f);
                Call(arena, "UpdateSortie");
                CheckObjective(arena, null, "Костёр гаснет! Отгони врагов");
                Check(arc.startColor.r > arc.startColor.g, "Contested fire progress is marked in red");
                CheckObjectiveLayout(arena, "contested");
                Check(Get<float>(arena, "signalTime") < 10, "Enemy at the beacon reduces the signal");
                float savedSignal = Get<float>(arena, "signalTime");
                ui.ToggleMenu(); Call(arena, "UpdateSortie");
                Check(Get<float>(arena, "signalTime") == savedSignal, "Paused beacon does not advance or decay");
                ui.StartGame();
                foreach (var enemy in enemies) enemy.transform.position = fire.position + Vector3.right * 9;
                Set(arena, "signalTime", 24.9999f);
                Next(); break;
            case 27:
                Check(WaveSpawner.ClearedSorties == 3 && player.totalCoins == coins + 450, "Guarding the beacon unlocks the optional boss");
                Check(Get<TMP_Text>(arena, "sortieHint").text == "+200 монет\nОткрыта вылазка «Испытание Шаулы»",
                    "The beacon shows the reward and the unlocked veteran encounter");
                player.TeleportPlayerHome();
                StartSortieFromMenu(WaveSpawner.Sortie.Veteran);
                var prisms = Get<List<Transform>>(arena, "sortieTargets");
                CheckSortieLayout(arena, prisms.ToArray());
                Vector2 prism = prisms[0].position;
                Check(arena.TryReflectSortieLaser(prism + Vector2.left * 3, prism + Vector2.right * 3, out var point) && Vector2.Distance(point, prism) < .1f
                    && !arena.TryReflectSortieLaser(prism + Vector2.up * 3, prism + Vector2.up * 7, out _), "The beam reflects only on its real path");
                MoveHero(prism); Next(); break;
            case 28:
                if (arena.Shaula == null || !arena.Shaula.IsMirrorStunned) return;
                Check(true, "The actual Shaula laser hit a prism and stunned the boss");
                arena.Shaula.TakeDamage(100000);
                Next(); break;
            case 29:
                if (!arena.IsArenaCleared) return;
                Check(WaveSpawner.ClearedSorties == 4 && player.totalCoins == coins + 450, "Veteran victory awards the patch without ordinary Shaula loot");
                CheckSortieResultLayout(arena, "Получена нашивка «Страж разлома»\nВозвращайся в лагерь через портал",
                    "Rift Warden patch earned\nTake the portal back to camp");
                ui.ToggleMenu();
                Check(Get<GameObject>(ui, "menuPanel").GetComponentsInChildren<Image>().Any(i => i.name == "GarrisonPatch" && i.sprite != null),
                    "Earned patch is visible in the actual pause profile");
                ui.StartGame(); player.TeleportPlayerHome();
                MoveHero(arena.GetComponent<Collider2D>().bounds.center);
                Next(); frame = Time.frameCount + 6; break;
            case 30:
                Check(WaveSpawner.ActiveArena == arena && arena.CurrentWaveNumber == 1 && !arena.IsVeteranSortie
                    && RedefineYG.PlayerPrefs.GetInt("ArenaRunKind", -1) == 0, "Ordinary arena still starts wave one after the campaign");
                CheckLastEnemy(arena, false);
                player.TeleportPlayerHome();
                Check(Get<Image>(arena, "sortiePointer") == null, "No wave arrow left on return to camp");
                int campaignCoins = player.totalCoins;
                RedefineYG.PlayerPrefs.SetInt("GarrisonSorties.Cleared", 0);
                player.totalCoins = int.MaxValue - 5;
                StartSortieFromMenu(WaveSpawner.Sortie.Breach);
                foreach (var crystal in arena.GetComponentsInChildren<ArenaFeature>().Where(f => f.IsRiftTarget)) crystal.TakeEnvironmentDamage(3);
                Call(arena, "UpdateSortie");
                Check(player.totalCoins == int.MaxValue && Get<TMP_Text>(arena, "sortieHint").text == "+5 монет\nОткрыта вылазка «Пропавший обоз»",
                    "The result shows the coins actually credited at the wallet cap");
                player.TeleportPlayerHome();
                RedefineYG.PlayerPrefs.SetInt("GarrisonSorties.Cleared", (int)WaveSpawner.Sortie.Veteran);
                player.totalCoins = campaignCoins;
                var monday = new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);
                int openingWeek = WaveSpawner.WeekAt(monday);
                Check(WaveSpawner.WeekAt(monday.AddDays(7).AddTicks(-1)) == openingWeek
                    && WaveSpawner.WeeklyRestriction(openingWeek) == TipsManager.GuideAction.Heal
                    && WaveSpawner.WeeklyRestriction(WaveSpawner.WeekAt(monday.AddDays(7))) == TipsManager.GuideAction.Shield
                    && WaveSpawner.WeeklyRestriction(WaveSpawner.WeekAt(monday.AddDays(14))) == TipsManager.GuideAction.Dash,
                    "Weekly rules rotate at Monday 00:00 UTC");
                ui.ToggleMenu();
                Click("RuStorePauseSafeContent", "WeeklyBoss");
                Click("RuStoreDialog", "WeeklyLaunch");
                Check(WaveSpawner.CurrentSortie == WaveSpawner.Sortie.Weekly && arena.Shaula != null, "Weekly tile opens a real boss fight");
                var healthPanel = Get<GameObject>(arena, "shaulaHealthPanel").GetComponent<RectTransform>();
                var objective = Get<Image>(arena, "sortieBanner").rectTransform;
                var arrows = Get<Button[]>(UnityEngine.Object.FindObjectOfType<MobileControls>(), "directArrowButtons");
                foreach (var view in new[] { new Vector2Int(854, 393), new Vector2Int(1024, 768) })
                {
                    string path = Path.GetFullPath("Builds/RuStoreValidation/Previews/weekly-boss-" + view.x + ".png");
                    LocalizationChecks.CaptureView(path, view.x, view.y, () =>
                    {
                        var healthBounds = ScreenBounds(healthPanel);
                        Check(healthBounds.yMax < view.y * .5f && healthBounds.yMax < ScreenBounds(objective).yMin && arrows.Length > 0
                            && arrows.All(b => !healthBounds.Overlaps(ScreenBounds((RectTransform)b.transform))),
                            "Shaula's health clears the objective and all arrow slots at " + view);
                    });
                }
                var heldRule = Get<int>(arena, "weeklyContract");
                Check(!TipsManager.Allows(WaveSpawner.WeeklyRestriction(heldRule)), "This week's restriction reaches the gameplay input gate");
                for (int i = 0; i < 3; i++)
                {
                    Set(arena, "weeklyContract", openingWeek + i);
                    var restricted = WaveSpawner.WeeklyRestriction(openingWeek + i);
                    Check(WaveSpawner.WeeklyBlocks(restricted) && !TipsManager.Allows(restricted), "Weekly action is blocked: " + restricted);
                    if (restricted == TipsManager.GuideAction.Heal) Check(!player.UseHealingPotion(), "Potion cannot be spent in the no-potion challenge");
                    if (restricted == TipsManager.GuideAction.Dash) Check(!player.TryDash(), "No-dash rule reaches the player");
                }
                Set(arena, "weeklyContract", heldRule);
                ui.ToggleMenu(); float pausedTime = Get<float>(arena, "weeklyElapsed");
                Call(arena, "UpdateSortie");
                Check(pausedTime == Get<float>(arena, "weeklyElapsed"), "Pause does not count against the record");
                ui.StartGame();
                arena.Shaula.TakeDamage(100000);
                Next(); break;
            case 31:
                if (!arena.IsArenaCleared) return;
                int finishedWeek = Get<int>(arena, "weeklyContract");
                int best = WaveSpawner.WeeklyBest(finishedWeek);
                Check(best > 0 && Get<TMP_Text>(arena, "sortieHint").text.Contains(WaveSpawner.FormatRaceTime(best)),
                    "Weekly win displays and saves a personal time");
                Check(WaveSpawner.ClearedSorties == 4 && GameProgress.IsValid(YG2.saves, "guest"), "Weekly data keeps campaign and backup valid");
                ReloadSortie(); break;
            case 32:
                Check(arena.IsArenaCleared && WaveSpawner.CurrentSortie == WaveSpawner.Sortie.Weekly
                    && Get<TMP_Text>(arena, "sortieHint").text.Contains(WaveSpawner.FormatRaceTime(WaveSpawner.WeeklyBest(Get<int>(arena, "weeklyContract")))),
                    "Reload restores the completed result without awarding a second victory");
                var stats = UnityEngine.Object.FindObjectOfType<Stats>();
                Check(stats.AchievementProgress(Stats.AchievementMetric.WeeklyWins) == 1, "A completed checkpoint cannot add another achievement win");
                int winId = Stats.Achievements.ToList().FindIndex(goal => goal.Metric == Stats.AchievementMetric.WeeklyWins);
                player.totalCoins = 20;
                Check(stats.TryClaimAchievement(winId, player) && !stats.TryClaimAchievement(winId, player) && player.totalCoins == 420,
                    "New achievement pays exactly once");
                player.TeleportPlayerHome();
                // Model a fresh tutorial in this disposable profile.
                foreach (string key in new[] { "Done", "ArenaDone", "Step", "Result", "Supplies", "Loot" })
                    RedefineYG.PlayerPrefs.DeleteKey("GuidedTutorial.v1." + key);
                ReloadSortie(); break;
            case 33:
                var quick = UnityEngine.Object.FindObjectsOfType<TipsManager>().First(g => g.CurrentStep == TipsManager.GuideStep.FirstCrystal);
                var first = Get<ArenaFeature>(quick, "firstCrystal");
                Check(TipsManager.IsFirstPatrolActive && first != null && first.IsRiftTarget, "Fresh game begins at a breakable crystal");
                Check(Get<int>(UnityEngine.Object.FindObjectOfType<Shop>(), "videoCoinsReward") == 1500, "Serialized merchant reward is 1500");
                coins = player.totalCoins;
                Check(first.transform.parent == null && Mathf.Approximately(first.transform.lossyScale.x, 1f), "First crystal uses world units independent of UI scale");
                var crystalSprite = first.GetComponent<SpriteRenderer>();
                var ground = GameObject.Find("Ground").GetComponent<TilemapRenderer>();
                Check(crystalSprite.sprite != null && crystalSprite.sortingLayerID == ground.sortingLayerID
                    && crystalSprite.sortingOrder > ground.sortingOrder, "The first crystal draws above the actual camp ground");
                var phone = UnityEngine.Object.FindObjectOfType<MobileControls>();
                var aim = phone.ResolveShotDirection();
                Check(Vector2.Dot(aim.normalized, ((Vector2)(first.transform.position - player.transform.position)).normalized) > .97f,
                    "Default touch shot targets the first crystal at the spawn point");
                player.crossbowController.Shoot(aim);
                Next(); break;
            case 34:
                var patrol = UnityEngine.Object.FindObjectsOfType<TipsManager>().First(g => Get<bool>(g, "guidedTutorial"));
                if (patrol.CurrentStep != TipsManager.GuideStep.FirstDodge)
                {
                    if (Time.frameCount - frame < 180) return;
                    throw new Exception("First shot did not hit the crystal at camp");
                }
                Check(player.TryDash(), "After the first shot a real dash advances the fight");
                Check(patrol.CurrentStep == TipsManager.GuideStep.FirstLoot, "A dodge unlocks the dropped coin");
                Next(); break;
            case 35:
                var lootLesson = UnityEngine.Object.FindObjectsOfType<TipsManager>().First(g => Get<bool>(g, "guidedTutorial"));
                if (lootLesson.CurrentStep == TipsManager.GuideStep.FirstLoot)
                {
                    var drop = Get<Coin>(lootLesson, "trainingCoin");
                    var campGround = GameObject.Find("Ground").GetComponent<TilemapRenderer>();
                    Check(drop.GetComponent<SpriteRenderer>().sortingOrder > campGround.sortingOrder
                        && Mathf.Approximately(drop.transform.position.z, player.transform.position.z), "The first coin draws above camp terrain on the player's world plane");
                    MoveHero(drop.transform.position);
                }
                Next(); break;
            case 36:
                var traderLesson = UnityEngine.Object.FindObjectsOfType<TipsManager>().First(g => Get<bool>(g, "guidedTutorial"));
                if (traderLesson.CurrentStep != TipsManager.GuideStep.FirstTrader) return;
                Check(player.totalCoins == coins + 10, "The first shop hint appears after actual loot collection");
                ReloadSortie(); break;
            case 37:
                var restoredGuide = UnityEngine.Object.FindObjectsOfType<TipsManager>().First(g => Get<bool>(g, "guidedTutorial"));
                Check(restoredGuide.CurrentStep == TipsManager.GuideStep.FirstTrader && player.totalCoins == coins + 10,
                    "Restarting the first session preserves progress and cannot duplicate supplies or the coin");
                restoredGuide.AdvanceGuide();
                Check(!TipsManager.HasUnfinishedTraining && !TipsManager.IsFirstPatrolActive, "Finishing the short route opens all camp actions");
                restoredGuide.RestartGuide();
                Check(restoredGuide.CurrentStep == TipsManager.GuideStep.Welcome, "The full tutorial is available from settings");
                restoredGuide.SkipGuide();
                StartSortieFromMenu(WaveSpawner.Sortie.Breach);
                player.hp = 0; Call(player, "DeadPlayer");
                var death = UnityEngine.Object.FindObjectOfType<GameMonetization>();
                var promise = Get<Button>(death, "continueButton").transform.parent.Find("ForestRewardNote").GetComponent<TMP_Text>();
                string status = Get<TMP_Text>(death, "deathStatus").text;
                if (status != GameLocalization.Text("Посмотрите видео, чтобы продолжить вылазку с полным здоровьем")
                    || promise.text != GameLocalization.Text("Та же вылазка · полное здоровье"))
                    throw new InvalidOperationException($"Unexpected defeat UI for {WaveSpawner.CurrentSortie}: '{status}' / '{promise.text}', awaiting={death.IsAwaitingContinue}");
                Check(true, "Defeat and revive labels refer to the active sortie");
                death.ReturnToCamp();
                Check(!YG2.nowAdsShow && Get<Interstitial>(RuStoreAds.Instance, "activeInterstitial") == null, "No interstitial on return to camp");
                Check(!player.IsAwaitingRevive && WaveSpawner.CurrentSortie == WaveSpawner.Sortie.None && WaveSpawner.ClearedSorties == 4,
                    "Returning to camp after defeat keeps previously earned unlocks");
                Finish(true, "Garrison, quick first fight, weekly boss, saves, records and achievement rewards passed.");
                break;
        }
    }

    static Vector2 firingStart;
    static int arrowsOnRelease;
    static float firingTime;
    static void CheckCrossbow()
    {
        var controls = UnityEngine.Object.FindObjectOfType<MobileControls>();
        var bow = player.crossbowController;
        var move = Get<TouchControl>(controls, "movement");
        var aim = Get<TouchControl>(controls, "aim");
        var guide = Get<ManualAimGuide>(controls, "aimGuide");
        var caption = Get<TMP_Text>(controls, "fireCaption");
        var icon = Get<Image>(controls, "fireIcon");
        var arena = WaveSpawner.ActiveArena;
        var target = Get<List<Transform>>(arena, "sortieTargets")[0];
        var arrows = Get<int[]>(bow, "arrowCounts");
        var camera = Camera.main;
        PointerEventData Touch(TouchControl pad, int id, float x = 0, float y = 0)
            => new PointerEventData(EventSystem.current) { pointerId = id,
                position = ScreenPoint((RectTransform)pad.transform, new Vector2(x, y)) };
        void Refresh()
        {
            controls.RefreshLayout(); Call(controls, "LateUpdate"); Canvas.ForceUpdateCanvases();
        }
        void CaptureAim(string id)
        {
            string original = GameLocalization.Selection;
            foreach (string language in new[] { "ru", "en" })
            foreach (var size in new[] { new Vector2Int(854, 393), new Vector2Int(1024, 768) })
            {
                GameLocalization.SetSelection(language);
                Call(arena, "RefreshSortieHud");
                string path = $"Builds/RuStoreValidation/Previews/aim-{id}-{language}-{size.x}.png";
                LocalizationChecks.CaptureView(Path.GetFullPath(path), size.x, size.y, () =>
                {
                    caption.ForceMeshUpdate();
                    var mode = Get<TMP_Text>(controls, "modeLabel"); mode.ForceMeshUpdate();
                    Check(!mode.isTextOverflowing && mode.textInfo.lineCount == 1
                        && mode.text.Contains("×3") == (bow.ArrowsPerShot == 3),
                        $"Mode and ammunition cost fit {language} {size} at {mode.fontSize}");
                    if (guide.enabled)
                    {
                        var mesh = guide.canvasRenderer.GetMesh();
                        int count = Get<int>(guide, "pointCount");
                        Check(!guide.canvasRenderer.cull && mesh != null && count > 0 && mesh.vertexCount == count * 8,
                            $"Aim overlay renders all {count} markers at {size}");
                        var vertices = mesh.vertices;
                        var points = Get<Vector3[]>(guide, "points");
                        for (int i = 0; i < count; i++)
                        {
                            var center = (vertices[i * 8] + vertices[i * 8 + 2]) * .5f;
                            Check(Vector2.Distance(ScreenPoint(guide.rectTransform, center), camera.WorldToScreenPoint(points[i])) < 1f,
                                $"Marker {i} follows world trajectory to within a screen pixel at {size}");
                        }
                    }
                    Check(!caption.isTextOverflowing && caption.textInfo.lineCount == (bow.HasAmmo ? 1 : 2)
                        && (language == "en") == !caption.text.Any(c => c >= 'А' && c <= 'я'),
                        $"Fire label fits {id} {language} {size} at {caption.fontSize}");
                    Check(!guide.raycastTarget && !caption.raycastTarget && !icon.raycastTarget,
                        "Aiming overlay and fire button art let touches through");
                });
            }
            GameLocalization.SetSelection(original);
        }
        if (phase == 20)
        {
            GameLocalization.SetSelection("ru");
            MoveHero(target.position - Vector3.right * 3.2f);
            camera.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, camera.transform.position.z);
            controls.ResetInput(); Refresh();
            Check(controls.CanControl && !guide.enabled, "Breach starts with touch enabled and no aim overlay");
            bow.RestoreWeaponUpgrades(Array.Empty<Beka.UpgradeItem>());
            Check(!bow.TrySelectMode(2) && !bow.TrySelectMode(3), "Steering does not grant locked weapons");
            Set(bow, "shotgunUnlocked", true); Set(bow, "automaticUnlocked", true);
            for (int type = 0; type < 4; type++)
            {
                Check(bow.TrySelectArrowType(type), "Touch ammo selection " + type);
                arrows[type] = 4; Refresh();
                Check(icon.sprite == Get<Image[]>(controls, "arrowIcons")[type].sprite,
                    "Fire icon follows the chosen slot " + type);
            }
            Check(Get<Image[]>(controls, "arrowIcons").Select(i => i.sprite).Distinct().Count() == 4,
                "Ordinary, poison, holy and piercing bolts have distinct silhouettes or sprites");
            CaptureAim("piercing");
            aim.OnPointerDown(Touch(aim, 2)); aim.OnPointerUp(Touch(aim, 2));
            Call(player, "CrossBowController");
            var tapped = UnityEngine.Object.FindObjectsOfType<ArrowDef>().Single();
            Check(arrows[3] == 3 && tapped.transform.up.x > .98f && !aim.IsManualAim && !guide.enabled,
                "A quick tap auto-aims at the crystal and spends one piercing arrow");
            UnityEngine.Object.DestroyImmediate(tapped.gameObject);
            Set(bow, "nextShotTime", 0f);
            bow.TrySelectArrowType(0); bow.TrySelectMode(2);
            for (int count = 0; count <= 2; count++)
            {
                arrows[0] = count; Refresh();
                Check(!bow.HasAmmo && !icon.enabled && caption.text == (count == 0 ? "Нет\nстрел" : "Нужно\n3 стрелы"),
                    "Correct shortage on shotgun with " + count);
                aim.OnPointerDown(Touch(aim, 2)); aim.OnDrag(Touch(aim, 2, 0, 40)); Refresh();
                Check(!guide.enabled && !Get<Image>(controls, "fireThumb").isActiveAndEnabled,
                    "No false shot preview or marker over the shortage with " + count + " arrows");
                aim.OnPointerUp(Touch(aim, 2, 0, 40)); Call(player, "CrossBowController");
                Check(arrows[0] == count && arrows[1] == 4 && bow.SelectedArrowIndex == 0
                    && !controls.HasFirePress, "Insufficient ammunition never borrows or queues a volley");
                if (count != 1) CaptureAim(count == 0 ? "empty" : "short");
            }
            bow.TrySelectMode(1); Refresh();
            Check(icon.enabled && caption.text == "Огонь", "Switching to single shot makes two arrows usable");
            bow.TrySelectMode(2); bow.AddArrows(0, 1); Refresh();
            Check(bow.HasAmmo && icon.enabled && caption.text == "Огонь", "Picking up the third arrow clears the warning");
            // Let the character's interpolated Rigidbody turn before checking the rendered shot.
            aim.OnPointerDown(Touch(aim, 2)); aim.OnDrag(Touch(aim, 2, -44, 24)); Call(player, "CrossBowController"); Refresh();
            phase++; frame = Time.frameCount + 5;
        }
        else if (phase == 21)
        {
            Check(Vector2.Dot(-player.transform.up, aim.LastDirection) > .999f,
                "The character turns towards the manual guide before release");
            CaptureAim("spread");
            var marker = Get<Image>(controls, "fireThumb");
            Check(marker.isActiveAndEnabled && Mathf.Abs(marker.rectTransform.anchoredPosition.magnitude
                + marker.rectTransform.rect.width * .5f - ((RectTransform)aim.transform).rect.width * .5f) < 1f,
                "The manual aim marker follows the rim outside the arrow icon");
            Check(guide.enabled && Get<int>(guide, "pointCount") == 18 && !controls.HasFirePress && arrows[0] == 3,
                $"Shotgun previews three lanes without spending the last volley. Points {Get<int>(guide, "pointCount")}, held {aim.IsManualAim}, ammo {arrows[0]}");
            var points = Get<Vector3[]>(guide, "points").Take(18).ToArray();
            aim.OnPointerUp(Touch(aim, 2, -44, 24)); Call(player, "CrossBowController"); Refresh();
            var fired = UnityEngine.Object.FindObjectsOfType<ArrowDef>();
            Check(!guide.enabled && fired.Length == 3 && arrows[0] == 0 && !icon.enabled, "Single release spends exactly three");
            for (int i = 0; i < 3; i++)
            {
                var heading = (points[i * 6 + 5] - points[i * 6]).normalized;
                var arrow = fired.Single(a => Vector3.Dot(a.transform.up, heading) > .9999f);
                Check(Vector3.Cross(points[i * 6] - arrow.transform.position, heading).magnitude < .002f,
                    "Preview matches actual spawn and direction of lane " + i);
            }
            foreach (var arrow in fired) UnityEngine.Object.DestroyImmediate(arrow.gameObject);

            bow.TrySelectMode(1); bow.AddArrows(0, 40);
            aim.OnPointerDown(Touch(aim, 2)); Set(aim, "pressedAt", Time.unscaledTime - .3f); Call(aim, "Update");
            aim.OnDrag(Touch(aim, 2, 0, 48)); Refresh();
            Check(aim.IsManualAim && Get<int>(guide, "pointCount") == 6, "Held single shot presents one path");
            var wall = new GameObject("AimWall", typeof(BoxCollider2D));
            wall.transform.position = Get<Vector3[]>(guide, "points")[2];
            Physics2D.SyncTransforms(); Refresh();
            Check(Get<int>(guide, "pointCount") > 0 && Get<int>(guide, "pointCount") < 3, "Guide stops at a wall");
            wall.GetComponent<BoxCollider2D>().isTrigger = true; Physics2D.SyncTransforms(); Refresh();
            Check(Get<int>(guide, "pointCount") == 6, "Loot triggers do not obstruct manual aim");
            UnityEngine.Object.DestroyImmediate(wall);
            bow.TrySelectMode(3); aim.OnPointerUp(Touch(aim, 2)); Refresh();
            Check(!aim.IsHeld && !guide.enabled && !controls.HasFirePress, "Mode change cancels pending single shot");
            move.OnPointerDown(Touch(move, 1)); move.OnDrag(Touch(move, 1, -60));
            aim.OnPointerDown(Touch(aim, 2)); aim.OnDrag(Touch(aim, 2, 10));
            Check(!aim.IsManualAim && controls.HasFirePress, "Sub-threshold drift preserves immediate autofire");
            aim.OnDrag(Touch(aim, 2, 0, 48)); aim.OnDrag(Touch(aim, 1, 46)); aim.OnPointerUp(Touch(aim, 1));
            Check(aim.IsManualAim && controls.ResolveShotDirection().y > .99f && controls.Movement.x < -.99f,
                "Other finger cannot steer or release the automatic trigger");
            aim.OnDrag(Touch(aim, 2, 0, 12));
            Check(aim.IsManualAim, "Steering persists between enter and exit thresholds");
            aim.OnDrag(Touch(aim, 2, 0, 4));
            Check(!aim.IsManualAim && controls.ResolveShotDirection().x > .98f, "Returning to center reacquires the crystal");
            aim.OnDrag(Touch(aim, 2, 0, 48)); Refresh();
            Set(bow, "nextShotTime", 0f);
            // Dispatch the first press now. Offscreen captures can otherwise eat the first simulation frame.
            Call(player, "CrossBowController");
            Check(arrows[0] == 39 && !controls.HasFirePress, "Initial automatic shot consumes only one arrow");
            firingStart = player.transform.position; firingTime = Time.time; phase++;
        }
        else if (phase == 22 && Time.time >= firingTime + .48f)
        {
            Check(player.transform.position.x < firingStart.x - .1f && controls.FireHeld && arrows[0] <= 38,
                $"Player walks left while firing up. x={firingStart.x} to {player.transform.position.x}, held={controls.FireHeld}, ammo={arrows[0]}");
            var shots = UnityEngine.Object.FindObjectsOfType<ArrowDef>();
            Check(shots.Length >= 2 && shots.All(a => a.GetComponent<Rigidbody2D>().velocity.normalized.y > .99f),
                "Launched automatic shots travel along the manual heading");
            CaptureAim("automatic");
            aim.OnPointerUp(Touch(aim, 2)); Refresh();
            Check(!controls.FireHeld && !controls.HasFirePress && !guide.enabled && controls.Movement.x < -.99f,
                "Releasing fire keeps movement and clears preview");
            move.OnPointerUp(Touch(move, 1)); arrowsOnRelease = arrows[0]; firingTime = Time.time; phase++;
        }
        else if (phase == 23 && Time.time >= firingTime + .25f)
        {
            Check(arrows[0] == arrowsOnRelease, "No extra automatic shot on release");
            aim.OnPointerDown(Touch(aim, 2)); aim.OnDrag(Touch(aim, 2, 40)); Refresh();
            ui.ToggleMenu(); Refresh(); aim.OnPointerUp(Touch(aim, 2)); ui.StartGame(); Refresh();
            Call(player, "CrossBowController");
            Check(arrows[0] == arrowsOnRelease && !aim.IsHeld && !guide.enabled && !controls.HasFirePress,
                "Pause, release and resume discard steering and queued shots");
            foreach (string interruption in new[] { "OnApplicationFocus", "OnApplicationPause", "OnSdkPause" })
            {
                aim.OnPointerDown(Touch(aim, 2)); aim.OnDrag(Touch(aim, 2, 40)); Refresh();
                Check(guide.enabled && aim.IsHeld, "Trigger active before " + interruption);
                bool pause = interruption != "OnApplicationFocus";
                Call(controls, interruption, pause); Refresh(); Call(controls, interruption, !pause); Refresh();
                Call(player, "CrossBowController");
                Check(arrows[0] == arrowsOnRelease && !aim.IsHeld && !guide.enabled && !controls.HasFirePress,
                    "No residual presses after " + interruption);
            }
            bow.SaveArrowCounts();
            arrows[0] = 0; bow.LoadArrowCounts(); Refresh();
            Check(bow.GetArrowCount(0) == arrowsOnRelease && Get<Text[]>(bow, "arrowCountsText")[0].text
                == CrossbowController.FormatArrowCount(arrowsOnRelease), "Loading refreshes the ammunition display");
            player.TeleportPlayerHome(); GameProgress.SaveNow();
            Check(WaveSpawner.ActiveArena == null && RedefineYG.PlayerPrefs.GetInt("ArenaRunActive", 1) == 0,
                "The isolated test returns to camp without a running arena checkpoint");
            Finish(true, "Mobile crossbow, multitouch movement, manual trajectories and ammunition feedback passed");
        }
    }

    static void CheckGameplayChanges(MobileControls controls)
    {
        // Frozen dynamic shore boxes used to allocate ~17 MiB every 60 steps, including in camp.
        var originalMode = Physics2D.simulationMode;
        try
        {
            Physics2D.simulationMode = SimulationMode2D.Script;
            Physics2D.SyncTransforms();
            for (int i = 0; i < 12; i++) Physics2D.Simulate(.02f);
            long baseline = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            bool ran = true;
            for (int i = 0; i < 300; i++) ran &= Physics2D.Simulate(.02f);
            long growth = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() - baseline;
            Check(ran && growth < 1024 * 1024, $"Camp Physics2D native allocation delta over 300 steps: {growth} bytes");
        }
        finally { Physics2D.simulationMode = originalMode; }
        CheckHudRefresh(controls); CheckMobCoins(); CheckHudScaling(controls); CheckShopScaling(); CheckOtherUiScaling(); MeasureHud(controls);
    }
    static void CheckOtherUiScaling()
    {
        var deathPanel = Get<GameObject>(monetization, "deathPanel");
        var tutorial = UnityEngine.Object.FindObjectsOfType<TipsManager>().First(t => Get<bool>(t, "guidedTutorial"));
        try
        {
            foreach (float scale in new[] { .8f, 1f, 1.2f })
            foreach (string language in new[] { "ru", "en" })
            {
                RuStoreMenu.SetInterfaceScale(scale); GameLocalization.SetSelection(language);
                deathPanel.SetActive(true); GameLocalization.RefreshAll();
                Check(Mathf.Approximately(deathPanel.transform.Find("RuStoreDeathSafeContent/DeathDialog").localScale.x, scale),
                    "Death menu uses the interface scale without changing its reward handlers");
                CaptureLayout("Builds/RuStoreValidation/Previews/death-" + language + "-scale" + Mathf.RoundToInt(scale * 100) + ".png",
                    new Vector2Int(1280, 720), player.gameObject.scene, screen:deathPanel.transform);
                deathPanel.SetActive(false);
                tutorial.RestartGuide(); Call(tutorial, "TickGuided"); Canvas.ForceUpdateCanvases();
                var body = Get<TextMeshProUGUI>(tutorial, "guideBodyText"); body.ForceMeshUpdate();
                Check(Get<RectTransform>(tutorial, "guideRoot").gameObject.activeInHierarchy, "Scaled tutorial stays visible");
                Capture("tutorial-" + language + "-scale" + Mathf.RoundToInt(scale * 100) + ".png");
                foreach (TipsManager.GuideStep lesson in Enum.GetValues(typeof(TipsManager.GuideStep)))
                {
                    Set(tutorial, "step", lesson); Call(tutorial, "RenderCurrent");
                    typeof(TipsManager).GetMethod("PositionGuide", Fields).Invoke(tutorial, new object[] { null, null, false, false });
                    GameLocalization.RefreshAll(); Canvas.ForceUpdateCanvases(); body.ForceMeshUpdate();
                    if (body.isTextOverflowing) Capture("tutorial-overflow-" + lesson + "-" + language + ".png");
                    Check(!body.isTextOverflowing,
                        "Tutorial text fits after interface scaling: " + lesson + " " + language + " " + scale
                        + "; height=" + body.rectTransform.rect.height + "; preferred=" + body.preferredHeight);
                }
                tutorial.SkipGuide();
                foreach (var arena in UnityEngine.Object.FindObjectsOfType<WaveSpawner>(true))
                {
                    Call(arena, "LayoutPairedBossHud");
                    var bar = Get<GameObject>(arena, "bossHPBar10").GetComponent<RectTransform>();
                    float safeWidth = Screen.safeArea.width / Screen.width * ((RectTransform)bar.parent).rect.width;
                    Check(Mathf.Approximately(bar.localScale.x, Mathf.Min(scale, safeWidth * .5f / (arena.IsCrimson || arena.IsFinalBossWave ? 536f : 260f))),
                        "Boss bars react to interface scale while remaining within their safe width");
                }
            }
        }
        finally { deathPanel.SetActive(false); tutorial.SkipGuide(); RuStoreMenu.SetInterfaceScale(1f); GameLocalization.SetSelection("ru"); }
    }
    static void CheckMobCoins()
    {
        var randomState = UnityEngine.Random.state;
        var activeField = typeof(WaveSpawner).GetField("<ActiveArena>k__BackingField", BindingFlags.NonPublic | BindingFlags.Static);
        var originalArena = WaveSpawner.ActiveArena;
        var crimson = UnityEngine.Object.FindObjectsOfType<WaveSpawner>(true).First(value => value.IsCrimson);
        var rows = new List<string> { "baseValue\tcrimson\trolls\tcoins\treward\toldReward\tincomeRatio" };
        try
        {
            foreach (bool crimsonMode in new[] { false, true })
            {
                activeField.SetValue(null, crimsonMode ? crimson : null);
                Vector3 position = crimsonMode ? crimson.GetComponent<Collider2D>().bounds.center : new Vector3(2500, 2500, 0);
                var paths = new[] { "Assets/Prefabs/LvlComponent/Money.prefab" }.Concat(
                    Directory.GetFiles("Assets/Prefabs/Money", "*.prefab")).ToArray();
                foreach (string path in paths)
                {
                    const int rolls = 900;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    int value = Get<int>(prefab.GetComponent<Coin>(), "coinValue");
                    UnityEngine.Random.InitState(4108 + value);
                    var existing = new HashSet<int>(UnityEngine.Object.FindObjectsOfType<Coin>().Select(c => c.GetInstanceID()));
                    for (int i = 0; i < rolls; i++) WaveSpawner.SpawnEnemyLoot(prefab, position, Quaternion.identity);
                    var drops = UnityEngine.Object.FindObjectsOfType<Coin>().Where(c => !existing.Contains(c.GetInstanceID())).ToArray();
                    long total = drops.Sum(c => (long)Get<int>(c, "coinValue"));
                    long oldReward = (long)value * rolls * (crimsonMode ? 2 : 1);
                    double ratio = (double)total / oldReward;
                    Check(drops.Length > rolls * 1.27 && drops.Length < rolls * 1.40, "Enemy coins appear about one third more often: " + path);
                    Check(ratio > 1.90 && ratio < 2.10, "Expected mob coin income is x2, not x4: " + path + "; crimson=" + crimsonMode + "; ratio=" + ratio);
                    int baseReward = value * (crimsonMode ? 2 : 1);
                    Check(drops.All(c => Get<int>(c, "coinValue") >= baseReward * 3 / 2
                        && Get<int>(c, "coinValue") <= (baseReward * 3 + 1) / 2), "Each coin gets only one 50 percent value increase");
                    rows.Add(value + "\t" + crimsonMode + "\t" + rolls + "\t" + drops.Length + "\t" + total + "\t" + oldReward
                        + "\t" + ratio.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
                    foreach (var drop in drops) UnityEngine.Object.DestroyImmediate(drop.gameObject);
                }
            }
            activeField.SetValue(null, null);
            var source = new GameObject("NonCoinEnemyLoot");
            var other = WaveSpawner.SpawnEnemyLoot(source, Vector3.zero, Quaternion.identity);
            Check(other != null && UnityEngine.Object.FindObjectsOfType<Transform>().Count(t => t.name == "NonCoinEnemyLoot(Clone)") == 1,
                "Non-coin loot is not duplicated");
            UnityEngine.Object.DestroyImmediate(other); UnityEngine.Object.DestroyImmediate(source);
            var coinObject = new GameObject("UnscaledCoin", typeof(Coin));
            var coin = coinObject.GetComponent<Coin>();
            coin.ConfigureTrainingCoin(5, null);
            Check(Get<int>(coin, "coinValue") == 5, "Training and direct coins keep their configured value");
            Set(coin, "coinValue", int.MaxValue); coin.ScaleReward(6, 2);
            Check(Get<int>(coin, "coinValue") == int.MaxValue, "Scaled coin values saturate safely at int.MaxValue");
            UnityEngine.Object.DestroyImmediate(coinObject);
            File.WriteAllLines("Builds/RuStoreValidation/mob-coins.tsv", rows);
        }
        finally { activeField.SetValue(null, originalArena); UnityEngine.Random.state = randomState; }
    }
    static void CheckHudRefresh(MobileControls controls)
    {
        float hp = player.hp, maximum = player.maxHp;
        int originalCoins = player.totalCoins;
        var statistics = UnityEngine.Object.FindObjectOfType<Stats>();
        int originalKills = statistics.countEnemyDead;
        var arrows = Get<int[]>(player.crossbowController, "arrowCounts"); int originalArrows = arrows[0];
        player.hp = 99.1f; player.maxHp = 123.1f; Call(player, "UpdateHudValues");
        Check(Get<TMP_Text>(player, "hpValueText").text == "100 / 124", "Cached health display still rounds both values up");
        player.hp = 90.1f; Call(player, "UpdateHudValues");
        Check(Get<TMP_Text>(player, "hpValueText").text == "91 / 124", "Health changes invalidate the HUD cache");
        player.totalCoins = 1234; Call(player, "UpdateCoinText");
        Check(Get<Text>(player, "coinValueText").text == 1234.ToString("N0"), "Direct balance changes invalidate the coin display cache");
        statistics.countEnemyDead++; statistics.UpdateUI();
        Check(Get<TextMeshProUGUI>(statistics, "profileKillsText").text == statistics.TotalKills.ToString("N0"),
            "Direct kill-count changes invalidate the statistics cache");
        player.hp = hp; player.maxHp = maximum; player.totalCoins = originalCoins;
        statistics.countEnemyDead = originalKills; statistics.UpdateUI();
        Call(player, "UpdateHudValues"); Call(player, "UpdateCoinText");
        arrows[0] = 1234; controls.RefreshLayout();
        Check(Get<TextMeshProUGUI[]>(controls, "directArrowCounts")[0].text == CrossbowController.FormatArrowCount(1234),
            "Arrow inventory changes invalidate touch HUD counts");
        arrows[0] = originalArrows; controls.RefreshLayout();
    }
    static void CheckHudScaling(MobileControls controls)
    {
        var hud = Get<RectTransform>(controls, "hudSafeArea");
        var status = Get<RectTransform>(controls, "combatStatus");
        var wallet = Get<RectTransform>(controls, "wallet");
        var mirror = Get<RectTransform>(controls, "mirrorProgress");
        var buttons = Get<RectTransform[]>(controls, "editableControls").Where(rect => rect != status).ToArray();
        var sizes = buttons.Select(rect => rect.sizeDelta).ToArray();
        var positions = buttons.Select(rect => rect.anchoredPosition).ToArray();
        var scales = buttons.Select(rect => rect.localScale).ToArray();
        RuStoreMenu.SetInterfaceScale(1f); controls.RefreshLayout(); Canvas.ForceUpdateCanvases();
        var walletPosition = ScreenPoint(wallet, Vector2.zero);
        var mirrorPosition = ScreenPoint(mirror, Vector2.zero);
        CheckDamageBehindHud(controls);
        Rect originalStatusBounds = ScreenBounds(status);
        Rect viewport = ScreenBounds((RectTransform)status.GetComponentInParent<Canvas>().rootCanvas.transform);
        float statusWidth = ScreenBounds(status).width;
        Rect originalHudBounds = ScreenBounds(hud);
        foreach (float scale in new[] { .8f, 1f, 1.2f })
        {
            RuStoreMenu.SetInterfaceScale(scale); controls.RefreshLayout(); Canvas.ForceUpdateCanvases();
            Check(SameBounds(ScreenBounds(hud), originalHudBounds), "HUD safe area does not shrink or drift at " + scale);
            CheckStatusAnchor(originalStatusBounds.xMin, originalStatusBounds.yMax);
            Check(Vector2.Distance(ScreenPoint(wallet, Vector2.zero), walletPosition) <= .5f
                && Vector2.Distance(ScreenPoint(mirror, Vector2.zero), mirrorPosition) <= .5f,
                "Wallet and mirror HUD keep their positions at " + scale);
            Check(Mathf.Approximately(UnityEngine.PlayerPrefs.GetFloat("LastSoldier.RuStore.InterfaceScale.v1"), scale), "Interface scale persists locally");
            for (int i = 0; i < buttons.Length; i++) Check(buttons[i].sizeDelta == sizes[i] && buttons[i].anchoredPosition == positions[i]
                && buttons[i].localScale == scales[i], "Interface scale leaves touch controls independent: " + buttons[i].name);
            // Simulate both landscape cutouts without changing the Editor display.
            Vector2 min = hud.anchorMin, max = hud.anchorMax;
            foreach (bool leftCutout in new[] { true, false })
            {
                SetViewportArea(hud, new Vector2(leftCutout ? .055f : 0f, .03f), new Vector2(leftCutout ? 1f : .945f, .98f));
                Canvas.ForceUpdateCanvases();
                CheckStatusAnchor(originalStatusBounds.xMin, originalStatusBounds.yMax);
            }
            SetViewportArea(hud, min, max);
            Capture("hud-scale-" + Mathf.RoundToInt(scale * 100) + ".png");

            void CheckStatusAnchor(float x, float y)
            {
                Rect statusBounds = ScreenBounds(status);
                Check(Mathf.Abs(statusBounds.xMin - x) <= .5f && Mathf.Abs(statusBounds.yMax - y) <= .5f,
                    "Combat status keeps its saved display position at " + scale);
                Check(Mathf.Abs(statusBounds.width - statusWidth * scale) <= .5f, "Combat status resizes around its top-left corner");
            }
        }
        RuStoreMenu.SetInterfaceScale(1f); controls.RefreshLayout();
        var statusX = UnityEngine.PlayerPrefs.GetFloat(StatusLayoutKey + ".X");
        var statusY = UnityEngine.PlayerPrefs.GetFloat(StatusLayoutKey + ".Y");
        bool hasStatus = UnityEngine.PlayerPrefs.HasKey(StatusLayoutKey + ".X");
        try
        {
            UnityEngine.PlayerPrefs.DeleteKey(StatusLayoutKey + ".X");
            UnityEngine.PlayerPrefs.DeleteKey(StatusLayoutKey + ".Y");
            Call(controls, "ApplySavedLayout");
            Vector2 min = hud.anchorMin, max = hud.anchorMax;
            try
            {
                SetViewportArea(hud, new Vector2(.055f, 0), Vector2.one);
                Canvas.ForceUpdateCanvases();
                Check(Mathf.Abs(ScreenBounds(status).xMin - viewport.xMin) <= .5f
                    && Mathf.Abs(ScreenBounds(status).yMax - viewport.yMax) <= .5f
                    && ScreenBounds(hud).xMin > viewport.xMin + 1f,
                    "Default combat status touches the physical top-left even when the HUD safe area has an inset");
                LocalizationChecks.CaptureView(Path.GetFullPath("Builds/RuStoreValidation/Previews/hud-full-edge.png"),
                    Screen.width, Screen.height, () =>
                    {
                        var hits = new List<RaycastResult>();
                        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = ScreenBounds(status).center }, hits);
                        Check(!hits.Any(hit => hit.gameObject.transform.IsChildOf(status)), "Combat status passes taps through during gameplay");
                    });
            }
            finally { SetViewportArea(hud, min, max); }
        }
        finally
        {
            if (hasStatus)
            {
                UnityEngine.PlayerPrefs.SetFloat(StatusLayoutKey + ".X", statusX);
                UnityEngine.PlayerPrefs.SetFloat(StatusLayoutKey + ".Y", statusY);
            }
            Call(controls, "ApplySavedLayout");
        }
    }
    static void CheckDamageBehindHud(MobileControls controls)
    {
        var numbers = UnityEngine.Object.FindObjectOfType<DamageNumbers>();
        var wallet = Get<RectTransform>(controls, "wallet");
        var hud = wallet.GetComponentInParent<Canvas>().rootCanvas;
        bool enabled = DamageNumbers.IsEnabled;
        try
        {
            if (!enabled) DamageNumbers.SetEnabled(true);
            Call(numbers, "Clear");
            DamageNumbers.Show(player.transform, 100, 95.95);
            var label = numbers.GetComponentsInChildren<TextMeshPro>().Single();
            var mesh = label.GetComponent<MeshRenderer>();
            Check(mesh.sortingLayerID == hud.sortingLayerID && mesh.sortingOrder < hud.sortingOrder
                && mesh.sortingOrder > player.GetComponentsInChildren<SpriteRenderer>().Max(s => s.sortingOrder),
                "Damage remains above the hero and below the wallet and combat HUD");
            var camera = Camera.main;
            var center = ScreenBounds(wallet).center;
            float depth = camera.WorldToScreenPoint(player.transform.position).z;
            label.transform.position = camera.ScreenToWorldPoint(new Vector3(center.x, center.y, depth));
            label.ForceMeshUpdate();
            Check(ScreenBounds(wallet).Contains(camera.WorldToScreenPoint(label.transform.position)),
                "The test hit lands directly on the wallet");
            LocalizationChecks.CaptureView(Path.GetFullPath("Builds/RuStoreValidation/Previews/hud-wallet-hit.png"), Screen.width, Screen.height);
            label.transform.position = camera.ScreenToWorldPoint(new Vector3(center.x, center.y - Screen.height * .1f, depth));
            LocalizationChecks.CaptureView(Path.GetFullPath("Builds/RuStoreValidation/Previews/hud-visible-hit.png"), Screen.width, Screen.height);
        }
        finally
        {
            Call(numbers, "Clear");
            if (!enabled) DamageNumbers.SetEnabled(false);
        }
    }
    static void CheckShopScaling()
    {
        var shop = UnityEngine.Object.FindObjectOfType<Shop>();
        bool inRange = Get<bool>(shop, "isPlayerInRange");
        Set(shop, "isPlayerInRange", true); shop.OpenShop();
        Check(shop.IsOpen, "Existing merchant opens through the trade handler");
        var trainer = Get<Beka>(shop, "upgradeShop");
        int damageIndex = Array.FindIndex(trainer.upgradeItems, item => item.itemType == Beka.UpgradeItemType.ArrowDamage);
        var damage = trainer.upgradeItems[damageIndex];
        var damageHint = Get<TextMeshProUGUI[]>(trainer, "upgradeDetails")[damageIndex];
        int originalLevel = damage.purchaseCount;
        try
        {
            shop.ShowUpgrades();
            int[] gains = { 0, 0, 1, 2, 2, 2, 3, 4 };
            int[] next = { 2, 2, 3, 6, 6, 6, 7 };
            for (int level = 0; level < next.Length; level++)
            {
                damage.purchaseCount = level;
                trainer.RefreshOffers();
                Check(damage.ArrowDamageBonus() == gains[level] && damage.ArrowDamageBonus(1) == gains[level + 1]
                    && damageHint.text.EndsWith("+1 на уровне " + next[level]),
                    "Damage hint reflects actual rounded level progression from level " + level);
            }
        }
        finally { damage.purchaseCount = originalLevel; shop.ShowGoods(); }
        int piercing = Array.FindIndex(shop.shopItems, item => item.itemType == Shop.ItemType.ArrowPiercing);
        var controls = UnityEngine.Object.FindObjectOfType<MobileControls>();
        var bolt = Get<Image[]>(controls, "arrowIcons")[3].sprite;
        var card = Get<Button[]>(shop, "buyButtons")[piercing].transform.parent.Find("ItemIcon").GetComponent<Image>();
        Check(card.sprite == bolt && card.color == Color.white, "Merchant uses the same piercing bolt as the HUD");
        shop.BuyItem(piercing);
        Check(shop.IsQuantityOpen && Get<Image>(shop, "quantityIcon").sprite == bolt, "Purchase confirms the same piercing bolt");
        var goods = Get<Button[]>(shop, "buyButtons").Select(button =>
            button.transform.parent.Find("ItemInfo").GetComponent<TextMeshProUGUI>()).ToArray();
        var piercingPack = shop.shopItems[piercing];
        var bow = player.crossbowController;
        int startCount = bow.GetArrowCount(3), startCoins = player.totalCoins;
        try
        {
            player.AddCoin(2 * piercingPack.itemPrice);
            shop.IncreaseQuantity();
            shop.ConfirmPurchase();
            int expected = startCount + 2 * piercingPack.itemValue;
            Check(!shop.IsQuantityOpen && bow.GetArrowCount(3) == expected && player.totalCoins == startCoins
                && goods[piercing].text.StartsWith($"{piercingPack.itemValue:N0} шт. · в запасе {expected:N0}\n"),
                "Buying two packs updates the stock immediately in the open shop: " + goods[piercing].text);
            shop.BuyItem(piercing);
            shop.CloseQuantity();
            Check(bow.GetArrowCount(3) == expected && player.totalCoins == startCoins,
                "Cancelling a second purchase preserves coins and stock");
        }
        finally
        {
            bow.AddArrows(3, startCount - bow.GetArrowCount(3));
            if (player.totalCoins != startCoins) player.AddCoin(startCoins - player.totalCoins);
        }
        shop.ShowGoods();
        var panel = Get<GameObject>(shop, "panelShop");
        var content = panel.transform.Find("RuStoreShopSafeContent");
        var title = content.Find("ForestShopTitle");
        var quantityDialog = Get<GameObject>(shop, "quantityPanel").transform.Find("QuantityDialog");
        try
        {
            CheckWindowPositions(null, title, content.Find("ForestWallet"), content.Find("GoodsTab"));
            shop.BuyItem(0);
            Check(shop.IsQuantityOpen, "Purchase quantity dialog opens before the scale check");
            CheckWindowPositions(null, quantityDialog);
            // The merchant accepts bulk orders. Keep room for the full numeric range even on a short display.
            var inventory = Get<int[]>(bow, "arrowCounts");
            var saved = (int[])inventory.Clone();
            try
            {
                inventory[0] = int.MaxValue; inventory[1] = 1234567; inventory[2] = 9999; inventory[3] = 100000;
                RuStoreMenu.SetInterfaceScale(1.2f);
                foreach (string locale in new[] { "ru", "en" })
                {
                    GameLocalization.SetSelection(locale);
                    shop.ShowGoods();
                    string preview = $"Builds/RuStoreValidation/Previews/shop-large-{locale}.png";
                    LocalizationChecks.CaptureView(Path.GetFullPath(preview), 854, 393, () =>
                    {
                        foreach (var detail in goods)
                        {
                            detail.ForceMeshUpdate();
                            Check(detail.textInfo.lineCount == 2 && !detail.isTextOverflowing,
                                "Full stock fits alongside the effect in " + locale + ": " + detail.text);
                        }
                    });
                }
            }
            finally { Array.Copy(saved, inventory, saved.Length); shop.ShowGoods(); }
            foreach (float scale in new[] { .8f, 1f, 1.2f })
            foreach (string language in new[] { "ru", "en" })
            foreach (var size in new[] { new Vector2Int(854, 393), new Vector2Int(1280, 720) })
            {
                RuStoreMenu.SetInterfaceScale(scale); GameLocalization.SetSelection(language);
                foreach (var tab in new[] { (name:"goods", open:(Action)shop.ShowGoods), (name:"upgrades", open:(Action)shop.ShowUpgrades),
                    (name:"weapons", open:(Action)(() => { shop.ShowUpgrades(); trainer.ShowWeaponUpgrades(); })),
                    (name:"bonuses", open:(Action)shop.ShowBonuses), (name:"achievements", open:(Action)shop.ShowAchievements),
                    (name:"quantity", open:(Action)(() => { shop.ShowGoods(); shop.BuyItem(0); })) })
                {
                    tab.open(); GameLocalization.RefreshAll();
                    if (tab.name == "goods")
                    {
                        Check(goods.Length == 6, "The merchant sells all six types of goods");
                        for (int i = 0; i < goods.Length; i++)
                        {
                            var pack = shop.shopItems[i];
                            int count = pack.itemType switch
                            {
                                Shop.ItemType.Arrow => bow.GetArrowCount(0),
                                Shop.ItemType.ArrowPoison => bow.GetArrowCount(1),
                                Shop.ItemType.ArrowHoly => bow.GetArrowCount(2),
                                Shop.ItemType.ArrowPiercing => bow.GetArrowCount(3),
                                Shop.ItemType.Mirorr => player.MirrorCount,
                                Shop.ItemType.PoitionHeal => player.PotionCount,
                                _ => throw new Exception("Unexpected merchandise " + pack.itemType)
                            };
                            string stock = language == "ru" ? $"{pack.itemValue:N0} шт. · в запасе {count:N0}" : $"Pack of {pack.itemValue:N0} · owned {count:N0}";
                            Check(goods[i].text.StartsWith(stock + "\n")
                                && (language == "ru" || !goods[i].text.Any(c => c >= 'А' && c <= 'я')),
                                "The shop shows stock and translated effects for " + shop.shopItems[i].itemType + ": " + goods[i].text);
                        }
                    }
                    if (tab.name == "upgrades")
                        Check(damageHint.text.Contains(language == "ru" ? "на уровне" : "at level"),
                            "Damage threshold is visible in " + language + ": " + damageHint.text);
                    if (tab.name == "weapons")
                    {
                        var details = Get<TextMeshProUGUI[]>(trainer, "upgradeDetails");
                        foreach (var type in new[] { Beka.UpgradeItemType.Shotgun, Beka.UpgradeItemType.Automatic })
                        {
                            int index = Array.FindIndex(trainer.upgradeItems, item => item.itemType == type);
                            var hint = details[index];
                            Check(hint.isActiveAndEnabled && hint.text.Contains(language == "ru" ? "«Огонь»" : "Fire")
                                && hint.text.Contains(type == Beka.UpgradeItemType.Shotgun ? "3" : language == "ru" ? "пальцем" : "Drag"),
                                "Mobile shop explains touch gestures in " + language + " for " + type + ": " + hint.text);
                        }
                    }
                    string name = "Builds/RuStoreValidation/Previews/shop-" + tab.name + "-" + size.x + "-" + language + "-scale" + Mathf.RoundToInt(scale * 100) + ".png";
                    LocalizationChecks.CaptureView(Path.GetFullPath(name), size.x, size.y, () =>
                    {
                        Check(Mathf.Approximately(title.localScale.x, scale) && Mathf.Approximately(quantityDialog.localScale.x, scale),
                            "Merchant and purchase dialog use the saved interface scale");
                        foreach (var text in panel.GetComponentsInChildren<TMP_Text>().Where(t => t.isActiveAndEnabled))
                        { text.ForceMeshUpdate(); Check(!text.isTextOverflowing, "Merchant text fits: " + text.name + " " + text.text + " " + name); }
                        if (tab.name == "goods")
                            foreach (var info in goods)
                                Check(info.textInfo.lineCount == 2, "One line for stock, one for effect: " + info.text + " " + name);
                    });
                }
            }
        }
        finally
        {
            shop.CloseShop(); Set(shop, "isPlayerInRange", inRange);
            RuStoreMenu.SetInterfaceScale(1f); GameLocalization.SetSelection("ru");
        }
    }
    static void Next() { phase++; frame = Time.frameCount + 8; }
    static void CheckLocalNickname(Scene scene)
    {
        Check(!GameProgress.SetLocalNickname(" \n\t "), "Blank local names are rejected");
        Check(GameProgress.NormalizeLocalNickname(new string('я', 24)).Length == GameProgress.LocalNicknameLimit,
            "Local name length is bounded");
        Check(GameProgress.NormalizeLocalNickname(new string('x', 19) + "😀").Length == 19,
            "Local name truncation does not split a surrogate pair");
        Check(GameProgress.SetLocalNickname("  Сохранить  ") && GameProgress.LocalNickname == "Сохранить", "Local name is trimmed and saved");
        var display = UnityEngine.Object.FindObjectsOfType<UserDisplay>().First(value => value.gameObject.scene == scene
            && Get<TextMeshProUGUI>(value, "profileNameText") != null);
        var label = Get<TextMeshProUGUI>(display, "profileNameText");
        GameLocalization.SetSelection("en"); GameLocalization.RefreshAll();
        Check(label.text == "Сохранить" && !label.richText && !YG2.player.auth, "Custom names are not translated, interpreted as markup or treated as authentication");
        GameLocalization.SetSelection("ru");
        Check(GameProgress.SetLocalNickname("<b>Имя</b>") && label.text == "<b>Имя</b>" && !label.richText,
            "Profile shows name markup literally");
        label.GetComponent<Button>().onClick.Invoke();
        var input = GameObject.Find("RuStoreDialog/Panel/Nickname").GetComponent<TMP_InputField>();
        input.text = "Солдат тест"; Click("RuStoreDialog", "SaveNickname");
        Check(!RuStoreMenu.IsOverlayOpen && label.text == "Солдат тест"
            && UnityEngine.PlayerPrefs.GetString("LastSoldier.RuStore.Nickname.v1") == label.text,
            "Profile name opens the editor and Save refreshes the persistent local display");
    }
    static void CheckMenuControlsSave()
    {
        RuStoreMenu.OpenMainControls();
        var preview = UnityEngine.Object.FindObjectOfType<MobileControls>();
        Check(preview != null && preview.IsControlsSettingsOpen && !preview.CanControl
            && UnityEngine.Object.FindObjectOfType<PlayerController>() == null, "Menu controls editor opens without a gameplay scene or combat input");
        preview.ResetControls();
        Get<Slider>(preview, "sizeSlider").value = 1.1f;
        Get<Slider>(preview, "opacitySlider").value = .73f;
        preview.BeginLayoutEdit();
        var movement = Get<RectTransform[]>(preview, "editableControls")[0];
        var before = movement.anchoredPosition;
        var center = RectTransformUtility.WorldToScreenPoint(null, movement.position);
        Check(preview.BeginControlDrag(movement, center), "Main-menu preview uses the existing control drag handler");
        preview.DragControl(center + new Vector2(18, 10)); preview.EndControlDrag();
        Check(movement.anchoredPosition != before, "A menu layout drag changes the preview position");
        var status = Get<RectTransform>(preview, "combatStatus");
        Canvas.ForceUpdateCanvases();
        var statusBounds = ScreenBounds(status);
        Check(status.gameObject.activeInHierarchy && Mathf.Abs(statusBounds.xMin) <= .5f
            && Mathf.Abs(statusBounds.yMax - Screen.height) <= .5f, "Main-menu preview starts with the status at the actual display corner");
        // Use the Editor's rendered view for raycasting; the batch overlay is not drawn on screen.
        LocalizationChecks.CaptureView(Path.GetFullPath("Builds/RuStoreValidation/Previews/main-status-layout.png"),
            Screen.width, Screen.height, () => DragStatus(status, new Vector2(Screen.width * .04f, -Screen.height * .28f)));
        var movedStatus = ScreenBounds(status);
        Check(movedStatus.xMin > statusBounds.xMin && movedStatus.yMax < statusBounds.yMax,
            "The visible panel responds to pointer dragging in the main menu");
        statusPositionInMenu = new Vector2(movedStatus.xMin / Screen.width, movedStatus.yMax / Screen.height);
        LocalizationChecks.CaptureView(Path.GetFullPath("Builds/RuStoreValidation/Previews/main-controls-layout.png"), 1280, 720);
        preview.EndLayoutEdit(true);
        layoutKey = "MobileControls.v2." + movement.name;
        layoutX = UnityEngine.PlayerPrefs.GetFloat(layoutKey + ".X");
        layoutY = UnityEngine.PlayerPrefs.GetFloat(layoutKey + ".Y");
        preview.BeginLayoutEdit(); before = movement.anchoredPosition;
        var savedStatus = status.anchoredPosition;
        preview.ResetLayout(); preview.EndLayoutEdit(false);
        Check(movement.anchoredPosition == before && Mathf.Approximately(UnityEngine.PlayerPrefs.GetFloat(layoutKey + ".X"), layoutX),
            "Cancelling a menu layout edit restores the saved layout without overwriting it");
        Check(status.anchoredPosition == savedStatus && Mathf.Abs(UnityEngine.PlayerPrefs.GetFloat(StatusLayoutKey + ".X") - statusPositionInMenu.x) < .001f,
            "Cancelling a reset preserves the HUD position");
        preview.CloseControlsSettings();
        Check(!RuStoreMenu.IsOverlayOpen, "Closing the preview releases its modal state");
        RuStoreMenu.OpenMainControls();
        preview = UnityEngine.Object.FindObjectOfType<MobileControls>();
        preview.BeginLayoutEdit();
        Canvas.ForceUpdateCanvases();
        Check(SameBounds(ScreenBounds(Get<RectTransform>(preview, "combatStatus")), movedStatus),
            "Reopening the main-menu editor reloads the moved status");
        preview.EndLayoutEdit(false); preview.CloseControlsSettings();
    }
    static void DragStatus(RectTransform status, Vector2 delta)
    {
        var pointer = new PointerEventData(EventSystem.current) { position = ScreenBounds(status).center, pointerId = -1 };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Check(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(status),
            "Pointer hits the panel in the layout editor at " + pointer.position + "; hits=" + string.Join(", ", hits
                .Take(5).Select(hit => hit.gameObject.name + "/" + hit.module.name + "/" + hit.sortingOrder)));
        var target = hits[0].gameObject;
        ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
        pointer.position += delta;
        ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.dragHandler);
        ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerUpHandler);
    }
    static void CheckMenuLayouts(Scene scene, GameObject settings, Action openSettings, Action closeSettings)
    {
        Directory.CreateDirectory("Builds/RuStoreValidation/Previews");
        var menuViewport = UnityEngine.Object.FindObjectsOfType<RectTransform>()
            .First(value => value.gameObject.scene == scene && value.name == (scene.name == "Menu" ? "RuStoreBannerSafeContent" : "RuStorePauseSafeContent"));
        bool titleScreen = scene.name == "Menu";
        var actions = menuViewport.GetComponentsInChildren<Button>(true);
        var names = new[] { "Play", "GarrisonSorties", titleScreen ? "ForestSettingsButton" : "Setings",
            titleScreen ? "MainControlsSettings" : "PauseControlsSettings" };
        var navRects = names.Select(name => (RectTransform)actions.Single(button => button.name == name).transform).ToList();
        navRects.Add((RectTransform)navRects[0].parent);
        var slots = navRects.Select(rect => new Vector4(rect.anchorMin.x, rect.anchorMin.y, rect.anchorMax.x, rect.anchorMax.y)).ToArray();
        var scaler = menuViewport.GetComponentInParent<Canvas>().rootCanvas.GetComponent<CanvasScaler>();
        if (titleScreen)
        {
            mainNavigationSlots = slots; mainNavigationResolution = scaler.referenceResolution; mainNavigationMatch = scaler.matchWidthOrHeight;
        }
        else Check(mainNavigationSlots.SequenceEqual(slots) && mainNavigationResolution == scaler.referenceResolution
            && mainNavigationMatch == scaler.matchWidthOrHeight, "Title and pause use identical action slots and typography scale");
        CheckWindowPositions(null, menuViewport.Cast<Transform>().Where(child => child.gameObject.activeSelf).ToArray());
        openSettings();
        var settingsViewport = settings.transform.Find("RuStoreSettingsSafeContent");
        var scaleControl = settingsViewport.Find("InterfaceScale/ScaleSlider").GetComponent<Slider>();
        CheckWindowPositions(scaleControl, settingsViewport.Find("ForestAudioSection"), settingsViewport.Find("ForestControlsSection"),
            settingsViewport.Find("LanguageSelector"));
        settingsViewport.Find("About").GetComponent<Button>().onClick.Invoke();
        CheckWindowPositions(null, GameObject.Find("RuStoreDialog/Panel").transform);
        Click("RuStoreDialog", "CloseAbout");
        closeSettings();
        foreach (var size in new[] { new Vector2Int(854, 393), new Vector2Int(1280, 720), new Vector2Int(1024, 768), new Vector2Int(2400, 1080) })
        foreach (string language in new[] { "ru", "en" })
        foreach (float scale in new[] { .8f, 1f, 1.2f })
        {
            RuStoreMenu.SetInterfaceScale(scale);
            GameLocalization.SetSelection(language);
            string prefix = "Builds/RuStoreValidation/Previews/mobile-" + scene.name + "-" + size.x + "x" + size.y + "-" + language
                + "-scale" + Mathf.RoundToInt(scale * 100);
            CaptureLayout(prefix + ".png", size, scene);
            var viewport = UnityEngine.Object.FindObjectsOfType<RectTransform>()
                .First(value => value.gameObject.scene == scene && value.name == (scene.name == "Menu" ? "RuStoreBannerSafeContent" : "RuStorePauseSafeContent"));
            var min = viewport.anchorMin; var max = viewport.anchorMax;
            // Simulate a cutout and a loaded bottom banner without making ad requests.
            SetViewportArea(viewport, new Vector2(.055f, scene.name == "Menu" ? .17f : .03f), new Vector2(.975f, .98f));
            CaptureLayout(prefix + "-insets.png", size, scene);
            viewport.anchorMin = min; viewport.anchorMax = max;
            var stats = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Stats>(true))
                .First(value => Get<Image>(value, "profileMedal") != null);
            Get<Image>(stats, "profileMedal").GetComponent<Button>().onClick.Invoke();
            var medals = GameObject.Find("RuStoreDialog/Panel/Medals").transform;
            Check(medals.childCount == Stats.MedalCount, "Medal click shows all eight medals: " + scene.name);
            GameLocalization.RefreshAll();
            Check(medals.Find("Medal_3/Name/Text").GetComponent<TMP_Text>().text == (language == "en" ? "Platinum" : "Платина"),
                "Fourth medal is displayed as Platinum in the selected language");
            for (int index = 0; index < Stats.MedalCount; index++)
            {
                Check(medals.GetChild(index).Find("Icon").GetComponent<Image>().sprite == stats.MedalForMmr(Stats.MedalMinimumMmr(index)),
                    "Catalog uses the existing medal sprite and threshold: " + index);
                Check(Stats.MedalIndexForMmr(Stats.MedalMinimumMmr(index)) == index
                    && (index == 0 || Stats.MedalIndexForMmr(Stats.MedalMinimumMmr(index) - 1) == index - 1),
                    "Medal threshold and previous value remain correct: " + index);
            }
            CaptureLayout(prefix + "-medals.png", size, scene, screen: medals.parent, backdrop: medals.parent.parent);
            Click("RuStoreDialog", "CloseMedals");
            var profileName = Get<Image>(stats, "profileMedal").transform.parent.Find("ProfileName");
            profileName.GetComponent<Button>().onClick.Invoke();
            var namePanel = GameObject.Find("RuStoreDialog/Panel").transform;
            var oldName = GameProgress.LocalNickname;
            namePanel.Find("Nickname").GetComponent<TMP_InputField>().text = "Другое имя";
            CaptureLayout(prefix + "-nickname.png", size, scene, screen: namePanel, backdrop: namePanel.parent);
            Click("RuStoreDialog", "Cancel");
            Check(GameProgress.LocalNickname == oldName, "Cancelling the name editor leaves the stored name unchanged");
            openSettings();
            CaptureLayout(prefix + "-settings.png", size, scene, screen: settings.transform, backdrop: settings.transform);
            var settingsContent = settings.transform.Find("RuStoreSettingsSafeContent").GetComponent<RectTransform>();
            var interfaceSlider = settingsContent.Find("InterfaceScale/ScaleSlider").GetComponent<Slider>();
            Check(interfaceSlider.value == Mathf.RoundToInt(scale * 100), "Settings slider reloads the current interface scale in both scenes");
            min = settingsContent.anchorMin; max = settingsContent.anchorMax;
            foreach (bool leftCutout in new[] { true, false })
            {
                SetViewportArea(settingsContent, new Vector2(leftCutout ? .055f : 0, scene.name == "Menu" ? .17f : .03f),
                    new Vector2(leftCutout ? 1 : .945f, .98f));
                CaptureLayout(prefix + (leftCutout ? "-settings-left-cutout.png" : "-settings-right-cutout.png"), size, scene,
                    screen: settings.transform, backdrop: settings.transform);
            }
            settingsContent.anchorMin = min; settingsContent.anchorMax = max;
            settingsContent.Find("About").GetComponent<Button>().onClick.Invoke();
            var about = GameObject.Find("RuStoreDialog/Panel").transform;
            CaptureLayout(prefix + "-about.png", size, scene, screen: about, backdrop: about.parent);
            Click("RuStoreDialog", "CloseAbout");
            // Use the real serialized Back handler, not a direct hide of the panel.
            settingsContent.Find("BackTyMenu").GetComponent<Button>().onClick.Invoke();
            Check(!settings.activeSelf, "Settings Back returns to menu: " + scene.name + " " + size + " " + language);
            if (scene.name == "Menu")
            {
                Click("RuStoreBannerSafeContent", "MainControlsSettings");
                var preview = UnityEngine.Object.FindObjectOfType<MobileControls>();
                Check(preview.IsControlsSettingsOpen && SceneManager.GetActiveScene() == scene, "Control customization is directly available in the main menu");
                CaptureLayout(prefix + "-controls.png", size, scene, "RuStoreControlsSafeContent", backdrop: Get<GameObject>(preview, "settingsBackdrop").transform);
                CheckLayoutTouches(preview, prefix, size);
                Get<Button>(preview, "closeControlsSettingsButton").onClick.Invoke();
                openSettings();
                settingsContent.Find("ForestControlsSection/MobileControlsCard/MobileControlsSettings").GetComponent<Button>().onClick.Invoke();
                preview = UnityEngine.Object.FindObjectOfType<MobileControls>();
                Check(preview.IsControlsSettingsOpen, "Main-menu settings open the same controls editor");
                Get<Button>(preview, "closeControlsSettingsButton").onClick.Invoke();
                Check(settings.activeSelf && !RuStoreMenu.IsOverlayOpen, "Closing menu controls returns to the original settings screen");
            }
            else if (scene.name == "SampleScene")
            {
                var mobile = UnityEngine.Object.FindObjectOfType<MobileControls>();
                Get<Button>(mobile, "pauseControlsSettingsButton").onClick.Invoke();
                Check(mobile.IsControlsSettingsOpen && Time.timeScale == 0, "Control customization opens from pause without resuming combat");
                CaptureLayout(prefix + "-controls.png", size, scene, "RuStoreControlsSafeContent", backdrop: Get<GameObject>(mobile, "settingsBackdrop").transform);
                CheckLayoutTouches(mobile, prefix, size);
                Get<Button>(mobile, "closeControlsSettingsButton").onClick.Invoke();
                Check(!settings.activeSelf && ui.IsMenuOpen && !mobile.IsControlsSettingsOpen,
                    "Direct control customization returns to pause in one tap");
                openSettings();
                Get<Button>(mobile, "controlsSettingsButton").onClick.Invoke();
                Get<Button>(mobile, "closeControlsSettingsButton").onClick.Invoke();
                Check(settings.activeSelf && ui.IsMenuOpen && !mobile.IsControlsSettingsOpen,
                    "Control customization opened through settings returns to settings");
            }
            closeSettings();
        }
        GameLocalization.SetSelection("ru");
        RuStoreMenu.SetInterfaceScale(1f);
    }
    static void CheckLayoutTouches(MobileControls mobile, string prefix, Vector2Int size)
    {
        var safe = Get<RectTransform>(mobile, "safeArea");
        var min = safe.anchorMin; var max = safe.anchorMax;
        try
        {
            foreach (bool leftCutout in new[] { true, false })
            {
                safe.anchorMin = new Vector2(leftCutout ? .055f : 0, .03f);
                safe.anchorMax = new Vector2(leftCutout ? 1 : .945f, .98f);
                CaptureLayout(prefix + (leftCutout ? "-controls-left-cutout.png" : "-controls-right-cutout.png"), size,
                    mobile.gameObject.scene, "RuStoreControlsSafeContent", backdrop: Get<GameObject>(mobile, "settingsBackdrop").transform);
            }
        }
        finally { safe.anchorMin = min; safe.anchorMax = max; }
        mobile.BeginLayoutEdit();
        // Verify the toolbar against the default layout, independent of an offset
        // dragged earlier at the Editor's real Game View resolution.
        mobile.ResetLayout();
        LocalizationChecks.CaptureView(Path.GetFullPath(prefix + "-layout.png"), size.x, size.y, () =>
        {
            foreach (var rect in Get<RectTransform[]>(mobile, "editableControls").Where(value => value.gameObject.activeInHierarchy))
            {
                var buttons = rect.GetComponentsInChildren<Button>().Where(value => value.isActiveAndEnabled).ToArray();
                var targets = buttons.Length > 0 ? buttons.Select(value => value.GetComponent<RectTransform>()).ToArray() : new[] { rect };
                foreach (var target in targets)
                {
                    var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
                    var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                    var corners = new Vector3[4]; target.GetWorldCorners(corners);
                    Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, (corners[0] + corners[2]) * .5f);
                    var pointer = new PointerEventData(EventSystem.current) { position = point };
                    var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
                    Check(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(target),
                        "Layout toolbar leaves the draggable control accessible: " + rect.name + "/" + target.name + " " + prefix
                        + "; hit=" + (hits.Count > 0 ? hits[0].gameObject.name : "none"));
                }
            }
            foreach (var text in Get<GameObject>(mobile, "layoutToolbar").GetComponentsInChildren<TMP_Text>())
            {
                text.ForceMeshUpdate(); Check(!text.isTextOverflowing, "Layout toolbar text fits: " + text.text + " " + prefix);
            }
        });
        mobile.EndLayoutEdit(false);
    }
    static void SetViewportArea(RectTransform viewport, Vector2 min, Vector2 max)
        => typeof(RuStoreMenu).GetMethod("FitViewportBounds", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { viewport, min, max });
    static void CheckWindowPositions(Slider slider, params Transform[] windows)
    {
        float original = RuStoreMenu.InterfaceScale;
        void Apply(float scale)
        {
            if (slider != null) slider.value = Mathf.RoundToInt(scale * 100);
            else RuStoreMenu.SetInterfaceScale(scale);
            Canvas.ForceUpdateCanvases();
        }
        try
        {
            Apply(1f);
            var positions = windows.Select(window => ScreenPoint((RectTransform)window, Vector2.zero)).ToArray();
            var track = slider != null ? slider.handleRect.parent as RectTransform : null;
            Rect trackBounds = track != null ? ScreenBounds(track) : default;
            foreach (float scale in new[] { .8f, 1.2f, 1f })
            {
                Apply(scale);
                for (int i = 0; i < windows.Length; i++)
                    Check(Vector2.Distance(ScreenPoint((RectTransform)windows[i], Vector2.zero), positions[i]) <= .5f,
                        "Window anchor remains at the same screen position at " + scale + ": " + windows[i].name);
                if (track != null)
                {
                    Check(SameBounds(ScreenBounds(track), trackBounds),
                        "Scale slider track remains stationary while changing scale");
                }
            }
        }
        finally { Apply(original); }
    }
    static Vector2 ScreenPoint(RectTransform rect, Vector2 point)
    {
        var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(point));
    }
    static Rect ScreenBounds(RectTransform rect)
    {
        Vector2 min = ScreenPoint(rect, rect.rect.min), max = ScreenPoint(rect, rect.rect.max);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
    static bool SameBounds(Rect a, Rect b)
        => Vector2.Distance(a.min, b.min) <= .5f && Vector2.Distance(a.max, b.max) <= .5f;
    static void CaptureLayout(string filename, Vector2Int size, Scene scene, string rootName = null, Transform screen = null, Transform backdrop = null)
    {
        LocalizationChecks.CaptureView(Path.GetFullPath(filename), size.x, size.y, () =>
        {
            var root = screen ?? UnityEngine.Object.FindObjectsOfType<RectTransform>()
                .First(value => value.gameObject.scene == scene && value.name == (rootName ?? (scene.name == "Menu" ? "RuStoreBannerSafeContent" : "RuStorePauseSafeContent")));
            if (backdrop != null)
            {
                Check(backdrop.GetComponent<Image>().color.a >= .999f, "Menu fill is opaque: " + filename);
                var corners = new Vector3[4]; ((RectTransform)backdrop).GetWorldCorners(corners);
                var camera = backdrop.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
                var points = corners.Select(value => RectTransformUtility.WorldToScreenPoint(camera, value)).ToArray();
                Check(points.Min(value => value.x) <= 1 && points.Min(value => value.y) <= 1
                    && points.Max(value => value.x) >= size.x - 1 && points.Max(value => value.y) >= size.y - 1,
                    "Backdrop covers every edge independently of cutout and banner insets: " + filename);
                foreach (float x in new[] { 1f, size.x - 1f })
                {
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = new Vector2(x, size.y * .5f) }, hits);
                    Check(hits.Count > 0 && (hits[0].gameObject.transform == backdrop || hits[0].gameObject.transform.IsChildOf(backdrop)),
                        "Menu backdrop blocks touches at the screen edge: " + x + " " + filename);
                }
            }
            var controls = root.GetComponentsInChildren<Selectable>().Where(value => value.isActiveAndEnabled).ToArray();
            var bounds = new Dictionary<Selectable, Rect>();
            foreach (var control in controls)
            {
                var canvas = control.GetComponentInParent<Canvas>();
                var camera = canvas.rootCanvas.worldCamera;
                var corners = new Vector3[4]; ((RectTransform)control.transform).GetWorldCorners(corners);
                var points = corners.Select(value => RectTransformUtility.WorldToScreenPoint(camera, value)).ToArray();
                var rect = Rect.MinMaxRect(points.Min(value => value.x), points.Min(value => value.y), points.Max(value => value.x), points.Max(value => value.y));
                Check(rect.xMin >= -1 && rect.yMin >= -1 && rect.xMax <= size.x + 1 && rect.yMax <= size.y + 1,
                    "Touch target is inside viewport: " + control.name + " " + filename);
                Check(rect.height >= size.y * .095f * Mathf.Min(1f, RuStoreMenu.InterfaceScale), "Touch target has usable height: " + control.name + " " + filename);
                bounds[control] = rect;
                foreach (float x in new[] { .2f, .5f, .8f })
                {
                    var pointer = new PointerEventData(EventSystem.current) { position = new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, x), rect.center.y) };
                    var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
                    Check(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(control.transform),
                        "Touch reaches intended control: " + control.name + " " + x + " " + filename);
                }
                foreach (var text in control.GetComponentsInChildren<TMP_Text>().Where(value => value.isActiveAndEnabled))
                {
                    text.ForceMeshUpdate();
                    Check(!text.isTextOverflowing, "Button label is not clipped: " + text.text + " " + filename);
                }
            }
            for (int i = 0; i < controls.Length; i++) for (int j = i + 1; j < controls.Length; j++)
                Check(!bounds[controls[i]].Overlaps(bounds[controls[j]]), "Touch targets do not overlap: " + controls[i].name + "/" + controls[j].name + " " + filename);
            foreach (var text in root.GetComponentsInChildren<TMP_Text>().Where(value => value.isActiveAndEnabled))
            {
                text.ForceMeshUpdate();
                Check(!text.isTextOverflowing, "Menu text fits: " + text.name + " " + filename);
            }
        });
    }
    static T Get<T>(object obj, string field) => (T)obj.GetType().GetField(field, Fields).GetValue(obj);
    static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Fields).SetValue(obj, value);
    static void Call(object obj, string method) => obj.GetType().GetMethod(method, Fields).Invoke(obj, null);
    static void Call(object obj, string method, bool value) => obj.GetType().GetMethod(method, Fields).Invoke(obj, new object[] { value });
    static void Emit(string eventName, object value)
    { ((Delegate)client.GetType().GetField(eventName, Fields).GetValue(client)).DynamicInvoke(client, value); }
    static void Click(string root, string name) => GameObject.Find(root).GetComponentsInChildren<Button>(true).First(button => button.name == name).onClick.Invoke();
    static void Check(bool value, string message) { if (!value) throw new Exception(message); checks.Add(message); }
    static void Capture(string name)
    {
        Directory.CreateDirectory("Builds/RuStoreValidation/Previews");
        LocalizationChecks.CaptureView(Path.GetFullPath("Builds/RuStoreValidation/Previews/" + name), 1280, 720);
    }
    static void Finish(bool success, string message)
    {
        SessionState.SetBool(Flag, false); EditorApplication.update -= Tick; Application.logMessageReceived -= Log;
        PlayerSettings.companyName = SessionState.GetString(Flag + ".company", "Joe6355");
        PlayerSettings.productName = SessionState.GetString(Flag + ".product", "Последний солдат — проверка");
        Directory.CreateDirectory("Builds/RuStoreValidation");
        File.WriteAllText("Builds/RuStoreValidation/editor-checks.txt", (success ? "PASS" : "FAIL") + "\n" + message + "\nAssertions: " + checks.Count
            + "\nUnrelated vendor Editor update warnings: " + editorUpdateWarnings + "; Editor resumes: " + editorAutoResumes + "\n" + string.Join("\n", checks));
        EditorApplication.Exit(success ? 0 : 1);
    }
}
#endif
