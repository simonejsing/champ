#nullable enable

using System;

namespace Champ.Sim
{
    public sealed partial class CastleWorld
    {
        /// <summary>
        /// The rally: while the Gloam fights, every wave that still has its light drops its work and
        /// marches to the arena, wherever it was, and new waves go straight there from the gate.
        /// Called to arms, rallied minions stop wearing down. Lit lanterns take posts round the
        /// ring's inside edge, spread out so one snuff cannot reach them all; the rest fall on the
        /// Gloam. When the fight ends -- slain, or reset because the hero left -- they go back to
        /// their lanes and their work.
        /// </summary>
        public bool Rallying => Gloam.Alive && Gloam.State == GloamState.Fight;

        // Where a rallying minion turns off its lane into the wilds: far enough out that the way on
        // clears the keep, short of the clearing's props.
        const float RallyTurnOffMin = 35f;
        const float RallyTurnOffBeforeEnd = 14f;

        /// <summary>Just outside the arena's gate, on the keep side: where rallying waves gather to go in.</summary>
        public static Vec2 ArenaGate => ArenaCenter + new Vec2(-1f, -1f).Normalized() * (ArenaRadius + 3f);

        // Just inside the gate.
        static Vec2 ArenaGateIn => ArenaCenter + new Vec2(-1f, -1f).Normalized() * (ArenaRadius - 3f);

        // Two ways round the north-east moonglade (and its trolls) to the gate: over its top for
        // waves from the north and west, round its east side for the rest.
        static readonly Vec2 ApproachNorth = new Vec2(72f, 98f);
        static readonly Vec2 ApproachEast = new Vec2(98f, 72f);

        // How many waves have rallied, turning each one's lantern posts round the ring a golden
        // angle from the last, so successive waves' lanterns spread out.
        int _rallies;
        bool _wasRallying;

        /// <summary>
        /// The way a rallying minion walks, leg by leg: back to its lane's turn-off, round the
        /// moonglade, to the gate, and in. Leg 4 is the arena itself. Going home walks it backwards.
        /// </summary>
        Vec2 RallyPoint(Minion m, int leg) => leg switch
        {
            0 => m.RallyExit,
            1 => (m.RallyExit - ApproachNorth).LengthSquared <= (m.RallyExit - ApproachEast).LengthSquared
                ? ApproachNorth
                : ApproachEast,
            2 => ArenaGate,
            _ => ArenaGateIn,
        };

        const int InArenaLeg = 4;

        void AnnounceRally()
        {
            var rallying = Rallying;
            if (rallying == _wasRallying)
                return;
            _wasRallying = rallying;
            var anyone = false;
            for (var w = 0; w < _waves.Count && !anyone; w++)
                anyone = !_waves[w].Lost;
            if (!anyone)
                return;
            _announcements.Add(rallying ? "Every wave rallies to the Gloam's arena" : "The waves go back to work");
        }

        // A minion answering the call: it walks back to its lane's turn-off first, unless it was
        // already on its way home from an earlier rally, when it simply turns round.
        void StartRally(Minion m)
        {
            if (m.State != MinionState.Returning)
            {
                m.RallyLeg = 0;
                m.RallyExit = LanePoint(m.Wave.Lane, LaneAlong(m.Wave.Lane, m.Position));
            }

            if (float.IsNaN(m.Wave.RallyAngle))
                m.Wave.RallyAngle = _rallies++ * 2.39996f;
            m.State = MinionState.Rallying;
        }

        void TickRally(Minion m, float dt)
        {
            if (m.RallyLeg < InArenaLeg && InArena(m.Position))
                m.RallyLeg = InArenaLeg;
            if (m.RallyLeg < InArenaLeg)
            {
                if (WalkTo(m, RallyPoint(m, m.RallyLeg), dt, 0.6f))
                    m.RallyLeg++;
                return;
            }

            // In the arena: a lit lantern holds its post at the edge, out of the way; the rest
            // fall on the Gloam.
            if (m.Lit)
            {
                WalkTo(m, LanternPost(m), dt, 0.3f);
                return;
            }

            FightGloam(m, dt);
        }

        // The rally over: back the way it came, then down its lane to work as if newly arrived.
        void TickReturn(Minion m, float dt)
        {
            if (m.RallyLeg > 0)
            {
                if (WalkTo(m, RallyPoint(m, m.RallyLeg - 1), dt, 0.6f))
                    m.RallyLeg--;
                return;
            }

            m.Along = LaneAlong(m.Wave.Lane, m.Position);
            m.State = MinionState.Marching;
        }

        /// <summary>
        /// Where lantern-bearer <paramref name="m"/> stands in the arena: on a ring just inside the
        /// wall, its wave's bearers spread evenly round it, so a wave with more lights is harder to
        /// snuff out entirely.
        /// </summary>
        internal Vec2 LanternPost(Minion m)
        {
            var angle = m.Wave.RallyAngle + 2f * MathF.PI * m.BearerOrdinal / Math.Max(1, m.Wave.BearerCount);
            return ArenaCenter + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * (ArenaRadius - 2f);
        }

        void FightGloam(Minion m, float dt)
        {
            var g = Gloam;
            var reach = g.Half + Balance.MinionHalf + Balance.MinionAttackRange;
            if ((g.Position - m.Position).Length > reach)
            {
                WalkTo(m, g.Position, dt, reach - Balance.MinionAttackRange * 0.5f);
                return;
            }

            if (m.AttackCooldown > 0f)
                return;
            m.AttackCooldown = Balance.MinionAttackInterval;
            HurtGloam(Balance.MinionDamageAt(m.Wave.WeaponLevel) * Balance.RallyDamageBonus *
                      (m.Wave.Formation == Formation.Wedge ? Balance.WedgeDamageBonus : 1f), byMinion: true);
        }

        // Steps towards target, edging round whatever it walks into head-on. True once within near.
        bool WalkTo(Minion m, Vec2 target, float dt, float near)
        {
            var to = target - m.Position;
            var distance = to.Length;
            if (distance <= near)
                return true;
            var step = MathF.Min(Balance.MinionSpeed * dt, distance);
            m.Position = StepRound(m.Position, to * (1f / distance), step, Balance.MinionHalf);
            return (target - m.Position).Length <= near;
        }

        /// <summary>
        /// Moves a body by <paramref name="step"/> along unit <paramref name="dir"/>, sliding like
        /// <see cref="Move"/>; walked into something head-on, it edges round it, always the same
        /// way, rather than stand pressed against it.
        /// </summary>
        Vec2 StepRound(Vec2 from, Vec2 dir, float step, float half)
        {
            var to = Move(from, dir * step, half);
            if ((to - from).Length < step * 0.25f)
                to = Move(from, new Vec2(-dir.Y, dir.X) * step, half);
            return to;
        }

        /// <summary>Distance along <paramref name="lane"/> from its start to the point level with <paramref name="at"/>.</summary>
        float LaneAlong(int lane, Vec2 at)
        {
            var start = LaneStart(lane);
            var dir = (Objectives[lane].Center - start).Normalized();
            var off = at - start;
            return off.X * dir.X + off.Y * dir.Y;
        }

        // The point on lane's line at along, clamped to where a rally can turn off it.
        Vec2 LanePoint(int lane, float along)
        {
            var start = LaneStart(lane);
            var end = Objectives[lane].Center;
            var length = (end - start).Length;
            var clamped = Math.Clamp(along, RallyTurnOffMin, length - RallyTurnOffBeforeEnd);
            return start + (end - start) * (clamped / length);
        }
    }
}
