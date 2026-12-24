#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System.Collections.Generic;
using UnityEngine;

public sealed partial class CampHomestead
{
    // A preview only changes sprite bindings. It cannot add a collider to live
    // gameplay, consume stock or animate a bird out of its proposed enclosure.
    sealed class Prop
    {
        public CampPiece piece;
        public SpriteRenderer art, glow;
        public SpriteRenderer[] sprouts;
        public BoxCollider2D solid;
        public Animator bird;
        public float wait;
        public Vector2 destination;
        public bool ghost, valid;
    }

    readonly List<Prop> props = new List<Prop>();
    readonly List<SpriteRenderer> edges = new List<SpriteRenderer>();
    readonly List<int> edgeKinds = new List<int>();
    readonly List<SpriteRenderer> seams = new List<SpriteRenderer>();
    int activeSeams;
    readonly List<CampPiece> links = new List<CampPiece>();
    readonly List<Rect> tallProps = new List<Rect>();
    readonly (Vector2 from, List<Vector2> steps)[] patrol = new (Vector2, List<Vector2>)[Walk.Length];
    readonly List<Rect> traderLane = new List<Rect>();
    internal int PastureRevision { get; private set; }
    readonly System.Random garden = new System.Random();
    SpriteRenderer cabin, lantern, houseLight, doorLight, tentEntry, tentLight, trader, badge;
    List<Vector2> route;
    int waypoint, stop, activeProps;
    float rest, stride;
    bool returning;

    SpriteRenderer SpriteAt(string title, Sprite sprite, Vector2 pos, float depth, Transform parent = null)
    {
        var go = new GameObject(title, typeof(SpriteRenderer));
        go.transform.SetParent(parent != null ? parent : world.transform, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, depth);
        var art = go.GetComponent<SpriteRenderer>();
        art.sprite = sprite;
        return art;
    }

    SpriteRenderer Glow(Transform target, Vector2 offset, float width)
    {
        var glow = SpriteAt("Warm light", CampArt.Glow, offset, -.14f, target);
        glow.transform.localScale = Vector3.one * width;
        return glow;
    }

    void BuildWorld()
    {
        cabin = SpriteAt("Cabbage trader's house", CampArt.House(false), new Vector2(-9.25f, 1.49f), -3);
        var wall = cabin.gameObject.AddComponent<BoxCollider2D>();
        wall.size = Cabin.size;
        wall.offset = Cabin.center - (Vector2)cabin.transform.position;
        lantern = SpriteAt("Porch lamp", CampArt.Item(CampKind.Lamp, 0, true), new Vector2(-10.34f, .95f), -3.24f);
        houseLight = Glow(cabin.transform, new Vector2(.46f, -.34f), 2.3f);
        doorLight = Glow(lantern.transform, new Vector2(0, .12f), 3.4f);
        var tent = GameObject.Find("Camping");
        if (tent != null && tent.TryGetComponent(out SpriteRenderer canvas))
        {
            // Opening centred on (81,117) of the native 160px tent, behind the shopkeeper.
            Bounds bounds = canvas.bounds;
            Vector2 entry = bounds.min + Vector3.Scale(bounds.size, new Vector3(81, 43) / 160f);
            tentEntry = SpriteAt("Lit canvas", CampArt.TentFlap, entry, canvas.transform.position.z - .05f);
            tentLight = Glow(tentEntry.transform, Vector2.down * .09f, 3.5f);
        }
        foreach (Rect bank in Banks)
        for (int i = 0; i < bank.width; i++)
        {
            int kind = i == 0 ? 2 : i == bank.width - 1 ? 3 : i % 2;
            edgeKinds.Add(kind);
            edges.Add(SpriteAt("Terrace", CampArt.Verge(kind, WinterFestival.Winter),
                new Vector2(bank.x + .5f + i, bank.center.y), -2.15f));
        }
        trader = SpriteAt("Cabbage trader", CampArt.Trader(0), Door, -3.72f);
        badge = SpriteAt("Market", CampArt.Sign, new Vector2(.54f, .44f), -.7f, trader.transform);
        badge.transform.localScale = Vector3.one * .82f;
    }

