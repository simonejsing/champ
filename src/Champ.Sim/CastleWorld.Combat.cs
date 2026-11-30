using System;
using System.Collections.Generic;

namespace Champ.Sim
{
    /// <summary>One blow landing this tick, for damage numbers and hit flashes.</summary>
    public readonly struct Hit
    {
        public Vec2 At { get; }
        public float Amount { get; }

        /// <summary>True when the hero took it; false when a monster did.</summary>
        public bool OnHero { get; }

        public Hit(Vec2 at, float amount, bool onHero)
        {
            At = at;
            Amount = amount;
            OnHero = onHero;
        }
    }

    public sealed partial class CastleWorld
    {
        public float HeroHealth { get; private set; } = Balance.HeroMaxHealth;

        /// <summary>Seconds until the dead hero gets up at the castle, or null while he lives.</summary>
        public float? Respawn { get; private set; }

        public bool HeroDead => Respawn != null;

        /// <summary>Debug: the hero takes no damage while this is set.</summary>
        public bool Invulnerable { get; set; }

        /// <summary>Seconds since the hero last swung; large before his first. For the swing effect.</summary>
        public float SinceSwing { get; private set; } = float.MaxValue;

        /// <summary>Seconds since the hero last took damage. For his hit flash.</summary>
        public float SinceHurt { get; private set; } = float.MaxValue;

        float _attackCooldown;

        public IReadOnlyList<Camp> Camps { get; private set; } = Array.Empty<Camp>();

        readonly List<Hit> _hits = new List<Hit>();

        /// <summary>Every blow that landed during the last <see cref="Tick"/>.</summary>
        public IReadOnlyList<Hit> Hits => _hits;

        /// <summary>
        /// Advances the world by <paramref name="dt"/> seconds. <paramref name="input"/> is the
        /// movement direction (any length; zero stands still), <paramref name="gather"/> whether
        /// the gather key is held and <paramref name="attack"/> whether the attack key is.
        /// </summary>
        public void Tick(float dt, Vec2 input, bool gather = false, bool attack = false)
        {
            _hits.Clear();
            SinceSwing += dt;
            SinceHurt += dt;
            _attackCooldown -= dt;

            if (Respawn is float respawn)
            {
                respawn -= dt;
                if (respawn > 0f)
                {
                    Respawn = respawn;
                }
                else
                {
                    Respawn = null;
                    Hero = Home;
                    HeroHealth = Balance.HeroMaxHealth;
                }
            }
            else
            {
                if (attack)
                {
                    // Fighting breaks a recall or a gathering swing.
                    Recall = null;
                    gather = false;
                    if (_attackCooldown <= 0f)
                        Swing();
                }

                TickHero(dt, input, gather);
                if (InKeep(Hero))
                    HeroHealth = MathF.Min(Balance.HeroMaxHealth, HeroHealth + Balance.HeroKeepRegen * dt);
            }

            for (var c = 0; c < Camps.Count; c++)
                TickCamp(Camps[c], dt);
        }

        static bool InKeep(Vec2 p) =>
            MathF.Abs(p.X) < KeepHalfW && MathF.Abs(p.Y) < KeepHalfH;

        // One swing: everything alive whose edge is inside the radius takes the hit.
        void Swing()
        {
            _attackCooldown = Balance.HeroAttackCooldown;
            SinceSwing = 0f;
            for (var c = 0; c < Camps.Count; c++)
            {
                var camp = Camps[c];
                for (var m = 0; m < camp.Monsters.Count; m++)
                {
                    var monster = camp.Monsters[m];
                    if (!monster.Alive)
                        continue;
                    if ((monster.Position - Hero).Length > Balance.HeroAttackRadius + monster.Stats.Half)
                        continue;

                    monster.Health -= Balance.HeroAttackDamage;
                    monster.SinceHurt = 0f;
                    _hits.Add(new Hit(monster.Position, Balance.HeroAttackDamage, onHero: false));
                    // Struck from out of its sight still sets the whole camp on him.
                    if (monster.Alive && monster.State == MonsterState.Idle)
                        Alert(camp);
                }
            }
        }

        static void Alert(Camp camp)
        {
            for (var i = 0; i < camp.Monsters.Count; i++)
            {
                var m = camp.Monsters[i];
                if (m.Alive && m.State == MonsterState.Idle)
                    m.State = MonsterState.Chase;
            }
        }

