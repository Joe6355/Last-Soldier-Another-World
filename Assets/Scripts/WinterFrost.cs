using UnityEngine;

public sealed class WinterFrost : MonoBehaviour
{
    float remaining;
    SpriteRenderer mark;

    public static float Speed(Component enemy) =>
        enemy.TryGetComponent<WinterFrost>(out var frost) && frost.enabled ? .6f : 1f;

    public static void Apply(MonoBehaviour enemy)
    {
        if (!(enemy is Enemy || enemy is SceletonDef || enemy is SceletMag || enemy is HealerEnemy || enemy is Slime)) return;
        if (!enemy.TryGetComponent<WinterFrost>(out var frost))
        {
            frost = enemy.gameObject.AddComponent<WinterFrost>();
            frost.mark = WinterWorld.Attach(enemy.transform, "Flake", .38f, 0, -.35f);
        }
        frost.remaining = 2f;
        frost.enabled = true;
        frost.mark.enabled = true;
    }

    void Update()
    {
        remaining -= Time.deltaTime;
        if (remaining > 0) return;
        mark.enabled = false;
        enabled = false;
    }
}
