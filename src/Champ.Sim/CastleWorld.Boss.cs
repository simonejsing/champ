#nullable enable

using System;
using System.Collections.Generic;

namespace Champ.Sim
{
    public sealed partial class CastleWorld
    {
        /// <summary>
        /// The middle of the ruined arena, out in the north-east corner of the wilds beyond the
        /// north-east moonglade: the furthest place from the keep that is not a lane's end.
        /// </summary>
        public static readonly Vec2 ArenaCenter = new Vec2(106f, 106f);

        /// <summary>Radius of the arena's broken ring of wall. Inside it, the Gloam fights.</summary>
        public const float ArenaRadius = 14f;

        /// <summary>The arena's floor: a square of old flagstones under the ring.</summary>
        public static Aabb ArenaFloor => new Aabb(ArenaCenter.X - ArenaRadius - 2f, ArenaCenter.Y - ArenaRadius - 2f,
            (ArenaRadius + 2f) * 2f, (ArenaRadius + 2f) * 2f);

        /// <summary>
        /// The ruins: what is left of the arena's wall -- a ring of fallen blocks with a wide gap
        /// facing the keep and smaller ones round the rest -- and four broken pillars inside it,
        /// cover from a lunge. Solid, like walls.
        /// </summary>
        public IReadOnlyList<Aabb> Ruins { get; }

        public Gloam Gloam { get; }

        /// <summary>Whether the hero has come within sight of the arena: from then on the minimap shows it.</summary>
        public bool ArenaFound { get; private set; }

        /// <summary>
        /// Seconds the hero's own light stays smothered by the Gloam's snuff; zero when it burns.
        /// The view dims it; nothing else depends on it.
        /// </summary>
        public float HeroLightOut { get; private set; }

        // Seconds each torch stays out after a snuff; zero while it burns.
        float[] _torchOut = Array.Empty<float>();

        /// <summary>Whether torch <paramref name="i"/> (index into <see cref="Torches"/>) is burning.</summary>
        public bool TorchLit(int i) => _torchOut[i] <= 0f;

        static List<Aabb> BuildRuins()
        {
            var ruins = new List<Aabb>();
            const float block = 1.4f;
            var c = ArenaCenter;
            // Round the ring a block at a time. The way in faces the keep (225 degrees, towards
            // the origin) and is wide; a hashed few others crumble away for back doors.
            var count = (int)(2f * MathF.PI * ArenaRadius / (block * 1.15f));
            for (var i = 0; i < count; i++)
            {
                var angle = 2f * MathF.PI * i / count;
                var fromGate = MathF.Abs(AngleBetween(angle, 1.25f * MathF.PI));
                if (fromGate < 0.32f)
                    continue;
                if (Hash(i, 3, 977u) % 7 == 0)
                    continue;
                var at = c + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * ArenaRadius;
                ruins.Add(new Aabb(at.X - block * 0.5f, at.Y - block * 0.5f, block, block));
            }

            // Four broken pillars, off the diagonals so none sits in the gate's line.
            const float pillar = 1.6f;
            for (var i = 0; i < 4; i++)
            {
                var angle = MathF.PI * 0.5f * i;
                var at = c + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * (ArenaRadius * 0.55f);
                ruins.Add(new Aabb(at.X - pillar * 0.5f, at.Y - pillar * 0.5f, pillar, pillar));
            }

            return ruins;
        }

        // Signed difference between two angles, in -pi..pi.
        static float AngleBetween(float a, float b)
        {
            var d = (a - b) % (2f * MathF.PI);
            if (d > MathF.PI) d -= 2f * MathF.PI;
            if (d < -MathF.PI) d += 2f * MathF.PI;
            return d;
        }

        /// <summary>The four braziers round the inside of the arena, the only light there -- until the Gloam snuffs them.</summary>
        static IEnumerable<Vec2> ArenaBraziers()
        {
            for (var i = 0; i < 4; i++)
            {
                var angle = MathF.PI * 0.25f + MathF.PI * 0.5f * i;
                yield return ArenaCenter + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * (ArenaRadius - 3f);
            }
        }

        static bool InArena(Vec2 p) => (p - ArenaCenter).Length <= ArenaRadius;