    void Render(CampLayout plan, List<CampPiece> preview, bool valid)
    {
        RenderFlowers(plan);
        activeSeams = 0;
        activeProps = 0;
        tallProps.Clear();
        links.Clear();
        links.AddRange(plan.pieces);
        if (preview != null) links.AddRange(preview);
        foreach (var p in links)
        {
            bool ghost = activeProps >= plan.pieces.Count;
            if (props.Count <= activeProps)
                props.Add(new Prop { art = SpriteAt("Camp item", null, p.pos, -3) });
            Prop prop = props[activeProps++];
            prop.piece = p;
            prop.ghost = ghost;
            prop.valid = valid;
            prop.art.gameObject.SetActive(true);
            if (prop.bird != null) prop.bird.enabled = false;
            bool flower = p.kind == CampKind.Flowers;
            prop.art.transform.localScale = flower ? decorMap.transform.lossyScale : Vector3.one;
            if (!flower && prop.art.sharedMaterial != cabin.sharedMaterial)
                prop.art.sharedMaterial = cabin.sharedMaterial;
            float z = flower ? -2.12f : p.kind == CampKind.Path ? -2.22f : p.kind == CampKind.Chicken ? -3.6f :
                p.kind == CampKind.Gate ? -3.35f : -3 + .009f * p.pos.y;
            prop.art.transform.position = new Vector3(p.pos.x, p.pos.y + CampArt.Rise(p.kind), z);
            prop.art.flipX = false;
            prop.art.sprite = p.kind == CampKind.Path ? CampArt.Path(CampLayout.Sides(p, links), p.pos) :
                CampArt.Item(p.kind, p.turn, Lit(p));
            if (CampLayout.Solid(p.kind) && !ghost && editor == null)
            {
                if (prop.solid == null) prop.solid = prop.art.gameObject.AddComponent<BoxCollider2D>();
                prop.solid.enabled = true;
                prop.solid.size = CampLayout.Size(p.kind, p.turn);
                prop.solid.offset = Vector2.down * CampArt.Rise(p.kind);
                if (p.kind == CampKind.Apple || p.kind == CampKind.Lamp || (int)p.kind >= (int)CampKind.Barrel)
                {
                    // Avoid the visible sprite as well as its much smaller physical base.
                    var cover = prop.art.bounds;
                    cover.Expand(trader.sprite.bounds.size);
                    tallProps.Add(new Rect(cover.min, cover.size));
                }
            }
            else if (prop.solid != null) prop.solid.enabled = false;
            if (p.kind == CampKind.Bed && prop.sprouts == null)
            {
                prop.sprouts = new SpriteRenderer[CabbageMarket.Slots];
                for (int j = 0; j < prop.sprouts.Length; j++)
                    prop.sprouts[j] = SpriteAt("Cabbage", null, Vector2.zero, -.06f, prop.art.transform);
            }
            if (CampLayout.LightSource(p.kind) && prop.glow == null)
                prop.glow = Glow(prop.art.transform, new Vector2(0, .14f), 3.25f);
            if (p.kind == CampKind.Chicken && !ghost && editor == null)
            {
                prop.destination = p.pos;
                prop.wait = .8f + (float)garden.NextDouble();
                if (CampArt.ChickenController != null)
                {
                    if (prop.bird == null) prop.bird = prop.art.gameObject.AddComponent<Animator>();
                    prop.bird.runtimeAnimatorController = CampArt.ChickenController;
                    prop.bird.enabled = true;
                    prop.bird.SetTrigger("Idle");
                }
            }
            Shade(prop);
            if (p.kind == CampKind.Path) JoinOldPaths(prop);
        }
        for (int i = activeSeams; i < seams.Count; i++) seams[i].enabled = false;
        for (int i = activeProps; i < props.Count; i++) props[i].art.gameObject.SetActive(false);
        RefreshCrops();
    }

