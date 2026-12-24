#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections.Generic;
using UnityEngine;

// Persisted ordinals also index the inventory. Append new kinds at the end.
public enum CampKind { Bed, Path, Fence, Gate, Bench, Lamp, Apple, Chicken, Flowers, Barrel, Woodpile, Planter, Signpost, Pine, Firepit, Banner }

[Serializable]
public sealed class CampPiece
{
    public int id, turn, light;
    public CampKind kind;
    public Vector2 pos;
    public long[] planted = new long[3];

    public bool HasCrop => kind == CampKind.Bed && planted != null && Array.Exists(planted, stamp => stamp != 0);

    public CampPiece Copy()
    {
        var copy = (CampPiece)MemberwiseClone();
        copy.planted = planted == null ? new long[3] : (long[])planted.Clone();
        return copy;
    }
}

[Serializable]
public sealed class CampLayout
{
    public List<CampPiece> pieces = new List<CampPiece>();
    // Owned includes deployed items. Removing one frees stock, never refunds coins.
    public int[] owned = { 1, 8, 4, 1, 1, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0 };
    // Keep unmodified flowers on the native tilemap. A negative ID identifies a lifted cell.
    public List<int> picked = new List<int>();
    public bool importedRails;

    public const int BedLimit = 10;
    public const int Kinds = (int)CampKind.Banner + 1;
    internal static readonly string[] FlowerNames = { "sheet_40", "sheet_7", "sheet_15", "sheet_23", "sheet_31", "sheet_39",
        "sheet_47", "sheet_55", "sheet_63", "sheet_71", "sheet_41" };
    static readonly int[] limits = { BedLimit, 144, 160, 12, 8, 12, 12, 6, 512, 16, 12, 20, 12, 16, 6, 12 };
    static readonly int[] prices = { 300, 8, 15, 25, 60, 150, 70, 35, 0, 65, 80, 55, 75, 120, 200, 125 };
    static readonly Vector2[] sizes = {
        new Vector2(1.5f, .94f), Vector2.one, new Vector2(1, .18f), new Vector2(1, .18f),
        new Vector2(1.06f, .5f), new Vector2(.42f, .42f), new Vector2(.82f, .68f), new Vector2(.65f, .65f),
        new Vector2(.32f, .32f), new Vector2(.56f, .56f), new Vector2(.74f, .74f),
        new Vector2(.48f, .48f), new Vector2(.34f, .34f), new Vector2(.62f, .62f),
        new Vector2(.78f, .78f), new Vector2(.38f, .38f)
    };
    internal static readonly Vector2[] Directions = { Vector2.right, Vector2.up, Vector2.left, Vector2.down };

    public static int Limit(CampKind kind) => limits[(int)kind];
    public static int Price(CampKind kind) => prices[(int)kind];
    public static bool LightSource(CampKind kind) => kind == CampKind.Lamp || kind == CampKind.Firepit;
    public static bool Solid(CampKind kind) => kind != CampKind.Gate && kind != CampKind.Path &&
        kind != CampKind.Chicken && kind != CampKind.Flowers;
    internal static bool Rail(CampKind kind) => kind == CampKind.Fence || kind == CampKind.Gate;
    internal static Vector2 End(int turn) => Directions[turn & 1] * .5f;
    public static Vector2 Size(CampKind kind, int turn)
    {
        var size = sizes[(int)kind];
        return (turn & 1) == 0 ? size : new Vector2(size.y, size.x);
    }

    public static int Sides(CampPiece piece, List<CampPiece> pieces)
    {
        int mask = 0, diagonals = 0;
        foreach (var other in pieces)
        {
            if (other.kind != CampKind.Path || other == piece) continue;
            var delta = other.pos - piece.pos;
            int x = Mathf.RoundToInt(delta.x), y = Mathf.RoundToInt(delta.y);
            if (Mathf.Abs(x) > 1 || Mathf.Abs(y) > 1 ||
                Mathf.Abs(delta.x - x) > .02f || Mathf.Abs(delta.y - y) > .02f) continue;
            if (x != 0 && y != 0) diagonals |= (x > 0 ? 1 : 2) << (y > 0 ? 0 : 2);
            else mask |= x > 0 ? 1 : y > 0 ? 2 : x < 0 ? 4 : 8;
        }
        // Only fill the inner corner of a complete 2x2 block. An elbow keeps its rounded edge.
        return mask | ((diagonals & InnerCorners(mask)) << 4);
    }

    internal static int InnerCorners(int sides)
    {
        int eastWest = (sides & 1) | ((sides & 4) >> 1);
        return ((sides & 2) != 0 ? eastWest : 0) | ((sides & 8) != 0 ? eastWest << 2 : 0);
    }

