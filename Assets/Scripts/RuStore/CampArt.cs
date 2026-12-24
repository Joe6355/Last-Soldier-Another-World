#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using UnityEngine;

/// <summary>Original camp artwork. One point-filtered atlas shared by the world, previews and UI.</summary>
public static partial class CampArt
{
    // The red, blue and yellow groups, rose and clover on SampleScene's Decor layer.
    static readonly Sprite[] flowers = new Sprite[CampLayout.FlowerNames.Length];
    internal static int RegisterFlower(Sprite sprite)
    {
        int i = sprite == null ? -1 : System.Array.IndexOf(CampLayout.FlowerNames, sprite.name);
        if (i >= 0) flowers[i] = sprite;
        return i;
    }

    static readonly Sprite[,] pieces = new Sprite[CampLayout.Kinds, 4];
    static readonly Sprite[] paths = new Sprite[256], crops = new Sprite[3], traders = new Sprite[5], houses = new Sprite[4], lamps = new Sprite[4];
    static readonly Sprite[,] fires = new Sprite[4, 6];
    static Sprite crystal;
    static readonly Sprite[] portals = new Sprite[9];

    public static Sprite Gateway(float seconds)
    {
        Prepare();
        return portals[seconds < 0 ? 8 : Mathf.FloorToInt(seconds * 10) % 8];
    }
    static Sprite eastTrail, northTrail;
    static readonly Sprite[,] banks = new Sprite[2, 4];
    static Sprite sign, seeds, glow, dash, chicken, tentFlap, bulb;
    static RuntimeAnimatorController chickenController;
    static int chickenScene = -1;
    static Texture2D texture;

    public static Sprite Item(CampKind kind, int turn = 0, bool lit = false)
    {
        Prepare();
        if (kind == CampKind.Flowers) return flowers[turn % flowers.Length];
        turn &= 3;
        if (kind == CampKind.Portal) return portals[0];
        if (kind == CampKind.Chicken) return Chicken();
        if (kind == CampKind.Lamp && lit) return lamps[turn];
        if (kind == CampKind.Firepit && lit) return fires[turn, 0];
        return pieces[(int)kind, turn];
    }

    // Height from the placement point to the sprite centre. Upright props keep their verticals after a turn.
    public static float Rise(CampKind kind)
    {
        switch (kind)
        {
            case CampKind.Signpost:
            case CampKind.Banner:
            case CampKind.Pine: return .37f;
            case CampKind.Firepit: return .17f;
            case CampKind.Planter:
            case CampKind.Woodpile: return .17f;
            case CampKind.Barrel: return .21f;
            case CampKind.Apple: return 15f / 26;
            case CampKind.Lamp: return 11f / 26;
            case CampKind.Fence:
            case CampKind.Gate: return 4f / 24;
            case CampKind.Bench: return 3f / 28;
            default: return 0;
        }
    }

    // Neighbours in world coordinates, starting at east and rotating counterclockwise.
    public static Sprite Path(int sides, Vector2 pos = default)
    {
        Prepare();
        // Break up long runs of identical gravel without changing appearance after save/reload.
        if (sides == 5 || sides == 10)
        {
            int phase = (Mathf.FloorToInt(pos.x) + 3 * Mathf.FloorToInt(pos.y)) & 7;
            if (phase == 1 || phase == 3 || phase == 4 || phase == 6)
                return sides == 5 ? eastTrail : northTrail;
        }
        return paths[sides];
    }

