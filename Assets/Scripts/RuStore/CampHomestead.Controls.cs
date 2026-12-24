#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using Cinemachine;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed partial class CampHomestead
{
    RuStoreMenu.CampEditor editor;
    RuStoreMenu.GardenWindow bedDialog;
    RectTransform hud, safe, compass, needle;
    TMP_Text build, status;
    float noticeEnd;
    CinemachineBrain brain;
    readonly List<Canvas> hidden = new List<Canvas>();
    readonly List<SpriteRenderer> grazing = new List<SpriteRenderer>();
    CampPiece nearby;
    bool inMarketRange;
    string language;
    public string Interaction { get; private set; }

    bool CanAct => ready && AtHome && touch.CanControl && !TipsManager.IsGuideActive &&
        !RuStoreMenu.IsOverlayOpen && !GameProgress.IsArenaDemo && !WaveSpawner.BlocksDemoInput;

    void BuildHud()
    {
        hud = RuStoreMenu.BuildGardenHud(touch.CampHudParent, this, out build, out status, out compass, out needle);
        hud.gameObject.SetActive(false);
    }

    void Notice(string text, float duration = 6)
    {
        status.text = text;
        status.transform.parent.gameObject.SetActive(true);
        noticeEnd = Time.time + duration;
    }

    void UpdateHud()
    {
        if (safe != null)
        {
            var r = Screen.safeArea;
            safe.anchorMin = new Vector2(r.xMin / Screen.width, r.yMin / Screen.height);
            safe.anchorMax = new Vector2(r.xMax / Screen.width, r.yMax / Screen.height);
        }
        bool active = CanAct;
        if (hud.gameObject.activeSelf != active) hud.gameObject.SetActive(active);
        if (!active)
        {
            Interaction = null;
            if (!badge.enabled) badge.enabled = true;
            return;
        }
        bool onHill = Hill.Contains(transform.position);
        var arrange = build.transform.parent.gameObject;
        if (arrange.activeSelf != onHill) arrange.SetActive(onHill);
        if (language != GameLocalization.Language || string.IsNullOrEmpty(build.text))
        {
            language = GameLocalization.Language;
            build.text = L("Обустроить базу", "Edit camp");
        }
        if (Time.time >= noticeEnd)
        {
            if (Market.SpoiledPending > 0)
            {
                int loss = Market.TakeSpoiled();
                Notice(L("Капуста в рюкзаке испортилась", "Cabbage spoiled in your pack") + "  × " + loss +
                    L("\nУрожай на грядках цел.", "\nYour beds are safe."), 9);
                Save();
            }
            else if (!data.shownSeeds)
            {
                Notice(L("У тебя 3 семени. Поставь грядку и подойди к ней.\nКапуста вырастет за сутки.",
                    "You have 3 seeds. Place a bed and walk up to it.\nCome back for the harvest in 24 hours."), 10);
                data.shownSeeds = true;
                Save();
            }
            else if (status.transform.parent.gameObject.activeSelf) status.transform.parent.gameObject.SetActive(false);
        }
        FindAction();
        Vector3 screen = view.WorldToViewportPoint(badge.transform.position);
        bool guiding = compass.gameObject.activeSelf;
        float pad = guiding ? .012f : 0;
        bool outside = screen.x < .035f + pad || screen.x > .965f - pad || screen.y < .10f + pad || screen.y > .93f - pad;
        // The edge guide takes over before the floating sign gets clipped.
        if (badge.enabled == outside) badge.enabled = !outside;
        if (compass.gameObject.activeSelf != outside) compass.gameObject.SetActive(outside);
        if (outside)
        {
            Vector2 d = (Vector2)screen - Vector2.one * .5f;
            var place = Vector2.one * .5f + d / Mathf.Max(Mathf.Abs(d.x) / .37f, Mathf.Abs(d.y) / .23f);
            float angle = Mathf.Atan2(d.y, d.x * view.aspect) * Mathf.Rad2Deg;
            float blend = guiding ? 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime) : 1;
            compass.anchorMin = compass.anchorMax = Vector2.Lerp(compass.anchorMin, place, blend);
            needle.localEulerAngles = new Vector3(0, 0, Mathf.LerpAngle(needle.localEulerAngles.z, angle, blend));
        }
    }

    readonly RaycastHit2D[] blockers = new RaycastHit2D[12];
    bool Clear(Vector2 to, Collider2D target)
    {
        Vector2 start = transform.position;
        var filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.Linecast(start, to, filter, blockers);
        for (int i = 0; i < count; i++)
        {
            var hit = blockers[i].collider;
            if (hit == target) return true;
            if (hit.transform != transform && !hit.transform.IsChildOf(transform)) return false;
        }
        return true;
    }

    void FindAction()
    {
        float best = CampGround.BedReach * CampGround.BedReach;
        Vector2 here = transform.position;
        nearby = null;
        inMarketRange = false;
        Interaction = null;
        float range = (here - (Vector2)trader.transform.position).sqrMagnitude;
        if (range <= best && Clear(trader.transform.position, null))
        {
            inMarketRange = true;
            best = range;
            Interaction = L("Биржа", "Market");
        }
        for (int i = 0; i < activeProps; i++)
        {
            Prop prop = props[i];
            if (prop.piece.kind != CampKind.Bed) continue;
            float distance = (here - prop.piece.pos).sqrMagnitude;
            if (distance >= best || !Clear(prop.piece.pos, prop.solid)) continue;
            best = distance;
            inMarketRange = false;
            nearby = prop.piece;
            Interaction = L("Грядка", "Garden");
        }
    }

    public void Interact(string expected)
    {
        if (!CanAct || expected == null) return;
        FindAction();
        if (Interaction != expected) return;
        ReadClock(false);
        touch.ResetInput();
        if (inMarketRange) RuStoreMenu.OpenMarket(this);
        else if (nearby != null) bedDialog = RuStoreMenu.OpenBed(this, nearby);
    }

    public void Arrange()
    {
        if (!CanAct || !Hill.Contains(transform.position))
        {
            if (CanAct) Notice(L("Вернись на холм, к дому торговца.", "Come back to the hill near the merchant's home."));
            return;
        }
        touch.ResetInput();
        status.transform.parent.gameObject.SetActive(false);
        safe = RuStoreMenu.EditorSurface();
        if (safe == null) return;
        var cameraBrain = view.GetComponent<CinemachineBrain>();
        if (cameraBrain != null && cameraBrain.enabled) { brain = cameraBrain; brain.enabled = false; }
        foreach (var c in FindObjectsOfType<Canvas>())
        {
            if (!c.isRootCanvas || !c.enabled || c.name != "CanvasUI" && c.name != "Canvas") continue;
            c.enabled = false;
            hidden.Add(c);
        }
        AddCurrentVisit(bodyCollider.bounds.center);
        AddCurrentVisit(trader.transform.position);
        // Hide the uneditable wandering animals while positioning objects.
        // Their hats are child renderers. Leave owned hens visible and editable.
        foreach (var animal in FindObjectsOfType<Animals>())
        foreach (var sprite in animal.GetComponentsInChildren<SpriteRenderer>())
        {
            if (sprite.forceRenderingOff) continue;
            grazing.Add(sprite);
            sprite.forceRenderingOff = true;
        }
        ShowSea();
        editor = new RuStoreMenu.CampEditor(safe, view, Layout, ground, Balance, Render, CommitLayout, RuStoreMenu.Close);
    }

    public void DialogClosed()
    {
        MarketVisible = false;
        bedDialog = null;
        if (editor == null) return;
        var last = editor;
        editor = null;
        if (sea != null) sea.gameObject.SetActive(false);
        safe = null;
        // The system back button can close the overlay without pressing Cancel.
        // CampEditor.Finish is idempotent, including the already-saved case.
        if (view != null) last.Cancel();
        if (brain != null) brain.enabled = true;
        brain = null;
        foreach (var c in hidden) if (c != null) c.enabled = true;
        hidden.Clear();
        foreach (var sprite in grazing) if (sprite != null) sprite.forceRenderingOff = false;
        grazing.Clear();
        visits.RemoveRange(fixedVisits, visits.Count - fixedVisits);
        if (world != null)
        {
            Render(Layout, null, true);
            ClearPasture();
            route = null;
            if (evening) rest = 0;
        }
    }
}
#endif