    // Old saves may have different grid origins on either side of a join.
    // Bridge only adjacent ends. A one-cell eraser gap and diagonals must stay open.
    internal static bool StaggeredJoin(Vector2 delta)
    {
        float a = Mathf.Abs(delta.x), b = Mathf.Abs(delta.y);
        float along = Mathf.Max(a, b), across = Mathf.Min(a, b);
        return along <= 1.55f && across <= .55f && (Mathf.Abs(along - 1) > .02f || across > .02f);
    }

    public int Count(CampKind kind)
    {
        int count = 0;
        foreach (var piece in pieces) if (piece.kind == kind) count++;
        return count;
    }

    public int Free(CampKind kind) => owned[(int)kind] - Count(kind);
    public CampLayout Copy() => new CampLayout {
        picked = new List<int>(picked), importedRails = importedRails,
        owned = (int[])owned.Clone(), pieces = pieces.ConvertAll(piece => piece.Copy())
    };

    // Unchanged pieces are immutable for the lifetime of a draft. Copy only the
    // collection on drag, and the one modified piece (including its crop array).
    internal CampLayout Fork() => new CampLayout {
        picked = new List<int>(picked), importedRails = importedRails,
        owned = (int[])owned.Clone(), pieces = new List<CampPiece>(pieces)
    };

    internal CampPiece Find(int id)
    {
        foreach (var piece in pieces) if (piece.id == id) return piece;
        return null;
    }

    internal static bool Overlap(CampPiece a, CampPiece b)
    {
        if (a.kind != b.kind && (a.kind == CampKind.Flowers || b.kind == CampKind.Flowers)) return false;
        // Trails are floor paint. A fence, lamp or wandering chicken keeps its
        // own collision and draw order regardless of the ground underneath.
        if (a.kind == CampKind.Path || b.kind == CampKind.Path)
        {
            var top = a.kind == CampKind.Path ? b.kind : a.kind;
            if (Rail(top) || top == CampKind.Lamp || top == CampKind.Chicken) return false;
            if (top == CampKind.Path) return (a.pos - b.pos).sqrMagnitude < .49f;
        }
        var half = (Size(a.kind, a.turn) + Size(b.kind, b.turn)) * .5f;
        var delta = a.pos - b.pos;
        // A two-pixel transparent gutter should not block a path beside a bed.
        if (a.kind != b.kind && !Rail(a.kind) && !Rail(b.kind) &&
            (a.kind == CampKind.Path || b.kind == CampKind.Path)) half -= Vector2.one * (2f / 24);
        if (Mathf.Abs(delta.x) >= half.x - .001f || Mathf.Abs(delta.y) >= half.y - .001f) return false;
        // Corner posts meet at a shared endpoint. Parallel pieces and crossings still collide.
        if (Rail(a.kind) && Rail(b.kind) && ((a.turn ^ b.turn) & 1) != 0)
            return Mathf.Abs(Mathf.Abs(delta.x) - .5f) > .001f || Mathf.Abs(Mathf.Abs(delta.y) - .5f) > .001f;
        return true;
    }
}

// One clearance grid for the editor and the cabbage trader. Static terrain is sampled
// once. The grid is only for traversal, placement itself uses exact world coordinates.
public sealed class CampGround
{
    public readonly Dictionary<int, CampPiece> flowers = new Dictionary<int, CampPiece>();
    public readonly Rect bounds;
    readonly Func<Vector2, Vector2, string> terrain;
    readonly Func<Vector2, bool> walkable;
    readonly IList<Vector2> required;
    readonly float clearance;
    // A one-metre gate between two perpendicular rails leaves .22 m for the
    // centre of a body with .30 m clearance. At least one cell must fit.
    const float Step = .2f;
    readonly Vector2 first;
    readonly int width, height;
    readonly bool[] walls, blocked;
    readonly int[] queue, parent;
    int tail;

    public CampGround(Rect bounds, Func<Vector2, Vector2, string> terrain, IList<Vector2> required,
        Func<Vector2, bool> walkable, float clearance = .30f)
    {
        this.bounds = bounds;
        this.terrain = terrain;
        this.required = required;
        this.walkable = walkable;
        this.clearance = clearance;
        width = Mathf.Max(1, Mathf.FloorToInt(bounds.width / Step));
        height = Mathf.Max(1, Mathf.FloorToInt(bounds.height / Step));
        first = bounds.center - new Vector2(width - 1, height - 1) * (Step * .5f);
        walls = new bool[width * height];
        blocked = new bool[walls.Length];
        queue = new int[walls.Length];
        parent = new int[walls.Length];
        if (walkable != null)
            for (int i = 0; i < walls.Length; i++) walls[i] = !walkable(World(i));
    }

