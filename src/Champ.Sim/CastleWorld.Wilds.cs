#nullable enable

using System;
using System.Collections.Generic;

namespace Champ.Sim
{
    public sealed partial class CastleWorld
    {
        /// <summary>
        /// Distance from the keep's centre to each wild spot's centre along both axes: one spot in
        /// each quarter of the wilds, on the diagonal between two lanes and well clear of both.
        /// </summary>
        public const float WildSpotDistance = 72f;

        /// <summary>Side of each square wild clearing.</summary>
        public const float WildSpotSize = 16f;

        /// <summary>
        /// Rare-resource clearings out in the wilds, off every lane: Moonstone in the two
        /// northern quarters, Ghostcap in the two southern ones. Only the hero gathers here --
        /// no lane leads to them, so no minion wave does -- and only once the troll camp on the
        /// spot is beaten. Order: north-west, north-east, south-west, south-east.
        /// </summary>
        public IReadOnlyList<Objective> WildSpots { get; }

        static List<Objective> BuildWildSpots()
        {
            const float d = WildSpotDistance;
            const float half = WildSpotSize * 0.5f;
            Aabb At(float sx, float sy) => new Aabb(sx * d - half, sy * d - half, WildSpotSize, WildSpotSize);
            return new List<Objective>
            {
                new("North-west Moonglade", ResourceKind.Moonstone, At(-1f, 1f), SurfaceKind.Moonglade, PropKind.Moonstone),
                new("North-east Moonglade", ResourceKind.Moonstone, At(1f, 1f), SurfaceKind.Moonglade, PropKind.Moonstone),
                new("South-west Mire", ResourceKind.Ghostcap, At(-1f, -1f), SurfaceKind.Mire, PropKind.Ghostcap),
                new("South-east Mire", ResourceKind.Ghostcap, At(1f, -1f), SurfaceKind.Mire, PropKind.Ghostcap),
            };
        }

        /// <summary>
        /// Index into <see cref="WildSpots"/> of the clearing the hero stands in, or -1 outside
        /// them all.
        /// </summary>
        public int HeroWild
        {
            get
            {
                for (var i = 0; i < WildSpots.Count; i++)
                {
                    var a = WildSpots[i].Area;
                    if (Hero.X >= a.Left && Hero.X <= a.Right && Hero.Y >= a.Bottom && Hero.Y <= a.Top)
                        return i;
                }

                return -1;
            }
        }

        /// <summary>The camp on wild spot <paramref name="wild"/>, while it stands; null once beaten.</summary>
        public Camp? WildGuard(int wild)
        {
            for (var i = 0; i < Camps.Count; i++)
            {
                if (Camps[i].Wild == wild && !Camps[i].Cleared)
                    return Camps[i];
            }

            return null;
        }

        /// <summary>The camp that lives on wild spot <paramref name="wild"/>, standing or not.</summary>
        public Camp WildCamp(int wild)
        {
            for (var i = 0; i < Camps.Count; i++)
            {
                if (Camps[i].Wild == wild)
                    return Camps[i];
            }

            throw new ArgumentOutOfRangeException(nameof(wild));
        }

        // A troll camp in the middle of each wild spot, its lair behind it on the far side from
        // the keep. The wilds are open ground, so these are never warded.
        static void AddWildCamps(List<Camp> camps, IReadOnlyList<Objective> spots)
        {
            for (var i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                var dir = s.Center.Normalized();
                var members = s.Resource == ResourceKind.Moonstone ? Balance.MoonstoneCamp : Balance.GhostcapCamp;
                camps.Add(new Camp(s.Name + " Trolls", s.Center, objective: -1, members,
                    new Lair(s.Center + dir * LairOffset, LairHalf, Balance.WildLairHealth), Balance.WildRespawnTime,
                    wild: i));
            }
        }

        // A ring of the spot's own props round its edge: crystals in a moonglade, mushroom clumps
        // in a mire. The middle stays open for the camp and its lair, and a gap on every side
        // keeps the spot open from any direction across the wilds.
        static void AddWildProps(List<Prop> props, IReadOnlyList<Objective> spots)
        {
            const float spacing = 2.6f;
            for (var i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                var c = s.Center;
                var a = s.Area;
                var cell = 0;
                for (var y = a.Bottom + 1.5f; y <= a.Top - 1.5f; y += spacing)
                for (var x = a.Left + 1.5f; x <= a.Right - 1.5f; x += spacing)
                {
                    cell++;
                    var h = Hash(cell, i, 113u);
                    var px = x + ((h & 0xFF) / 255f - 0.5f) * 1.2f;
                    var py = y + (((h >> 8) & 0xFF) / 255f - 0.5f) * 1.2f;
                    var off = new Vec2(px - c.X, py - c.Y);
                    if (off.Length < 6f)
                        continue;
                    if (MathF.Abs(off.X) < 2.5f || MathF.Abs(off.Y) < 2.5f)
                        continue;
                    if ((h >> 16) % 3 == 0)
                        continue;
                    var size = PropSize(s.Props) * (0.8f + ((h >> 20) & 0xFF) / 255f * 0.4f);
                    props.Add(new Prop(new Aabb(px - size * 0.5f, py - size * 0.5f, size, size), s.Props));
                }
            }
        }

        // The hero's gathering site this tick, if any: an unguarded objective clearing or a
        // beaten wild spot, with what it yields and how long a swing takes there.
        bool GatherSite(out ResourceKind kind, out float swingTime)
        {
            var objective = HeroObjective;
            if (objective >= 0 && GuardingCamp(objective) == null)
            {
                kind = Objectives[objective].Resource;
                swingTime = Balance.HeroGatherTime;
                return true;
            }

            var wild = HeroWild;
            if (wild >= 0 && WildGuard(wild) == null)
            {
                kind = WildSpots[wild].Resource;
                swingTime = Balance.WildGatherTime;
                return true;
            }

            kind = default;
            swingTime = 0f;
            return false;
        }

        /// <summary>How far through the current gathering swing the hero is, 0 to 1; null when not gathering.</summary>
        public float? GatherFraction =>
            Gather is float swing && GatherSite(out _, out var time) ? swing / time : (float?)null;
    }
}
