#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Stage = WaveSpawner.Sortie;

public static partial class HomesteadChecks
{
    public static void Sorties() => Begin("sorties");

    static IEnumerator Patrols()
    {
        Time.captureFramerate = 30;
        Tap("Arrange");
        yield return 2;
        editor.QaAction("Cancel");
        yield return 6;
        var arena = WaveSpawner.FindArena(false);
        var targets = Member<List<Transform>>(arena, "sortieTargets");
        var enemies = Member<List<GameObject>>(arena, "activeEnemies");
        var initial = JsonUtility.ToJson(home.Layout);
        foreach (var stage in new[] { Stage.Breach, Stage.Convoy, Stage.Beacon, Stage.Ice, Stage.Embers, Stage.Gifts })
        {
            Expect(arena.LaunchSortie(stage, hero), "Launch " + stage);
            yield return 9;
            Expect(WaveSpawner.ActiveArena == arena && WaveSpawner.CurrentSortie == stage, "Active " + stage);
            var pointer = Member<Image>(arena, "sortiePointer");
            Expect(pointer != null && Object.FindObjectsOfType<Image>().Count(x=>x.name=="SortieDirection") == 1,
                "One pointer " + stage);
            for (int i = 0; i < 2; i++)
            {
                Field(arena, "nextReinforcement", 0f);
                yield return 2;
            }
            var types = enemies.Select(e=>e.name.Replace("(Clone)", "")).Distinct().ToList();
            Expect(types.Count == 3 && types.Count(t=>!t.Contains("Slime")) >= 2,
                stage + " first patrol " + string.Join(", ", types));
            if (stage == Stage.Breach)
            {
                var rock = targets.OrderBy(t=>Vector2.Distance(t.position, hero.transform.position)).First();
                Expect(rock.GetComponent<SpriteRenderer>().sprite == CampArt.Crystal && !pointer.GetComponent<Outline>(),
                    "Native upright crystal, no extra outline");
                Warp((Vector2)rock.position + new Vector2(-6.3f, .8f));
                yield return 8;
                Shot("crystal", 1600, 720, () => Expect(!pointer.enabled, "Visible crystal has no duplicate arrow"));
                Warp((Vector2)rock.position + new Vector2(-8f, -2.6f));
                yield return 6;
                Shot("crystal-side", 1600, 720, () => Expect(!pointer.enabled, "No floating side arrow"));
                rock.GetComponent<ArenaFeature>().TakeEnvironmentDamage(3);
                yield return 4;
                Shot("next-crystal", 1600, 720, () => Expect(!rock.gameObject.activeSelf && pointer.enabled,
                    "Next offscreen target marked immediately"));
                var heading = pointer.rectTransform.localEulerAngles.z;
                var marker = pointer.rectTransform.position;
                yield return 7;
                Expect(pointer.enabled && Mathf.Abs(Mathf.DeltaAngle(heading, pointer.rectTransform.localEulerAngles.z)) < .5f &&
                    Vector2.Distance(marker, pointer.rectTransform.position) < 1f, "Stationary pointer remains fixed");
                var runStart = hero.transform.position;
                for (int step = 1; step <= 12; step++)
                {
                    Warp(runStart + Vector3.right * (step * .08f));
                    yield return 1;
                    float nowAngle = pointer.rectTransform.localEulerAngles.z;
                    if (!pointer.enabled || Mathf.Abs(Mathf.DeltaAngle(heading, nowAngle)) > 1 ||
                        Vector2.Distance(marker, pointer.rectTransform.position) > Screen.height * .005f)
                        throw new System.Exception("Pointer jumped in motion at " + step);
                    heading = nowAngle;
                    marker = pointer.rectTransform.position;
                }
                notes.Add("Stable arrow through twelve movement steps");
                foreach (var t in targets)
                    if (t.gameObject.activeSelf) t.GetComponent<ArenaFeature>().TakeEnvironmentDamage(3);
                yield return 6;
                Expect(WaveSpawner.ClearedSorties == 1 && hero.totalCoins == 2140, "Rift reward, convoy unlocked");
            }
            else if (stage == Stage.Convoy || stage == Stage.Gifts)
            {
                foreach (var crate in targets)
                {
                    Warp(crate.position);
                    yield return 3;
                    Expect(Member<bool>(arena, "carrying"), "Carry " + stage);
                    Warp(Member<Transform>(arena, "sortiePost").position);
                    yield return 3;
                }
                if (stage == Stage.Convoy)
                    Expect(WaveSpawner.ClearedSorties == 2 && hero.totalCoins == 2290, "Convoy reward, fire unlocked");
            }
            else if (stage == Stage.Beacon || stage == Stage.Embers)
            {
                var fire = Member<Transform>(arena, "sortiePost");
                var art = fire.GetComponent<SpriteRenderer>();
                if (stage == Stage.Beacon)
                {
                    Warp((Vector2)fire.position + new Vector2(.88f, -3.5f));
                    yield return 5;
                    var map = GameObject.Find("Ground").GetComponent<UnityEngine.Tilemaps.Tilemap>();
                    var wet = new Vector3(94, -5, enemies[0].transform.position.z);
                    Expect(!DryTile(map, wet), "Test starts on water");
                    enemies[0].transform.position = wet;
                    yield return 3;
                    Expect(enemies.All(e => DryTile(map, e.transform.position)), "All patrols ashore after knockback");
                    Shot("beacon-coast", 1600, 720, () => Expect(!pointer.enabled, "No arrow over visible fire"));
                }
                Warp((Vector2)fire.position + new Vector2(-.8f, 1.7f));
                yield return 7;
                if (stage == Stage.Embers)
                    Expect(targets[1].GetComponent<SpriteRenderer>().sprite == CampArt.Item(CampKind.Firepit),
                        "Second campfire awaits ignition");
                var frames = new HashSet<Sprite>();
                var firelight = fire.Find("Firelight").GetComponent<SpriteRenderer>();
                var alpha = firelight.color.a;
                for (int i = 0; i < 22; i++)
                {
                    if (frames.Add(art.sprite) && stage == Stage.Beacon)
                        Shot("fire-" + frames.Count, 1600, 720);
                    yield return 1;
                }
                Expect(frames.Count == 6 && Mathf.Abs(alpha-firelight.color.a) > .0001f &&
                    !pointer.enabled, "Six flame frames, glow, no pointer while guarding " + stage);
                Expect(Member<float>(arena,"signalTime") > 0, "Capture running " + stage);
                for (int i = 0; i < 3; i++)
                {
                    Field(arena, "nextReinforcement", 0f);
                    yield return 2;
                }
                Expect(enemies.Count == 5 && enemies.Any(e=>e.name.StartsWith("HolyOrc")), "Fire has an orc and stops at five");
                Field(arena, "nextReinforcement", Time.time + 5f);
                // First prove that a nearby enemy blocks capture, then move the patrol
                // out of the ring before testing the award. Spawn positions vary.
                enemies[0].transform.position = fire.position + Vector3.right;
                Field(arena, "signalTime", 5f);
                yield return 2;
                Expect(Member<float>(arena, "signalTime") < 5f, "Enemy contests the fire " + stage);
                for (int i = 0; i < enemies.Count; i++)
                    enemies[i].transform.position = fire.position + new Vector3(i - 2, 5);
                Field(arena, "signalTime", stage == Stage.Beacon ? 24.99f : 14.99f);
                yield return 5;
                if (stage == Stage.Beacon)
                    Expect(WaveSpawner.ClearedSorties == 3 && hero.totalCoins == 2490, "Fire reward, veteran unlocked. Stage=" + WaveSpawner.ClearedSorties + " coins=" + hero.totalCoins);
                else Expect(targets[1].Find("Firelight") != null && targets[1] == Member<Transform>(arena, "sortiePost"),
                    "Fire moved to second beacon");
            }
            if (stage == Stage.Breach)
            {
                Warp(arena.TutorialExit.position);
                yield return 10;
                var landing = (Vector2)hero.transform.position;
                Expect(home.AtHome && WaveSpawner.ActiveArena == null &&
                    Vector2.Distance(landing, new Vector2(13.58f, .78f)) > 2.7f, "Exit through the real portal " + landing);
                Shot("return", 1600, 720);
            }
            else hero.TeleportPlayerHome();
            yield return 12;
            Expect(home.AtHome && WaveSpawner.ActiveArena == null && GameObject.Find("SortieDirection") == null &&
                initial == JsonUtility.ToJson(home.Layout), "Return after " + stage);
        }
    }
}
#endif