    public string Validate(CampLayout plan, CampLayout before = null, Func<string, string, string> text = null)
    {
        string L(string ru, string en) => text?.Invoke(ru, en) ?? ru;
        var counts = new int[CampLayout.Kinds];
        var picked = new HashSet<int>();
        foreach (var id in plan.picked)
            if (!flowers.ContainsKey(id) || !picked.Add(id)) return L("Проверьте цветы", "Check flowers");
        if (plan.owned[(int)CampKind.Flowers] != picked.Count || plan.Free(CampKind.Flowers) < 0)
            return L("Сначала уберите цветы с карты", "Pick up flowers on the map first");
        for (int i = 0; i < plan.pieces.Count; i++)
        {
            var p = plan.pieces[i];
            if (p == null || (uint)p.kind >= counts.Length || (uint)p.light > 2 ||
                (uint)p.turn >= (p.kind == CampKind.Flowers ? CampLayout.FlowerNames.Length : 4) ||
                !bounds.Contains(p.pos)) return L("За границей участка", "Outside your land");
            if (++counts[(int)p.kind] > CampLayout.Limit(p.kind))
                return p.kind == CampKind.Bed ? L("Грядок не больше ", "Bed limit is ") + CampLayout.BedLimit :
                    L("Достигнут предел для этого предмета", "Item limit reached");
            if (p.kind == CampKind.Bed && (p.planted == null || p.planted.Length != 3 ||
                p.HasCrop && before != null && before.Find(p.id)?.HasCrop != true))
                return L("Проверьте посевы на грядке", "Check the crops in this bed");
            var size = CampLayout.Size(p.kind, p.turn);
            var lo = p.pos - size * .5f;
            var hi = p.pos + size * .5f;
            if (lo.x < bounds.xMin || lo.y < bounds.yMin || hi.x > bounds.xMax || hi.y > bounds.yMax)
                return L("За границей участка", "Outside your land");
            var error = terrain?.Invoke(p.pos, size);
            if (!string.IsNullOrEmpty(error)) return error;
            if (p.kind == CampKind.Flowers)
                foreach (var pair in flowers)
                    if ((pair.Value.pos - p.pos).sqrMagnitude < .09f && !picked.Contains(pair.Key))
                        return L("Здесь уже растут цветы", "Flowers already grow here");
            for (int j = 0; j < i; j++)
            {
                var other = plan.pieces[j];
                if (p.id == other.id) return L("Повтор предмета", "Duplicate item");
                if (CampLayout.Overlap(p, other)) return L("Здесь уже есть предмет", "This spot is taken");
            }
        }

        if (before != null)
        {
            foreach (var p in before.pieces)
            {
                if (!p.HasCrop) continue;
                var moved = plan.Find(p.id);
                if (moved == null || moved.kind != CampKind.Bed || moved.planted == null
                    || moved.planted.Length != p.planted.Length) return L("Сначала соберите урожай", "Harvest the bed first");
                for (int i = 0; i < p.planted.Length; i++)
                    if (p.planted[i] != moved.planted[i]) return L("Сначала соберите урожай", "Harvest the bed first");
            }
            if (counts[(int)CampKind.Chicken] != 0 && OpenedPen(before, plan))
                return L("Загон откроется. Сначала переселите курицу", "That opens the pen. Move the chicken first");
        }

        if (required == null || required.Count == 0) return null;
        Prepare(plan);
        int start = Cell(plan, required[0], out _);
        if (start < 0) return L("Оставьте место у точки появления", "Keep the spawn clear");
        Flood(start);
        for (int i = 1; i < required.Count; i++)
            if (!Reached(plan, required[i])) return L("Нужен свободный проход к важным точкам", "Keep important routes open");
        foreach (var piece in plan.pieces)
        {
            if (piece.kind == CampKind.Gate)
            {
                var normal = CampLayout.End(piece.turn + 1);
                if (!Reached(plan, piece.pos) || !Reached(plan, piece.pos + normal) || !Reached(plan, piece.pos - normal))
                    return L("Оставьте проход с обеих сторон калитки", "Keep both sides of the gate clear");
            }
            if (piece.kind == CampKind.Bed && !CanTend(plan, piece))
                return L("К грядке нужен подход", "Leave room to reach the bed");
            if (piece.kind == CampKind.Chicken && walkable != null && !walkable(piece.pos))
                return L("Курице нужна свободная земля", "The chicken needs open ground");
        }
        return null;
    }

    public List<Vector2> Route(CampLayout plan, Vector2 from, Vector2 to, List<Rect> avoid = null)
    {
        Prepare(plan);
        if (avoid != null && avoid.Count > 0)
        {
            // A canopy can overhang the only open gate. Keep that route usable.
            foreach (var zone in avoid) Block(zone.min, zone.max);
            var preferred = TraceRoute(plan, from, to);
            if (preferred != null) return preferred;
            Prepare(plan);
        }
        return TraceRoute(plan, from, to);
    }

