#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using UnityEngine;

public static partial class CampArt
{
    // Anchor the main facet over the centre of the round hit area.
    static Tile RiftStone()
    {
        var p = new Tile(25, 25);
        p.Disk(12, 21, 11, 3, ':');
        p.Disk(12, 20, 10, 3, 'k');
        p.Disk(12, 20, 9, 2, 's');
        p.Bar(5, 20, 4, 1, 'm');
        p.Bar(16, 20, 4, 1, 'm');
        p.Stamp(6, 1,
            "......k......",
            ".....kZk.....",
            "....kwZZk....",
            "...kwZZzzk...",
            "..kwZZZzzxk..",
            ".kwZZZZzzxxk.",
            "kwZZZwwzzxxxk",
            "kwwwwZZzzxxxk",
            "kZwwZzzzzxxxk",
            "kZwZZzzzzxxXk",
            "kZZZZzzzzxxXk",
            "kZZZzzzzzxxXk",
            "kZZZzzzzxxxXk",
            "kZZzzzzzxxxXk",
            ".kZzzzzxxxxk.",
            "..kzzzxxxxk..",
            "...kzzxxxk...",
            "....kzxxk....",
            ".....kxk.....",
            "......k......");
        p.Stamp(1, 11, ".kk.....", ".kZkk...", ".kwZZk..", ".kZzzxk.", "..kzzxk.", "..kzxxXk", "...kxxXk", "....kkk.");
        p.Stamp(16, 11, ".....kk.", "...kkZk.", "..kZZwk.", ".kzzxXk.", ".kzzxk..", "kZzxXk..", "kzxXk...", ".kkk....");
        return p;
    }

    // Decorations share the same 24 px grid and palette as the existing rails.
    // Style changes the paint and facing, never the object's upright silhouette.
    static Tile StoneArch(int frame)
    {
        var p = new Tile(32, 32);
        for (int y = 1; y < 31; y++)
        for (int x = 1; x < 31; x++)
        {
            float dx = x - 15.5f, dy = y - 16f;
            float radius = Mathf.Sqrt(dx * dx + Mathf.Min(0, dy) * Mathf.Min(0, dy));
            if (radius > 15) continue;
            if (radius >= 10)
            {
                // Mortar between the voussoirs, horizontal courses on the jambs.
                float block = dy < 0 ? Mathf.Atan2(-dy, dx) * 9 / Mathf.PI : y / 5f;
                bool joint = block % 1 < .17f || y == 16;
                char stone = joint || radius >= 14.6f || radius < 10.6f ? 'k' :
                    radius > 13.5f ? 'l' : radius < 11.6f ? 'D' : (int)block % 3 == 1 ? 's' : 'm';
                p.Dot(x, y, stone);
                continue;
            }
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            char fire = 'k';
            if (frame < 8 && d <= 10)
            {
                float band = (d + frame * .875f) % 7;
                float angle = Mathf.Atan2(dy, dx) + frame * Mathf.PI / 4;
                fire = d > 9 ? 't' : band < 1 ? 'y' : band < 2 ? 'u' : band < 3 ? 'v' : band < 5 ? 't' : 'R';
                if (d >= 7 && d <= 9 && Mathf.Sin(angle) > .91f) fire = 'w';
            }
            p.Dot(x, y, fire);
        }
        p.Stamp(13, 1, ".kkkk.", "kUUUUk", "kBBBOk", ".kOOk.", ".kkkk.");
        return p;
    }