    // 0 and 1 tile together, 2 and 3 taper off at the west and east ends respectively.
    public static Sprite Verge(int variant, bool snow) { Prepare(); return banks[snow ? 1 : 0, variant & 3]; }
    public static Sprite Crop(int stage) { Prepare(); return crops[Mathf.Clamp(stage, 0, 2)]; }
    public static Sprite Trader(int frame) { Prepare(); return traders[frame & 1]; }
    public static Sprite TraderSide(int frame) { Prepare(); return traders[2 + ((frame & 1) == 1 ? 1 : frame & 2)]; }
    public static Sprite TentFlap { get { Prepare(); return tentFlap; } }
    public static Sprite House(bool lit, bool snow = true) { Prepare(); return houses[(snow ? 2 : 0) + (lit ? 1 : 0)]; }
    public static Sprite Sign { get { Prepare(); return sign; } }
    public static Sprite Seeds { get { Prepare(); return seeds; } }
    public static Sprite Dash { get { Prepare(); return dash; } }
    public static Sprite Bulb { get { Prepare(); return bulb; } }
    public static Sprite Crystal { get { Prepare(); return crystal; } }
    public static Sprite Flame(int style, float time)
    {
        Prepare();
        return fires[style & 3, Mathf.FloorToInt(time * 9) % fires.GetLength(1)];
    }
    public static Sprite Glow { get { Prepare(); return glow; } }
    public static RuntimeAnimatorController ChickenController { get { Chicken(); return chickenController; } }

    // Use the native Animals animation and its side-view sprite without cloning the original AI or physics.
    static Sprite Chicken()
    {
        if (chicken != null) return chicken;
        Prepare();
        // A menu preview can be requested before the camp containing Animals is loaded.
        int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        if (chickenScene == scene) return pieces[(int)CampKind.Chicken, 0];
        chickenScene = scene;
        foreach (var animal in Object.FindObjectsOfType<Animals>(true))
        {
            if (!animal.TryGetComponent(out SpriteRenderer view) || view.sprite == null) continue;
            string name = view.sprite.name;
            if (!name.StartsWith("chicken_", System.StringComparison.Ordinal)) continue;
            chicken = view.sprite;
            if (animal.TryGetComponent(out Animator animator)) chickenController = animator.runtimeAnimatorController;
            if (name == "chicken_eat_4" || name == "chicken_walk_4") break;
        }
        return chicken != null ? chicken : pieces[(int)CampKind.Chicken, 0];
    }

