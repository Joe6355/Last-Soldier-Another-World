using UnityEngine;

// The sprite rect can include a shield, a club or empty rows above the head.
// Anchors are measured in source pixels from the top left, before mirroring.
public sealed class WinterCap : MonoBehaviour
{
    SpriteRenderer body, cap;
    Sprite frame;
    bool flipped;
    bool fitted;

    public static void Dress(GameObject enemy)
    {
        if (!enemy.TryGetComponent<SpriteRenderer>(out var source) || source.sprite == null ||
            !Head(source.sprite, out _)) return;
        var fit = enemy.AddComponent<WinterCap>();
        fit.body = source;
        fit.cap = WinterWorld.Attach(source.transform, "Cap", 1, 0, 0);
        fit.LateUpdate();
    }

    // x, crown of the head, width of the white brim. Preserve the original
    // hoods, wizard hats and bombs on enemies whose heads are already occupied.
    static bool Head(Sprite sprite, out Vector3 anchor)
    {
        var rect = sprite.rect;
        switch (sprite.name)
        {
            case "allEnemy_57": case "allEnemy_61": case "allEnemy_65": case "allEnemy_68":
            case "allEnemy_73": case "allEnemy_75": case "allEnemy_77": case "allEnemy_79":
                anchor = new Vector3(8, 0, 15) * (rect.width / 34f); return true;
            case "allEnemy_89": case "allEnemy_90": case "allEnemy_91": case "allEnemy_92":
            case "allEnemy_93": case "allEnemy_94": case "allEnemy_95": case "allEnemy_96":
                anchor = new Vector3(7, rect.height * 14 / rect.width - 10, 9) * (rect.width / 14f); return true;
            case "slime_monster_spritesheet_3": case "slime_monster_spritesheet_4":
            case "slime_monster_spritesheet_5": case "slime_monster_spritesheet_6":
            case "slime_monster_spritesheet_7": case "slime_monster_spritesheet_8":
                anchor = new Vector3(rect.width / 2f, 0, 13); return true;
            case "HolyOrc_Idle_0": anchor = new Vector3(174, 114, 81); break;
            case "HolyOrc_Idle_1": anchor = new Vector3(166, 99, 81); break;
            case "HolyOrc_Idle_2": anchor = new Vector3(167, 106, 81); break;
            case "HolyOrc_Idle_3": anchor = new Vector3(163, 111, 81); break;
            case "HolyOrc_Walk_0": anchor = new Vector3(172, 87, 81); break;
            case "HolyOrc_Walk_1": anchor = new Vector3(166, 83, 81); break;
            case "HolyOrc_Walk_2": anchor = new Vector3(169, 87, 81); break;
            case "HolyOrc_Walk_3": anchor = new Vector3(165, 79, 81); break;
            case "HolyOrc_Attack_0": anchor = new Vector3(189, 91, 81); break;
            case "HolyOrc_Attack_1": anchor = new Vector3(181, 106, 72); break;
            case "HolyOrc_Attack_2": anchor = new Vector3(155, 104, 81); break;
            case "HolyOrc_Attack_3": anchor = new Vector3(154, 97, 81); break;
            default: anchor = default; return false;
        }
        // The orc sheet is resampled on import. Match the rect of the actual frame.
        anchor *= rect.width / 313.5f;
        return true;
    }

    void LateUpdate()
    {
        if (body.sprite != frame || flipped != body.flipX)
        {
            frame = body.sprite;
            flipped = body.flipX;
            fitted = false;
            if (frame != null && Head(frame, out var head))
            {
                // In the 19 x 14 cap, the brim is 15 pixels wide and centred at x=7.5.
                float sign = flipped ? -1 : 1;
                float scale = head.z / 15f;
                float x = head.x - frame.pivot.x + 2f * scale;
                float y = frame.rect.height - frame.pivot.y - head.y + 2f * scale;
                cap.transform.localPosition = new Vector3(sign * x, y, 0) / frame.pixelsPerUnit;
                cap.transform.localScale = Vector3.one * (scale * cap.sprite.pixelsPerUnit / frame.pixelsPerUnit);
                cap.flipX = flipped;
                fitted = true;
            }
        }
        cap.enabled = fitted && body.enabled;
        cap.sortingOrder = body.sortingOrder + 1;
        cap.color = body.color;
    }
}
