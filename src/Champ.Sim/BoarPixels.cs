namespace Champ.Sim
{
    /// <summary>
    /// 16×16 Bristleboar pixels, row 0 = top, AARRGGBB, facing right. A heavy brown body under a
    /// dark bristled ridge, pale tusks, and small red eyes that show in the dark.
    /// </summary>
    public static class BoarPixels
    {
        public const int Width = 16;
        public const int Height = 16;

        public static uint[] CreateArgb()
        {
            var p = new uint[Width * Height];
            uint C(byte r, byte g, byte b) => (uint)(255 << 24 | r << 16 | g << 8 | b);

            var hide = C(112, 76, 50);
            var bristle = C(58, 38, 26);
            var snout = C(150, 108, 84);
            var hoof = C(40, 28, 20);
            var tusk = C(240, 232, 210);
            var eye = C(255, 70, 50);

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

            // Barrel body, taller at the shoulders than the rump.
            Fill(1, 6, 11, 12, hide);
            Fill(2, 5, 10, 5, hide);
            // Bristled ridge along the back, ragged at the top.
            Fill(2, 4, 10, 5, bristle);
            Set(3, 3, bristle);
            Set(5, 3, bristle);
            Set(7, 3, bristle);
            Set(9, 3, bristle);
            // Stubby tail.
            Set(0, 6, bristle);
            // Head, low and forward, with a pale snout.
            Fill(11, 6, 14, 11, hide);
            Fill(14, 8, 15, 11, snout);
            Set(12, 7, eye);
            // Tusks curling up from the jaw.
            Set(14, 12, tusk);
            Set(15, 11, tusk);
            Set(13, 12, tusk);
            // Short legs.
            Fill(2, 13, 3, 14, hoof);
            Fill(9, 13, 10, 14, hoof);

            return p;
        }
    }
}