    static void Prepare()
    {
        if (texture != null) return;
        // Pack rows by height, reserving a one-texel border on every side.
        var sheet = new Texture2D(256, 768, TextureFormat.RGBA32, false)
        {
            name = "RuStore camp", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        int x = 1, y = 1, row = 0;
        Sprite Add(string name, Tile tile, int ppu)
        {
            if (x + tile.width >= sheet.width)
            {
                x = 1;
                y += row + 2;
                row = 0;
            }
            if (y + tile.height >= sheet.height) throw new System.InvalidOperationException("Camp atlas overflow");
            var rect = new Rect(x, y, tile.width, tile.height);
            tile.Write(sheet, x, y);
            var sprite = Sprite.Create(sheet, rect, Vector2.one * .5f, ppu, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            row = Mathf.Max(row, tile.height);
            x += tile.width + 2;
            return sprite;
        }

        for (int i = 0; i < 4; i++) houses[i] = Add("Cabin" + i, Cabin((i & 1) != 0, i >= 2), 24);
        glow = Add("Lantern glow", LightPool(), 48);
        for (int i = 1; i < 4; i += 2) pieces[(int)CampKind.Bed, i] = Add("Bed" + i, Bed(i), 32);
        for (int i = 0; i < 4; i++) pieces[(int)CampKind.Apple, i] = Add("Apple" + i, Sapling(i), 26);
        for (int i = 1; i < 4; i += 2)
        {
            pieces[(int)CampKind.Gate, i] = Add("Gate" + i, Rail(i, true), 24);
            pieces[(int)CampKind.Bench, i] = Add("Bench" + i, Seat(i), 28);
        }
        pieces[(int)CampKind.Fence, 1] = pieces[(int)CampKind.Fence, 3] = Add("Fence N", Rail(1, false), 24);
        for (int i = 0; i < 4; i++)
        {
            pieces[(int)CampKind.Lamp, i] = Add("Lamp" + i, Lantern(i, false), 26);
            lamps[i] = Add("Lamp lit" + i, Lantern(i, true), 26);
        }
        sign = Add("Cabbage sign", Marker(), 32);
        for (int i = 0; i < 4; i += 2) pieces[(int)CampKind.Bed, i] = Add("Bed" + i, Bed(i), 32);
        for (int i = 0; i < 2; i++) traders[i] = Add("Grocer" + i, Grocer(i), 32);
        for (int i = 0; i < 3; i++) traders[2 + i] = Add("Grocer side " + i, GrocerSide(i), 32);
        for (int i = 0; i < paths.Length; i++)
            if (((i >> 4) & ~CampLayout.InnerCorners(i)) == 0)
                paths[i] = Add("Footpath" + i, Trail(i), 24);
        eastTrail = Add("Worn trail E", Trail(5, true), 24);
        northTrail = Add("Worn trail N", Trail(10, true), 24);
        pieces[(int)CampKind.Path, 0] = pieces[(int)CampKind.Path, 2] = paths[5];
        pieces[(int)CampKind.Path, 1] = pieces[(int)CampKind.Path, 3] = paths[10];
        for (int i = 0; i < 4; i += 2) pieces[(int)CampKind.Bench, i] = Add("Bench" + i, Seat(i), 28);
        seeds = Add("Seed packet", Packet(), 32);
        dash = Add("Last dash", Speed(), 32);
        for (int i = 0; i < 3; i++) crops[i] = Add("Cabbage" + i, Plant(i), 32);
        for (int i = 0; i < 4; i += 2) pieces[(int)CampKind.Gate, i] = Add("Gate" + i, Rail(i, true), 24);
        pieces[(int)CampKind.Fence, 0] = pieces[(int)CampKind.Fence, 2] = Add("Fence E", Rail(0, false), 24);
        pieces[(int)CampKind.Chicken, 0] = Add("Hen", Hen(), 32);
        for (int season = 0; season < 2; season++)
        for (int i = 0; i < 4; i++)
            banks[season, i] = Add("Bank" + season + i, Bank(i, season == 1), 24);
        var flap = new Tile(13, 12);
        for (int i = 0; i < flap.height; i++)
        {
            int half = i / 2;
            flap.Bar(6 - half, i, 1 + 2 * half, 1, i < 3 ? 'v' : i < 7 ? 'u' : 'y');
        }
        tentFlap = Add("Warm tent entrance", flap, 24);
        var glass = new Tile(3, 3);
        glass.Bar(1, 0, 1, 3, 'w');
        glass.Bar(0, 1, 3, 1, 'w');
        bulb = Add("Fairy light", glass, 3);
        for (int kind = (int)CampKind.Barrel; kind < (int)CampKind.Portal; kind++)
        for (int style = 0; style < 4; style++)
        {
            var item = (CampKind)kind;
            int density = item == CampKind.Firepit ? 33 : item == CampKind.Barrel || item == CampKind.Woodpile ? 30 : 28;
            pieces[kind, style] = Add(item.ToString() + style, Ornament(item, style), density);
            if (item == CampKind.Firepit)
                for (int frame = 0; frame < fires.GetLength(1); frame++)
                    fires[style, frame] = Add($"Flame {style}.{frame}", Ornament(item, style, frame), density);
        }
        for (int i = 0; i < portals.Length; i++) portals[i] = Add("Camp portal " + i, StoneArch(i), 32);
        crystal = Add("Rift crystal", RiftStone(), 31);
        sheet.Apply(false, true);
        texture = sheet;
    }

    // Match Tools/WinterSprites.cjs, the canvas tent, Supplies and the original Shoper palette.
    static Color32 Ink(char key)
    {
        static Color32 Rgb(int c, byte alpha = 255) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, alpha);
        return key switch
        {
            'X' => Rgb(0x482f68), 'x' => Rgb(0x79539f), 'z' => Rgb(0xab73df),
            'Z' => Rgb(0xecadff),
            'k' => Rgb(0x18202c), 'o' => Rgb(0x263543), 's' => Rgb(0x395068), 'm' => Rgb(0x6387a0),
            'l' => Rgb(0x99c6d6), 'c' => Rgb(0xc7e6ea), 'w' => Rgb(0xfffbea), 'b' => Rgb(0x264d75),
            'g' => Rgb(0x193f40), 'f' => Rgb(0x226454), 'e' => Rgb(0x368563), 'a' => Rgb(0x77b27b),
            'L' => Rgb(0xafd785), 'W' => Rgb(0xdeeed6), 'G' => Rgb(0x4d9956),
            'd' => Rgb(0x402f34), 'h' => Rgb(0x563443), 't' => Rgb(0x935135), 'v' => Rgb(0xd77b36),
            'u' => Rgb(0xffc256), 'y' => Rgb(0xfff19c), 'r' => Rgb(0x932841), 'p' => Rgb(0xd64041), 'q' => Rgb(0xff8054),
            'D' => Rgb(0x624936), 'T' => Rgb(0x775033), 'O' => Rgb(0x896446), 'B' => Rgb(0xb18c5a),
            'U' => Rgb(0xd5b674), 'Y' => Rgb(0xf1e0a2), 'A' => Rgb(0xe8b86a), 'P' => Rgb(0xf5ebd2),
            'F' => Rgb(0xe8b796), 'N' => Rgb(0x262b44), 'n' => Rgb(0x202439),
            ':' => Rgb(0x102b24, 64), '_' => Rgb(0x18202c, 114),
            '0' => Rgb(0x896446, 40), '1' => Rgb(0x896446, 82), '2' => Rgb(0xb18c5a, 166),
            '3' => Rgb(0xc4a078, 227), '4' => Rgb(0xd5b98c), '5' => Rgb(0xe4cc9e),
            // Ground and weathered rock colours from Sprits/Map/sheet.
            '6' => Rgb(0x70c0a0), '7' => Rgb(0x40b080), '8' => Rgb(0x18a068),
            'H' => Rgb(0xb89088, 215), 'I' => Rgb(0x987070, 220), 'J' => Rgb(0x805858, 200), 'K' => Rgb(0x604050, 156),
            'M' => Rgb(0xa3533c), 'V' => Rgb(0xc86d4a), 'C' => Rgb(0xe39c63), 'R' => Rgb(0x743f37),
            _ => default
        };
    }

    // Coordinates in the drawings start at the top left. Convert to Unity's bottom-up rows on write.
    sealed class Tile
    {
        public readonly int width, height;
        readonly int stride;
        readonly Color32[] pixels;
        public Tile(int width, int height)
        {
            this.width = width;
            this.height = height;
            stride = width + 2;
            pixels = new Color32[stride * (height + 2)];
        }

        public Color32 this[int x, int y]
        {
            get => pixels[x + 1 + (height - y) * stride];
            set => pixels[x + 1 + (height - y) * stride] = value;
        }

        public void Dot(int x, int y, char key) => this[x, y] = Ink(key);

        public void Bar(int x, int y, int w, int h, char key)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++) Dot(i, j, key);
        }