    void JoinOldPaths(Prop prop)
    {
        // The later item owns the link so a green preview never recolours the existing road.
        for (int i = 0; i < activeProps - 1; i++)
        {
            if (links[i].kind != CampKind.Path) continue;
            Vector2 a = links[i].pos, d = prop.piece.pos - a;
            if (!CampLayout.StaggeredJoin(d)) continue;
            if (activeSeams == seams.Count)
                seams.Add(SpriteAt("Trail join", CampArt.Path(5), Vector2.zero, -2.23f));
            var join = seams[activeSeams++];
            Vector2 mid = a + d * .5f;
            join.transform.SetPositionAndRotation(new Vector3(mid.x, mid.y, -2.23f),
                Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg));
            join.transform.localScale = new Vector3(d.magnitude, 1, 1);
            join.color = prop.art.color;
            join.enabled = true;
        }
    }

    void RefreshCrops()
    {
        for (int i = 0; i < activeProps; i++)
        {
            Prop prop = props[i];
            if (prop.sprouts == null) continue;
            CampPiece p = prop.piece;
            for (int j = 0; j < prop.sprouts.Length; j++)
            {
                var sprout = prop.sprouts[j];
                int stage = p.kind == CampKind.Bed ? Market.Stage(p.planted[j]) : 0;
                sprout.enabled = stage > 0;
                if (stage == 0) continue;
                sprout.sprite = CampArt.Crop(stage - 1);
                sprout.transform.localPosition = Quaternion.Euler(0, 0, p.turn * 90f) * Vector3.right *
                    ((j - 1) * .4375f) + new Vector3(0, .055f, -.06f);
                sprout.color = prop.art.color;
            }
        }
    }

    void ReturnToDoor()
    {
        route = null;
        stop = waypoint = 0;
        rest = 3.5f;
        stride = 0;
        returning = evening;
        trader.transform.position = new Vector3(Door.x, Door.y, -3.72f);
        trader.sprite = CampArt.Trader(0);
        trader.flipX = false;
    }

    bool BehindTallProp(Vector2 point)
    {
        foreach (var cover in tallProps) if (cover.Contains(point)) return true;
        return false;
    }

    // Reserve the actual turns around beds and posts, not a straight line
    // across the pasture. These are grazing limits, never player colliders.
    void PlanPatrol()
    {
        System.Array.Clear(patrol, 0, patrol.Length);
        traderLane.Clear();
        Vector2 from = Door;
        Vector2 half = trader.sprite.bounds.extents;
        for (int i = 1; i <= Walk.Length; i++)
        {
            int target = i % Walk.Length;
            if (target != 0 && BehindTallProp(Walk[target])) continue;
            var steps = ground.Route(Layout, from, Walk[target], tallProps);
            patrol[target] = (from, steps);
            if (steps == null) break; // WalkTrader falls back to the door.
            foreach (var to in steps)
            {
                var min = Vector2.Min(from, to) - half;
                var max = Vector2.Max(from, to) + half;
                traderLane.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
                from = to;
            }
        }
    }

    void WalkTrader()
    {
        if (returning != evening)
        {
            returning = evening;
            route = null;
            rest = 0;
            stop = 0;
        }
        Vector2 pos = trader.transform.position;
        if (route == null)
        {
            if (returning && pos == Door || (rest -= Time.deltaTime) > 0f) return;
            stop = returning ? 0 : (stop + 1) % Walk.Length;
            while (stop != 0 && BehindTallProp(Walk[stop])) stop = (stop + 1) % Walk.Length;
            // Dusk and closing the editor can interrupt a leg midway.
            var leg = patrol[stop];
            route = leg.steps != null && pos == leg.from ? leg.steps : ground.Route(Layout, pos, Walk[stop], tallProps);
#if UNITY_EDITOR
            if (BlockRouteForTests) route = null;
#endif
            if (route == null) { ReturnToDoor(); return; }
            waypoint = 0;
        }
        // Stop to talk if approached. Never block or push the player.
        if (!returning && (pos - (Vector2)transform.position).sqrMagnitude < 1.85f && !BehindTallProp(pos))
        {
            trader.sprite = CampArt.Trader(0);
            return;
        }
        Vector2 next = Vector2.MoveTowards(pos, route[waypoint], Time.deltaTime * (returning ? 1.35f : .82f));
        trader.transform.position = new Vector3(next.x, next.y, -3.72f);
        Vector2 step = next - pos;
        stride = Mathf.Repeat(stride + step.magnitude * 8, 4);
        bool lateral = Mathf.Abs(step.x) > Mathf.Abs(step.y);
        trader.sprite = lateral ? CampArt.TraderSide((int)stride) : CampArt.Trader((int)stride);
        trader.flipX = lateral && step.x < 0;
        if (next != route[waypoint] || ++waypoint < route.Count) return;
        trader.sprite = CampArt.Trader(0);
        route = null;
        rest = 3.8f;
    }

    // The posts of lanterns and trees have small physical bases. Give roaming
    // livestock extra headroom so they do not graze over the actual artwork.
    public bool ClearGrazingRoute(Vector2 from, Vector2 to, SpriteRenderer sprite)
    {
        if (!AtHome || ground == null || !Hill.Contains(from) || !Hill.Contains(to)) return true;
        Vector2 step = to - from;
        float t = Mathf.Clamp01(Vector2.Dot(Door - from, step) / Mathf.Max(.0001f, step.sqrMagnitude));
        if ((from + step * t - Door).sqrMagnitude < .81f) return false;
        var extent = sprite.bounds.extents;
        float radius = Mathf.Max(.25f, Mathf.Max(extent.x, extent.y)) + .08f;
        return ground.CanRoam(Layout, from, to, radius, traderLane) &&
            ground.CanRoam(Layout, from - Vector2.up * .49f, to - Vector2.up * .49f, radius);
    }

    // If a player saves a prop under an animal, nudge it clear once so its
    // next circle cast can start. Its old waypoint is invalidated in Animals.
    void ClearPasture()
    {
        PlanPatrol();
        PastureRevision++;
        foreach (var animal in FindObjectsOfType<Animals>())
        {
            Vector2 start = animal.transform.position;
            if (!Hill.Contains(start) || !animal.TryGetComponent(out SpriteRenderer sprite)) continue;
            if (ClearGrazingRoute(start, start, sprite)) continue;
            for (int i = 0; i < 128; i++)
            {
                float angle = Mathf.PI * (i % 16) / 8;
                Vector2 to = start + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (.45f * (1 + i / 16));
                if (!Hill.Contains(to) || !ClearGrazingRoute(to, to, sprite) ||
                    (to - (Vector2)transform.position).sqrMagnitude < .72f) continue;
                animal.transform.position = new Vector3(to.x, to.y, animal.transform.position.z);
                if (animal.TryGetComponent(out Rigidbody2D body)) body.position = to;
                break;
            }
        }
    }

    void WalkBirds()
    {
        for (int i = 0; i < activeProps; i++)
        {
            Prop prop = props[i];
            if (prop.piece.kind != CampKind.Chicken || (prop.wait -= Time.deltaTime) > 0) continue;
            Vector2 pos = prop.art.transform.position;
            if (pos == prop.destination)
            {
                prop.wait = .7f;
                for (int attempt = 0; attempt < 7; attempt++)
                {
                    float angle = (float)garden.NextDouble() * 2 * Mathf.PI;
                    float distance = .24f + (float)garden.NextDouble() * 1.13f;
                    Vector2 next = prop.piece.pos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                    if ((pos - next).sqrMagnitude < .04f || !ground.CanRoam(Layout, pos, next)) continue;
                    prop.destination = next;
                    prop.art.flipX = next.x > pos.x;
                    prop.wait = 0;
                    if (prop.bird != null) prop.bird.SetTrigger("Walk");
                    break;
                }
            }
            else
            {
                pos = Vector2.MoveTowards(pos, prop.destination, .51f * Time.deltaTime);
                prop.art.transform.position = new Vector3(pos.x, pos.y, -3.6f);
                if (pos != prop.destination) continue;
                prop.wait = 1.1f + (float)garden.NextDouble() * 2;
                if (prop.bird != null) prop.bird.SetTrigger(garden.Next(2) == 0 ? "Idle" : "Eat");
            }
        }
    }
}
#endif
