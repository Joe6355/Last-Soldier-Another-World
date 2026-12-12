using System;
using UnityEngine;

public sealed class FrostGiant : MonoBehaviour
{
    const int MaxHealth = 180;
    public int Health { get; private set; } = MaxHealth;
    public float Fraction => (float)Health / MaxHealth;
    int Phase => Health > 120 ? 1 : Health > 60 ? 2 : 3;
    public string Hint => Phase == 1 ? "Морозный исполин · уклоняйся от шипов" :
        Phase == 2 ? "Морозный исполин · призыв снеговиков" : "Морозный исполин · метель";
    PlayerController hero;
    Action summon;
    readonly SpriteRenderer[] spikes = new SpriteRenderer[5];
    float attackIn, summonIn, strikeIn, flash;
    SpriteRenderer body;

    public void Init(PlayerController target, Action spawn)
    {
        hero = target;
        summon = spawn;
        body = GetComponent<SpriteRenderer>();
        body.sortingOrder += 2;
        gameObject.AddComponent<CircleCollider2D>().radius = 1.35f;
        var rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        attackIn = 1.4f;
        for (int i = 0; i < spikes.Length; i++)
        {
            var spike = new GameObject("FrostWarning", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            spike.transform.SetParent(transform.parent, false);
            spike.sortingLayerID = body.sortingLayerID;
            spike.sortingOrder = body.sortingOrder - 1;
            spikes[i] = spike;
            spike.enabled = false;
        }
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
        body.flipX = delta.x > 0;
        if (delta.sqrMagnitude > 5 && strikeIn <= 0)
            transform.position += delta.normalized * ((.95f + Phase * .22f) * dt);
        if (Phase >= 2 && (summonIn -= dt) <= 0)
        {
            summon(); summon();
            summonIn = Phase == 3 ? 5 : 8;
        }
        attackIn -= dt;
        bool warning = strikeIn > 0;
        strikeIn -= dt;
        if (warning && strikeIn <= 0)
        {
            bool hit = false;
            foreach (var spike in spikes)
            {
                if (!spike.enabled) continue;
                spike.sprite = WinterWorld.Art("Spike");
                if (Vector2.Distance(hero.transform.position, spike.transform.position) < 1.05f) hit = true;
            }
            if (hit) hero.TakeDamage(8 + 2 * Phase);
        }
        if (strikeIn <= -.32f) foreach (var spike in spikes) spike.enabled = false;
        if (attackIn > 0) return;
        attackIn = 3.1f - Phase * .36f;
        strikeIn = Phase == 3 ? .78f : 1f;
        for (int i = 0; i < spikes.Length; i++)
        {
            var spike = spikes[i];
            spike.enabled = i < (Phase == 3 ? 5 : 3);
            spike.sprite = WinterWorld.Art("Warning");
            Vector3 line = Phase == 2 ? Vector3.up : Vector3.right;
            Vector3 offset = i == 0 ? Vector3.zero : i <= 2 ? line * (i == 1 ? 2 : -2) : Vector3.up * (i == 3 ? 2 : -2);
            spike.transform.position = hero.transform.position + offset;
        }
    }
}