        void TickBoss(float dt)
        {
            for (var i = 0; i < _torchOut.Length; i++)
                _torchOut[i] = MathF.Max(0f, _torchOut[i] - dt);
            HeroLightOut = MathF.Max(0f, HeroLightOut - dt);
            if (!HeroDead && (Hero - ArenaCenter).Length < ArenaRadius + 20f)
                ArenaFound = true;

            var g = Gloam;
            if (!g.Alive)
                return;
            g.SinceHurt += dt;
            g.SlamCooldown -= dt;
            g.LungeCooldown -= dt;
            g.SnuffCooldown -= dt;

            switch (g.State)
            {
                case GloamState.Idle:
                    if (!HeroDead && InArena(Hero))
                        Wake();
                    break;

                case GloamState.Fight:
                    // A lunge under way runs to its end; everything else is given up if its
                    // quarry is gone.
                    if (g.Attack is GloamAttack.Lunging or GloamAttack.LungeRecover)
                    {
                        TickLunge(g, dt);
                        break;
                    }

                    if (HeroDead || (Hero - ArenaCenter).Length > ArenaRadius + Balance.GloamLeashSlack)
                    {
                        g.State = GloamState.Return;
                        g.Attack = GloamAttack.None;
                        break;
                    }

                    TickGloamFight(g, dt);
                    break;

                case GloamState.Return:
                    var home = ArenaCenter - g.Position;
                    var step = Balance.GloamSpeed * dt;
                    if (home.Length <= step)
                    {
                        g.Position = ArenaCenter;
                        g.Health = g.MaxHealth;
                        g.State = GloamState.Idle;
                    }
                    else
                    {
                        g.Position = Move(g.Position, home * (step / home.Length), g.Half);
                    }

                    break;
            }
        }

        void Wake()
        {
            var g = Gloam;
            g.State = GloamState.Fight;
            g.Attack = GloamAttack.None;
            // A moment before its first snuff, so the fight opens in the light.
            g.SnuffCooldown = Balance.GloamFirstSnuff;
            g.LungeCooldown = 0f; // it opens with a lunge, if the hero is in reach of one
            g.SlamCooldown = 0f;
            _announcements.Add("The Gloam stirs in the ruins");
        }

        void TickGloamFight(Gloam g, float dt)
        {
            var pace = g.Enraged ? Balance.GloamEnragedPace : 1f;
            var toHero = Hero - g.Position;
            var distance = toHero.Length;

            if (g.Attack != GloamAttack.None)
            {
                g.AttackTimer -= dt;
                if (g.AttackTimer > 0f)
                    return;
                switch (g.Attack)
                {
                    case GloamAttack.Slam:
                        Slam(g);
                        g.SlamCooldown = Balance.GloamSlamCooldown * pace;
                        g.Attack = GloamAttack.None;
                        break;
                    case GloamAttack.Snuff:
                        Snuff(g);
                        g.SnuffCooldown = Balance.GloamSnuffCooldown * pace;
                        g.Attack = GloamAttack.None;
                        break;
                    case GloamAttack.LungeWindUp:
                        g.Attack = GloamAttack.Lunging;
                        g.AttackTimer = Balance.GloamLungeDistance / Balance.GloamLungeSpeed;
                        g.LungeLanded = false;
                        break;
                }

                return;
            }

            // Choosing its next move: snuff when it can, slam what is on top of it, lunge at what
            // is at middle distance, otherwise close in.
            if (g.SnuffCooldown <= 0f)
            {
                g.Attack = GloamAttack.Snuff;
                g.AttackTimer = Balance.GloamSnuffWindUp;
                return;
            }

            if (distance - HeroHalf <= Balance.GloamSlamRadius - 0.5f && g.SlamCooldown <= 0f)
            {
                g.Attack = GloamAttack.Slam;
                g.AttackTimer = Balance.GloamSlamWindUp * pace;
                return;
            }

            if (g.LungeCooldown <= 0f && distance >= Balance.GloamLungeMin && distance <= Balance.GloamLungeDistance * 0.85f)
            {
                g.Attack = GloamAttack.LungeWindUp;
                g.AttackTimer = Balance.GloamLungeWindUp * pace;
                g.LungeDirection = toHero.Normalized();
                return;
            }

            // Close in, but not onto him: a slam wants him inside its ring, not under its feet.
            var gap = distance - g.Half - HeroHalf;
            if (gap > 0.6f)
            {
                var step = MathF.Min(Balance.GloamSpeed * dt, gap - 0.3f);
                var dir = toHero.Normalized();
                var from = g.Position;
                g.Position = Move(from, dir * step, g.Half);
                // Walked into a pillar head-on: edge round it, always the same way, rather than
                // stand pressed against the stone.
                if ((g.Position - from).Length < step * 0.25f)
                    g.Position = Move(from, new Vec2(-dir.Y, dir.X) * step, g.Half);
            }
        }