    List<Vector2> TraceRoute(CampLayout plan, Vector2 from, Vector2 to)
    {
        int start = Cell(plan, from, out var entry), goal = Cell(plan, to, out var exit);
        if (start < 0 || goal < 0 || walkable != null && !walkable(to)) return null;
        if (from == to) return new List<Vector2> { to };
        Flood(start, goal);
        if (parent[goal] == 0) return null;

        // Retain turns, plus both endpoint cells. A shortcut through a solid corner
        // would disagree with the path that the editor validated.
        var route = new List<Vector2> { to };
        if (exit != to) route.Add(exit);
        int direction = 0;
        for (int i = goal; ; i = parent[i] - 1)
        {
            int next = parent[i] - 1;
            if ((i == start || i - next != direction) && World(i) != route[route.Count - 1]) route.Add(World(i));
            if (i == start) break;
            direction = i - next;
        }
        if (entry != from) route.Add(entry);
        if (route.Count > 1 && route[route.Count - 1] == from) route.RemoveAt(route.Count - 1);
        route.Reverse();
        return route;
    }

    public bool CanRoam(CampLayout plan, Vector2 from, Vector2 to, float radius = .14f, List<Rect> avoid = null)
    {
        // Gates let people through, but stay closed for the birds.
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / .12f));
        for (int i = 0; i <= steps; i++)
        {
            var p = Vector2.Lerp(from, to, i / (float)steps);
            if (!bounds.Contains(p) || walkable != null && !walkable(p)) return false;
            if (avoid != null)
            {
                var body = Rect.MinMaxRect(p.x - radius, p.y - radius, p.x + radius, p.y + radius);
                foreach (var region in avoid) if (body.Overlaps(region)) return false;
            }
            foreach (var piece in plan.pieces)
                if ((CampLayout.Solid(piece.kind) || piece.kind == CampKind.Gate) && Inside(piece, p, radius)) return false;
        }
        return true;
    }

    static bool Inside(CampPiece piece, Vector2 pos, float margin)
    {
        var d = pos - piece.pos;
        var half = CampLayout.Size(piece.kind, piece.turn) * .5f;
        return Mathf.Abs(d.x) < half.x + margin && Mathf.Abs(d.y) < half.y + margin;
    }

    Vector2 World(int index) => first + new Vector2(index % width, index / width) * Step;

    int Cell(CampLayout plan, Vector2 point, out Vector2 via)
    {
        via = point;
        if (!bounds.Contains(point) || !Clear(point)) return -1;
        int cell = Nearest(point);
        if (cell < 0) return -1;
        var center = World(cell);
        if (center.x == point.x || center.y == point.y) return cell;
        // Both endpoints can be clear while their short diagonal clips a corner.
        // In that case enter the grid cell via its unobstructed axis.
        var horizontal = new Vector2(center.x, point.y);
        var vertical = new Vector2(point.x, center.y);
        bool x = Clear(horizontal) && (walkable == null || walkable(horizontal));
        bool y = Clear(vertical) && (walkable == null || walkable(vertical));
        if (!x && !y) return -1;
        if (x != y) via = x ? horizontal : vertical;
        return cell;

        bool Clear(Vector2 pos)
        {
            foreach (var piece in plan.pieces)
                if (CampLayout.Solid(piece.kind) && Inside(piece, pos, clearance)) return false;
            return true;
        }
    }

    int Nearest(Vector2 point)
    {
        var f = (point - first) / Step;
        int x = Mathf.Clamp(Mathf.RoundToInt(f.x), 0, width - 1);
        int y = Mathf.Clamp(Mathf.RoundToInt(f.y), 0, height - 1);
        if (Mathf.Abs(f.x - x) > .5001f || Mathf.Abs(f.y - y) > .5001f) return -1;
        int i = y * width + x;
        if (!blocked[i]) return i;
        // Exactly between cells the rounded side may be occupied. Never search
        // farther than half a step along either axis, even at a narrow fence.
        for (int row = Mathf.Max(0, y - 1); row <= Mathf.Min(height - 1, y + 1); row++)
        for (int col = Mathf.Max(0, x - 1); col <= Mathf.Min(width - 1, x + 1); col++)
            if (Mathf.Abs(f.x - col) <= .5001f && Mathf.Abs(f.y - row) <= .5001f && !blocked[row * width + col])
                return row * width + col;
        return -1;
    }

    bool Reached(CampLayout plan, Vector2 point)
    {
        int i = Cell(plan, point, out _);
        return i >= 0 && parent[i] != 0;
    }

    public const float BedReach = 1.65f;

    bool CanTend(CampLayout plan, CampPiece bed)
    {
        var center = (bed.pos - first) / Step;
        int range = Mathf.CeilToInt(BedReach / Step);
        int x0 = Mathf.Max(0, Mathf.RoundToInt(center.x) - range), x1 = Mathf.Min(width - 1, Mathf.RoundToInt(center.x) + range);
        int y0 = Mathf.Max(0, Mathf.RoundToInt(center.y) - range), y1 = Mathf.Min(height - 1, Mathf.RoundToInt(center.y) + range);
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            int index = y * width + x;
            if (parent[index] == 0) continue;
            var stand = World(index);
            if ((stand - bed.pos).sqrMagnitude <= BedReach * BedReach && ClearView(stand)) return true;
        }
        return false;

        bool ClearView(Vector2 stand)
        {
            for (int i = 1; i < 16; i++)
            {
                var p = Vector2.Lerp(stand, bed.pos, i / 16f);
                if (Inside(bed, p, 0)) break;
                if (walkable != null && !walkable(p)) return false;
                foreach (var other in plan.pieces)
                    if (other != bed && CampLayout.Solid(other.kind) && Inside(other, p, .04f)) return false;
            }
            return true;
        }
    }

    void Prepare(CampLayout plan, bool pen = false)
    {
        if (pen) Array.Clear(blocked, 0, blocked.Length);
        else Array.Copy(walls, blocked, walls.Length);
        Array.Clear(parent, 0, parent.Length);
        tail = 0;
        foreach (var piece in plan.pieces)
        {
            if (pen ? !CampLayout.Rail(piece.kind) : !CampLayout.Solid(piece.kind)) continue;
            var half = CampLayout.Size(piece.kind, piece.turn) * .5f + Vector2.one * (pen ? .14f : clearance);
            Block(piece.pos - half, piece.pos + half);
        }
    }

    void Block(Vector2 min, Vector2 max)
    {
        var lo = (min - first) / Step;
        var hi = (max - first) / Step;
        int x0 = Mathf.Max(0, Mathf.CeilToInt(lo.x)), x1 = Mathf.Min(width - 1, Mathf.FloorToInt(hi.x));
        int y0 = Mathf.Max(0, Mathf.CeilToInt(lo.y)), y1 = Mathf.Min(height - 1, Mathf.FloorToInt(hi.y));
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++) blocked[y * width + x] = true;
    }

    void Enqueue(int cell, int source)
    {
        if (blocked[cell] || parent[cell] != 0) return;
        parent[cell] = source + 1;
        queue[tail++] = cell;
    }

    void Flood(int start, int goal = -1)
    {
        if (start >= 0) Enqueue(start, start);
        for (int head = 0; head < tail; head++)
        {
            int cell = queue[head];
            if (cell == goal) break;
            int col = cell % width;
            if (col > 0) Enqueue(cell - 1, cell);
            if (col + 1 < width) Enqueue(cell + 1, cell);
            if (cell >= width) Enqueue(cell - width, cell);
            if (cell + width < blocked.Length) Enqueue(cell + width, cell);
        }
    }

    void VisitOutside(CampLayout plan)
    {
        Prepare(plan, true);
        for (int x = 0; x < width; x++)
        {
            Enqueue(x, x);
            int last = blocked.Length - width + x;
            Enqueue(last, last);
        }
        for (int y = 0; y < height; y++)
        {
            int left = width * y;
            Enqueue(left, left);
            Enqueue(left + width - 1, left + width - 1);
        }
        Flood(-1);
    }

    bool OpenedPen(CampLayout before, CampLayout after)
    {
        foreach (var old in before.pieces)
        {
            if (!CampLayout.Rail(old.kind)) continue;
            var kept = after.Find(old.id);
            if (kept != null && CampLayout.Rail(kept.kind) && kept.pos == old.pos && (kept.turn & 1) == (old.turn & 1)) continue;
            VisitOutside(before);
            var penned = new List<Vector2>();
            foreach (var chicken in before.pieces)
            {
                if (chicken.kind != CampKind.Chicken) continue;
                var now = after.Find(chicken.id);
                if (now == null || now.pos != chicken.pos) continue;
                int cell = Nearest(chicken.pos);
                if (cell >= 0 && parent[cell] == 0) penned.Add(chicken.pos);
            }
            if (penned.Count == 0) return false;
            VisitOutside(after);
            foreach (var pos in penned)
            {
                int cell = Nearest(pos);
                if (cell < 0 || parent[cell] != 0) return true;
            }
            break;
        }
        return false;
    }
}

