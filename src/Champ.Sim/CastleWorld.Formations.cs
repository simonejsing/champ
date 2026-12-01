#nullable enable

using System;

namespace Champ.Sim
{
    /// <summary>How a wave arranges itself on the march.</summary>
    public enum Formation
    {
        /// <summary>Single file, bearers in the middle. Known from the start.</summary>
        Line,

        /// <summary>
        /// A V with the bearers inside it. Its minions hit harder:
        /// <see cref="Balance.WedgeDamageBonus"/>.
        /// </summary>
        Wedge,

        /// <summary>
        /// A ring round the bearers. The bearers, walled in, take less from every blow:
        /// <see cref="Balance.RingBearerArmour"/>.
        /// </summary>
        Ring
    }

    public sealed partial class CastleWorld
    {
        static readonly int FormationCount = Enum.GetValues(typeof(Formation)).Length;

        readonly bool[] _researched = NewResearched();

        static bool[] NewResearched()
        {
            var r = new bool[FormationCount];
            r[(int)Formation.Line] = true;
            return r;
        }

        /// <summary>The formation waves set out in from now on. Waves already out keep theirs.</summary>
        public Formation ChosenFormation { get; private set; } = Formation.Line;

        /// <summary>Whether <paramref name="formation"/> has been researched; Line always is.</summary>
        public bool Researched(Formation formation) => _researched[(int)formation];

        public bool CanResearch(Formation formation)
        {
            if (Researched(formation))
                return false;
            foreach (var c in Balance.FormationCost(formation))
            {
                if (Stockpile[c.Kind] < c.Amount)
                    return false;
            }

            return true;
        }

        /// <summary>Researches <paramref name="formation"/> if the stockpile covers it. Researching does not choose it.</summary>
        public bool Research(Formation formation)
        {
            if (!CanResearch(formation))
                return false;
            foreach (var c in Balance.FormationCost(formation))
                Stockpile.Add(c.Kind, -c.Amount);
            _researched[(int)formation] = true;
            return true;
        }

        /// <summary>Chooses a researched formation for every wave sent from now on.</summary>
        public bool Choose(Formation formation)
        {
            if (!Researched(formation))
                return false;
            ChosenFormation = formation;
            return true;
        }

        /// <summary>
        /// Where each place in a wave of <paramref name="bearer"/>.Length stands on the march:
        /// metres along the lane from the front (zero or less) and metres to the side of it.
        /// Bearers take the sheltered places -- inside the V, the middle of the ring -- and every
        /// side offset stays inside the lane's width, which the layout keeps clear.
        /// </summary>
        internal static (float Along, float Lateral)[] FormationSlots(Formation formation, bool[] bearer)
        {
            const float maxLateral = LaneHalfWidth - 0.4f;
            var s = Balance.MinionSpacing;
            var size = bearer.Length;
            var slots = new (float, float)[size];
            if (formation == Formation.Line)
            {
                for (var i = 0; i < size; i++)
                    slots[i] = (-i * s, 0f);
                return slots;
            }

            var bearers = 0;
            for (var i = 0; i < size; i++)
                if (bearer[i])
                    bearers++;
            var others = size - bearers;

            var k = 0; // places taken by the rest
            var j = 0; // places taken by bearers
            if (formation == Formation.Wedge)
            {
                for (var i = 0; i < size; i++)
                {
                    if (bearer[i])
                    {
                        // Down the middle of the V, behind its tip.
                        slots[i] = (-(j + 1) * s, 0f);
                        j++;
                    }
                    else
                    {
                        // The tip, then a pair a row further back and further out each time.
                        var row = (k + 1) / 2;
                        var side = k % 2 == 1 ? 1f : -1f;
                        slots[i] = (-row * s, k == 0 ? 0f : side * MathF.Min(row * 0.6f, maxLateral));
                        k++;
                    }
                }

                return slots;
            }

            // Ring: the rest evenly round a circle, the bearers side by side in its middle.
            var radius = Math.Clamp(others * s / (2f * MathF.PI), 1f, maxLateral);
            for (var i = 0; i < size; i++)
            {
                if (bearer[i])
                {
                    slots[i] = (-radius, (j - (bearers - 1) * 0.5f) * 0.6f);
                    j++;
                }
                else
                {
                    var angle = 2f * MathF.PI * k / MathF.Max(1, others);
                    slots[i] = (-radius + radius * MathF.Cos(angle), radius * MathF.Sin(angle));
                    k++;
                }
            }

            return slots;
        }
    }
}
