#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections;
using UnityEngine;

public static partial class HomesteadChecks
{
    // Enter with the inventory visible. No real OS events or purchases are injected.
    static IEnumerator ScreenGestures(RuStoreMenu.CampEditor editor)
    {
        yield return 2;
        Shot("editor-phone", 854, 393);
        Shot("editor-overview", 1280, 720);
        Shot("editor-tablet", 1024, 768);
        yield return 2;
        string original = JsonUtility.ToJson(editor.QaPlan);
        int coins = hero.totalCoins, due = editor.QaCost;
        bool Intact() => JsonUtility.ToJson(editor.QaPlan) == original && hero.totalCoins == coins && editor.QaCost == due;

        var position = view.transform.position;
        float zoom = view.orthographicSize;
        var center = view.pixelRect.center;
        var offset = Vector2.right * (view.pixelWidth * .07f);
        editor.QaScreenDrag(center, center + offset);
        Expect(view.transform.position.x < position.x && editor.QaPreviewCount == 0 && Intact(), "Pan without building");
        editor.QaScreenDrag(center + offset, center);
        editor.QaAction("ZoomIn");
        Expect(view.orthographicSize < zoom && Intact(), "Zoom without moving objects");
        editor.QaAction("ZoomOut");
        Expect((view.transform.position - position).sqrMagnitude < .001f && Mathf.Abs(view.orthographicSize - zoom) < .001f,
            "Restore camera after inverse gestures");

        editor.QaAction("Path");
        editor.QaScreenDrag(new Vector2(center.x, view.pixelHeight * .06f), center);
        Expect(editor.QaPreviewCount == 0 && Intact(), "Drag from toolbar does not build");
        float metre = view.pixelHeight / (2 * zoom);
        bool found = false;
        foreach (float y in new[] { -1.5f, 1.5f, 2.7f, -.4f })
        {
            foreach (float x in new[] { -4.5f, 1.5f, -1.3f, -6.5f, 3.8f })
            {
                var start = center + new Vector2(x, y) * metre;
                editor.QaScreenDrag(start, start + Vector2.right * (2 * metre));
                if (editor.QaError != null || editor.QaPreviewCount < 2) continue;
                found = true;
                break;
            }
            if (found) break;
        }
        Expect(found && Intact() && (view.transform.position - position).sqrMagnitude < .001f,
            "Screen drag previews a path without spending or panning. Pieces " + editor.QaPreviewCount + " " + editor.QaError);
        yield return 2;
        Shot("editor-gesture", 854, 393);
        editor.QaAction("CancelPreview");
        Expect(editor.QaPreviewCount == 0 && Intact(), "Cancel leaves saved items and coins untouched");
        yield return 1;
    }
}
#endif