        public void Disk(int x, int y, int rx, int ry, char key)
        {
            for (int j = -ry; j <= ry; j++)
            for (int i = -rx; i <= rx; i++)
                if (i * i * ry * ry + j * j * rx * rx <= rx * rx * ry * ry)
                    Dot(x + i, y + j, key);
        }

        public void Stamp(int x, int y, params string[] rows)
        {
            for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < rows[j].Length; i++)
                if (rows[j][i] != '.') Dot(x + i, y + j, rows[j][i]);
        }

        public void Mirror()
        {
            for (int i = stride; i < pixels.Length - stride; i += stride) System.Array.Reverse(pixels, i, stride);
        }

        public Tile Turn(int turn)
        {
            if (turn == 0) return this;
            var result = turn == 2 ? new Tile(width, height) : new Tile(height, width);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (turn == 1) result[y, width - 1 - x] = this[x, y];
                else if (turn == 2) result[width - 1 - x, height - 1 - y] = this[x, y];
                else result[height - 1 - y, x] = this[x, y];
            }
            return result;
        }

        // Carry edge colours into the atlas gutter so joined tiles stay flush at fractional zoom levels.
        public void Write(Texture2D sheet, int x, int y)
        {
            for (int i = stride; i < pixels.Length - stride; i += stride)
            {
                pixels[i] = pixels[i + 1];
                pixels[i + width + 1] = pixels[i + width];
            }
            System.Array.Copy(pixels, stride, pixels, 0, stride);
            System.Array.Copy(pixels, height * stride, pixels, (height + 1) * stride, stride);
            sheet.SetPixels32(x - 1, y - 1, stride, height + 2, pixels);
        }
    }
}
#endif