// A preview is a proposal. Applying it only changes this editor session. Each
// proposal is priced against the saved stock so erasing a new purchase cancels it.
public sealed class CampDraft
{
    readonly CampLayout saved;
    readonly CampGround ground;
    readonly int coins;
    readonly Func<string, string, string> text;
    readonly List<CampLayout> history = new List<CampLayout>();
    int cursor, lastId;
    CampLayout proposal;
    public CampLayout Plan => history[cursor];
    public CampLayout Underneath { get; private set; }
    public readonly List<CampPiece> preview = new List<CampPiece>();
    public string Error { get; private set; }
    public int Cost { get; private set; }
    public int NextCost { get; private set; }
    public bool Replacing { get; private set; }
    public bool CanUndo => cursor > 0;
    public bool CanRedo => cursor + 1 < history.Count;

    public CampDraft(CampLayout current, CampGround ground, int coins, Func<string, string, string> text = null)
    {
        saved = current;
        this.ground = ground;
        this.coins = coins;
        this.text = text ?? ((ru, en) => ru);
        foreach (var item in current.pieces) lastId = Mathf.Max(lastId, item.id);
        history.Add(current.Copy());
        Discard();
    }

    int Quote(CampLayout plan)
    {
        int total = 0;
        for (int i = 0; i < saved.owned.Length; i++)
        {
            var kind = (CampKind)i;
            if (kind == CampKind.Flowers)
            {
                plan.owned[i] = plan.picked.Count;
                continue;
            }
            int buy = Mathf.Max(0, plan.Count(kind) - saved.owned[i]);
            plan.owned[i] = saved.owned[i] + buy;
            total += buy * CampLayout.Price(kind);
        }
        return total;
    }

