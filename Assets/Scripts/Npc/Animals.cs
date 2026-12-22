using System.Collections;
using UnityEngine;

public class Animals : Sounds
{
    [Header("Прогулка")]
    [SerializeField] private Transform[] waypoints;
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private Animator animator;
    [SerializeField] private Transform spriteTransform;
    [SerializeField] private float stopDistance = .1f;
    [SerializeField] private float waitAfterEat = 1f;

    private SpriteRenderer animal;
    private Rigidbody2D body;
    private Vector2 home;
    private Coroutine stopSoundCoroutine;
    private readonly RaycastHit2D[] obstacles = new RaycastHit2D[1];

    private void Awake()
    {
        // The scene adds another solid box even on animals with a prefab box.
        // Keep only the sound trigger, including while a player dashes through.
        foreach (var shape in GetComponents<Collider2D>())
            if (!shape.isTrigger) shape.enabled = false;
        if (TryGetComponent(out body))
        {
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
        }
    }

    private void Start()
    {
        animal = spriteTransform.GetComponent<SpriteRenderer>();
        home = transform.position;
        if (waypoints != null && waypoints.Length > 0 && moveSpeed > 0)
            StartCoroutine(MoveAndEatRoutine());
    }

    // The clips show a side view. Graze in short, mostly lateral stretches
    // towards the pasture markers instead of sliding across the whole camp.
    private bool NextStep(out Vector2 target)
    {
        Vector2 start = transform.position;
        target = start;
        int first = Random.Range(0, waypoints.Length);
        for (int i = 0; i < waypoints.Length; i++)
        {
            var marker = waypoints[(first + i) % waypoints.Length];
            if (marker == null) continue;
            Vector2 direction = (Vector2)marker.position - start;
            if (direction.sqrMagnitude < 1f) continue;
            float length = Mathf.Min(direction.magnitude, moveSpeed * Random.Range(3f, 6f));
            var step = direction.normalized * length + Random.insideUnitCircle * .4f;
            if (Mathf.Abs(step.x) < Mathf.Max(.5f, Mathf.Abs(step.y) * .75f)) continue;
            if ((start + step - home).sqrMagnitude > 25f) continue;
            var filter = new ContactFilter2D { useTriggers = false };
            if (Physics2D.CircleCast(start, animal.bounds.extents.y, step.normalized, filter, obstacles, step.magnitude) != 0)
                continue;
#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
            var camp = CampHomestead.Current;
            if (camp != null && !camp.ClearGrazingRoute(start, start + step, animal)) continue;
#endif
            target = start + step;
            return true;
        }
        return false;
    }

    private IEnumerator MoveAndEatRoutine()
    {
        var tick = new WaitForFixedUpdate();
        yield return new WaitForSeconds(Random.Range(.1f, 1.4f));
        while (true)
        {
            if (NextStep(out var target))
            {
#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
                var pasture = CampHomestead.Current?.PastureRevision;
#endif
                animal.flipX = target.x > transform.position.x;
                animator.SetTrigger("Walk");
                float speed = 0;
                while (true)
                {
                    yield return tick;
#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
                    // Camp entry can relocate an animal even when the layout is unchanged.
                    if (pasture != CampHomestead.Current?.PastureRevision) break;
#endif
                    Vector2 position = body != null ? body.position : (Vector2)transform.position;
                    float remaining = Vector2.Distance(position, target);
                    if (remaining <= stopDistance) break;
                    speed = Mathf.MoveTowards(speed, Mathf.Min(moveSpeed, remaining * 4f), moveSpeed * 6f * Time.fixedDeltaTime);
                    var step = Vector2.MoveTowards(position, target, speed * Time.fixedDeltaTime);
                    if (body != null) body.MovePosition(step);
                    else transform.position = new Vector3(step.x, step.y, transform.position.z);
                }
                animator.SetTrigger("Idle");
                yield return new WaitForSeconds(.65f);
            }

            animator.SetTrigger("Eat");
            // Wait for the transition before reading the eating clip's length.
            yield return new WaitForSeconds(.3f);
            yield return new WaitForSeconds(animator.GetCurrentAnimatorStateInfo(0).length + waitAfterEat);
            animator.SetTrigger("Idle");
            yield return new WaitForSeconds(Random.Range(.5f, 1.4f));
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;
        if (stopSoundCoroutine != null)
        {
            StopCoroutine(stopSoundCoroutine);
            stopSoundCoroutine = null;
        }
        if (!audioSrc.isPlaying && sounds.Length > 0) PlaySound(sounds[0], volume: .5f);
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;
        if (stopSoundCoroutine != null) StopCoroutine(stopSoundCoroutine);
        stopSoundCoroutine = StartCoroutine(StopSoundAfterDelay(1f));
    }

    private IEnumerator StopSoundAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        audioSrc.Stop();
        stopSoundCoroutine = null;
    }
}