    static Tile Ornament(CampKind kind, int style, int flame = -1)
    {
        bool tall = kind == CampKind.Banner || kind == CampKind.Pine || kind == CampKind.Signpost;
        var p = new Tile(26, tall ? 32 : 22);
        char dye = "pbfe"[style], edge = "qlGa"[style], trim = "usvB"[style];
        int foot = tall ? 26 : 16;
        p.Disk(13, foot + 1, tall ? 7 : 9, 3, ':');
        p.Disk(13, foot, tall ? 5 : 7, 2, '_');
        switch (kind)
        {
            case CampKind.Barrel:
                // Separate the elliptical lid from the two shaded iron hoops.
                p.Stamp(7, 1,
                    "...kkkkkkk...",
                    ".kkUUUUBBBkk.",
                    ".kUBBOBOOOTk.",
                    ".kOUUUBBBOTk.",
                    ".kBTOOOOTTDk.",
                    "kmlsDDDDDsmsk",
                    "kosmlmmmmsook",
                    "kTBDoooooDTdk",
                    "kTODUBTOOTTDk",
                    "kBODUBTOOTTDk",
                    "kTODBBTOOTDDk",
                    "kTODBOTOTTDdk",
                    "kmscDDDDDsmok",
                    "koomlmmmmsook",
                    ".kBDoooooDDk.",
                    ".kTOTBTOOTdk.",
                    ".kDDTOOTDDdk.",
                    "..kkkkkkkkk..");
                if (style > 1) p.Stamp(9, 3, "blllmbbb", ".bbbbbb.");
                else p.Dot(15, 3, 'D');
                break;
            case CampKind.Woodpile:
                for (int row = 2; row >= 0; row--)
                for (int i = 0; i <= row; i++)
                {
                    int x = 10 + 6 * i - row * 3, y = 6 + 5 * row;
                    for (int j = 6; j >= 0; j--) p.Disk(x + j, y - j / 2, 3, 3, 'd');
                    p.Bar(x + 2, y - 3, 5, 2, style < 2 ? 'O' : 'M');
                    p.Stamp(x - 3, y - 3, "..ddd..", ".dYUUd.", "dYBBBUd", "dUBOTBd", "dUBBBBd", ".dBOOd.", "..ddd..");
                    p.Dot(x + (i == 0 ? 1 : -1), y - 1, 'U');
                    p.Bar(x + 3, y - 2, 2, 1, 'B');
                }
                break;
            case CampKind.Planter:
                p.Stamp(6, 10, "kkkkkkkkkkkkkk","kCCVVVVVVVVMMk","kMMRRRRRRRRRRk",
                    ".kVVCVVVVVMMk.",".kMVVVVVVMMRk.","..kMCCVVMMRk..","..kMVVVMMRRk..","...kRMMRRRk...","....kkkkkk....");
                for (int i = 0; i < 3; i++)
                {
                    int x = 8 + i * 5, y = i == 1 ? 4 : 7;
                    p.Bar(x, y, 1, 11 - y, 'f');
                    p.Stamp(x - 3, 8, "gag..gGg", ".faggGe.", "..gfefg.");
                    p.Disk(x, y, 3, 3, 'g');
                    p.Bar(x - 2, y - 1, 5, 3, dye);
                    p.Bar(x - 1, y - 2, 3, 5, dye);
                    p.Bar(x - 1, y - 1, 2, 1, edge);
                    p.Dot(x + 1, y + 1, edge);
                    p.Dot(x, y, 'y');
                }
                break;
            case CampKind.Pine:
                p.Bar(11, 18, 5, 10, 'd');
                p.Bar(12, 19, 2, 8, 'O');
                for (int tier = 2; tier >= 0; tier--)
                {
                    int top = 2 + tier * 5;
                    for (int y = 0; y <= 8 + tier; y++)
                    {
                        int half = y * (6 + tier * 2) / (8 + tier);
                        for (int x = -half; x <= half; x++)
                        {
                            int tip = Mathf.Abs(x) / 4 + ((x + tier + 10) % 4 == 1 ? 1 : 0);
                            int py = top + y + (y > 2 ? tip : 0);
                            char color = Mathf.Abs(x) == half || y == 8 + tier ? 'g' :
                                y >= 6 + tier ? 'f' : x < 0 ? 'e' : 'f';
                            if (y < 5 + tier && Mathf.Abs(x) < half)
                                color = style < 2 ? (y == 4 + tier ? 'l' : x <= 0 ? 'w' : 'c') : (x <= 0 ? 'G' : 'e');
                            if (y == 6 + tier && x < 0 && x > -half) color = 'a';
                            p.Dot(13 + x, py, color);
                        }
                    }
                }
                break;
            case CampKind.Firepit:
                p.Disk(13, 15, 9, 4, 'd');
                for (int i = 0; i < 10; i++)
                {
                    int x = 13 + Mathf.RoundToInt(7 * Mathf.Cos(i * .6283f));
                    int y = 15 + Mathf.RoundToInt(3 * Mathf.Sin(i * .6283f));
                    p.Disk(x, y, 3, 2, 'k');
                    p.Disk(x, y, 2, 1, style < 2 ? 's' : 'D');
                    p.Bar(x - 1, y - 1, 2, 1, style < 2 ? 'm' : 'B');
                    if (i % 3 != 1) p.Dot(x - 1, y - 1, style < 2 ? 'l' : 'U');
                }
                for (int i = 0; i < 10; i++)
                {
                    p.Bar(8 + i, 11 + i / 2, 2, 2, 'd');
                    p.Bar(8 + i, 15 - i / 2, 2, 2, 't');
                }
                p.Stamp(8, 15, "OO.....M", "BU....BB");
                if (flame < 0) break;
                // The coal bed stays still as the core grows, splits and sheds sparks.
                p.Disk(13, 12, 6, 3, 'd');
                p.Disk(13, 12, 5, 2, 'q');
                switch (flame)
                {
                    case 0:
                        p.Stamp(7, 2, "......v", ".....vv", "....vuv", ".v..vuuv", "..vvuuuv.v",
                            "..vuuuuvvv.v", ".vuuyuuvuvv", ".vuuyyuuvuv", "vuuuyyyuuvv", "vuyyywyyuv", ".vuywwwyuv");
                        break;
                    case 1:
                        p.Stamp(7, 1, ".....v", ".....vv", ".....vuv", "....vuuv..u", "v..vuuuv",
                            "vv.vuuyuv.v", ".vvuuyyuuvv", ".vuuyyyuuvv", "..vuyyyyuuvv", ".vuuywwyyuv", ".vuywwwyyuv", ".vuywwwyuv");
                        break;
                    case 2:
                        p.Stamp(7, 1, "....u", ".......v", "......vv", "..v..vuv", "..vv.vuv...v",
                            "..vuvuuvv.vv", ".vuuyuuuvvu", ".vuuyyyuuuv", "vuyyyyyuuv", "vuyywwyuuv", ".vuywwwyyuv", "..vuywwyuv");
                        break;
                    case 3:
                        p.Stamp(7, 3, "...v.....u", "...vv", "...vuv.v", "...vuvvvv.v", ".vvuuuyuvvv",
                            ".vuuyyyuuuv", "vuuuyyyyuvv", "vuyyyywyuv", ".vuyywwyuv", ".vuywwwyuv");
                        break;
                    case 4:
                        p.Stamp(7, 2, "..u", ".......v", "......vv", "....v.vuv", ".v..vvuuuv.v",
                            ".vvvuuuyuvv", ".vuuyyyyuvv", "vuuuyywyuuv", ".vuyyywyyuv", ".vuyywwyuv", "..vuywwyuv");
                        break;
                    default:
                        p.Stamp(7, 2, ".......vv", "......vv", "..v..vuv", "....vuuv..v", "....vuuuv.v",
                            ".vvvuuyuuvv", ".vuuuyyyuuv", ".vuuyyyyuvv", "vuuyywwyuvv", "vuyywwwyuv", ".vuywwwyuv");
                        break;
                }
                p.Bar(11, 13, 5, 1, 'y');
                p.Bar(12, 14, 3, 1, 'u');
                p.Dot(8 + flame % 3, 14, 'q');
                p.Dot(16 + flame % 2, 14, 'u');
                break;
            default:
                p.Bar(11, 3, 4, 25, 'k');
                p.Bar(12, 4, 1, 23, 'B');
                p.Bar(13, 4, 1, 23, 'T');
                p.Disk(13, 26, 4, 2, 's');
                p.Bar(11, 25, 3, 1, 'm');
                if (kind == CampKind.Banner)
                {
                    p.Bar(4, 6, 19, 3, 'd');
                    p.Bar(5, 6, 17, 1, 'B');
                    p.Disk(13, 4, 2, 2, 'D');
                    p.Disk(13, 4, 1, 1, 'u');
                    for (int x = -6; x <= 6; x++)
                    {
                        int h = 15 - Mathf.Abs(x);
                        p.Bar(13 + x, 8, 1, h, 'k');
                        if (Mathf.Abs(x) < 6) p.Bar(13 + x, 8, 1, h - 1, x < -3 ? edge : dye);
                    }
                    p.Bar(8, 8, 11, 1, 'D');
                    p.Bar(8, 9, 11, 1, trim);
                    p.Bar(9, 6, 1, 3, 'U');
                    p.Bar(17, 6, 1, 3, 'U');
                    p.Disk(13, 14, 3, 4, 'U');
                    p.Disk(13, 14, 2, 3, 'Y');
                    p.Disk(13, 14, 1, 2, dye);
                }
                else
                {
                    p.Bar(4, 8, 16, 9, 'd');
                    p.Bar(5, 9, 15, 7, 'O');
                    p.Bar(5, 9, 14, 1, 'U');
                    p.Bar(5, 14, 13, 1, 'T');
                    p.Bar(7, 10, 4, 1, 'B');
                    p.Bar(7, 15, 6, 1, 'D');
                    p.Dot(6, 12, 'm');
                    p.Dot(7, 12, 'k');
                    for (int i = -4; i <= 4; i++)
                    {
                        p.Bar(19, 12 + i, 6 - Mathf.Abs(i), 1, 'd');
                        if (Mathf.Abs(i) < 4) p.Bar(19, 12 + i, 4 - Mathf.Abs(i), 1, 'B');
                    }
                    p.Bar(10, 12, 8, 1, 'Y');
                    p.Stamp(15, 10, "Y..", ".Y.", "..Y", ".Y.", "Y..");
                    p.Bar(11, 18, 4, 2, trim);
                }
                break;
        }
        if ((style & 1) != 0 && kind != CampKind.Banner) p.Mirror();
        return p;
    }

