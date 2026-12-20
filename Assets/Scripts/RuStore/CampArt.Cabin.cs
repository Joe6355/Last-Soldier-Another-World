#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using UnityEngine;

public static partial class CampArt
{
    // Threshold at y = 46 and the window centred at (41, 34) anchor the entrance and evening light.
    static Tile Cabin(bool lit, bool snow)
    {
        var p = new Tile(60, 52);
        p.Disk(30, 45, 29, 6, ':');
        p.Disk(30, 45, 25, 4, '_');
        p.Bar(5, 21, 50, 26, 'd');
        for (int i = 0; i < 6; i++)
        {
            int y = 22 + i * 4;
            p.Bar(5, y, 50, 3, 'T');
            p.Bar(6, y, 48, 2, 'O');
            p.Bar(7, y, 44, 1, 'B');
            p.Bar(12 + i * 5, y + 1, 6, 1, 'T');
            p.Bar(46 - i * 6, y, 5, 1, 'O');
            foreach (int x in new[] { 4, 51 })
                p.Stamp(x, y - 1, ".ddd.", "dUBBd", "dBOTd", ".ddd.");
        }
        // Stone footings and porch, with a small stack of split logs on the west wall.
        for (int x = 5; x < 53; x += 7)
            p.Stamp(x, 43, ".kkkkk.", "kmmmsok", "kssoook", "ksooook", ".kkkkk.");
        p.Bar(15, 26, 17, 20, 'd');
        p.Bar(16, 27, 15, 18, 'B');
        p.Bar(17, 28, 13, 17, 'k');
        for (int x = 18; x <= 26; x += 4)
        {
            p.Bar(x, 29, 3, 15, 'T');
            p.Bar(x, 30, 1, 13, 'O');
        }
        p.Bar(18, 31, 6, 2, 'o');
        p.Bar(18, 41, 6, 2, 'o');
        p.Dot(19, 31, 'm');
        p.Dot(19, 41, 'm');
        p.Stamp(25, 36, ".kk.", "kyuk", "kBvk", ".kk.");
        p.Bar(14, 45, 19, 4, 'd');
        p.Bar(15, 45, 17, 2, 'B');
        p.Bar(13, 47, 21, 3, 'D');
        p.Bar(14, 47, 19, 1, 'U');
        p.Bar(14, 48, 19, 1, 'O');
        p.Stamp(0, 39,
            "....ddddddddd...",
            "..ddUUBBUUBBOd..",
            ".dBUOTTTTOTTTd..",
            ".dBOTdddBdddddd.",
            ".ddddUOOdBUUUUTd",
            "dBUUOdOTdBBBBBTd",
            "dBTOBdddBUBBBTTd",
            "dBOTddUBBBOOOOTd",
            ".dddddTOTTTTTdd.",
            "......ddddddd...");
        // Recessed four-pane window, matching brass hinges on the shutters.
        p.Bar(32, 28, 19, 14, 'd');
        p.Bar(33, 29, 17, 12, 'B');
        foreach (int x in new[] { 32, 47 })
        {
            p.Bar(x, 29, 4, 12, 'g');
            p.Bar(x + 1, 30, 2, 10, 'f');
            p.Bar(x + 1, 30, 1, 9, 'e');
            p.Bar(x, 31, 4, 1, 'o');
            p.Bar(x, 38, 4, 1, 'o');
            p.Dot(x + 1, 31, 'A');
        }
        p.Bar(36, 29, 11, 12, lit ? 'v' : 'k');
        for (int i = 0; i < 4; i++)
        {
            int x = 37 + i % 2 * 5, y = 30 + i / 2 * 5;
            p.Bar(x, y, 4, 4, lit ? 'u' : 'b');
            p.Bar(x, y + 1, 3, 3, lit ? 'y' : 'm');
            p.Bar(x, y + 2, 2, 2, lit ? 'w' : 'l');
            p.Dot(x + 2, y + 1, lit ? 'w' : 'c');
        }
        p.Bar(35, 40, 13, 1, 'U');
        p.Bar(35, 41, 13, 1, 'T');
        p.Bar(35, 42, 13, 1, 'D');
        // Shallow hip roof. The exposed tiles stagger between courses.
        p.Bar(3, 20, 54, 6, 'd');
        p.Bar(4, 22, 52, 2, 'T');
        p.Bar(4, 24, 52, 1, 'B');
        for (int y = 5; y <= 23; y++)
        {
            int left = (24 - y) / 2 + 1;
            p.Bar(left - 1, y, 62 - 2 * left, 1, 'k');
            if (snow)
            {
                p.Bar(left, y, 60 - 2 * left, 1, 'b');
                p.Bar(left + 1, y, 58 - 2 * left, 1, y % 4 == 1 ? 'm' : 's');
                continue;
            }
            for (int x = left; x < 60 - left; x++)
            {
                int seam = (x + 3 * (y / 4)) % 7;
                bool shade = x >= 55 - left || y >= 22;
                p.Dot(x, y, y % 4 == 3 || seam == 0 ? 'R' : shade ? 'M' :
                    y % 4 == 0 && seam < 5 ? 'C' : seam == 6 ? 'M' : 'V');
            }
            p.Dot(left, y, 'C');
        }
        p.Bar(11, 3, 38, 1, 'k');
        p.Bar(10, 4, 40, 1, 'k');
        p.Bar(11, 4, 38, 2, snow ? 'w' : 'V');
        if (snow) SnowCap(p);
        else p.Bar(11, 4, 38, 1, 'C');
        // Gable over the entrance.
        for (int y = 0; y <= 9; y++)
        {
            p.Bar(23 - y, 15 + y, 1 + 2 * y, 1, 'd');
            if (y >= 2) p.Bar(25 - y, 15 + y, 2 * y - 3, 1, 'B');
            if (y >= 3) p.Bar(26 - y, 15 + y, 2 * y - 5, 1, 'O');
            p.Bar(22 - y, 14 + y, 3, 1, 'k');
            p.Bar(22 + y, 14 + y, 3, 1, 'k');
            p.Dot(22 - y, 15 + y, 'U');
            p.Dot(24 + y, 15 + y, 'B');
        }
        p.Stamp(21, 19, ".ddd.", "dUkBd", "dUkBd", "dUkBd", "ddddd");
        // Brick flue on the far side of the ridge.
        p.Stamp(37, 0,
            "..kkkkkkk..",
            snow ? ".kwwwwwwck." : ".kmooooosk.",
            snow ? "kcccccllllk" : "klmmmmmsssk",
            "kmmssssssok",
            ".kdtttdtdk.",
            ".kdtttdtdk.",
            ".kdddddddk.",
            ".ktdttttdk.",
            ".ktdttttdk.",
            ".kdddddddk.",
            ".ktttdttdk.",
            ".kkkttddkk.",
            snow ? "..cckkkkll." : "..RRkkkkRR.",
            snow ? ".....cccc.." : ".....RRRR..");
        return p;
    }

    static void SnowCap(Tile p)
    {
        int[] edge = { 18,18,19,20,20,20,21,21,22,22,21,21,20,20,21,21,21,20,18,18,18,19,19,19,20,20,19,18,17,
                       17,18,19,20,20,21,21,20,20,20,19,20,21,21,21,22,22,21,21,20,20,19,19,19,20,20,20,19,18 };
        for (int x = 2; x <= 57; x++)
        {
            int top = Mathf.Max(5, 25 - 2 * Mathf.Min(x, 59 - x));
            int end = edge[x - 1];
            for (int y = top; y <= end; y++)
                p.Dot(x, y, y == end ? 'l' : y > end - 3 || x >= 47 && y > 8 ? 'c' : 'w');
        }
        p.Stamp(11, 12, ".......ccc......", "....ccc.........", "..cc..........cc");
        p.Stamp(40, 9, "...cc..", "ccc....");
        p.Stamp(43, 15, "cccc...l", "....llll");
        p.Bar(9, 21, 1, 4, 'l');
        p.Bar(46, 21, 1, 3, 'c');
    }
}
#endif
