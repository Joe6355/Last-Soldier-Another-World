#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using KeyButton = UnityEngine.UI.Button;
using Prefs = RedefineYG.PlayerPrefs;

public sealed partial class CampHomestead
{
    [SerializeField, Min(.1f)] float distance = 2f;
    [SerializeField, Min(.08f)] float duration = .15f;
    [SerializeField, Min(1)] float cooldown = 8f;
    const float Radius = .38f, PickupRadius = .56f;
    readonly List<RaycastHit2D> swept = new List<RaycastHit2D>(24);
    readonly List<Collider2D> drops = new List<Collider2D>(12);
    readonly List<RectTransform> obstacles = new List<RectTransform>();
    readonly Vector3[] corners = new Vector3[4];
    readonly ContactFilter2D allHits = new ContactFilter2D { useTriggers = true };
    Collider2D bodyCollider, island;
    Tilemap crimson;
    KeyButton skillButton;
    RectTransform skillRect;
    TMP_Text counter;
    Image shade, dashIcon;
    Vector2 direction, previousStep, parentSize, anchorSize;
    Vector3 lastAnchor;
    float remaining, portalRadius;
    int seconds = -1;
    bool crimsonDash, wasHome;
    public bool IsDashing => remaining > 0;
    public float DashRemaining => data?.dashWait ?? 0;

    void BindDash()
    {
        // Portal accepts both the solid body and the wider, rotating pickup
        // trigger. Reserve its full turning circle at a doorway, not at walls.
        portalRadius = Radius;
        foreach (var collider in GetComponents<Collider2D>())
        {
            if (!collider.isTrigger) bodyCollider = collider;
            if (collider is BoxCollider2D box)
            {
                Vector2 extent = new Vector2(Mathf.Abs(box.offset.x), Mathf.Abs(box.offset.y)) + box.size * .5f;
                portalRadius = Mathf.Max(portalRadius, Vector2.Scale(extent, box.transform.lossyScale).magnitude);
            }
        }
        data.dashWait = Mathf.Clamp(data.dashWait, 0, cooldown);
    }