    // A shallow earthen bank. Only the lip changes with WinterGround, the rock is the same in both seasons.
    static Tile Bank(int variant, bool snow)
    {
        var p = new Tile(24, 10);
        bool second = variant == 1;
        for (int x = 0; x < 24; x++)
        {
            int cap = variant >= 2 ? Mathf.Max(0, 4 - x / 4) : 0;
            int rim = second && x >= 10 && x <= 18 ? 4 : variant == 0 && x >= 5 && x <= 14 ? 2 : 3;
            int baseRow = 8 - cap + (second && x >= 4 && x <= 14 ? 1 : 0);
            for (int y = rim - 2 + cap / 2; y <= baseRow; y++)
            {
                char c = y == baseRow ? ':' : y == baseRow - 1 ? 'K' :
                         y < rim ? (snow ? 'c' : '7') : y == rim ? (snow ? 'l' : '8') :
                         y == rim + 1 ? 'J' : 'I';
                p.Dot(x, y, c);
            }
        }
        if (variant >= 2)
        {
            p.Stamp(15, 2, snow ? "..www.." : "..666..");
            p.Stamp(12, 5, "HHI...J.", ".I...JJ.");
            if (variant == 3) p.Mirror();
        }
        else if (second)
        {
            p.Stamp(6, 2, snow ? "ww..........ccww" : "66..........7766");
            p.Stamp(2, 5, "...HHHI...........J..", "JJHHII..JJ..HHHH...JJ", "...IIJ..JJIIJ........");
        }
        else
        {
            p.Stamp(6, 1, snow ? "wwwww..ww......w" : "66666..66......6");
            p.Stamp(3, 4, "....HHH...J.........", "IHH....J..J...HHI...", ".......JJ...HHIIJ...");
        }
        return p;
    }

