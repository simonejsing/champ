namespace Champ.Sim
{
    /// <summary>
    /// 8×12 pixels for a torch or brazier flame, row 0 = top, AARRGGBB: a teardrop of fire, red
    /// at the rim, then orange and yellow, a white-hot core low down. The view flickers it.
    /// </summary>
    public static class FlamePixels
    {
        public const int Width = 8;
        public const int Height = 12;

        public static uint[] CreateArgb()
        {
            var p = new uint[Width * Height];
            uint C(byte r, byte g, byte b, byte a = 255) => (uint)(a << 24 | r << 16 | g << 8 | b);
            var rim = C(214, 70, 30, 220);
            var outer = C(250, 140, 40);
            var inner = C(255, 210, 90);
            var core = C(255, 250, 220);

            // Half-widths down the teardrop, from the flickering tip to the round base.
            var half = new[] { 0.5f, 0.8f, 1.2f, 1.6f, 2f, 2.4f, 2.8f, 3.2f, 3.4f, 3.4f, 3f, 2.2f };
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var d = System.MathF.Abs(x + 0.5f - Width * 0.5f);
                var w = half[y];
                if (d > w)
                    continue;
                var depth = d / w;
                uint c = depth > 0.75f ? rim : depth > 0.45f ? outer : y < 6 ? inner : y > 9 ? inner : core;
                if (y < 3 && depth > 0.4f)
                    c = rim;
                p[y * Width + x] = c;
            }

            return p;
        }
    }
}
