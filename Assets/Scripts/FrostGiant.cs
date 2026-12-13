using System;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed class FrostGiant : MonoBehaviour
{
    const int MaxHealth = 180;
    public int Health { get; private set; } = MaxHealth;
    public float Fraction => (float)Health / MaxHealth;
    int Phase => Health > 120 ? 1 : Health > 60 ? 2 : 3;
    public string Hint => Phase == 1 ? "Морозный исполин · уклоняйся от шипов" :
        Phase == 2 ? "Морозный исполин · призыв снеговиков" : "Морозный исполин · метель";
    PlayerController hero;
    Action<Vector3> summon;
    struct Strike
    {
        public SpriteRenderer mark, effect;
        public Vector3 point;
        public float impact;
    }

    // Both sprites are reused for the warning, eruption and shatter.
    readonly Strike[] strikes = new Strike[7];
    int strikeCount, castPhase;
    float attackIn, summonIn, castTime, flash;
    bool damaged;
    SpriteRenderer body;
    Sprite idle, casting, warning, countdown, ice, burst;
    Tilemap ground;

    public void Init(PlayerController target, Action<Vector3> spawn)
    {
        hero = target;
        summon = spawn;
        body = GetComponent<SpriteRenderer>();
        body.sortingOrder += 2;
        idle = body.sprite;
        casting = WinterWorld.Art("GiantCast");
        warning = WinterWorld.Art("Warning");
        countdown = WinterWorld.Art("FrostSeal");
        ice = WinterWorld.Art("Spike");
        burst = WinterWorld.Art("IceBurst");
        ground = GameObject.Find("Ground")?.GetComponent<Tilemap>();
        gameObject.AddComponent<CircleCollider2D>().radius = 1.35f;
        var rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        attackIn = 1.4f;
        for (int i = 0; i < strikes.Length; i++)
        {
            strikes[i].mark = Layer("FrostWarning", body.sortingOrder - 3);
            strikes[i].effect = Layer("FrostIce", body.sortingOrder - 2);
        }
    }

    SpriteRenderer Layer(string label, int order)
    {
        var image = new GameObject(label, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        image.transform.SetParent(transform.parent, false);
        image.sortingLayerID = body.sortingLayerID;
        image.sortingOrder = order;
        image.enabled = false;
        return image;
    }

    public void Hit(int amount, bool holy)
    {
        if (Health == 0 || holy || amount <= 0) return;
        int previous = Health;
        Health = Mathf.Max(0, Health - amount);
        DamageNumbers.Show(transform, previous, Health);
        flash = .11f;
    }

    public void Tick()
    {
        float dt = Time.deltaTime;
        flash -= dt;
        body.color = flash > 0 ? new Color32(255, 164, 146, 255) : Color.white;
        Vector3 delta = hero.transform.position - transform.position;
        if (strikeCount == 0 || castTime >= strikes[0].impact)
        {
            body.flipX = delta.x > 0;
            if (delta.sqrMagnitude > 8)
                transform.position += delta.normalized * ((.95f + Phase * .22f) * dt);
        }
        if (Phase >= 2 && (summonIn -= dt) <= 0)
        {
            // Bring the two guards in on opposite flanks, outside the body.
            Vector3 flank = new Vector3(-delta.y, delta.x).normalized;
            if (flank == Vector3.zero) flank = Vector3.right;
            for (int side = -1; side <= 1; side += 2)
            {
                var point = transform.position + flank * (side * 2.6f);
                if (OnLand(point)) summon(point);
            }
            summonIn = Phase == 3 ? 5 : 8;
        }
        attackIn -= dt;
        if (strikeCount != 0) AdvanceCast(dt);
        else if (attackIn <= 0) BeginCast();
    }

    bool OnLand(Vector3 point) => ground == null || ground.HasTile(ground.WorldToCell(point));

    void Mark(Vector3 point, float impact)
    {
        if (!OnLand(point)) return;
        ref var strike = ref strikes[strikeCount++];
        strike.point = point;
        strike.impact = impact;
        strike.mark.sprite = warning;
        strike.effect.sprite = countdown;
        strike.effect.flipX = strikeCount % 2 == 0;
        strike.mark.transform.position = strike.effect.transform.position = point;
        strike.mark.color = strike.effect.color = Color.white;
        strike.mark.enabled = strike.effect.enabled = true;
        strike.effect.transform.localScale = Vector3.one * .86f;
    }

    void BeginCast()
    {
        castPhase = Phase;
        attackIn = 3.1f - castPhase * .36f;
        castTime = 0;
        damaged = false;
        Vector3 target = hero.transform.position;
        Vector3 forward = ((Vector2)(target - transform.position)).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.down;
        Vector3 side = new Vector3(-forward.y, forward.x);
        if (castPhase == 1)
        {
            // A travelling fissure. The player can sidestep it in either direction.
            if (Vector2.Distance(target, transform.position) > 4f) Mark(target - 2.1f * forward, .9f);
            for (int i = 0; i < 3; i++) Mark(target + i * 2.1f * forward, 1.05f + i * .13f);
        }
        else if (castPhase == 2)
        {
            // The centre of the crescent breaks first, then its wings.
            Mark(target, 1f);
            for (int i = 1; i <= 2; i++)
            {
                var middle = target + forward * (.38f * i * i);
                Mark(middle + side * (i * 2.1f), 1f + .12f * i);
                Mark(middle - side * (i * 2.1f), 1f + .12f * i);
            }
        }
        else
        {
            // Six spokes with open lanes between them.
            Mark(target, .88f);
            for (int i = 0; i < 6; i++)
                Mark(target + Quaternion.Euler(0, 0, i * 60) * forward * 2.85f, 1.16f);
        }
        if (strikeCount > 0) body.sprite = casting;
    }

    void AdvanceCast(float dt)
    {
        float previous = castTime;
        castTime += dt;
        bool active = false;
        for (int i = 0; i < strikeCount; i++)
        {
            ref var s = ref strikes[i];
            float age = castTime - s.impact;
            if (age < 0)
            {
                s.effect.transform.localScale = Vector3.one * Mathf.Lerp(.12f, .86f, -age / s.impact);
                active = true;
                continue;
            }

            if (previous < s.impact)
            {
                body.sprite = idle;
                s.mark.enabled = false;
                s.effect.sprite = ice;
                float radius = warning.bounds.extents.x;
                if (!damaged && ((Vector2)(hero.transform.position - s.point)).sqrMagnitude <= radius * radius)
                {
                    damaged = true;
                    hero.TakeDamage(8 + 2 * castPhase);
                }
            }
            if (age >= .61f) { s.effect.enabled = false; continue; }
            active = true;
            if (age < .33f)
            {
                // Grow from the crack at the locked point, never from mid-air.
                float height = Mathf.Lerp(.28f, 1f, 1 - Mathf.Pow(1 - Mathf.Clamp01(age / .12f), 3));
                s.effect.transform.localScale = new Vector3(1, height, 1);
                s.effect.transform.position = s.point + Vector3.up * (.54f * height);
            }
            else
            {
                float t = (age - .33f) / .28f;
                s.effect.sprite = burst;
                s.effect.transform.localScale = Vector3.one * (.65f + t * .8f);
                s.effect.transform.position = s.point + Vector3.up * (.52f - .43f * t * t);
                s.effect.color = new Color(1, 1, 1, 1 - t * t);
            }
        }
        if (!active) strikeCount = 0;
    }
}