    // At 32 px/m the row takes three 14-pixel plant cells centred at -14, 0 and +14.
    static Tile Bed(int turn)
    {
        var p = new Tile(48, 30);
        p.Bar(2, 0, 44, 30, 'd');
        p.Bar(0, 2, 48, 26, 'd');
        p.Bar(1, 1, 46, 28, 'd');
        p.Bar(1, 2, 46, 25, 'T');
        p.Bar(2, 1, 44, 25, 'B');
        p.Bar(2, 1, 44, 1, 'U');
        p.Bar(3, 3, 42, 21, 'd');
        p.Bar(4, 5, 40, 18, 'D');
        p.Bar(3, 25, 42, 1, 'U');
        p.Bar(3, 27, 42, 1, 'O');
        for (int i = 0; i < 3; i++)
        {
            int x = 10 + 14 * i;
            p.Disk(x, 14, 6, 8, 'T');
            p.Disk(x, 15, 5, 5, 'D');
            p.Disk(x, 15, 4, 3, 'd');
            p.Disk(x - 1, 14, 3, 2, 'D');
            p.Bar(x - 3, 8 + i % 2, 3, 1, 'O');
            p.Dot(x + 2, 7, 'O');
            p.Bar(x + 1, 21 - i % 2, 3, 1, 'O');
            p.Dot(x - 3, 19, 'D');
            p.Dot(x + 4, 18, 'D');
        }
        p.Stamp(13, 5, "....T...........TT..", ".OO...............O.");
        p.Stamp(5, 20, ".T........D.............O........O", "..O....D........O.........D.....T.");
        p.Bar(12, 2, 6, 1, 'O');
        p.Bar(28, 26, 8, 1, 'O');
        foreach (int x in new[] { 0, 43 })
        foreach (int y in new[] { 0, 24 })
            p.Stamp(x, y, ".ddd.", "dUUBd", "dUkBd", "dBBBd", "dTTTd", ".ddd.");
        // A small wooden row marker identifies orientation even when the bed is empty.
        p.Stamp(6, 0, "ddddddd", "dYYUYUd", "dBBBBBd", "dddtddd", "..dTd..", "...d...");
        return p.Turn(turn);
    }