        void TickCamp(Camp camp, float dt)
        {
            for (var i = 0; i < camp.Monsters.Count; i++)
            {
                var m = camp.Monsters[i];
                if (!m.Alive)
                    continue;
                m.SinceHurt += dt;
                m.AttackCooldown -= dt;
                var s = m.Stats;

                switch (m.State)
                {
                    case MonsterState.Idle:
                        if (!HeroDead && (Hero - m.Position).Length <= s.AggroRadius)
                            Alert(camp);
                        break;

                    case MonsterState.Chase:
                        if (HeroDead || (m.Position - camp.Center).Length > s.LeashRadius)
                        {
                            m.State = MonsterState.Return;
                            break;
                        }

                        var toHero = Hero - m.Position;
                        var gap = toHero.Length - s.Half - HeroHalf;
                        if (gap > s.AttackRange)
                        {
                            // Close in, stopping at biting distance rather than on top of him.
                            var step = MathF.Min(s.Speed * dt, gap - s.AttackRange * 0.5f);
                            m.Position = Move(m.Position, toHero.Normalized() * step, s.Half);
                        }
                        else if (m.AttackCooldown <= 0f)
                        {
                            m.AttackCooldown = s.AttackInterval;
                            HurtHero(s.Damage);
                        }

                        break;

                    case MonsterState.Return:
                        var toPost = m.Post - m.Position;
                        var left = toPost.Length;
                        if (left <= s.Speed * dt)
                        {
                            m.Position = m.Post;
                            m.Health = s.MaxHealth;
                            m.State = MonsterState.Idle;
                        }
                        else
                        {
                            m.Position = Move(m.Position, toPost * (s.Speed * dt / left), s.Half);
                        }

                        break;
                }
            }

            Separate(camp);
        }

        void HurtHero(float amount)
        {
            if (Invulnerable || HeroDead)
                return;
            HeroHealth -= amount;
            SinceHurt = 0f;
            _hits.Add(new Hit(Hero, amount, onHero: true));
            if (HeroHealth <= 0f)
            {
                HeroHealth = 0f;
                Respawn = Balance.HeroRespawnTime;
                Recall = null;
                Gather = null;
            }
        }

        // Pushes overlapping camp-mates apart, so a pack spreads around its target instead of
        // stacking into one sprite.
        void Separate(Camp camp)
        {
            var ms = camp.Monsters;
            for (var i = 0; i < ms.Count; i++)
            for (var j = i + 1; j < ms.Count; j++)
            {
                var a = ms[i];
                var b = ms[j];
                if (!a.Alive || !b.Alive)
                    continue;
                var apart = b.Position - a.Position;
                var want = a.Stats.Half + b.Stats.Half;
                var d = apart.Length;
                if (d >= want)
                    continue;
                // Coincident bodies get pushed along an arbitrary but fixed axis.
                var dir = d > 1e-4f ? apart * (1f / d) : new Vec2(1f, 0f);
                var push = (want - d) * 0.5f;
                a.Position = Move(a.Position, dir * -push, a.Stats.Half);
                b.Position = Move(b.Position, dir * push, b.Stats.Half);
            }
        }

        // Indices into Objectives, in the order BuildObjectives lists them.
        const int ForestObjective = 0;

        /// <summary>
        /// The first camp still standing on the lane to objective <paramref name="objective"/>, or
        /// null once they are all defeated -- which is when the objective opens for gathering.
        /// </summary>
        public Camp? GuardingCamp(int objective)
        {
            for (var i = 0; i < Camps.Count; i++)
            {
                if (Camps[i].Objective == objective && !Camps[i].Cleared)
                    return Camps[i];
            }

            return null;
        }

        static List<Camp> BuildCamps()
        {
            // Step 3 has a single camp: three wolves astride the west lane, halfway to the Forest.
            return new List<Camp>
            {
                new Camp("Wolf Den", new Vec2(-60f, 0f), ForestObjective, MonsterKind.Gloomwolf,
                    new[] { new Vec2(0f, 1.5f), new Vec2(-1.3f, -0.8f), new Vec2(1.3f, -0.8f) }),
            };
        }
    }
}
