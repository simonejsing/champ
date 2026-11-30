namespace Champ.Sim
{
    /// <summary>
    /// 16×16 lair pixels, row 0 = top, AARRGGBB: a mound of grey stones round a black mouth, with
    /// bones strewn in front; or, razed, the same stones knocked flat and scattered.
    /// </summary>
    public static class LairPixels
    {
        public const int Width = 16;
        public const int Height = 16;

        public static uint[] CreateArgb(bool razed)
        {
            var p = new uint[Width * Height];
            uint C(byte r, byte g, byte b) => (uint)(255 << 24 | r << 16 | g << 8 | b);

            var stone = C(104, 100, 96);
            var light = C(140, 136, 128);
            var dark = C(64, 60, 58);
            var mouth = C(14, 10, 10);
            var bone = C(226, 218, 196);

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

            if (razed)
            {
                // Scattered stones and a few bones where the mound stood.
                Fill(2, 10, 4, 11, stone);
                Fill(6, 12, 8, 13, dark);
                Fill(10, 9, 12, 10, stone);
                Fill(11, 13, 13, 14, light);
                Fill(4, 6, 5, 7, dark);
                Fill(9, 5, 10, 6, stone);
                Set(7, 9, bone);
                Set(8, 9, bone);
                Set(13, 7, bone);
                return p;
            }

            // The mound: a rounded heap of stones, lit along its top.
            Fill(3, 4, 12, 13, stone);
            Fill(1, 7, 14, 13, stone);
            Fill(5, 2, 10, 3, stone);
            Fill(5, 2, 10, 2, light);
            Fill(3, 4, 4, 4, light);
            Fill(11, 4, 12, 4, light);
            Fill(1, 13, 14, 13, dark);
            // Stone seams.
            Set(4, 8, dark);
            Set(11, 7, dark);
            Set(7, 4, dark);
            Set(2, 10, dark);
            Set(13, 10, dark);
            // The mouth: an arch of black at the foot of the heap.
            Fill(6, 8, 9, 13, mouth);
            Fill(5, 10, 10, 13, mouth);
            // Bones before it.
            Set(3, 14, bone);
            Set(4, 14, bone);
            Set(5, 15, bone);
            Set(11, 15, bone);
            Set(12, 14, bone);

            return p;
        }
    }
}
