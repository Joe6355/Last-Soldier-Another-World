#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using UnityEngine;

public static partial class CampArt
{
    // The same folded hearts and outer leaves identify the crop in the bed, basket, sign and inventory.
    static void Cabbage(Tile p, int x, int y)
    {
        p.Stamp(x, y,
            "....ggggg....",
            "..ggLWWWLgg..",
            ".gLLWLaaLLag.",
            ".gLWLaaLLaGg.",
            "ggGaLLLaGaGgg",
            "gLgeGLLLaegLg",
            "gaLgefGGegLag",
            "geaLgeffgLaeg",
            ".geeaLggLeGg.",
            "gLaaeaLLeaaLg",
            "geGGLaaLaaGeg",
            ".ggfeeaeefgg.",
            "...ggggggg...");
    }

    static Tile Plant(int stage)
    {
        var p = new Tile(14, 14);
        p.Disk(7, 11, 6, 2, '_');
        if (stage == 2) Cabbage(p, 0, 1);
        else
        {
            p.Stamp(1, 7,
                "....DDD....",
                "..DDOOODD..",
                ".DBBOOBBOD.",
                "dOOOTTOOTDd",
                ".ddTTTTTdd.",
                "...ddddd...");
            if (stage == 0)
                p.Stamp(3, 6,
                    "....dd..",
                    ".dd.dYU.",
                    "dYU.dBdd",
                    "dBd..dd.");
            else
                p.Stamp(0, 1,
                    "........ggggg",
                    "ggggg..gLWWag",
                    "gLWLag.gLaaeg",
                    "gaGLLaggGeeg.",
                    ".gfaaGgLefg..",
                    "..ggfefeeg...",
                    ".....gag.....",
                    ".....gag.....",
                    ".....geg.....",
                    "......g......");
        }
        return p;
    }

    static Tile Packet()
    {
        var p = new Tile(18, 19);
        p.Stamp(1, 0,
            ".dddddddddddddd.",
            "dPYYYYYYYYYYYYUd",
            "dYUYUYUYUYUYUYBd",
            "dBUUUUUUUUUUUUBd",
            ".dBTTTTTTTTTTBd.",
            ".dPYYYYYYYYYYUd.",
            ".dYYYYYYYggggUd.",
            ".dYggggYgLLagUd.",
            ".dYgaLaegeefgUd.",
            ".dYYgeeGaggYYUd.",
            ".dYYYggagYYYYUd.",
            ".dYYYYYgYYYYYUd.",
            ".dYYTYYgYYOTYUd.",
            ".dYOTDYYYOTDYUd.",
            ".dYYDYYOTDYYYUd.",
            ".dBTTTTTTTTTTBd.",
            "dPUUUUUUUUUUUUBd",
            "dYUYUYUYUYUYUYBd",
            ".dddddddddddddd.");
        return p;
    }

    static Tile Marker()
    {
        var p = new Tile(23, 24);
        p.Disk(11, 11, 11, 10, 'k');
        p.Disk(11, 10, 11, 10, 'k');
        p.Disk(11, 10, 10, 9, 'B');
        p.Disk(11, 9, 9, 8, 'Y');
        p.Disk(11, 10, 9, 8, 'D');
        p.Bar(2, 9, 19, 4, 'T');
        p.Bar(3, 8, 17, 1, 'O');
        p.Bar(4, 14, 15, 1, 'd');
        p.Stamp(8, 19, "kBBBBBk", ".kUBBk.", "..kBk..", "...k...");
        p.Dot(3, 10, 'Y');
        p.Dot(19, 10, 'Y');
        Cabbage(p, 5, 4);
        return p;
    }

    static Tile Grocer(int step)
    {
        var p = new Tile(24, 29);
        p.Disk(11, 26, 10, 2, ':');
        int left = step == 0 ? 6 : 7;
        int right = step == 0 ? 13 : 12;
        p.Stamp(left, 22 + step, "knnkk", "kTTTk", "kDTdk", "kDDdk", "kkkkk");
        p.Stamp(right, 23 - step, "knnkk", "kTTTk", "kDTdk", "kDDdk", "kkkkk");
        // Short sheepskin coat, brass clasps and the wool scarf under the beard.
        p.Stamp(2, 11 + step,
            ".....kkkkkkk.....",
            "...kkuvuuvvvkk...",
            "..keeyuvvvtuuek..",
            ".keeeffuuutfeefk.",
            "keefaffguvtffefgk",
            "kefgafegvuTgfefgk",
            "kffgffegkffgeefgk",
            "kffgfeUgUfffgefkk",
            "kgggffegfffgfggk.",
            "kNNkffUgUfeggnnk.",
            ".kkffefgffefgkk..",
            "..klwwwwcwcclk...",
            "..kklllllllkkk...",
            "....kkkkkkkkk....");
        p.Stamp(1, 19 - step, ".kkk.", "keefk", "klclk", "kTTDk", ".kdk.");
        // Keep the face in the compact proportions of ShoperAllAnim.
        p.Stamp(3, 0 + step,
            "......kkkk......",
            "....kkeeeekk....",
            "...keaeeeeffk...",
            "..keaeeeeefffk..",
            "..keeeeffffffk..",
            ".kkggggggggggkk.",
            ".kcwccccccccclk.",
            ".kcllllllllmmlk.",
            ".klkTTTTTTTTklk.",
            ".klkFkFFFFkFkmk.",
            ".klkFFFTFFFFkmk.",
            "..kkwwcFcwcckk..",
            "...kccccccllk...",
            "....kclcllmk....",
            "......kkmk......",
            "........k.......");
        Basket(p, 12, 12 - step);
        return p;
    }

