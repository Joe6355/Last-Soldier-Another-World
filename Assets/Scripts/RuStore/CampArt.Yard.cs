#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using UnityEngine;

public static partial class CampArt
{
    // A shallow earthen bank. Only the lip changes with WinterGround, the rock is the same in both seasons.
    static Tile Bank(int variant, bool snow)
    {
        var p = new Tile(24, 10);
        bool second = variant == 1;
        int[] lip = second ? new[] { 3,3,3,3,4,4,4,4,3,3,3,2,2,2,2,2,3,3,3,4,4,3,3,3 }
                           : new[] { 3,3,3,2,2,2,2,2,3,3,4,4,4,4,3,3,3,3,3,2,2,3,3,3 };
        for (int x = 0; x < 24; x++)
        {
            int cap = variant >= 2 ? Mathf.Max(0, 4 - x / 4) : 0;
            int rim = cap > 0 ? 3 : lip[x];
            int baseRow = 8 - cap + (cap == 0 && (second ? x >= 3 && x <= 7 : x >= 12 && x <= 17) ? 1 : 0);
            for (int y = rim - 2 + cap / 2; y <= baseRow; y++)
            {
                char c = y == baseRow ? ':' : y == baseRow - 1 ? 'K' :
                         y == rim - 2 ? (snow ? 'w' : '6') : y < rim ? (snow ? 'c' : '7') :
                         y == rim ? (snow ? 'l' : '8') : y == rim + 1 ? 'J' : 'I';
                p.Dot(x, y, c);
            }
        }
        if (variant >= 2)
        {
            p.Stamp(12, 5, "HHI..J..", ".I..JJI.");
            if (variant == 3) p.Mirror();
        }
        else if (second)
        {
            p.Stamp(2, 5, "JJ.......J..HHHJ......", ".JHHHI...JJHIIJ..JJHH.", "..IIJ................");
            p.Stamp(12, 2, snow ? "ccll...l" : "7788...8");
        }
        else
        {
            p.Stamp(2, 4, ".HHHJ.....", "HHIJJ.JJ.......H..H..", "...JJ....JHHH...JJ...", "...........IIJJJ.....");
            p.Stamp(5, 2, snow ? "ccl.l" : "778.8");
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
        if (turn == 0) return p;
        var result = turn == 2 ? new Tile(p.width, p.height) : new Tile(p.height, p.width);
        for (int y = 0; y < p.height; y++)
        for (int x = 0; x < p.width; x++)
        {
            if (turn == 1) result[y, p.width - 1 - x] = p[x, y];
            else if (turn == 2) result[p.width - 1 - x, p.height - 1 - y] = p[x, y];
            else result[p.height - 1 - y, x] = p[x, y];
        }
        return result;
    }

    // A worn, slightly irregular shoulder. The two terminal samples match across every adjacent tile.
    static readonly int[] verge = { 0, 0, 1, 1, 1, 0, 0, -1, -1, 0, 0, 0, 1, 1, 0, -1, 0, 0, 1, 1, 0, 0, 0, 0 };

    static Tile Trail(int sides)
    {
        var p = new Tile(24, 24);
        for (int y = 0; y < 24; y++)
        for (int x = 0; x < 24; x++)
        {
            bool horizontal = (sides & (x < 12 ? 4 : 1)) != 0;
            bool vertical = (sides & (y < 12 ? 2 : 8)) != 0;
            int dx = Mathf.Abs(x * 2 - 23), dy = Mathf.Abs(y * 2 - 23);
            int distance = dx * dx + dy * dy;
            if (horizontal) distance = dy * dy;
            if (vertical) distance = Mathf.Min(distance, dx * dx);
            int edge = 17 + (vertical && (!horizontal || dx < dy) ? verge[y] : verge[x]);
            if (distance > (edge + 3) * (edge + 3)) continue;
            char c = distance > (edge + 1) * (edge + 1) ? '1' :
                     distance > (edge - 1) * (edge - 1) ? '2' :
                     distance > (edge - 4) * (edge - 4) ? '3' : '4';
            p.Dot(x, y, c);
        }
        p.Stamp(7, 6, "55...4..3.", ".....5....", ".....55..3");
        p.Stamp(13, 14, ".55...", "...3..");
        p.Stamp(6, 12, "...5..", ".33...", ".4....", ".....5");
        if ((sides & 4) != 0) p.Stamp(1, 16, "..5", ".33");
        if ((sides & 2) != 0) p.Stamp(8, 1, "3...55", "...33.");
        if ((sides & 1) != 0) p.Stamp(19, 8, "..3", ".55");
        if ((sides & 8) != 0) p.Stamp(14, 20, "55.", "..3");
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