    // The silhouette is continuous across tiles. Only the soil, loose pebbles and shoulder wear vary.
    static Tile Trail(int sides, bool alternate = false)
    {
        if (sides == 10) return Trail(5, alternate).Turn(1);
        var p = new Tile(24, 24);
        for (int y = 0; y < 24; y++)
        for (int x = 0; x < 24; x++)
        {
            bool horizontal = (sides & (x < 12 ? 4 : 1)) != 0;
            bool vertical = (sides & (y < 12 ? 2 : 8)) != 0;
            int dx = Mathf.Abs(x * 2 - 23), dy = Mathf.Abs(y * 2 - 23);
            int distance = Mathf.Max(dx * dx, dy * dy);
            if (horizontal) distance = dy * dy;
            if (vertical) distance = Mathf.Min(distance, dx * dx);
            int corner = (x >= 12 ? 16 : 32) << (y < 12 ? 0 : 2);
            if ((sides & corner) != 0) distance = 0;
            if (distance > 20 * 20) continue;
            char c = distance > 18 * 18 ? '1' : distance > 16 * 16 ? '2' : distance > 13 * 13 ? '3' : '4';
            p.Dot(x, y, c);
        }
        if (alternate)
        {
            p.Stamp(11, 2, ".000000..", "..111....", "..22..3..");
            p.Stamp(3, 18, "4444.....", "..44..44.", "...3333..");
            p.Stamp(4, 7, ".55......3", "...3......");
            p.Stamp(14, 14, "...5..", ".33...");
            p.Dot(8, 16, '5');
        }
        else
        {
            p.Stamp(7, 8, "....55..", ".....3..");
            p.Stamp(10, 15, "5...3.", "...55.");
            if ((sides & 4) != 0) p.Stamp(2, 13, ".3.", "..5");
            if ((sides & 2) != 0) p.Stamp(8, 4, "3..55");
            if ((sides & 1) != 0) p.Stamp(18, 7, "..3", ".55");
            if ((sides & 8) != 0) p.Stamp(14, 20, "55.", "..3");
            if (sides == 5)
            {
                p.Stamp(4, 3, "..3333....", "...44..444");
                p.Stamp(13, 19, "...222..", "..11111.", ".00000..");
            }
        }
        return p;
    }

