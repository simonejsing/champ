namespace Champ.Sim
{
    /// <summary>
    /// 16×16 Gloomwolf pixels, row 0 = top, AARRGGBB, facing right. Slate fur that sinks into the
    /// night, and eyes bright enough to give the pack away before the hero's light reaches it.
    /// </summary>
    public static class WolfPixels
    {
        public const int Width = 16;
        public const int Height = 16;

        public static uint[] CreateArgb()
        {
            var p = new uint[Width * Height];
            uint C(byte r, byte g, byte b) => (uint)(255 << 24 | r << 16 | g << 8 | b);

            var fur = C(78, 84, 104);
            var dark = C(46, 50, 64);
            var belly = C(118, 124, 140);
            var eye = C(255, 214, 90);
            var fang = C(236, 232, 220);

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

            // Tail, raised behind.
            Fill(0, 5, 1, 6, dark);
            Fill(1, 6, 2, 7, fur);
            // Body, with a pale belly and a dark ridge along the back.
            Fill(2, 7, 11, 11, fur);
            Fill(3, 6, 10, 6, dark);
            Fill(4, 10, 10, 11, belly);
            // Legs.
            Fill(3, 12, 3, 14, dark);
            Fill(5, 12, 5, 14, dark);
            Fill(9, 12, 9, 14, dark);
            Fill(11, 12, 11, 14, dark);
            // Head and snout, ears up.
            Fill(10, 4, 14, 8, fur);
            Fill(14, 6, 15, 8, fur);
            Set(11, 3, dark);
            Set(12, 2, dark);
            Set(12, 3, dark);
            Set(13, 3, dark);
            Set(15, 6, dark); // nose
            Set(12, 5, eye);
            Set(13, 5, eye);
            Set(14, 9, fang);

            return p;
        }
    }
}