    public void Discard()
    {
        proposal = null;
        preview.Clear();
        Underneath = Plan;
        Error = null;
        Replacing = false;
        NextCost = Cost;
    }

    public void Undo()
    {
        if (CanUndo) cursor--;
        Cost = Quote(Plan);
        Discard();
    }

    public void Redo()
    {
        if (CanRedo) cursor++;
        Cost = Quote(Plan);
        Discard();
    }

    bool Check(CampLayout next)
    {
        proposal = next;
        NextCost = Quote(next);
        Error = ground.Validate(next, Plan, text);
        if (Error == null && NextCost > coins) Error = text("Не хватает монет", "Not enough coins");
        return Error == null;
    }

    public bool Apply()
    {
        if (proposal == null || Error != null) return false;
        if (preview.Count == 1 && !Replacing)
        {
            var item = preview[0];
            var prior = Plan.Find(item.id);
            if (prior != null && item.pos == prior.pos && item.turn == prior.turn && item.light == prior.light)
            {
                Discard();
                return true;
            }
        }
        foreach (var item in preview) lastId = Mathf.Max(lastId, item.id);
        if (CanRedo) history.RemoveRange(cursor + 1, history.Count - cursor - 1);
        history.Add(proposal);
        if (history.Count > 41) history.RemoveAt(0);
        cursor = history.Count - 1;
        Cost = NextCost;
        Discard();
        return true;
    }

    public bool Remove(int id) => PreviewRemoval(new[] { id }) && Apply();

    public bool PreviewRemoval(ICollection<int> ids)
    {
        Discard();
        if (ids.Count == 0) return false;
        var next = Plan.Fork();
        foreach (int id in ids)
        {
            if (id < 0 && ground.flowers.ContainsKey(id) && !next.picked.Contains(id)) next.picked.Add(id);
            else if (!next.pieces.Remove(next.Find(id)))
            {
                Error = text("Предмет не найден", "Item not found");
                return false;
            }
        }
        if (!Check(next)) return false;
        Underneath = next;
        return true;
    }

    public bool Preview(CampKind kind, Vector2 from, Vector2 to, int turn = 0, int light = 0, CampPiece moving = null,
        List<Vector2> stroke = null)
    {
        Discard();
        Underneath = Plan.Fork();
        if (moving != null)
        {
            if (moving.id < 0 && !Plan.picked.Contains(moving.id) && ground.flowers.TryGetValue(moving.id, out var native))
            {
                moving = native;
                Underneath.picked.Add(native.id);
            }
            else moving = Plan.Find(moving.id);
            if (moving == null || moving.kind != kind)
            {
                Error = text("Предмет не найден", "Item not found");
                return false;
            }
            Underneath.pieces.Remove(moving);
        }
        bool path = kind == CampKind.Path;
        bool rail = CampLayout.Rail(kind);
        bool line = moving == null && (path || kind == CampKind.Fence) && (to - from).sqrMagnitude >= .25f;
        bool painted = path && moving == null && stroke != null && stroke.Count > 1;
        if (painted) Paint(stroke);
        else if (line) Trace(kind, from, to);
        else
        {
            var piece = moving?.Copy() ?? new CampPiece { kind = kind };
            piece.turn = kind == CampKind.Flowers ? turn : turn & 3;
            piece.light = light;
            piece.pos = to;
            if (rail && moving == null)
            {
                foreach (var old in Underneath.pieces)
                {
                    if (!CampLayout.Rail(old.kind) || old.kind == kind || (old.pos - to).sqrMagnitude > .16f) continue;
                    piece.pos = old.pos;
                    piece.turn = old.turn;
                    piece.id = old.id;
                    Replacing = true;
                    break;
                }
                if (Replacing) Underneath.pieces.Remove(Underneath.Find(piece.id));
            }
            if (!Replacing && (moving == null || moving.pos != to))
            {
                if (path)
                {
                    piece.pos = SnapPath(to, out bool matched);
                    if (!matched && stroke != null) piece.pos = PathGrid(to);
                }
                else if (rail) piece.pos = SnapRail(to, piece.turn, kind == CampKind.Gate);
            }
            preview.Add(piece);
        }
        var next = Underneath.Fork();
        int id = lastId;
        foreach (var piece in preview)
        {
            if (piece.id < 0 || piece.id == 0 && moving == null && !Replacing) piece.id = ++id;
            next.pieces.Add(piece);
        }
        if (preview.Count == 0)
        {
            Error = text("Участок уже проложен", "Section already placed");
            return false;
        }
        if (Check(next)) return true;
        // A diagonal stroke has two equally short elbows. Try the other
        // bend when a building or a fence occupies the preferred one.
        if (painted || !path || !line || NextCost > coins || Mathf.Abs(to.x - from.x) < .5f ||
            Mathf.Abs(to.y - from.y) < .5f) return false;
        var first = preview.ToArray();
        preview.Clear();
        Trace(kind, from, to, true);
        var alternate = Underneath.Fork();
        id = lastId;
        foreach (var piece in preview)
        {
            piece.id = ++id;
            alternate.pieces.Add(piece);
        }
        if (preview.Count > 0 && Check(alternate)) return true;
        preview.Clear();
        preview.AddRange(first);
        return Check(next);
    }

