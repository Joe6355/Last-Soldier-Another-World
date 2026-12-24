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
        float cost = Member<float>(hero, "dashCost");
        float reduced = cost * .8f;
        Expect(Key("LastDash") == null && home.DashCost(cost) == cost, "Regular dash unchanged before training");
        market.DashLevel = 1;
        home.SaveForTests();
        var reload = ReloadGame();
        while (reload.MoveNext()) yield return reload.Current;
        yield return 4;
        var button = Member<Button>(touch, "dashButton");
        Expect(market.DashLevel == 1 && button.isActiveAndEnabled && Key("LastDash") == null,
            "One dash button and saved rank after reloading");
        Shot("dash-phone", 854, 393);
        Shot("dash-normal");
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
        hero.stamina = reduced - 1;
        Expect(!hero.CanDash && !hero.TryDash(), "Cannot spend more stamina than available");
        hero.stamina = reduced;
        Expect(hero.CanDash, "Reduced stamina threshold");
        button.onClick.Invoke();
        Vector2 pos = hero.GetComponent<Rigidbody2D>().position;
        Expect(hero.stamina == 0 && !hero.TryDash() && Mathf.Abs(pos.x - start.x - 2) < .07f &&
            Mathf.Abs(pos.y - start.y) < .04f, "Original button uses reduced cost and follows movement " + pos);
        aim.OnPointerUp(Pointer(aim, 11, Vector2.up * 52));
        yield return 1;
        Expect(move.IsHeld && !aim.IsHeld, "Fire release does not release movement");
        move.OnPointerUp(Pointer(move, 10, Vector2.zero));
        yield return 9;
        Expect(bow.GetArrowCount(0) == arrows - 1, "Shot fired independently");
        hero.stamina = 100;
        Time.timeScale = 0;
        Expect(!hero.TryDash(), "Pause disables dash");
        Time.timeScale = 1;
        yield return 2;
        Warp(start);
        void RightDash()
        {
            move.OnPointerDown(Pointer(move, 10, Vector2.zero));
            move.OnDrag(Pointer(move, 10, Vector2.right * 91));
            Expect(hero.TryDash(), "Normal dash available");
            move.OnPointerUp(Pointer(move, 10, Vector2.zero));
        }
        var wall = new GameObject("QA thin wall", typeof(BoxCollider2D));
        wall.transform.position = start + Vector2.right * 1.28f;
        wall.GetComponent<BoxCollider2D>().size = new Vector2(.05f, 2);
        Physics2D.SyncTransforms();
        wall.transform.SetParent(GameObject.Find("Homestead").transform, true);
        Physics2D.SyncTransforms();
        RightDash();
        yield return 3;
        pos = hero.transform.position;
        Expect(pos.x > start.x + .55f && pos.x < start.x + .94f, "Camp fence still blocks the original dash");
        market.DashLevel = 2;
        Warp(start);
        int cash = home.Balance;
        int taken = 0;
        var behind = Item<Coin>(start + Vector2.right * 1.56f, c => c.ConfigureTrainingCoin(70, null));
        Item<Coin>(start + new Vector2(.56f, .51f), c => c.ConfigureTrainingCoin(9, () => taken++));
        Item<Coin>(start + new Vector2(.7f, .07f), c => c.ConfigureTrainingCoin(13, () => taken++));
        Physics2D.SyncTransforms();
        touch.RecordShotDirection(Vector2.right);
        RightDash();
        yield return 9;
        Expect(home.Balance == cash + 22 && taken == 2 && behind != null,
            "Level II collected both swept and direct drops once. Behind wall untouched. Actual " + (home.Balance - cash));
        Object.Destroy(wall);
        Object.Destroy(behind);
        yield return 2;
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
        RightDash();
        yield return 10;
        Expect(bow.GetArrowCount(1) == green + 3 && bow.GetArrowCount(2) == red + 2,
            "Both native arrow pickups credited once " + bow.GetArrowCount(1) + "/" + bow.GetArrowCount(2));
        Expect(Key("LastDash") == null, "Rank two adds no extra control");
        Time.captureFramerate = 0;
    }
}
#endif
