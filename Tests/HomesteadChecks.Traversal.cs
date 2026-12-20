#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections;
using System.Linq;
using UnityEngine;

public static partial class HomesteadChecks
{
    public static void Traversal() => Begin("traversal");

    static IEnumerator FieldTrip()
    {
        Time.captureFramerate = 30;
        Tap("Arrange");
        yield return 2;
        Fence();
        Place(CampKind.Path, gate);
        Place(CampKind.Lamp, warm);
        Place(CampKind.Apple, sapling);
        Place(CampKind.Chicken, bird);
        editor.QaAction("Save");
        yield return 8;

        var flock = GameObject.Find("Homestead").GetComponentsInChildren<Animator>();
        var hen = flock.Single(c => c.gameObject.name == "Camp item").transform;
        Vector2 entry = gate + Vector2.right * 1.1f;
        Warp(entry);
        yield return 4;
        var walk = WalkTo(() => gate + Vector2.left, .18f);
        while (walk.MoveNext()) yield return walk.Current;
        Expect(hero.transform.position.x < gate.x - .6f, "Entered pen with joystick");
        Shot("walk-gate");
        walk = WalkTo(() => entry, .18f);
        while (walk.MoveNext()) yield return walk.Current;
        Expect(hero.transform.position.x > gate.x + .6f, "Walked back through gate");

        Vector2 approach = new Vector2(-9f, -2.3f);
        Warp(approach);
        yield return 3;
        var pad = Member<TouchControl>(touch, "movement");
        pad.OnPointerDown(Pointer(pad, 7, Vector2.zero));
        pad.OnDrag(Pointer(pad, 7, Vector2.left * 90));
        Expect(hero.TryDash(), "Existing stamina dash in camp");
        var landing = hero.GetComponent<Rigidbody2D>().position;
        pad.OnPointerUp(Pointer(pad, 7, Vector2.zero));
        yield return 4;
        Expect(landing.x < approach.x - .3f && landing.x > gate.x + .36f &&
            hero.transform.position.x > gate.x + .36f, "Could not phase through fence " + landing);
        float house = home.LimitCampDash(door, Vector2.up, 2f);
        Expect(house >= 0 && house < .7f, "Cabin blocks dash, distance " + house);
        Time.timeScale = 2;
        float furthest = 0;
        float until = Time.time + 32;
        int samples = 0;
        while (Time.time < until)
        {
            Vector2 at = hen.position;
            if (!(at.x > -13.5f && at.x < -10.5f && at.y > -3.5f && at.y < -1.5f))
                throw new System.Exception("Hen left pen " + at);
            furthest = Mathf.Max(furthest, Vector2.Distance(at, bird));
            samples++;
            yield return 1;
        }
        Time.timeScale = 1;
        Expect(furthest > .16f && samples >= 150,
            "Hen roaming inside occupied pen for 32 s, max offset " + furthest + ", samples " + samples);
    }
}
#endif
