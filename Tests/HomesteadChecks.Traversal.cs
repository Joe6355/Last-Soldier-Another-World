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
        var sheep = GameObject.Find("Sheep").GetComponent<SpriteRenderer>();
        var crossing = new Vector2(-8.35f, .04f);
        var pasture = new Vector2(-7.8f, -5.65f);
        var lower = new Vector2(-5.24f, -1.15f);
        var upper = new Vector2(-5.24f, 1.23f);
        var offset = Vector2.up * .49f;
        Expect(home.GroundForTests.CanRoam(home.Layout, lower, upper, .5f) &&
            home.GroundForTests.CanRoam(home.Layout, lower - offset, upper - offset, .5f),
            "The crossing alone has no fence, cabin or other ground obstacle");
        Expect(!home.ClearGrazingRoute(crossing, crossing, sheep) &&
            !home.ClearGrazingRoute(lower, upper, sheep) &&
            home.ClearGrazingRoute(pasture, pasture + Vector2.right, sheep),
            "Livestock cannot stand or cross on the morning route, open pasture still available");
        Tap("Arrange");
        yield return 2;
        Fence();
        Place(CampKind.Path, gate);
        Place(CampKind.Lamp, warm);
        Vector2 post = new Vector2(-3.93f, -2.60f);
        Place(CampKind.Lamp, post);
        Place(CampKind.Apple, sapling);
        Place(CampKind.Chicken, bird);
        // Reproduce a sheep standing across the path while the editor is open.
        sheep.transform.position = new Vector3(crossing.x, crossing.y, sheep.transform.position.z);
        sheep.GetComponent<Rigidbody2D>().position = crossing;
        editor.QaAction("Save");
        yield return 8;
        Expect(Vector2.Distance(sheep.transform.position, crossing) > .8f &&
            home.ClearGrazingRoute(sheep.transform.position, sheep.transform.position, sheep),
            "Saving the yard clears livestock from the trader route " + sheep.transform.position);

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

        var distant = new Vector2(-5.39f, -5.35f);
        Warp(distant);
        At(new System.DateTimeOffset(now.UtcDateTime.Date.AddDays(1)));
        until = Time.time + 24f;
        while (Time.time < until && Vector2.Distance(home.TraderForTests, door) > .01f) yield return 1;
        Expect(Vector2.Distance(home.TraderForTests, door) < .02f, "Trader returned past lamps");
        yield return 5;
        var marker = Member<SpriteRenderer>(home, "badge");
        var compass = Member<RectTransform>(home, "compass");
        Expect(!marker.enabled && compass.gameObject.activeInHierarchy, "Only an arrow at the screen edge");
        Shot("edge-guide");
        Warp(new Vector2(-4.69f, -1.41f));
        yield return 6;
        Expect(marker.enabled && !compass.gameObject.activeSelf, "Only a sign when the trader is in view");
        var lamp = GameObject.Find("Homestead").GetComponentsInChildren<SpriteRenderer>().Single(s =>
            s.name == "Camp item" && Mathf.Abs(s.transform.position.x - post.x) < .03f);
        var grocer = GameObject.Find("Cabbage trader").GetComponent<SpriteRenderer>();
        var visiblePost = new Rect(lamp.bounds.min, lamp.bounds.size);
        At(now.AddHours(6.5));
        bool visited = false, passed = false, dawn = false;
        int checkedFrames = 0;
        until = Time.time + 42f;
        while (Time.time < until && (!passed || home.TraderForTests.x > -7.2f))
        {
            Vector2 at = home.TraderForTests;
            if (new Rect(sheep.bounds.min, sheep.bounds.size).Overlaps(new Rect(grocer.bounds.min, grocer.bounds.size)))
                throw new System.Exception("Sheep covers trader at " + at + " from " + sheep.transform.position);
            checkedFrames++;
            if (!dawn && Vector2.Distance(at, crossing) < .12f)
            {
                Shot("clear-dawn");
                dawn = true;
                Warp(distant);
                At(now.AddHours(5.5));
            }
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
        Expect(dawn && checkedFrames > 120, "Trader and sheep stayed clear over " + checkedFrames + " samples");
        Expect(passed && home.TraderForTests.x <= -7.2f, "Trader walked past lamp without covering its sprite");
    }
}
#endif