    // Right-facing walk. The boots pass under the coat between the two strides.
    static Tile GrocerSide(int phase)
    {
        var p = new Tile(24, 29);
        int bob = phase == 1 ? 0 : 1;
        p.Disk(11, 26, 10, 2, ':');
        int far = 7 + phase * 3, near = 12 - phase * 4;
        p.Stamp(far, 22, "kNNk..", "kTTk..", "kDDdk.", "kDDDDk", "kkkkkk");
        p.Stamp(near, 22 + bob, "kNNk..", "kTTk..", "kOTDk.", "kDDDDk", "kkkkkk");
        p.Stamp(3, 11 + bob,
            ".....kkkkkkk..",
            "...kkuuuuvvvk.",
            "..kvvuuvvvtTk.",
            ".kefevvttTffk.",
            ".keeffffgfeeek",
            "kaeeffefgfeefk",
            "keefffeggfeefk",
            "keffgfeggfffgk",
            "kffggfeggggggk",
            "kfgkffggffggk.",
            "kgggfffgfgfgk.",
            "klcwwcwcwclk..",
            ".kkllllllkk...",
            "...kkkkkk.....");
        p.Stamp(3, bob,
            ".....kkkk.....",
            "...kkeeeekk...",
            "..keaeeeeefk..",
            ".keaeeeeefffk.",
            ".keeeeefffffk.",
            "kkggggggggggkk",
            "kcwccccccccclk",
            "kcllllllllmmlk",
            "klkTTTTTTTTTk.",
            ".kmTTFTkFFkFk.",
            ".kllTTTFFFFFTk",
            "..kklTTccwFFk.",
            "....kclllccck.",
            ".....kkcllllk.",
            ".......kkcllk.",
            ".........kkk..");
        Basket(p, 12, 12 + bob);
        p.Stamp(5, 15 + bob, ".kkkk....", "keeeek...", "kafeefkk.", "keffeflck",
            "kffggflck", ".kgggkTDk", "..kkk.kk.");
        return p;
    }

    static void Basket(Tile p, int x, int y)
    {
        // The load moves with the arm on the second step.
        p.Stamp(x + 1, y,
            "...ggggg..",
            ".ggLWWLag.",
            "gaLLaGaLag",
            "gaGLaaGfag",
            "gfeGLLageg",
            ".gfeeaeeg.",
            "..gggggg..");
        p.Stamp(x, y + 5,
            ".dddddddddd.",
            "dYUUBUUUBUBd",
            "dOTBTOTBTOTd",
            ".dBUBBUBBBd.",
            ".dOTOOTOTDd.",
            ".dBBUBBBBdd.",
            "..dTTTDTdd..",
            "...ddddd....");
    }

    // Fallback for an isolated preview scene without the native Animals prefab.
    static Tile Hen()
    {
        var p = new Tile(16, 13);
        p.Stamp(0, 0,
            "...rr.r.........",
            "..rpppr.........",
            "..kkkkk......kk.",
            ".kwkwwwk....kwk.",
            "uvwwwwwwkkkkwwk.",
            ".rkwcwwwwwwwck..",
            ".rkwcwwwwwccck..",
            "..kwccwwccllk...",
            "...kccclllmk....",
            "....kkmmmmk.....",
            "......vkkv......",
            ".....vv.vv......");
        return p;
    }

    static Tile Speed()
    {
        var p = new Tile(22, 16);
        p.Stamp(0, 0,
            "...kkkkk..kkkkk.......",
            "...kPAAAk.kPAAAk......",
            "....kPAAAk.kPAAAk.....",
            ".....kPAAAk.kPAAAk....",
            ".kkkk.kPAAAk.kPAAAk...",
            ".kAAAk.kPAAAk.kPAAAk..",
            "..kkkkk.kPAAAk.kPAAAk.",
            "kkkkkkk.kPAAAk.kPAAAk.",
            "kPAAAAk.kAAABk.kAAABk.",
            "kkkkkkk.kAAABk.kAAABk.",
            ".kAAAk.kAAABk.kAAABk..",
            ".kkkk.kAAABk.kAAABk...",
            ".....kAAABk.kAAABk....",
            "....kAAABk.kAAABk.....",
            "...kAAABk.kAAABk......",
            "...kkkkk..kkkkk.......");
        return p;
    }

    // White 1 m sprite, tinted and scaled independently from the global day/night palette.
    static Tile LightPool()
    {
        var p = new Tile(48, 48);
        for (int y = 0; y < p.height; y++)
        for (int x = 0; x < p.width; x++)
        {
            float dx = (x - 23.5f) / 24, dy = (y - 23.5f) / 24;
            float a = Mathf.Max(0f, 1f - Mathf.Sqrt(dx * dx + dy * dy));
            p[x, y] = new Color32(255, 255, 255, (byte)(255 * a * a));
        }
        return p;
    }
}
#endif