    // A disconnected finger stroke starts on the same lattice as the camp entrance.
    static Vector2 PathGrid(Vector2 pos) => new Vector2(Mathf.Floor(pos.x) + .5f, Mathf.Round(pos.y));

    // Retain every bend. Between sparse input events walk the crossed grid
    // boundaries in order so the 4-way sprites always share an edge.
    readonly HashSet<Vector2Int> paintedCells = new HashSet<Vector2Int>();
    void Paint(List<Vector2> samples)
    {
        paintedCells.Clear();
        var origin = SnapPath(samples[0], out bool anchored);
        if (!anchored)
        {
            origin = PathGrid(samples[0]);
            // An unconnected road still needs to align when crossing an old one.
            float best = 1.1f * 1.1f;
            foreach (var old in Underneath.pieces)
            {
                if (old.kind != CampKind.Path && old.kind != CampKind.Gate) continue;
                for (int i = 1; i < samples.Count; i++)
                {
                    Vector2 a = samples[i - 1], d = samples[i] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(old.pos - a, d) / Mathf.Max(.00001f, d.sqrMagnitude));
                    float gap = (old.pos - a - d * t).sqrMagnitude;
                    if (gap >= best) continue;
                    best = gap;
                    origin = old.pos + (Vector2)Vector2Int.RoundToInt(samples[0] - old.pos);
                }
            }
        }
        var cell = Vector2Int.zero;
        int limit = CampLayout.Limit(CampKind.Path);
        Place();
        for (int i = 1; i < samples.Count && preview.Count <= limit; i++)
        {
            var end = Vector2Int.RoundToInt(samples[i] - origin);
            var delta = end - cell;
            int dx = Mathf.Abs(delta.x), dy = Mathf.Abs(delta.y), ix = 0, iy = 0;
            while (cell != end && preview.Count <= limit)
            {
                if ((2 * ix + 1) * dy <= (2 * iy + 1) * dx)
                { cell.x += System.Math.Sign(delta.x); ix++; }
                else { cell.y += System.Math.Sign(delta.y); iy++; }
                Place();
            }
        }

