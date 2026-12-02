namespace Champ.Sim
{
    /// <summary>
    /// 16×16 Mossback Troll pixels, row 0 = top, AARRGGBB, facing right. A hunched grey-green
    /// hulk with moss growing down its back, long arms, a knotted club, and pale eyes that show
    /// in the dark.
    /// </summary>
    public static class TrollPixels
    {
        public const int Width = 16;
        public const int Height = 16;

        public static uint[] CreateArgb()
        {
            var p = new uint[Width * Height];
            uint C(byte r, byte g, byte b) => (uint)(255 << 24 | r << 16 | g << 8 | b);

            var hide = C(96, 110, 92);
            var hideDark = C(64, 74, 62);
            var moss = C(58, 104, 46);
            var mossLight = C(92, 140, 64);
            var eye = C(220, 236, 170);
            var tooth = C(232, 224, 196);
            var club = C(104, 74, 46);
            var clubDark = C(66, 46, 30);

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

            // Hunched body: broad shoulders, the head slung low and forward of them.
            Fill(2, 4, 10, 12, hide);
            Fill(3, 3, 9, 3, hide);
            Fill(2, 11, 10, 12, hideDark);
            // Moss down the back, ragged at its edge.
            Fill(2, 3, 6, 8, moss);
            Fill(3, 2, 5, 2, moss);
            Set(3, 4, mossLight);
            Set(5, 6, mossLight);
            Set(2, 9, moss);
            Set(4, 9, moss);
            // Head with a heavy brow, pale eyes and a tusk.
            Fill(9, 5, 12, 8, hide);
            Fill(9, 5, 12, 5, hideDark);
            Set(11, 6, eye);
            Set(12, 8, tooth);
            // Thick legs.
            Fill(3, 13, 4, 15, hideDark);
            Fill(8, 13, 9, 15, hideDark);
            // A long arm reaching forward to the club, which rises up past the head.
            Fill(10, 9, 12, 10, hide);
            Fill(13, 3, 14, 11, club);
            Fill(13, 1, 15, 4, clubDark);
            Set(14, 2, club);

            return p;
        }
    }
}
