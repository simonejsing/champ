namespace Champ.Sim
{
    /// <summary>
    /// 16×16 pixels for the props, seen from straight above, row 0 = top, AARRGGBB, transparent
    /// round the shape: tree crowns, boulders, ore, moonstone crystals and ghostcap mushrooms.
    /// Each kind has <see cref="Variants"/> looks so a scatter of them does not read as stamped.
    /// Drawn on the top of each prop's block, lit like the ground, so they sit in the torchlight.
    /// </summary>
    public static class PropPixels
    {
        public const int Size = 16;
        public const int Variants = 2;

        public static uint[] CreateArgb(PropKind kind, int variant)
        {
            var p = new uint[Size * Size];
            uint C(byte r, byte g, byte b, byte a = 255) => (uint)(a << 24 | r << 16 | g << 8 | b);
            var seed = (uint)kind * 31u + (uint)variant * 7u + 3u;

            uint Hash(int x, int y)
            {
                var h = (uint)(x * 374761393 + y * 668265263) + seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }

            void Set(int x, int y, uint c)
            {
                if ((uint)x < Size && (uint)y < Size)
                    p[y * Size + x] = c;
            }

            // A filled blob: a circle stretched and wobbled by the hash, so no two read the same.
            void Blob(float cx, float cy, float rx, float ry, uint dark, uint mid, uint light, float wobble)
            {
                for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var dx = (x + 0.5f - cx) / rx;
                    var dy = (y + 0.5f - cy) / ry;
                    var d = dx * dx + dy * dy;
                    var edge = 1f + ((Hash(x, y) & 0xFF) / 255f - 0.5f) * wobble;
                    if (d > edge)
                        continue;
                    // Lit from the top-left: lighter towards it, darker at the far rim.
                    var shade = -dx * 0.5f - dy * 0.5f;
                    var c = d > edge * 0.72f && shade < 0.1f ? dark : shade > 0.25f ? light : mid;
                    Set(x, y, c);
                }
            }

            switch (kind)
            {
                case PropKind.Tree:
                {
                    // A round crown of leaves, clumped, with a darker underside.
                    var dark = C(24, 52, 22);
                    var mid = C(40, 86, 34);
                    var light = C(70, 124, 52);
                    Blob(8f, 8.5f, 7.4f, 7.2f, dark, mid, light, 0.5f);
                    // Clumps of leaves catching the light.
                    var clumps = variant == 0
                        ? new[] { (5, 5), (9, 4), (4, 9), (10, 9), (7, 7) }
                        : new[] { (6, 4), (10, 6), (5, 8), (8, 11), (11, 10) };
                    foreach (var (x, y) in clumps)
                    {
                        Set(x, y, light);
                        Set(x + 1, y, light);
                        Set(x, y + 1, mid);
                        Set(x + 1, y + 1, dark);
                    }

                    break;
                }

                case PropKind.Rock:
                {
                    Blob(8f, 8.5f, 7f, variant == 0 ? 6f : 6.8f, C(70, 68, 66), C(112, 110, 106), C(152, 150, 144), 0.35f);
                    // A crack across it.
                    for (var i = 0; i < 6; i++)
                        Set(5 + i, 9 - i / 2 + variant, C(58, 56, 54));
                    break;
                }

                case PropKind.IronOre:
                {
                    Blob(8f, 8.5f, 7f, 6.5f, C(54, 46, 44), C(88, 78, 74), C(118, 108, 102), 0.35f);
                    // Rusty seams of ore.
                    var rust = C(166, 76, 44);
                    var bright = C(204, 112, 66);
                    for (var i = 0; i < 7; i++)
                    {
                        Set(3 + i, 6 + (i + variant) % 3, rust);
                        Set(6 + i % 4, 10 + i / 4, rust);
                    }

                    Set(5, 7, bright);
                    Set(9, 11, bright);
                    break;
                }

                case PropKind.GoldOre:
                {
                    Blob(8f, 8.5f, 7f, 6.5f, C(60, 54, 46), C(96, 88, 76), C(126, 118, 104), 0.35f);
                    // Nuggets of gold glinting in the rock.
                    var gold = C(232, 184, 60);
                    var glint = C(255, 236, 150);
                    var nuggets = variant == 0
                        ? new[] { (5, 6), (9, 5), (7, 9), (11, 10), (4, 11) }
                        : new[] { (6, 5), (10, 7), (5, 9), (9, 11) };
                    foreach (var (x, y) in nuggets)
                    {
                        Set(x, y, gold);
                        Set(x + 1, y, gold);
                        Set(x, y + 1, gold);
                        Set(x, y, glint);
                    }

                    break;
                }

                case PropKind.Moonstone:
                {
                    // A cluster of pale crystals, each a pointed shard lit along one face.
                    var dark = C(70, 96, 150);
                    var mid = C(140, 170, 230);
                    var light = C(222, 236, 255);
                    var shards = variant == 0
                        ? new[] { (7, 2, 13), (4, 5, 12), (11, 4, 12), (9, 7, 14) }
                        : new[] { (8, 1, 13), (5, 4, 13), (11, 6, 14) };
                    foreach (var (x, top, bottom) in shards)
                    {
                        for (var y = top; y <= bottom; y++)
                        {
                            var w = (y - top) / 3;
                            for (var dx = -w; dx <= w && dx <= 1; dx++)
                                Set(x + dx, y, dx < 0 ? light : dx == 0 ? mid : dark);
                        }
                    }

                    break;
                }

                case PropKind.Ghostcap:
                {
                    // Pale mushroom caps, round, with dark gills showing at the rim and spots.
                    var rim = C(120, 140, 120);
                    var cap = C(200, 228, 204);
                    var glow = C(236, 255, 236);
                    var caps = variant == 0
                        ? new[] { (6f, 6f, 4.5f), (11f, 10f, 3.5f), (4f, 12f, 2.5f) }
                        : new[] { (8f, 7f, 5f), (4f, 12f, 3f) };
                    foreach (var (cx, cy, r) in caps)
                        Blob(cx, cy, r, r, rim, cap, glow, 0.1f);
                    Set(5, 5, C(150, 176, 154));
                    Set(7, 7, C(150, 176, 154));
                    break;
                }
            }

            return p;
        }
    }
}