        void Place()
        {
            if (!paintedCells.Add(cell)) return;
            Vector2 point = origin + (Vector2)cell;
            foreach (var old in Underneath.pieces)
                if (old.kind == CampKind.Path && (old.pos - point).sqrMagnitude < .49f) return;
            preview.Add(new CampPiece { kind = CampKind.Path, pos = point });
        }
    }

    // Path tiles meet at centres one metre apart. Rails instead meet at the two
    // posts, so an L turn offsets the next segment by half a metre on both axes.
    void Trace(CampKind kind, Vector2 from, Vector2 to, bool alternate = false)
    {
        bool path = kind == CampKind.Path;
        bool anchored;
        var point = path ? SnapPath(from, out anchored) : SnapPost(from, out anchored);
        // Drawing towards an existing road or post should connect just as well as
        // drawing away from it. Only shift a start that has no connection yet.
        if (!anchored)
        {
            var end = path ? SnapPath(to, out anchored) : SnapPost(to, out anchored);
            if (anchored)
            {
                var d = end - from;
                point = end - new Vector2(Mathf.Round(d.x), Mathf.Round(d.y));
                to = end;
            }
            else if (!path) point = AlignPostToRoad(point);
            else
            {
                // A stroke crossing a road midway must meet the existing
                // tile centres, even when both fingers land away from it.
                Vector2 bend = Mathf.Abs(to.y - from.y) > Mathf.Abs(to.x - from.x)
                    ? new Vector2(from.x, to.y) : new Vector2(to.x, from.y);
                float closest = 1.1f * 1.1f;
                foreach (var old in Underneath.pieces)
                {
                    if (old.kind != CampKind.Path && old.kind != CampKind.Gate) continue;
                    float gap = Mathf.Min(DistanceToLeg(old.pos, from, bend), DistanceToLeg(old.pos, bend, to));
                    if (gap >= closest) continue;
                    closest = gap;
                    Vector2 offset = from - old.pos;
                    point = old.pos + new Vector2(Mathf.Round(offset.x), Mathf.Round(offset.y));
                }
            }
        }
        var span = to - point;
        bool vertical = (Mathf.Abs(span.y) > Mathf.Abs(span.x)) != alternate;
        int budget = CampLayout.Limit(kind) + 1;
        if (path) Append(point, vertical ? 1 : 0);
        for (int axis = 0; axis < 2; axis++, vertical = !vertical)
        {
            float distance = vertical ? span.y : span.x;
            var dir = (vertical ? Vector2.up : Vector2.right) * Mathf.Sign(distance);
            int steps = Mathf.RoundToInt(Mathf.Abs(distance));
            if (!path && axis == 0) steps = Mathf.Max(1, steps);
            for (int i = 0; i < steps && budget > 0; i++, budget--)
            {
                point += dir;
                Append(path ? point : point - dir * .5f, vertical ? 1 : 0);
            }
        }

        void Append(Vector2 pos, int turn)
        {
            foreach (var old in Underneath.pieces)
                if ((old.kind == kind || kind == CampKind.Fence && old.kind == CampKind.Gate)
                    && (path || (old.turn & 1) == turn) && (old.pos - pos).sqrMagnitude < (path ? .49f : .0001f)) return;
            preview.Add(new CampPiece { kind = kind, pos = pos, turn = turn });
        }
    }

    static float DistanceToLeg(Vector2 p, Vector2 a, Vector2 b)
    {
        var min = Vector2.Min(a, b);
        var max = Vector2.Max(a, b);
        return (p - Vector2.Max(min, Vector2.Min(max, p))).sqrMagnitude;
    }

    // A new fence stroke can start a few screen pixels off the nearby
    // trail's spacing. Align only a loose endpoint, never an existing pen.
    Vector2 AlignPostToRoad(Vector2 point)
    {
        var best = point;
        float radius = .24f * .24f;
        foreach (var p in Underneath.pieces)
        {
            if (p.kind != CampKind.Path || (point - p.pos).sqrMagnitude > 36) continue;
            for (int axis = 0; axis < 2; axis++)
            {
                // A gate centred over a road has a post half a metre to either side.
                Vector2 origin = p.pos + CampLayout.End(axis);
                Vector2 d = point - origin;
                Consider(point, origin + new Vector2(Mathf.Round(d.x), Mathf.Round(d.y)), ref best, ref radius);
            }
        }
        return best;
    }

    Vector2 SnapPath(Vector2 pos, out bool matched)
    {
        var best = pos;
        const float reach = .58f;
        float radius = reach * reach;
        foreach (var p in Underneath.pieces)
        {
            if (p.kind != CampKind.Path && p.kind != CampKind.Gate) continue;
            Consider(pos, p.pos, ref best, ref radius);
            if (p.kind == CampKind.Path)
                foreach (var dir in CampLayout.Directions) Consider(pos, p.pos + dir, ref best, ref radius);
        }
        matched = radius < reach * reach;
        return best;
    }

    Vector2 SnapPost(Vector2 pos, out bool matched)
    {
        var best = pos;
        float radius = .38f * .38f;
        foreach (var p in Underneath.pieces)
        {
            if (!CampLayout.Rail(p.kind)) continue;
            var end = CampLayout.End(p.turn);
            Consider(pos, p.pos + end, ref best, ref radius);
            Consider(pos, p.pos - end, ref best, ref radius);
        }
        matched = radius < .38f * .38f;
        return best;
    }

    Vector2 SnapRail(Vector2 pos, int turn, bool gate)
    {
        var end = CampLayout.End(turn);
        var left = SnapPost(pos - end, out bool joinedLeft) + end;
        var right = SnapPost(pos + end, out bool joinedRight) - end;
        if (!joinedLeft && !joinedRight)
        {
            if (gate)
                foreach (var p in Underneath.pieces)
                    if (p.kind == CampKind.Path && (p.pos - pos).sqrMagnitude < .35f * .35f) return p.pos;
            return pos;
        }
        if (!joinedLeft) return right;
        if (!joinedRight) return left;
        return (left - pos).sqrMagnitude < (right - pos).sqrMagnitude ? left : right;
    }

    static void Consider(Vector2 pos, Vector2 candidate, ref Vector2 best, ref float radius)
    {
        float distance = (pos - candidate).sqrMagnitude;
        if (distance >= radius) return;
        best = candidate;
        radius = distance;
    }
}
#endif