    // Two post centres are exactly 24 pixels apart in each projection. At corners they coincide.
    static Tile Rail(int turn, bool gate)
    {
        bool vertical = (turn & 1) != 0;
        var p = vertical ? new Tile(gate ? 17 : 7, 37) : new Tile(29, 13);
        if (vertical)
        {
            if (gate)
            {
                p.Stamp(9, 4, "ddd.....", "dUBdd...", "dBBUBdd.", "dTTBBUBd", "dBOTTTkd",
                    "dUBBBkuk", ".ddBBkvd", "...ddTTd", ".....dd.");
                p.Stamp(9, 21, ".....dd.", "...ddUBd", ".ddBBkuk", "dUBBBkvd", "dBOTTTkd",
                    "dTTBBUBd", "dBBUBdd.", "dUBdd...", "ddd.....");
            }
            else
            {
                p.Bar(1, 6, 5, 23, 'd');
                p.Bar(2, 6, 3, 23, 'T');
                p.Bar(2, 7, 2, 20, 'B');
                p.Bar(2, 13, 1, 8, 'U');
                p.Bar(3, 18, 1, 3, 'O');
                p.Bar(3, 7, 1, 3, 'U');
            }
        }
        else
        {
            p.Bar(2, 10, 25, 2, ':');
            if (gate)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (turn == 0)
                        p.Stamp(3, 1, "ddd...", "dUUdd.", "dBBUBd", "dTTBBd", "dTBkud",
                            "dBUBvd", "dUTTTd", "dBBUBd", "dddBBd", "...ddd");
                    else
                        p.Stamp(3, 0, "...ddd", ".ddUBd", "dUUBBd", "dBTkud", "dTBkvd",
                            "dBUBBd", "dUTTTd", "dBBUdd", "dBBd..", "ddd...");
                    p.Mirror();
                }
            }
            else
            {
                foreach (int y in new[] { 3, 7 })
                {
                    p.Bar(2, y, 25, 4, 'd');
                    p.Bar(3, y + 1, 23, 1, 'B');
                    p.Bar(4, y + 1, 6, 1, 'U');
                    p.Bar(3, y + 2, 23, 1, 'O');
                    p.Bar(13 + y, y + 2, 3, 1, 'T');
                }
            }
        }
        if (turn == 3) p.Mirror();
        for (int i = 0; i < 2; i++)
        {
            int x = vertical ? p.width / 2 - 2 : i * 24;
            int y = vertical ? i * 24 : 0;
            p.Stamp(x, y, ".ddd.", "dUUBd", "dUBBd", "dBOOd", "dBTOd", "dBTDd", "dOTDd", "dOTDd",
                "dBTDd", "dOTDd", "dTTDd", ".ddd.", ".:::.");
            if (gate) p.Stamp(x, y + 4, "kkkkk", "kuuvk", "kkkkk");
        }
        return p;
    }

    static Tile Seat(int turn)
    {
        if ((turn & 1) != 0)
        {
            var side = new Tile(16, 36);
            side.Disk(8, 20, 7, 15, ':');
            side.Bar(2, 4, 12, 30, 'd');
            side.Bar(3, 5, 10, 27, 'T');
            for (int x = 3; x <= 11; x += 4)
            {
                side.Bar(x, 5, 2, 27, 'B');
                side.Bar(x + 2, 5, 1, 27, 'O');
                side.Bar(x, 7, 1, 11, 'U');
            }
            side.Bar(1, 0, 5, 32, 'd');
            side.Bar(2, 1, 3, 30, 'O');
            side.Bar(2, 1, 1, 30, 'U');
            side.Bar(3, 3, 1, 15, 'B');
            foreach (int y in new[] { 3, 29 })
            {
                side.Stamp(1, y, "ddddddddddddd", "dUkBUUUUBBBTd", "dBBBOOOOTTTTd", ".ddddddddddd.");
            }
            if (turn == 3) side.Mirror();
            return side;
        }
        var p = new Tile(30, 20);
        p.Disk(15, 15, 14, 4, ':');
        foreach (int x in new[] { 3, 23 })
        {
            p.Bar(x, 2, 4, 17, 'd');
            p.Bar(x + 1, 3, 2, 15, 'T');
            p.Bar(x + 1, 4, 1, 13, 'B');
        }
        int y0 = turn == 0 ? 8 : 3;
        p.Bar(1, y0, 28, 8, 'd');
        for (int y = y0 + 1; y <= y0 + 4; y += 3)
        {
            p.Bar(2, y, 26, 2, 'B');
            p.Bar(2, y, 11, 1, 'U');
            p.Bar(y + 7, y + 1, 5, 1, 'O');
        }
        int back = turn == 0 ? 1 : 9;
        p.Bar(1, back, 28, 6, 'd');
        p.Bar(2, back + 1, 26, 1, 'U');
        p.Bar(2, back + 2, 26, 2, 'B');
        p.Bar(2, back + 4, 26, 1, 'O');
        p.Bar(11, back + 3, 8, 1, 'O');
        foreach (int x in new[] { 0, 25 })
        {
            p.Stamp(x, 8, ".ddd.", "dUUBd", "dUBBd", "dBTDd", ".ddd.");
            p.Dot(x == 0 ? 4 : 25, back + 2, 'd');
        }
        return p;
    }

    static Tile Lantern(int turn, bool lit)
    {
        var p = new Tile(15, 31);
        p.Disk(7, 27, 7, 3, ':');
        p.Disk(7, 26, 4, 2, '_');
        p.Bar(5, 10, 5, 17, 'k');
        p.Bar(6, 11, 3, 15, 'T');
        p.Bar(6, 11, 1, 12, 'B');
        p.Bar(7, 15, 1, 4, 'O');
        p.Stamp(4, 21, ".kkkkk.", ".kmlsk.", ".kosok.", "kmmmssk", "klmssok", "ksooook", ".kkkkk.");
        int x = (turn & 1) == 0 ? 1 : 2;
        p.Stamp(x, 0,
            ".....kkk.....",
            "....kUkBk....",
            "...kkBBTkk...",
            "..kllllmssk..",
            ".kmossssoook.",
            "kkkkkkkkkkkkk",
            ".kmlcclllmok.",
            ".kmlwclllmok.",
            ".kmlcllmmsok.",
            ".kmlllmmsook.",
            ".kmlmmsssosk.",
            ".kkkkkkkkkkk.",
            "..ksmUsBsok..",
            "...kkssokk...",
            "....kkkkk....");
        if (lit)
            p.Stamp(x + 2, 6, "vuyyyyyuv", "uywwwwwyu", "uywwwwyyu", "uyyyyyyuu", "vuuuuuuvv");
        if (turn == 2) p.Bar(7, 5, 1, 7, 'o');
        if (turn == 3) p.Mirror();
        return p;
    }

    static Tile Sapling(int turn)
    {
        var p = new Tile(33, 41);
        p.Disk(16, 36, 10, 4, ':');
        p.Disk(16, 36, 7, 2, '_');
        p.Stamp(7, 19,
            "..dd....dd...dd....",
            "..dBd..dBd...dBd...",
            "...dBd.dTd..dBTd...",
            "....dBdBTd.dBTd....",
            ".....dBBTddBTd.....",
            "......dBTTBTd......",
            ".......dBTDTd......",
            ".......dBTTd.......",
            ".......dBTDd.......",
            "......dBOTDd.......",
            "......dBOTTd.......",
            "......dBOBTd.......",
            "......dBBOTd.......",
            "......dBTTTd.......",
            ".....dBOTTTDd......",
            "....dBOTTTTTDd.....",
            "..ddOTTDTTTTDDd....",
            "..dddddTTDddddd....",
            "......ddd..........");
        p.Stamp(1, 0,
            ".............ggggg.............",
            "..........gggLLLLaggg..........",
            ".........gaLaaLLaaaefg.........",
            ".......ggaLaaaGaGaaeeeg........",
            "......gLaaaGGGGGaGGeefg........",
            "......gaeaGGeeGGGeeefegg.......",
            "...gggGaeGGaaGGeGfeffffffg.....",
            "..gaaaaGGaeaaGGeeffgfeeeegg....",
            ".gLaaaGGefeGeefeffgaaGaaeeeg...",
            ".gaaGGeefgfefeffgGaGaGGeffg....",
            "gaGGGeeefegfffegaaGaGeeefeggg..",
            "gaeGGeffeegfgggaGaaGGeegfeaefg.",
            "geeegfgaaGGeffGGeGGeeeffgaaeefg",
            "gfefggaaGGeefgeeeefefffeGeefefg",
            ".gfgaaaGGeefgfgefffeffgeeeefffg",
            ".ggaaGGaGeefgffeeffgggfgeeefeg.",
            "..gGaaGGeefggfeaefgGaaegffgffg.",
            "..geeeGefggGeeaaGaaeGGeefggfg..",
            "..gffeffgaGaGaGGeGGeGeefffg....",
            "...gfggfeaaGGGeGfeeefefffgg....",
            "....ggfgeGeeGefegeefffeegg.....",
            ".....gffefefefeffggfffffg......",
            "......ggfffggfffg..gffgg.......",
            "........ggg..ggg....gg.........");
        p.Stamp(7, 28, "..dd", ".dBd", ".dTd", ".dTd", ".dTd", ".dTd", ".dTd", ".dDd", "..d.");
        p.Bar(9, 30, 10, 1, 'D');
        p.Bar(9, 31, 10, 1, 'U');
        void Apple(int x, int y) => p.Stamp(x, y, "..d.a", "grdrg", "rwqpp", "rqppp", ".prr.");
        if ((turn & 1) == 0)
        {
            Apple(4, 10); Apple(17, 3); Apple(22, 14); Apple(11, 16);
        }
        else
        {
            Apple(10, 5); Apple(4, 14); Apple(16, 13); Apple(24, 9);
        }
        if (turn >= 2) p.Mirror();
        return p;
    }
}
#endif