    void BuildSkill()
    {
        var go = new GameObject("LastDash", typeof(RectTransform), typeof(Image), typeof(KeyButton));
        skillRect = go.GetComponent<RectTransform>();
        skillRect.SetParent(touch.CampHudParent, false);
        skillRect.anchorMin = skillRect.anchorMax = touch.DashAnchor.anchorMin;
        skillButton = go.GetComponent<KeyButton>();
        var background = go.GetComponent<Image>();
        background.sprite = touch.DashAnchor.GetComponent<Image>().sprite;
        background.color = new Color32(36, 68, 59, 239);
        background.preserveAspect = true;
        skillButton.targetGraphic = background;
        skillButton.onClick.AddListener(() => TryLastDash());
        RuStoreMenu.Frame(skillRect, true);
        RectTransform Part(string title, float inset)
        {
            var rect = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(skillRect, false);
            rect.anchorMin = Vector2.one * inset;
            rect.anchorMax = Vector2.one * (1 - inset);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
        dashIcon = Part("Dash", .176f).gameObject.AddComponent<Image>();
        dashIcon.sprite = CampArt.Dash;
        dashIcon.preserveAspect = true;
        dashIcon.raycastTarget = false;
        shade = Part("Cooldown", .06f).gameObject.AddComponent<Image>();
        shade.sprite = background.sprite;
        shade.color = new Color32(9, 22, 27, 220);
        shade.type = Image.Type.Filled;
        shade.fillMethod = Image.FillMethod.Radial360;
        shade.fillOrigin = (int)Image.Origin360.Top;
        shade.raycastTarget = false;
        counter = Part("Seconds", .13f).gameObject.AddComponent<TextMeshProUGUI>();
        counter.font = TMP_Settings.defaultFontAsset;
        counter.fontStyle = FontStyles.Bold;
        counter.fontSize = 34;
        counter.color = new Color32(255, 236, 182, 255);
        counter.alignment = TextAlignmentOptions.Center;
        counter.raycastTarget = false;
        foreach (var key in touch.CampHudParent.GetComponentsInChildren<Selectable>(true))
            if (key != skillButton) obstacles.Add((RectTransform)key.transform);
        foreach (var control in touch.CampHudParent.GetComponentsInChildren<TouchControl>(true))
            obstacles.Add((RectTransform)control.transform);
        Canvas.preWillRenderCanvases += PositionSkill;
    }

    Rect BoundsInHud(RectTransform rect)
    {
        rect.GetWorldCorners(corners);
        Vector2 a = touch.CampHudParent.InverseTransformPoint(corners[0]);
        Vector2 b = touch.CampHudParent.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
    }

    void PositionSkill()
    {
        if (skillButton == null || !skillButton.isActiveAndEnabled || touch == null) return;
        var parent = touch.CampHudParent;
        Rect source = BoundsInHud(touch.DashAnchor);
        if (parentSize == parent.rect.size && lastAnchor == (Vector3)source.center && anchorSize == source.size) return;
        parentSize = parent.rect.size;
        lastAnchor = source.center;
        anchorSize = source.size;
        float size = Mathf.Clamp(source.width * .96f, 62, 105);
        skillRect.sizeDelta = Vector2.one * size;
        var area = parent.rect;
        // Fit next to the saved stamina button without changing the player's layout.
        float gap = (size + Mathf.Max(source.width, source.height)) * .5f + 10;
        Vector2 origin = area.min + Vector2.Scale(area.size, skillRect.anchorMin);
        for (int ring = 1; ring <= 6; ring++)
        for (int i = 0; i < 8; i++)
        {
            float angle = (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * Mathf.PI / 4;
            Vector2 pos = source.center + new Vector2(-Mathf.Cos(angle), -Mathf.Sin(angle)) * (ring * gap);
            Rect candidate = Foot(pos, Vector2.one * (size + 5));
            if (!area.Contains(candidate.min) || !area.Contains(candidate.max)) continue;
            bool clear = true;
            foreach (var rect in obstacles)
                if (rect != null && rect.gameObject.activeInHierarchy && candidate.Overlaps(BoundsInHud(rect))) { clear = false; break; }
            if (!clear) continue;
            skillRect.anchoredPosition = pos - origin;
            return;
        }
        skillRect.anchoredPosition = area.center - origin + new Vector2(area.width * .22f, 0);
    }

    void RememberWait()
    {
        Prefs.SetString(Key, JsonUtility.ToJson(data));
        GameProgress.RequestSave();
    }

    void UpdateDash()
    {
        if (Market.DashLevel == 0) return;
        if (skillButton == null) BuildSkill();
        if (hero.IsAwaitingRevive || hero.hp <= 0 || AtHome != wasHome) remaining = 0;
        if (data.dashWait > 0 && !YG.YG2.isPauseGame && Time.timeScale > 0f)
        {
            data.dashWait = Mathf.Max(0, data.dashWait - Time.deltaTime);
            if (data.dashWait == 0) RememberWait();
        }
        bool allowed = touch.CanControl && !TipsManager.IsGuideActive &&
            !WaveSpawner.WeeklyBlocks(TipsManager.GuideAction.Dash) && !WaveSpawner.BlocksDemoInput;
        if (skillButton.gameObject.activeSelf != allowed) skillButton.gameObject.SetActive(allowed);
        if (!allowed) { parentSize = Vector2.zero; return; }
        int value = Mathf.CeilToInt(data.dashWait);
        shade.fillAmount = data.dashWait / cooldown;
        if (value == seconds) return;
        seconds = value;
        skillButton.interactable = value == 0;
        counter.text = value == 0 ? "" : value.ToString();
        dashIcon.color = value == 0 ? Color.white : new Color(1, 1, 1, .23f);
    }

    public bool TryLastDash()
    {
        if (!ready || Market.DashLevel <= 0 || data.dashWait > 0 || !touch.CanControl ||
            GameProgress.IsArenaDemo || WaveSpawner.BlocksDemoInput || bodyCollider == null ||
            TipsManager.IsGuideActive || WaveSpawner.WeeklyBlocks(TipsManager.GuideAction.Dash) ||
            !TipsManager.Allows(TipsManager.GuideAction.Dash)) return false;
        direction = touch.Movement;
        if (direction.sqrMagnitude < .001f) direction = touch.FacingDirection;
        if (direction.sqrMagnitude < .001f) direction = -(Vector2)transform.up;
        direction.Normalize();
        previousStep = transform.position;
        wasHome = AtHome;
        var arena = WaveSpawner.ActiveArena;
        crimsonDash = arena != null && arena.IsCrimson;
        island = arena != null ? arena.GetComponent<Collider2D>() : null;
        if (crimsonDash && crimson == null)
            foreach (var map in arena.transform.root.GetComponentsInChildren<Tilemap>())
                if (map.name == "CrimsonGround") { crimson = map; break; }
        remaining = distance;
        data.dashWait = cooldown;
        RememberWait();
        return true;
    }

    bool Wall(Collider2D c)
    {
        if (c == null || c.attachedRigidbody == bodyCollider.attachedRigidbody) return false;
        if (c.TryGetComponent<Portal>(out _)) return true;
        if (c.TryGetComponent<DeadZone>(out _)) return !crimsonDash;
        // Slimes, shield skeletons and healers use independent controllers.
        // Use the same target classification as the actual crossbow.
        if (c.isTrigger || ArrowDef.FindEnemy(c) != null) return false;
        return true;
    }

    float StopAtSolid(Vector2 start, Vector2 travel, float step, bool furnishingsOnly)
    {
        Physics2D.CircleCast(start, Radius, travel, allHits, swept, step + .025f);
        foreach (var hit in swept)
        {
            if (furnishingsOnly && !hit.collider.transform.IsChildOf(world.transform)) continue;
            if (!Wall(hit.collider)) continue;
            if (hit.distance <= 0 && Vector2.Dot(travel, start - hit.collider.ClosestPoint(start)) >= .0001f)
                continue; // Only let the player move away from an initial overlap.
            step = Mathf.Min(step, Mathf.Max(0, hit.distance - .025f));
        }
        return step;
    }

    // The original stamina dash keeps its existing rules on every arena.
    // In camp don't teleport inside a new bench, house or pen.
    public float LimitCampDash(Vector2 start, Vector2 travel, float length) =>
        AtHome && world != null && bodyCollider != null && OnIsland(start)
            ? StopAtSolid(start, travel, length, true) : length;

    // DeadZone tolerates a small mismatch between the eight-sided red arena
    // and its stepped artwork. The skill must actually land on a painted cell.
    bool Dry(Vector2 point) => crimsonDash && crimson != null
        ? crimson.HasTile(crimson.WorldToCell(point))
        : island == null || island.OverlapPoint(point);

    float Allowed(Vector2 start, float step)
    {
        step = StopAtSolid(start, direction, step, false);
        Physics2D.CircleCast(start, portalRadius, direction, allHits, swept, step + .03f);
        foreach (var hit in swept)
        {
            if (!hit.collider.TryGetComponent<Portal>(out _)) continue;
            if (hit.distance <= 0 && Vector2.Dot(direction, start - hit.collider.ClosestPoint(start)) > 0) continue;
            step = Mathf.Min(step, Mathf.Max(0, hit.distance - .03f));
        }
        if (island != null)
        {
            Vector2 front = direction * Radius;
            Vector2 side = Vector2.Perpendicular(front);
            int checks = Mathf.CeilToInt(step / .07f);
            for (int i = 1; i <= checks; i++)
            {
                Vector2 p = start + direction * (step * i / checks);
                if (!Dry(p) || !Dry(p + front) || !Dry(p + (front + side) * .707f) ||
                    !Dry(p + (front - side) * .707f)) return step * (i - 1) / checks;
            }
        }
        return step;
    }

    // Driven only by the player's normal FixedUpdate. Do not disable contacts,
    // touch aim, enemy attacks or the player's damage handler.
    public bool StepDash(Rigidbody2D body)
    {
        if (!IsDashing || body != bodyCollider.attachedRigidbody) return false;
        if (hero.hp <= 0 || hero.IsAwaitingRevive || !touch.CanControl ||
            OnIsland(body.position) != wasHome || (body.position - previousStep).sqrMagnitude > .64f)
        { remaining = 0; return false; }
        float request = Mathf.Min(remaining, distance * Time.fixedDeltaTime / duration);
        float travel = Allowed(previousStep, request);
        Vector2 next = previousStep + direction * travel;
        body.velocity = Vector2.zero;
        body.position = next;
        if (travel > 0 && Market.DashLevel >= 2) SweepLoot(previousStep, travel);
        remaining = travel < request ? 0 : Mathf.Max(0, remaining - request);
        previousStep = next;
        return true;
    }

    void SweepLoot(Vector2 start, float length)
    {
        Vector2 mid = start + direction * (length * .5f);
        Physics2D.OverlapCapsule(mid, new Vector2(length + PickupRadius * 2, PickupRadius * 2),
            CapsuleDirection2D.Horizontal, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, allHits, drops);
        foreach (var drop in drops)
        {
            if (drop == null || !drop.isTrigger) continue;
            Vector2 centre = drop.bounds.center;
            float projection = Vector2.Dot(centre - start, direction);
            if (projection < -.001f || projection > length + .001f) continue;
            Vector2 foot = start + direction * projection;
            if ((centre - foot).sqrMagnitude > PickupRadius * PickupRadius) continue;
            if (!Dry(centre) || !Dry((foot + centre) * .5f)) continue;
            Physics2D.Linecast(foot, centre, allHits, swept);
            bool blocked = false;
            foreach (var hit in swept) if (Wall(hit.collider)) { blocked = true; break; }
            if (blocked) continue;
            if (drop.TryGetComponent(out Coin coin)) coin.CollectOnDash(bodyCollider);
            else if (drop.TryGetComponent(out NewArrow arrows)) arrows.CollectOnDash(bodyCollider);
            else if (drop.TryGetComponent(out AddHolyArrow holy)) holy.CollectOnDash(bodyCollider);
        }
    }
}
#endif
