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
        Vector2 post = new Vector2(-3.93f, -2.60f);
        Place(CampKind.Lamp, post);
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
        Expect(furthest > .16f && samples >= 150,
            "Hen roaming inside occupied pen for 32 s, max offset " + furthest + ", samples " + samples);

        Warp(new Vector2(-5.39f, -5.35f));
        At(new System.DateTimeOffset(now.UtcDateTime.Date.AddDays(1)));
        until = Time.time + 24f;
        while (Time.time < until && Vector2.Distance(home.TraderForTests, door) > .01f) yield return 1;
        Expect(Vector2.Distance(home.TraderForTests, door) < .02f, "Trader returned past lamps");
        var lamp = GameObject.Find("Homestead").GetComponentsInChildren<SpriteRenderer>().Single(s =>
            s.name == "Camp item" && Mathf.Abs(s.transform.position.x - post.x) < .03f);
        var grocer = GameObject.Find("Cabbage trader").GetComponent<SpriteRenderer>();
        var visiblePost = new Rect(lamp.bounds.min, lamp.bounds.size);
        At(now.AddHours(12));
        bool visited = false, passed = false;
        until = Time.time + 42f;
        while (Time.time < until && (!passed || home.TraderForTests.x > -7.2f))
        {
            Vector2 at = home.TraderForTests;
            if (visiblePost.Overlaps(new Rect(grocer.bounds.min, grocer.bounds.size)))
                throw new System.Exception("Trader covered the player lamp at " + at);
            if (Vector2.Distance(at, new Vector2(-2.7f, -2.6f)) < .05f) visited = true;
            if (visited && !passed && Mathf.Abs(at.x - post.x) < .07f)
            {
                Shot("trader-lamp");
                passed = true;
            }
            yield return 1;
        }
        Time.timeScale = 1;
        Expect(passed && home.TraderForTests.x <= -7.2f, "Trader walked past lamp without covering its sprite");
    }
}
#endif
