namespace Champ.Sim
{
    /// <summary>
    /// 12×12 minion pixels, row 0 = top, AARRGGBB: a small worker in the hero's blue, cap on,
    /// pick over the shoulder. Unlit, like the hero, so a file of them reads in the dark.
    /// </summary>
    public static class MinionPixels
    {
        public const int Width = 12;
        public const int Height = 12;

        /// <param name="bearer">
        /// Draw the wave's light bearer: a lantern held out in place of the pick.
        /// </param>
        public static uint[] CreateArgb(bool bearer = false)
        {
            var p = new uint[Width * Height];
            uint C(byte r, byte g, byte b) => (uint)(255 << 24 | r << 16 | g << 8 | b);

            var skin = C(226, 190, 150);
            var cap = C(170, 120, 60);
            var tunic = C(60, 120, 200);
            var belt = C(62, 42, 28);
            var boot = C(48, 32, 24);
            var eye = C(24, 24, 28);
            var haft = C(120, 84, 50);
            var head = C(170, 176, 186);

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

            Fill(3, 1, 7, 2, cap);
            Fill(4, 3, 7, 5, skin);
            Set(5, 4, eye);
            Set(7, 4, eye);
            Fill(3, 6, 8, 9, tunic);
            Fill(3, 8, 8, 8, belt);
            Fill(4, 10, 4, 11, boot);
            Fill(7, 10, 7, 11, boot);
            if (bearer)
            {
                // The lantern: held out at arm's length, a dark frame round a bright flame.
                var frame = C(60, 48, 36);
                var flame = C(255, 220, 120);
                Fill(9, 6, 9, 7, haft);
                Fill(9, 7, 11, 11, frame);
                Fill(10, 8, 10, 10, flame);
                Set(10, 6, frame);
                return p;
            }

            // The pick: a haft up past the shoulder, a grey head across its top.
            Fill(9, 2, 9, 8, haft);
            Fill(8, 1, 11, 1, head);
            Set(11, 2, head);

            return p;
        }
    }
}
