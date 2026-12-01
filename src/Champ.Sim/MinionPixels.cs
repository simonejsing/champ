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
        /// <param name="weapons">
        /// Weapons level its wave set out with. From 1 the pick is a sword: a steel blade, then a
        /// longer one with a red crossguard, then gold-hilted with a bright edge.
        /// </param>
        /// <param name="armour">
        /// Armour level its wave set out with. 1 swaps the cap for a steel helmet; 2 adds
        /// pauldrons and a breastplate; 3 plates it head to boot, plume on top.
        /// </param>
        public static uint[] CreateArgb(bool bearer = false, int weapons = 0, int armour = 0)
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

            var steel = C(196, 204, 216);
            var steelDark = C(120, 128, 142);

            Fill(4, 3, 7, 5, skin);
            Set(5, 4, eye);
            Set(7, 4, eye);
            Fill(3, 6, 8, 9, tunic);
            Fill(3, 8, 8, 8, belt);
            Fill(4, 10, 4, 11, boot);
            Fill(7, 10, 7, 11, boot);
            if (armour <= 0)
            {
                Fill(3, 1, 7, 2, cap);
            }
            else
            {
                // A steel helmet, cheek guards down the sides of the face.
                Fill(3, 1, 8, 2, steel);
                Fill(3, 3, 3, 5, steelDark);
                Fill(8, 3, 8, 4, steelDark);
            }

            if (armour >= 2)
            {
                // Pauldrons and a breastplate over the tunic; the belt still shows.
                Fill(2, 6, 3, 7, steel);
                Fill(8, 6, 9, 7, steel);
                Fill(4, 6, 7, 7, steelDark);
            }

            if (armour >= 3)
            {
                // Full plate: tassets, greaves, and a red plume.
                Fill(3, 9, 8, 9, steelDark);
                Fill(4, 10, 4, 11, steel);
                Fill(7, 10, 7, 11, steel);
                Fill(5, 0, 6, 0, C(210, 50, 50));
            }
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

            if (weapons <= 0)
            {
                // The pick: a haft up past the shoulder, a grey head across its top.
                Fill(9, 2, 9, 8, haft);
                Fill(8, 1, 11, 1, head);
                Set(11, 2, head);
                return p;
            }

            // A sword held up: grip in the hand, a crossguard, the blade pointing skyward.
            var blade = weapons >= 3 ? C(240, 244, 255) : steel;
            var guard = weapons >= 3 ? C(240, 190, 60) : weapons >= 2 ? C(200, 50, 50) : steelDark;
            var tip = weapons >= 2 ? 0 : 2;
            Fill(10, 7, 10, 8, haft);
            Fill(9, 6, 11, 6, guard);
            Fill(10, tip, 10, 5, blade);
            if (weapons >= 3)
                Fill(11, tip + 1, 11, 4, C(255, 236, 150)); // the edge catching the light

            return p;
        }
    }
}
