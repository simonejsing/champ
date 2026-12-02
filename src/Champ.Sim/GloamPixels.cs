namespace Champ.Sim
{
    /// <summary>
    /// 24×24 pixels for the Gloam, row 0 = top, AARRGGBB, facing right: a hulking shadow beast,
    /// near-black violet with a ragged smoky edge, swept-back horns, a pale maw and cold white
    /// eyes. Drawn unlit, so it reads as a darker shape against the night with its eyes burning.
    /// </summary>
    public static class GloamPixels
    {
        public const int Width = 24;
        public const int Height = 24;

        public static uint[] CreateArgb()
        {
            var p = new uint[Width * Height];
            uint C(byte r, byte g, byte b, byte a = 255) => (uint)(a << 24 | r << 16 | g << 8 | b);

            var body = C(30, 20, 44);
            var bodyLight = C(56, 38, 80);
            var smoke = C(44, 30, 64, 150);
            var horn = C(120, 110, 132);
            var eye = C(236, 240, 255);
            var glow = C(150, 170, 255);
            var maw = C(170, 60, 90);
            var fang = C(226, 222, 230);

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

            // A smoky ragged halo round the whole shape, so its edge never quite settles.
            for (var y = 4; y <= 21; y++)
            for (var x = 1; x <= 21; x++)
            {
                var h = (uint)(x * 73856093 ^ y * 19349663);
                if (h % 3 == 0)
                    Set(x, y, smoke);
            }

            // The body: a great hunched mass, higher at the shoulders.
            Fill(3, 9, 17, 19, body);
            Fill(5, 7, 15, 8, body);
            Fill(7, 6, 13, 6, body);
            // A sheen along the back.
            Fill(6, 8, 13, 9, bodyLight);
            Fill(8, 7, 11, 7, bodyLight);
            // Tattered tail of smoke trailing behind.
            Fill(0, 12, 2, 14, smoke);
            Fill(1, 15, 3, 16, body);

            // The head, thrust forward and low.
            Fill(15, 9, 21, 15, body);
            Fill(17, 8, 20, 8, body);
            // Horns sweeping back over the shoulders.
            Fill(15, 5, 16, 8, horn);
            Fill(13, 3, 15, 4, horn);
            Set(12, 3, horn);
            Fill(19, 5, 19, 7, horn);
            Set(18, 4, horn);
            // Eyes, with a cold glow round them.
            Fill(18, 10, 20, 11, glow);
            Set(19, 10, eye);
            Set(20, 10, eye);
            // The maw, open, with fangs.
            Fill(18, 13, 22, 14, maw);
            Set(19, 12, fang);
            Set(21, 12, fang);
            Set(20, 15, fang);
            Set(22, 15, fang);

            // Legs: thick, clawed.
            Fill(4, 20, 6, 22, body);
            Fill(13, 20, 15, 22, body);
            Set(7, 22, horn);
            Set(16, 22, horn);

            return p;
        }
    }
}
