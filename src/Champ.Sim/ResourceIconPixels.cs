namespace Champ.Sim
{
    /// <summary>
    /// 12×12 resource icons, row 0 = top, AARRGGBB, transparent round the shape: a log for wood,
    /// a grey boulder for stone, a dark ingot for iron, a gold nugget for gold. They mark the way
    /// to each objective and the stockpile counts, so the same picture means the same resource
    /// everywhere.
    /// </summary>
    public static class ResourceIconPixels
    {
        public const int Size = 12;

        public static uint[] CreateArgb(ResourceKind kind)
        {
            var p = new uint[Size * Size];
            uint C(byte r, byte g, byte b) => (uint)(255 << 24 | r << 16 | g << 8 | b);

            void Set(int x, int y, uint c)
            {
                if ((uint)x < Size && (uint)y < Size)
                    p[y * Size + x] = c;
            }

            void Fill(int x0, int y0, int x1, int y1, uint c)
            {
                for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                    Set(x, y, c);
            }

            // A rounded blob: a filled ellipse inside the given box.
            void Blob(int x0, int y0, int x1, int y1, uint c)
            {
                var cx = (x0 + x1) * 0.5f;
                var cy = (y0 + y1) * 0.5f;
                var rx = (x1 - x0) * 0.5f + 0.5f;
                var ry = (y1 - y0) * 0.5f + 0.5f;
                for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    var dx = (x - cx) / rx;
                    var dy = (y - cy) / ry;
                    if (dx * dx + dy * dy <= 1f)
                        Set(x, y, c);
                }
            }

            switch (kind)
            {
                case ResourceKind.Wood:
                {
                    // A log on its side, the cut end facing out with its rings.
                    var bark = C(110, 70, 38);
                    var barkDark = C(72, 44, 24);
                    var cut = C(222, 176, 112);
                    var ring = C(168, 120, 66);
                    Fill(1, 3, 8, 8, bark);
                    Fill(1, 3, 8, 3, barkDark);
                    Fill(1, 8, 8, 8, barkDark);
                    Fill(3, 5, 6, 5, barkDark);
                    Blob(6, 2, 11, 9, barkDark);
                    Blob(7, 3, 10, 8, cut);
                    Blob(8, 4, 9, 7, ring);
                    Set(8, 5, cut);
                    break;
                }

                case ResourceKind.Stone:
                {
                    // A boulder, lit from the top left.
                    Blob(1, 2, 10, 10, C(96, 96, 102));
                    Blob(2, 2, 9, 9, C(146, 146, 152));
                    Blob(3, 3, 6, 5, C(196, 196, 202));
                    Fill(6, 7, 8, 7, C(110, 110, 116)); // a crack
                    Set(5, 8, C(110, 110, 116));
                    break;
                }

                case ResourceKind.Iron:
                {
                    // An ingot: a trapezoid bar, darker sides, a bright top face.
                    var side = C(80, 84, 96);
                    var top = C(150, 156, 172);
                    var shine = C(210, 214, 228);
                    Fill(1, 6, 10, 9, side);
                    Fill(2, 3, 9, 6, top);
                    Fill(1, 9, 10, 9, C(52, 54, 64));
                    Fill(3, 4, 6, 4, shine);
                    Fill(1, 6, 10, 6, C(120, 124, 140));
                    break;
                }

                case ResourceKind.Moonstone:
                {
                    // A pale blue crystal, tall and faceted, lit along its left face.
                    var edge = C(70, 96, 150);
                    var body = C(140, 176, 232);
                    var face = C(200, 224, 255);
                    Fill(4, 2, 7, 10, edge);
                    Fill(5, 1, 6, 1, edge);
                    Fill(5, 2, 7, 10, body);
                    Fill(5, 3, 5, 9, face);
                    Set(6, 1, face);
                    // A smaller shard leaning beside it.
                    Fill(8, 6, 9, 10, edge);
                    Fill(9, 5, 9, 9, body);
                    Fill(2, 7, 3, 10, edge);
                    Fill(3, 8, 3, 10, body);
                    Fill(1, 11, 10, 11, C(52, 64, 90));
                    break;
                }

                case ResourceKind.Ghostcap:
                {
                    // A pale glowing mushroom: a broad cap with spots over a slim stalk.
                    var cap = C(170, 228, 186);
                    var capDark = C(96, 156, 116);
                    var spot = C(236, 255, 240);
                    var stalk = C(214, 222, 200);
                    Blob(1, 1, 10, 6, capDark);
                    Blob(1, 1, 10, 5, cap);
                    Set(3, 3, spot);
                    Set(6, 2, spot);
                    Set(8, 4, spot);
                    Fill(5, 6, 6, 10, stalk);
                    Fill(4, 10, 7, 10, stalk);
                    Fill(3, 11, 8, 11, C(60, 80, 64));
                    break;
                }

                default:
                {
                    // A gold nugget with a glint.
                    Blob(1, 2, 10, 10, C(168, 118, 22));
                    Blob(2, 2, 9, 9, C(232, 182, 48));
                    Blob(3, 3, 6, 6, C(255, 222, 110));
                    Set(4, 4, C(255, 250, 220));
                    Set(8, 1, C(255, 250, 220)); // a sparkle above it
                    Set(7, 1, C(255, 236, 150));
                    Set(9, 1, C(255, 236, 150));
                    Set(8, 0, C(255, 236, 150));
                    break;
                }
            }

            return p;
        }
    }
}
