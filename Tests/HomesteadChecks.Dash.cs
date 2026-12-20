#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static partial class HomesteadChecks
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    public static void Dash() => Begin("dash");
    static T Member<T>(object source, string name) => (T)source.GetType().GetField(name, Private).GetValue(source);
    static void Field(object source, string name, object value) => source.GetType().GetField(name, Private).SetValue(source, value);

    static PointerEventData Pointer(TouchControl pad, int id, Vector2 local)
    {
        var rect = (RectTransform)pad.transform;
        var canvas = pad.GetComponentInParent<Canvas>().rootCanvas;
        return new PointerEventData(EventSystem.current)
        {
            pointerId = id,
            position = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ?
                null : canvas.worldCamera, rect.TransformPoint(local))
        };
    }

    static Rect Area(RectTransform node)
    {
        var canvas = node.GetComponentInParent<Canvas>().rootCanvas;
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, node.TransformPoint(node.rect.min));
        Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, node.TransformPoint(node.rect.max));
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    static void CheckDashBounds()
    {
        var rect = Area((RectTransform)Key("LastDash").transform);
        var root = Area((RectTransform)Key("LastDash").transform.parent);
        Expect(root.Contains(rect.min) && root.Contains(rect.max), "Skill fits HUD " + rect);
        foreach (var field in new[] {"shield", "aim", "dashButton", "modeButton", "healButton", "movement", "pauseButton", "utilityButton"})
        {
            var other = (RectTransform)Member<Component>(touch, field).transform;
            Expect(!other.gameObject.activeInHierarchy || !rect.Overlaps(Area(other)), "No overlap with " + field + " " + Area(other));
        }
    }

    static IEnumerator WaitReady()
    {
        float start = Time.time;
        while (home.DashRemaining > 0 && Time.time < start + 8.3f) yield return 3;
        Expect(home.DashRemaining == 0 && Key("LastDash").interactable, "Cooldown expired");
    }

    static GameObject Item<T>(Vector2 pos, Action<T> setup) where T : Component
    {
        var go = new GameObject(typeof(T).Name + " QA");
        go.transform.position = pos;
        go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        var trigger = go.AddComponent<CircleCollider2D>();
        trigger.isTrigger = true;
        trigger.radius = .026f;
        setup(go.AddComponent<T>());
        return go;
    }

    static IEnumerator CombatSkill()
    {
        Time.captureFramerate = 30;
        Expect(!home.TryLastDash(), "Locked on existing save");
        // The UI purchase, persistence and empty-wallet checks are in Learn().
        market.DashLevel = 1;
        home.SaveForTests();
        yield return 4;
        Shot("dash-phone", 854, 393, CheckDashBounds);
        Shot("dash-43", 1024, 768, CheckDashBounds);
        Shot("dash-normal", 1280, 720, CheckDashBounds);
        Shot("dash-wide", 2400, 1080, CheckDashBounds);

        var bow = Object.FindObjectOfType<CrossbowController>();
        var move = Member<TouchControl>(touch, "movement");
        var aim = Member<TouchControl>(touch, "aim");
        var start = new Vector2(5.2f, -2.1f);
        Warp(start);
        yield return 3;
        move.OnPointerDown(Pointer(move, 10, Vector2.zero));
        move.OnDrag(Pointer(move, 10, Vector2.right * 91));
        aim.OnPointerDown(Pointer(aim, 11, Vector2.zero));
        aim.OnDrag(Pointer(aim, 11, Vector2.up * 52));
        Expect(aim.IsManualAim && touch.Movement.x > .99f && touch.FacingDirection.y > .99f, "Two fingers, aim up while moving right");
        int arrows = bow.GetArrowCount(0);
        float stamina = hero.stamina, hp = hero.hp;
        Tap("LastDash");
        Expect(home.IsDashing && !home.TryLastDash() && !hero.TryDash(), "No same-frame retrigger or stacking");
        hero.TakeDamage(3);
        Expect(hero.hp == hp - 3, "No invulnerability at start");
        aim.OnPointerUp(Pointer(aim, 11, Vector2.up * 52));
        yield return 1;
        Expect(move.IsHeld && !aim.IsHeld, "Fire release does not release movement");
        move.OnPointerUp(Pointer(move, 10, Vector2.zero));
        yield return 9;
        Vector2 pos = hero.transform.position;
        Expect(!home.IsDashing && Mathf.Abs(pos.x - start.x - 2) < .07f && Mathf.Abs(pos.y - start.y) < .04f &&
            hero.stamina == stamina, "Dash followed movement by 2m, original stamina intact " + pos);
        Expect(bow.GetArrowCount(0) == arrows - 1, "Shot fired independently " + bow.GetArrowCount(0));
        Expect(!home.TryLastDash() && home.DashRemaining > 7 && !Key("LastDash").interactable, "Eight second cooldown");
        Shot("cooldown", 1280, 720, CheckDashBounds);
        float wait = home.DashRemaining;
        Time.timeScale = 0;
        yield return 8;
        Expect(Mathf.Abs(home.DashRemaining - wait) < .001f && !home.TryLastDash(), "Pause freezes dash clock and input");
        Time.timeScale = 1;
        yield return 2;
        Expect(hero.TryDash() && !home.TryLastDash() && home.DashRemaining > 7, "Original dash cannot reset new skill");
        var reenter = ReloadGame();
        while (reenter.MoveNext()) yield return reenter.Current;
        bow = Object.FindObjectOfType<CrossbowController>();
        Expect(market.DashLevel == 1 && home.DashRemaining > 0 && !home.TryLastDash(), "Reload kept the paid level and cooldown");
        var ready = WaitReady();
        while (ready.MoveNext()) yield return ready.Current;

        Warp(start);
        touch.RecordShotDirection(Vector2.right);
        var wall = new GameObject("QA thin wall", typeof(BoxCollider2D));
        wall.transform.position = start + Vector2.right * 1.28f;
        wall.GetComponent<BoxCollider2D>().size = new Vector2(.05f, 2);
        Physics2D.SyncTransforms();
        Tap("LastDash");
        yield return 9;
        pos = hero.transform.position;
        Expect(pos.x > start.x + .55f && pos.x < start.x + .94f && Mathf.Abs(pos.y - start.y) < .05f,
            "Facing without joystick stops before 5 cm wall " + pos);
        ready = WaitReady();
        while (ready.MoveNext()) yield return ready.Current;
        market.DashLevel = 2;
        Warp(start);
        int cash = home.Balance;
        int taken = 0;
        var behind = Item<Coin>(start + Vector2.right * 1.56f, c => c.ConfigureTrainingCoin(70, null));
        Item<Coin>(start + new Vector2(.56f, .51f), c => c.ConfigureTrainingCoin(9, () => taken++));
        Item<Coin>(start + new Vector2(.7f, .07f), c => c.ConfigureTrainingCoin(13, () => taken++));
        Physics2D.SyncTransforms();
        touch.RecordShotDirection(Vector2.right);
        Tap("LastDash");
        yield return 9;
        Expect(home.Balance == cash + 22 && taken == 2 && behind != null,
            "Level II collected both swept and direct drops once. Behind wall untouched. Actual " + (home.Balance - cash));
        Object.Destroy(wall);
        Object.Destroy(behind);
        ready = WaitReady();
        while (ready.MoveNext()) yield return ready.Current;
        Warp(start);
        int green = bow.GetArrowCount(1), red = bow.GetArrowCount(2);
        Item<NewArrow>(start + new Vector2(.8f, .52f), a =>
        {
            a.SetController(bow); Field(a, "countArrow", 3); Field(a, "typeArrow", 1);
        });
        Item<AddHolyArrow>(start + new Vector2(1.31f, -.53f), a =>
        {
            a.SetController(bow); Field(a, "countArrow", 2); Field(a, "typeArrow", 2);
        });
        Physics2D.SyncTransforms();
        touch.RecordShotDirection(Vector2.right);
        Tap("LastDash");
        yield return 10;
        Expect(bow.GetArrowCount(1) == green + 3 && bow.GetArrowCount(2) == red + 2,
            "Both native arrow pickups credited once " + bow.GetArrowCount(1) + "/" + bow.GetArrowCount(2));
        ready = WaitReady();
        while (ready.MoveNext()) yield return ready.Current;
        Warp(new Vector2(12, .7f));
        touch.RecordShotDirection(Vector2.right);
        Tap("LastDash");
        yield return 10;
        Expect(home.AtHome && hero.transform.position.x > 12 && hero.transform.position.x < 12.77f, "Solid stop at arena portal " + hero.transform.position);
        Warp(new Vector2(13.58f, .69f));
        yield return 13;
        Expect(WaveSpawner.ActiveArena != null && !home.AtHome && home.DashRemaining > 0, "Arena transition keeps cooldown");
        Shot("arena-cooldown", 1280, 720, CheckDashBounds);
        hero.TeleportPlayerHome();
        yield return 5;
        ready = WaitReady();
        while (ready.MoveNext()) yield return ready.Current;
        // Test water on arrival, before the first wave catches up with the hero.
        Warp(new Vector2(13.58f, .69f));
        yield return 8;
        pos = hero.transform.position;
        hp = hero.hp;
        touch.RecordShotDirection(Vector2.left);
        Tap("LastDash");
        yield return 10;
        Expect(hero.hp == hp && WaveSpawner.ActiveArena != null &&
            WaveSpawner.ActiveArena.ContainsArenaPoint(hero.transform.position) && hero.transform.position.x > pos.x - 1.94f,
            "Dash stopped on visible shore, no water damage " + pos + " to " + hero.transform.position + " HP " + hero.hp);
        hero.TeleportPlayerHome();
        yield return 5;
        ready = WaitReady();
        while (ready.MoveNext()) yield return ready.Current;

        var stats = Object.FindObjectOfType<Stats>();
        stats.completedWaves = 20;
        stats.SaveInfo();
        var redZone = WaveSpawner.FindArena(true);
        var tiles = redZone.transform.root.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>()
            .Single(t => t.name == "CrimsonGround");
        bool Land(Vector2 p) => tiles.HasTile(tiles.WorldToCell(p));
        foreach (Vector2 outward in new[] { Vector2.up, new Vector2(1, 1).normalized })
        {
            Vector2 shore = redZone.GetComponent<Collider2D>().bounds.center;
            for (int k = 0; k < 550 && Land(shore); k++) shore += outward * .08f;
            Expect(!Land(shore), "Found open water " + shore);
            pos = shore - outward * 1.53f;
            Warp(pos);
            yield return 8;
            Expect(WaveSpawner.ActiveArena == redZone && !home.AtHome, "Red arena active " + pos);
            touch.RecordShotDirection(outward);
            hp = hero.hp;
            Tap("LastDash");
            yield return 10;
            float length = Vector2.Distance(pos, hero.transform.position);
            Expect(hero.hp == hp && WaveSpawner.ActiveArena == redZone && Land(hero.transform.position)
                && Land((Vector2)hero.transform.position + outward * .32f)
                && length > .55f && length < 1.62f,
                "Red shore " + pos + " to " + hero.transform.position + " hp=" + hero.hp + " of " + hp);
            Shot(outward == Vector2.up ? "dash-red" : "dash-diagonal");
            hero.TeleportPlayerHome();
            yield return 5;
            ready = WaitReady();
            while (ready.MoveNext()) yield return ready.Current;
        }
        Warp(start);
        var ring = new List<GameObject>();
        var names = new[] { "SlimeTrue", "SceletSheld", "SceletMag", "HealerEnemy", "HolyOrc", "HolyGhost", "HolySlime", "Bomber" };
        for (int i = 0; i < names.Length; i++)
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/" + names[i] + ".prefab");
            var enemy = Object.Instantiate(asset, start + new Vector2(i * 2 - 7, 5), Quaternion.identity);
            var target = ArrowDef.FindEnemy(enemy.transform);
            Expect(target != null && enemy.GetComponents<Collider2D>().Any(c => !c.isTrigger && c.enabled),
                "Solid ring member " + names[i] + " " + target);
            ring.Add(enemy);
        }
        // Run Start on every prefab before arranging it. Even disabled scripts
        // can receive contact callbacks, e.g. a slime exploding against the player.
        yield return 3;
        Warp(start);
        for (int i = 0; i < ring.Count; i++)
        {
            var enemy = ring[i];
            var at = start + new Vector2(Mathf.Cos(i * Mathf.PI / 4), Mathf.Sin(i * Mathf.PI / 4)) * 1.02f;
            if (enemy.TryGetComponent(out Rigidbody2D rigid))
            {
                rigid.bodyType = RigidbodyType2D.Kinematic;
                rigid.velocity = Vector2.zero;
                rigid.position = at;
            }
            enemy.transform.position = at;
        }
        Physics2D.SyncTransforms();
        touch.RecordShotDirection(Vector2.right);
        Tap("LastDash");
        yield return 10;
        Expect(hero.transform.position.x > start.x + 1.72f, "Left a ring of eight solid game prefabs " + hero.transform.position);
        foreach (var enemy in ring) if (enemy != null) Object.Destroy(enemy);
        float remaining = home.DashRemaining;
        hero.TakeDamage(9999);
        yield return 6;
        Expect(hero.IsAwaitingRevive && !home.TryLastDash() && Key("LastDash") == null, "Death disables input");
        hero.ReturnToCampAfterDeath();
        ui.StartGame();
        yield return 4;
        Expect(!hero.IsAwaitingRevive && hero.hp > 0 && !home.TryLastDash() && home.DashRemaining <= remaining,
            "Revival did not reset cooldown");
        Time.captureFramerate = 0;
    }
}
#endif
