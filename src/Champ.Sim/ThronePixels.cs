namespace Champ.Sim
{
    /// <summary>
    /// 16×16 throne pixels, row 0 = top (north), AARRGGBB: seen from above, a tall carved back to
    /// the north, gold-trimmed arms either side of a red cushion, the seat facing the dais opening.
    /// Unlit, like the hero, so it reads in the dark.
    /// </summary>
    public static class ThronePixels
    {
        public const int Width = 16;
        public const int Height = 16;

        public static uint[] CreateArgb()
        {
            var p = new uint[Width * Height];
            uint C(byte r, byte g, byte b) => (uint)(255 << 24 | r << 16 | g << 8 | b);

            var wood = C(92, 58, 34);
            var woodDark = C(58, 36, 22);
            var gold = C(232, 186, 70);
            var goldDark = C(168, 126, 40);
            var cushion = C(170, 34, 44);
            var cushionLight = C(206, 62, 70);
            var gem = C(90, 170, 240);

            void Set(int x, int y, uint c)
            {
                if ((uint)x < Width && (uint)y < Height)
                    p[y * Width + x] = c;
            }

            void Fill(int x0, int y0, int x1, int y1, uint c)
            {
                for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                    Set(x, y, c);
            }

            // The back: a dark frame round carved wood, three gold points along its crown.
            Fill(1, 1, 14, 5, woodDark);
            Fill(2, 2, 13, 4, wood);
            Set(3, 0, gold);
            Fill(7, 0, 8, 0, gold);
            Set(12, 0, gold);
            Fill(2, 1, 13, 1, goldDark);
            Fill(7, 2, 8, 3, gem);

            // Arms down either side, capped in gold at the front.
            Fill(1, 6, 3, 14, woodDark);
            Fill(12, 6, 14, 14, woodDark);
            Fill(2, 6, 2, 13, wood);
            Fill(13, 6, 13, 13, wood);
            Fill(1, 14, 3, 15, gold);
            Fill(12, 14, 14, 15, gold);

            // The seat: a red cushion with a lighter crown, gold piping along its front edge.
            Fill(4, 6, 11, 14, cushion);
            Fill(5, 7, 10, 9, cushionLight);
            Fill(4, 15, 11, 15, goldDark);

            return p;
        }
    }
}