        void TickLunge(Gloam g, float dt)
        {
            g.AttackTimer -= dt;
            if (g.Attack == GloamAttack.LungeRecover)
            {
                if (g.AttackTimer <= 0f)
                {
                    g.Attack = GloamAttack.None;
                    g.LungeCooldown = Balance.GloamLungeCooldown * (g.Enraged ? Balance.GloamEnragedPace : 1f);
                }

                return;
            }

            var from = g.Position;
            var stride = Balance.GloamLungeSpeed * dt;
            g.Position = Move(from, g.LungeDirection * stride, g.Half);
            if (!g.LungeLanded)
            {
                if (!HeroDead && (Hero - g.Position).Length - g.Half - HeroHalf <= 0.2f)
                {
                    g.LungeLanded = true;
                    HurtHero(Balance.GloamLungeDamage);
                    g.AttackTimer = 0f;
                }
                else if (MinionAt(g.Position, g.Half + Balance.MinionHalf + 0.2f) is Minion struck)
                {
                    HurtMinion(struck, Balance.GloamLungeDamage);
                }
            }

            // Into a pillar or the ring: the lunge is over.
            if ((g.Position - from).Length < stride * 0.5f)
                g.AttackTimer = 0f;
            if (g.AttackTimer <= 0f)
            {
                g.Attack = GloamAttack.LungeRecover;
                g.AttackTimer = Balance.GloamLungeRecover;
            }
        }

        // Everything inside the ring when it lands takes the blow -- the hero, and any minion.
        void Slam(Gloam g)
        {
            if (!HeroDead && (Hero - g.Position).Length - HeroHalf <= Balance.GloamSlamRadius)
                HurtHero(Balance.GloamSlamDamage);
            for (var w = 0; w < _waves.Count; w++)
            {
                var ms = _waves[w].MinionList;
                for (var i = 0; i < ms.Count; i++)
                {
                    if (ms[i].Alive && (ms[i].Position - g.Position).Length - Balance.MinionHalf <= Balance.GloamSlamRadius)
                        HurtMinion(ms[i], Balance.GloamSlamDamage);
                }
            }
        }

        // Every light inside the ring goes out: braziers for a while, the hero's own for a few
        // seconds, and a light bearer's lantern for good -- a wave whose lanterns are all out is
        // lost in the dark, as if its bearers had died.
        void Snuff(Gloam g)
        {
            var r = Balance.GloamSnuffRadius;
            for (var i = 0; i < Torches.Count; i++)
            {
                if ((Torches[i] - g.Position).Length <= r)
                    _torchOut[i] = Balance.GloamBrazierOutTime;
            }

            if (!HeroDead && (Hero - g.Position).Length <= r)
                HeroLightOut = Balance.GloamHeroLightOutTime;
            for (var w = 0; w < _waves.Count; w++)
            {
                var ms = _waves[w].MinionList;
                for (var i = 0; i < ms.Count; i++)
                {
                    if (ms[i].Bearer && (ms[i].Position - g.Position).Length <= r)
                        ms[i].LightOut = true;
                }
            }
        }

        // The hero's swing reaching the Gloam: called from Swing.
        void SwingAtGloam()
        {
            var g = Gloam;
            if (!g.Alive || (g.Position - Hero).Length > Balance.HeroAttackRadius + g.Half)
                return;
            g.Health -= HeroDamage;
            g.SinceHurt = 0f;
            _hits.Add(new Hit(g.Position, HeroDamage, onHero: false));
            if (g.State == GloamState.Idle && g.Alive)
                Wake();
            if (!g.Alive)
            {
                g.Attack = GloamAttack.None;
                // Its dark goes with it.
                for (var i = 0; i < _torchOut.Length; i++)
                    _torchOut[i] = 0f;
                HeroLightOut = 0f;
                _announcements.Add("The Gloam is slain!");
            }
        }
    }
}
