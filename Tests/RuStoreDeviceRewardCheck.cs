#if LAST_SOLDIER_RUSTORE_QA && UNITY_ANDROID && !UNITY_EDITOR
using System.Reflection;
using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YG;

// Copy into a temporary runtime Assets folder for an explicit QA build only.
// Explicit intent extras select menu checks or the real merchant request; the launcher stays idle.
// Neither mode emits SDK events or adds coins itself.
[DefaultExecutionOrder(1000)]
public sealed class RuStoreDeviceRewardCheck : MonoBehaviour
{
    private int phase, coinsBefore, granted;
    private float nextPoll, deadline;
    private bool completed;
    private bool menuMode;
    private string originalNickname;
    private System.Collections.IEnumerator layoutRoundTrip;
    private Vector2 statusBeforeDrag;
    private PlayerController player;
    private GameMonetization.CoinsRewardResult result;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        var host = new GameObject("RuStoreDeviceRewardCheck");
        DontDestroyOnLoad(host);
        host.AddComponent<RuStoreDeviceRewardCheck>();
    }
    private void Start()
    {
        bool rewardMode;
        using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
        using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
        {
            menuMode = intent.Call<bool>("getBooleanExtra", "lastsoldier_ui_check", false);
            rewardMode = intent.Call<bool>("getBooleanExtra", "lastsoldier_reward_check", false);
        }
        if (!menuMode && !rewardMode)
        {
            phase = 100; Debug.Log("[RuStoreDeviceCheck] Idle: explicit test intent required"); return;
        }
        deadline = Time.realtimeSinceStartup + 300f;
        Debug.Log(menuMode ? "[RuStoreMenuCheck] Started: menu geometry and existing handlers; no fullscreen ad request or coin mutation"
            : "[RuStoreDeviceCheck] Started: real native merchant reward, no simulated callbacks");
    }
    private void Update()
    {
        if (menuMode) { UpdateMenus(); return; }
        if (phase >= 4 || Time.realtimeSinceStartup < nextPoll) return;
        nextPoll = Time.realtimeSinceStartup + .5f;
        if (!GameProgress.IsReady || RuStoreMenu.IsOverlayOpen) return;
        if (phase == 0)
        {
            var menu = FindObjectOfType<MainMenuController>();
            if (menu == null) return;
            phase = 1;
            menu.Play();
            return;
        }
        if (SceneManager.GetActiveScene().buildIndex != 1) return;
        if (phase == 1)
        {
            player = FindObjectOfType<PlayerController>();
            var ui = FindObjectOfType<Ui>();
            if (player == null || ui == null) return;
            ui.StartGame();
            coinsBefore = player.totalCoins;
            Debug.Log("[RuStoreDeviceCheck] BEFORE coins=" + coinsBefore);
            phase = 2;
        }
        if (phase != 2 || YG2.nowAdsShow || YG2.isPauseGame) return;
        var readiness = typeof(RuStoreAds).GetField("rewarded", BindingFlags.Instance | BindingFlags.NonPublic);
        if (readiness == null) { Fail("Reward readiness field missing"); return; }
        if (readiness.GetValue(RuStoreAds.Instance) == null) return;
        var monetization = FindObjectOfType<GameMonetization>();
        if (monetization == null) return;
        phase = 3;
        bool accepted = monetization.RequestCoinsForVideo(player, 1500, (value, amount) =>
        {
            result = value; granted = amount; completed = true;
            Debug.Log("[RuStoreDeviceCheck] CALLBACK result=" + value + " granted=" + amount);
        });
        Debug.Log("[RuStoreDeviceCheck] REQUEST accepted=" + accepted);
        if (!accepted) Fail("Production merchant request rejected");
    }
    private void LateUpdate()
    {
        if (menuMode) return;
        if (phase >= 4) return;
        if (completed && !YG2.nowAdsShow && !YG2.isPauseGame)
        {
            phase = 4;
            bool passed = result == GameMonetization.CoinsRewardResult.Granted && granted == 1500
                && player != null && player.totalCoins == coinsBefore + 1500;
            Debug.Log("[RuStoreDeviceCheck] " + (passed ? "PASS" : "FAIL") + " before=" + coinsBefore
                + " after=" + (player != null ? player.totalCoins.ToString() : "missing")
                + " granted=" + granted + " result=" + result);
            return;
        }
        if (Time.realtimeSinceStartup > deadline) Fail("Timeout phase=" + phase + " callback=" + completed);
    }
    private void Fail(string reason)
    {
        phase = menuMode ? 100 : 4;
        Debug.LogError((menuMode ? "[RuStoreMenuCheck] FAIL " : "[RuStoreDeviceCheck] FAIL ") + reason);
    }

    private void UpdateMenus()
    {
        if (phase >= 100 || Time.realtimeSinceStartup < nextPoll) return;
        nextPoll = Time.realtimeSinceStartup + 1f;
        if (Time.realtimeSinceStartup > deadline) { Fail("Menu timeout phase=" + phase); return; }
        if (!GameProgress.IsReady) return;
        try
        {
            var menu = FindObjectOfType<MainMenuController>();
            var ui = FindObjectOfType<Ui>();
            switch (phase)
            {
                case 0:
                    if (menu == null) return;
                    Debug.Log("[RuStoreMenuCheck] screen=" + Screen.width + "x" + Screen.height + " safe=" + Screen.safeArea);
                    Debug.Log("[RuStoreFrameCheck] target=" + Application.targetFrameRate + "; refresh=" + Screen.currentResolution.refreshRateRatio.value);
                    if (RuStoreMenu.IsOverlayOpen) throw new Exception("Unexpected startup modal");
                    originalNickname = GameProgress.LocalNickname;
                    ValidateMenu(GameObject.Find("RuStoreBannerSafeContent").transform, "main");
                    CheckInterfaceScale(GameObject.Find("RuStoreBannerSafeContent").transform, "main");
                    GameObject.Find("RuStoreBannerSafeContent").GetComponentsInChildren<Button>()
                        .Single(button => button.name == "MainControlsSettings").onClick.Invoke(); phase++; break;
                case 1:
                    var menuControls = FindObjectOfType<MobileControls>();
                    if (menuControls == null || !menuControls.IsControlsSettingsOpen || menuControls.CanControl || FindObjectOfType<PlayerController>() != null)
                        throw new Exception("Main controls preview did not remain separate from gameplay");
                    ValidateMenu(GameObject.Find("RuStoreControlsSafeContent").transform, "main controls");
                    ValidateBackdrop(Field<GameObject>(menuControls, "settingsBackdrop").transform);
                    layoutRoundTrip = CheckMenuLayoutRoundTrip(menuControls); phase = 11; break;
                case 11:
                    if (layoutRoundTrip.MoveNext()) break;
                    layoutRoundTrip = null;
                    menu.ShowSettings(); phase = 2; break;
                case 2:
                    ValidateMenu(menu.SettingsPanel.transform, "main settings");
                    CheckInterfaceScale(menu.SettingsPanel.transform, "main settings");
                    ValidateBackdrop(menu.SettingsPanel.transform);
                    if (menu.SettingsPanel.GetComponentsInChildren<Button>(true).Any(button => button.name == "Privacy"
                        || button.name == "Support" || button.name == "AssetCredits")) throw new Exception("Removed settings links are still present");
                    menu.SettingsPanel.transform.Find("RuStoreSettingsSafeContent/About").GetComponent<Button>().onClick.Invoke();
                    phase = 10; break;
                case 10:
                    ValidateMenu(GameObject.Find("RuStoreDialog/Panel").transform, "About");
                    ValidateBackdrop(GameObject.Find("RuStoreDialog").transform);
                    var documents = GameObject.Find("RuStoreDialog/Panel/Scroll/Documents").GetComponent<TMP_Text>();
                    if (!documents.text.Contains("CC BY") || !documents.text.Contains("dudin1918@mail.ru"))
                        throw new Exception("About is missing the local policy or attribution");
                    GameObject.Find("RuStoreDialog/Panel/CloseAbout").GetComponent<Button>().onClick.Invoke();
                    menu.SettingsPanel.transform.Find("RuStoreSettingsSafeContent/ForestControlsSection/MobileControlsCard/MobileControlsSettings")
                        .GetComponent<Button>().onClick.Invoke(); phase = 3; break;
                case 3:
                    FindObjectOfType<MobileControls>().CloseControlsSettings(); menu.CloseSettings();
                    RuStoreMenu.OpenNickname(); phase++; break;
                case 4:
                    ValidateMenu(GameObject.Find("RuStoreDialog/Panel").transform, "name dialog");
                    GameObject.Find("RuStoreDialog").GetComponentsInChildren<Button>().Single(button => button.name == "Cancel").onClick.Invoke();
                    if (GameProgress.LocalNickname != originalNickname) throw new Exception("Name cancel changed the local profile");
                    var statistics = FindObjectOfType<Stats>();
                    var medal = (Image)typeof(Stats).GetField("profileMedal", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(statistics);
                    medal.GetComponent<Button>().onClick.Invoke(); phase++; break;
                case 5:
                    ValidateMenu(GameObject.Find("RuStoreDialog/Panel").transform, "medal catalog");
                    CheckInterfaceScale(GameObject.Find("RuStoreDialog/Panel").transform, "medal catalog");
                    var cards = GameObject.Find("RuStoreDialog/Panel/Medals").transform;
                    if (cards.childCount != Stats.MedalCount || cards.GetComponentsInChildren<Image>().Count(image => image.name == "Icon" && image.sprite != null) != Stats.MedalCount)
                        throw new Exception("Medal catalog is incomplete");
                    if (Stats.MedalName(3) != "Платина") throw new Exception("Fourth medal is not Platinum");
                    RuStoreMenu.Close(); menu.Play(); phase++; break;
                case 6:
                    if (SceneManager.GetActiveScene().buildIndex != 1 || ui == null) return;
                    player = FindObjectOfType<PlayerController>();
                    coinsBefore = player.totalCoins;
                    Debug.Log("[RuStoreMenuCheck] BEFORE coins=" + coinsBefore);
                    ui.StartGame(); ui.ToggleMenu(); phase++; break;
                case 7:
                    ValidateMenu(GameObject.Find("RuStorePauseSafeContent").transform, "pause");
                    CheckInterfaceScale(GameObject.Find("RuStorePauseSafeContent").transform, "pause", FindObjectOfType<MobileControls>());
                    ui.ShowSettings(); phase++; break;
                case 8:
                    ValidateMenu(ui.SettingsPanel.transform, "pause settings");
                    CheckInterfaceScale(ui.SettingsPanel.transform, "pause settings", FindObjectOfType<MobileControls>());
                    ValidateBackdrop(ui.SettingsPanel.transform);
                    var deathPanel = Field<GameObject>(FindObjectOfType<GameMonetization>(), "deathPanel");
                    bool deathWasVisible = deathPanel.activeSelf;
                    try
                    {
                        deathPanel.SetActive(true);
                        CheckInterfaceScale(deathPanel.transform, "death menu", FindObjectOfType<MobileControls>());
                    }
                    finally { deathPanel.SetActive(deathWasVisible); }
                    FindObjectOfType<MobileControls>().OpenControlsSettings(); phase++; break;
                case 9:
                    var mobile = FindObjectOfType<MobileControls>();
                    if (!mobile.IsControlsSettingsOpen) throw new Exception("Control settings did not open");
                    ValidateMenu(GameObject.Find("RuStoreControlsSafeContent").transform, "controls");
                    CheckInterfaceScale(GameObject.Find("RuStoreControlsSafeContent").transform, "controls", mobile);
                    ValidateBackdrop(Field<GameObject>(mobile, "settingsBackdrop").transform);
                    mobile.BeginLayoutEdit();
                    statusBeforeDrag = Field<RectTransform>(mobile, "combatStatus").anchoredPosition;
                    mobile.ResetLayout();
                    phase = 12; break;
                case 12:
                    var editing = FindObjectOfType<MobileControls>();
                    var status = Field<RectTransform>(editing, "combatStatus");
                    CheckStatusAtEdge(status);
                    DragStatusFromEdge(status);
                    editing.EndLayoutEdit(false);
                    if (status.anchoredPosition != statusBeforeDrag || status.GetComponent<CanvasGroup>().blocksRaycasts)
                        throw new Exception("Cancelling the status edit did not restore the original passive HUD");
                    editing.CloseControlsSettings(); ui.CloseSettings(); ui.StartGame();
                    if (ui.IsMenuOpen || Time.timeScale <= 0 || player.totalCoins != coinsBefore || GameProgress.LocalNickname != originalNickname)
                        throw new Exception("Resume or unchanged coin balance check failed");
                    ui.ToggleMenu();
                    Debug.Log("[RuStoreMenuCheck] PASS before=" + coinsBefore + " after=" + player.totalCoins
                        + " paused=" + ui.IsMenuOpen + " nicknameUnchanged=True; typed UI handlers, no screen capture or fullscreen ad request");
                    phase = 100; break;
            }
        }
        catch (Exception error) { Fail("phase=" + phase + " " + error); }
    }
    private static T Field<T>(object owner, string name) => (T)owner.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
    private static Rect ScreenBounds(Transform target)
    {
        var corners = new Vector3[4]; ((RectTransform)target).GetWorldCorners(corners);
        var canvas = target.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var points = corners.Select(value => RectTransformUtility.WorldToScreenPoint(camera, value)).ToArray();
        return Rect.MinMaxRect(points.Min(value => value.x), points.Min(value => value.y),
            points.Max(value => value.x), points.Max(value => value.y));
    }
    private static void ValidateBackdrop(Transform backdrop)
    {
        if (backdrop.GetComponent<Image>().color.a < .999f) throw new Exception("Menu fill is translucent");
        var bounds = ScreenBounds(backdrop);
        if (bounds.xMin > 1 || bounds.yMin > 1 || bounds.xMax < Screen.width - 1 || bounds.yMax < Screen.height - 1)
            throw new Exception("Menu backdrop does not cover the complete screen: " + backdrop.name
                + "; bounds=" + bounds + "; screen=" + Screen.width + "x" + Screen.height);
        Debug.Log("[RuStoreBackdropCheck] PASS full screen " + backdrop.name + "; bounds=" + bounds + "; content safe=" + Screen.safeArea);
    }
    private static System.Collections.IEnumerator CheckMenuLayoutRoundTrip(MobileControls preview)
    {
        var editable = Field<RectTransform[]>(preview, "editableControls");
        var movement = editable[0];
        var status = Field<RectTransform>(preview, "combatStatus");
        string positionKey = "MobileControls.v2." + movement.name;
        string[] keys = new[] { "MobileControls.v2.Size", "MobileControls.v2.Opacity" }
            .Concat(editable.SelectMany(rect => new[] { "MobileControls.v2." + rect.name + ".X", "MobileControls.v2." + rect.name + ".Y" })).ToArray();
        bool[] present = keys.Select(UnityEngine.PlayerPrefs.HasKey).ToArray();
        float[] original = keys.Select(key => UnityEngine.PlayerPrefs.GetFloat(key)).ToArray();
        try
        {
            var size = Field<Slider>(preview, "sizeSlider");
            var opacity = Field<Slider>(preview, "opacitySlider");
            float expectedSize = Mathf.Approximately(size.value, 1.1f) ? 1f : 1.1f;
            float expectedOpacity = Mathf.Approximately(opacity.value, .73f) ? .82f : .73f;
            size.value = expectedSize; opacity.value = expectedOpacity;
            preview.BeginLayoutEdit();
            preview.ResetLayout();
            Canvas.ForceUpdateCanvases();
            Vector2 before = movement.anchoredPosition;
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, movement.position);
            foreach (var delta in new[] { new Vector2(12, 0), new Vector2(-12, 0), new Vector2(0, 12), new Vector2(0, -12) })
            {
                if (!preview.BeginControlDrag(movement, center)) throw new Exception("Menu control drag was rejected");
                preview.DragControl(center + delta); preview.EndControlDrag();
                if (movement.anchoredPosition != before) break;
            }
            if (movement.anchoredPosition == before) throw new Exception("No valid nearby menu layout position");
            // Unity assigns UI raycast depths when the newly visible panel is rendered.
            yield return null;
            CheckStatusAtEdge(status);
            var savedStatusBounds = DragStatusFromEdge(status);
            preview.EndLayoutEdit(true);
            float x = UnityEngine.PlayerPrefs.GetFloat(positionKey + ".X"), y = UnityEngine.PlayerPrefs.GetFloat(positionKey + ".Y");
            preview.CloseControlsSettings();
            RuStoreMenu.OpenMainControls();
            preview = FindObjectOfType<MobileControls>();
            var area = Field<RectTransform>(preview, "safeArea");
            movement = Field<RectTransform[]>(preview, "editableControls")[0];
            if (!Mathf.Approximately(Field<Slider>(preview, "sizeSlider").value, expectedSize)
                || !Mathf.Approximately(Field<Slider>(preview, "opacitySlider").value, expectedOpacity)
                || Mathf.Abs(movement.anchoredPosition.x / area.rect.width - x) > .001f
                || Mathf.Abs(movement.anchoredPosition.y / area.rect.height - y) > .001f)
                throw new Exception("Saved menu controls did not survive closing and reopening");
            preview.BeginLayoutEdit();
            Canvas.ForceUpdateCanvases();
            var reopenedStatusBounds = ScreenBounds(Field<RectTransform>(preview, "combatStatus"));
            if (Vector2.Distance(reopenedStatusBounds.min, savedStatusBounds.min) > 1f
                || Vector2.Distance(reopenedStatusBounds.max, savedStatusBounds.max) > 1f)
                throw new Exception("Saved status position did not survive closing and reopening");
            preview.EndLayoutEdit(false);
            Debug.Log("[RuStoreLayoutCheck] PASS size, opacity, button and status positions survive menu reopen; restoring original preferences");
        }
        finally
        {
            if (RuStoreMenu.IsOverlayOpen) RuStoreMenu.Close();
            for (int i = 0; i < keys.Length; i++)
            {
                if (present[i]) UnityEngine.PlayerPrefs.SetFloat(keys[i], original[i]);
                else UnityEngine.PlayerPrefs.DeleteKey(keys[i]);
            }
            UnityEngine.PlayerPrefs.Save();
        }
    }
    private static void CheckStatusAtEdge(RectTransform status)
    {
        Canvas.ForceUpdateCanvases();
        var bounds = ScreenBounds(status);
        if (Mathf.Abs(bounds.xMin) > 1f || Mathf.Abs(bounds.yMax - Screen.height) > 1f)
            throw new Exception("Default status is not at the physical display edge: " + bounds);
        Debug.Log("[RuStoreStatusCheck] PASS display edge=" + bounds + "; safe=" + Screen.safeArea);
    }
    private static Rect DragStatusFromEdge(RectTransform status)
    {
        var bounds = ScreenBounds(status);
        var pointer = new PointerEventData(EventSystem.current) { position = bounds.center, pointerId = -1 };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(status))
            throw new Exception("Status raycast depth=" + status.GetComponent<Graphic>().depth + "; hits="
                + string.Join(", ", hits.Take(5).Select(hit => hit.gameObject.name + "/" + hit.depth)));
        var target = hits[0].gameObject;
        ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
        pointer.position += new Vector2(Screen.width * .04f, -Screen.height * .28f);
        ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.dragHandler);
        ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerUpHandler);
        var moved = ScreenBounds(status);
        if (moved.xMin <= bounds.xMin + 1f || moved.yMax >= bounds.yMax - 1f)
            throw new Exception("Pointer drag did not move the status panel");
        Debug.Log("[RuStoreStatusCheck] PASS draggable panel at " + moved);
        return moved;
    }
    private static void ValidateMenu(Transform root, string label)
    {
        Canvas.ForceUpdateCanvases();
        int count = 0;
        foreach (var control in root.GetComponentsInChildren<Selectable>().Where(value => value.isActiveAndEnabled))
        {
            var rect = ScreenBounds(control.transform);
            var safe = Screen.safeArea;
            if (rect.xMin < safe.xMin - 1 || rect.yMin < safe.yMin - 1 || rect.xMax > safe.xMax + 1 || rect.yMax > safe.yMax + 1
                || rect.height < Screen.height * .085f * Mathf.Min(1f, RuStoreMenu.InterfaceScale)) throw new Exception(label + "/" + control.name + " invalid touch area " + rect);
            count++;
            Debug.Log("[RuStoreMenuCheck] TARGET " + label + "/" + control.name + " " + rect);
        }
        foreach (var text in root.GetComponentsInChildren<TMP_Text>().Where(value => value.isActiveAndEnabled))
        {
            text.ForceMeshUpdate();
            if (text.isTextOverflowing) throw new Exception(label + "/" + text.name + " clipped text");
        }
        if (count == 0) throw new Exception(label + " has no visible controls");
        Debug.Log("[RuStoreMenuCheck] OK " + label + " controls=" + count);
    }
    private static void CheckInterfaceScale(Transform root, string label, MobileControls controls = null)
    {
        const string key = "LastSoldier.RuStore.InterfaceScale.v1";
        bool hadKey = UnityEngine.PlayerPrefs.HasKey(key);
        float original = RuStoreMenu.InterfaceScale;
        var status = controls != null ? Field<RectTransform>(controls, "combatStatus") : null;
        var buttons = controls != null ? Field<RectTransform[]>(controls, "editableControls").Where(rect => rect != status).ToArray()
            : Array.Empty<RectTransform>();
        var sizes = buttons.Select(rect => rect.sizeDelta).ToArray();
        var positions = buttons.Select(rect => rect.anchoredPosition).ToArray();
        var scales = buttons.Select(rect => rect.localScale).ToArray();
        var wallet = controls != null ? Field<RectTransform>(controls, "wallet") : null;
        var viewport = root.Find("RuStoreSettingsSafeContent") ?? root.Find("RuStoreDeathSafeContent") ?? root;
        var windows = root.parent != null && root.parent.name == "RuStoreDialog"
            ? new[] { root }
            : viewport.Cast<Transform>().Where(child => child is RectTransform && child.gameObject.activeInHierarchy).ToArray();
        var slider = root.GetComponentsInChildren<Slider>(true).FirstOrDefault(s => s.name == "ScaleSlider");
        var track = slider != null ? slider.handleRect.parent : null;
        Canvas.ForceUpdateCanvases();
        var anchors = windows.Select(ScreenPivot).ToArray();
        var walletPosition = wallet != null ? ScreenPivot(wallet) : Vector2.zero;
        Rect originalStatusBounds = status != null ? ScreenBounds(status) : default;
        float statusWidthAt100 = originalStatusBounds.width / original;
        // At the default anchor scaling never requires clamping. For a custom
        // anchor near the far edges, expect only enough movement to stay visible.
        Rect originalTrack = track != null ? ScreenBounds(track) : default;
        try
        {
            foreach (float value in new[] { .8f, 1f, 1.2f })
            {
                if (slider != null) slider.value = Mathf.RoundToInt(value * 100);
                else RuStoreMenu.SetInterfaceScale(value);
                if (!Mathf.Approximately(UnityEngine.PlayerPrefs.GetFloat(key, 1f), value)) throw new Exception("Interface scale did not save");
                ValidateMenu(root, label + " scale=" + value);
                for (int i = 0; i < windows.Length; i++)
                    if (Vector2.Distance(ScreenPivot(windows[i]), anchors[i]) > .5f)
                        throw new Exception("Interface scale moved " + windows[i].name + " at " + value);
                if (track != null)
                {
                    var bounds = ScreenBounds(track);
                    if (Vector2.Distance(bounds.min, originalTrack.min) > .5f || Vector2.Distance(bounds.max, originalTrack.max) > .5f)
                        throw new Exception("Interface scale moved the slider track");
                }
                if (controls != null)
                {
                    controls.RefreshLayout();
                    Canvas.ForceUpdateCanvases();
                    if (status != null)
                    {
                        var bounds = ScreenBounds(status);
                        const string statusKey = "MobileControls.v2.CombatStatus";
                        float expectedLeft = Mathf.Min(UnityEngine.PlayerPrefs.GetFloat(statusKey + ".X") * Screen.width, Screen.width - bounds.width);
                        float expectedTop = Mathf.Max((1f + UnityEngine.PlayerPrefs.GetFloat(statusKey + ".Y")) * Screen.height, bounds.height);
                        if (Mathf.Abs(bounds.xMin - expectedLeft) > 1f || Mathf.Abs(bounds.yMax - expectedTop) > 1f
                            || Mathf.Abs(bounds.width - statusWidthAt100 * value) > 1f)
                            throw new Exception("Combat status moved or scaled incorrectly at " + value + "; bounds=" + bounds);
                    }
                    if (wallet != null && Vector2.Distance(ScreenPivot(wallet), walletPosition) > .5f)
                        throw new Exception("Interface scale moved the wallet");
                    for (int i = 0; i < buttons.Length; i++)
                        if (buttons[i].sizeDelta != sizes[i] || buttons[i].anchoredPosition != positions[i] || buttons[i].localScale != scales[i])
                            throw new Exception("Interface scale changed touch controls: " + buttons[i].name);
                }
            }
            Debug.Log("[RuStoreScaleCheck] PASS " + label + " 80/100/120%; window, slider and status anchors verified");
        }
        finally
        {
            RuStoreMenu.SetInterfaceScale(original);
            if (!hadKey) UnityEngine.PlayerPrefs.DeleteKey(key);
            UnityEngine.PlayerPrefs.Save();
            if (controls != null) controls.RefreshLayout();
        }
    }
    private static Vector2 ScreenPivot(Transform target)
    {
        var canvas = target.GetComponentInParent<Canvas>().rootCanvas;
        return RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, target.position);
    }
}
#endif
