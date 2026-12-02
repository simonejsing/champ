#nullable enable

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

        /// <summary>
        /// True when it struck a monster on a lane not yet open (see
        /// <see cref="CastleWorld.LaneOpen"/>), which shrugs it off: <see cref="Amount"/> is zero.
        /// </summary>
        public bool Warded { get; }

        /// <summary>True when a minion took it.</summary>
        public bool OnMinion { get; }

        /// <summary>True when a minion dealt it, to a monster.</summary>
        public bool ByMinion { get; }

        public Hit(Vec2 at, float amount, bool onHero, bool warded = false, bool onMinion = false, bool byMinion = false)
        {
            At = at;
            Amount = amount;
            OnHero = onHero;
            Warded = warded;
            OnMinion = onMinion;
            ByMinion = byMinion;
        }
    }

    /// <summary>Resources gathered into the stockpile this tick, and where -- hero or minion.</summary>
    public readonly struct Gain
    {
        public Vec2 At { get; }
        public ResourceKind Kind { get; }
        public int Amount { get; }

        public Gain(Vec2 at, ResourceKind kind, int amount)
        {
            At = at;
            Kind = kind;
            Amount = amount;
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

        readonly List<Gain> _gains = new List<Gain>();

        /// <summary>Everything gathered into the stockpile during the last <see cref="Tick"/>.</summary>
        public IReadOnlyList<Gain> Gains => _gains;

        void AddGain(Vec2 at, ResourceKind kind, int amount)
        {
            Stockpile.Add(kind, amount);
            Gathered.Add(kind, amount);
            _gains.Add(new Gain(at, kind, amount));
        }

        /// <summary>
        /// Advances the world by <paramref name="dt"/> seconds. <paramref name="input"/> is the
        /// movement direction (any length; zero stands still), <paramref name="gather"/> whether
        /// the gather key is held and <paramref name="attack"/> whether the attack key is.
        /// </summary>
        public void Tick(float dt, Vec2 input, bool gather = false, bool attack = false)
        {
            _hits.Clear();
            _gains.Clear();
            _announcements.Clear();
            GameTime += dt;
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
            TickBoss(dt);
            OpenLanes();
            TickMinions(dt);
        }

        // Lanes open in order, Forest first. Index i is the lane to Objectives[i].
        bool[] _lanesOpen = Array.Empty<bool>();

        /// <summary>
        /// Whether the lane to objective <paramref name="objective"/> is open. The Forest's is from
        /// the start; each one after opens for good once every camp on the lane before it has been
        /// cleared. Monsters on a lane still closed are warded: the hero's blows do them no harm,
        /// so the lanes have to be taken in order -- the wilds around them are open ground, so a
        /// barred gate alone could simply be walked round.
        /// </summary>
        public bool LaneOpen(int objective) => objective < 0 || _lanesOpen[objective]; // -1: the wilds, always open

        void OpenLanes()
        {
            for (var i = 1; i < _lanesOpen.Length; i++)
            {
                // Latched: a lane, once open, stays open whatever later happens to the one before.
                if (!_lanesOpen[i] && _lanesOpen[i - 1] && LaneCleared(i - 1))
                    _lanesOpen[i] = true;
            }
        }

        bool LaneCleared(int objective)
        {
            for (var c = 0; c < Camps.Count; c++)
            {
                if (Camps[c].Objective == objective && !Camps[c].Cleared)
                    return false;
            }

            return true;
        }

        static bool InKeep(Vec2 p) =>
            MathF.Abs(p.X) < KeepHalfW && MathF.Abs(p.Y) < KeepHalfH;

        // One swing: everything alive whose edge is inside the radius takes the hit.
        void Swing()
        {
            _attackCooldown = Balance.HeroAttackCooldown;
            SinceSwing = 0f;
            SwingAtGloam();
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

                    if (!LaneOpen(camp.Objective))
                    {
                        // Warded: the blow glances off, but it still notices who struck it.
                        _hits.Add(new Hit(monster.Position, 0f, onHero: false, warded: true));
                    }
                    else
                    {
                        monster.Health -= HeroDamage;
                        monster.SinceHurt = 0f;
                        _hits.Add(new Hit(monster.Position, HeroDamage, onHero: false));
                    }

                    // Struck from out of its sight still sets the whole camp on him.
                    if (monster.Alive && monster.State == MonsterState.Idle)
                        Alert(camp);
                }

                // The lair: reached like a monster, by its edge, and defended by its camp.
                var lair = camp.Lair;
                if (lair.Destroyed || (lair.Position - Hero).Length > Balance.HeroAttackRadius + lair.Half)
                    continue;
                if (!LaneOpen(camp.Objective))
                {
                    _hits.Add(new Hit(lair.Position, 0f, onHero: false, warded: true));
                }
                else
                {
                    lair.Health = MathF.Max(0f, lair.Health - HeroDamage);
                    lair.SinceHurt = 0f;
                    _hits.Add(new Hit(lair.Position, HeroDamage, onHero: false));
                }

                Alert(camp);
            }
        }

        // A cleared camp counts down while its lair stands, then comes back whole at its posts.
        static void TickRespawn(Camp camp, float dt)
        {
            camp.Lair.SinceHurt += dt;
            if (camp.Cleared)
                camp.EverCleared = true;
            if (!camp.Cleared || camp.Lair.Destroyed)
            {
                camp.Respawn = null;
                return;
            }

            var left = (camp.Respawn ?? camp.RespawnTime) - dt;
            if (left > 0f)
            {
                camp.Respawn = left;
                return;
            }

            camp.Respawn = null;
            for (var i = 0; i < camp.Monsters.Count; i++)
                camp.Monsters[i].Revive();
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
                m.ChargeCooldown -= dt;
                var s = m.Stats;

                switch (m.State)
                {
                    case MonsterState.Idle:
                        if ((!HeroDead && (Hero - m.Position).Length <= s.AggroRadius) ||
                            MinionWithin(m.Position, s.AggroRadius))
                            Alert(camp);
                        break;

                    case MonsterState.Chase:
                        // A charge under way runs to its end, leash or not: it is committed.
                        if (m.Charge != ChargePhase.None)
                        {
                            TickCharge(m, dt);
                            break;
                        }

                        if ((m.Position - camp.Center).Length > s.LeashRadius ||
                            !PickTarget(m, out var at, out var targetHalf, out var victim))
                        {
                            m.State = MonsterState.Return;
                            break;
                        }

                        var toTarget = at - m.Position;
                        if (s.Charges && m.ChargeCooldown <= 0f)
                        {
                            // Far enough to be worth it, close enough to reach: plant and aim.
                            var reach = toTarget.Length;
                            if (reach >= ChargeMinDistance && reach <= s.ChargeDistance * 0.85f)
                            {
                                m.Charge = ChargePhase.WindUp;
                                m.ChargeTimer = s.ChargeWindUp;
                                m.ChargeDirection = toTarget.Normalized();
                                m.ChargeLanded = false;
                                break;
                            }
                        }

                        var gap = toTarget.Length - s.Half - targetHalf;
                        if (gap > s.AttackRange)
                        {
                            // Close in, stopping at biting distance rather than on top of it.
                            var step = MathF.Min(s.Speed * dt, gap - s.AttackRange * 0.5f);
                            m.Position = Move(m.Position, toTarget.Normalized() * step, s.Half);
                        }
                        else if (m.AttackCooldown <= 0f)
                        {
                            m.AttackCooldown = s.AttackInterval;
                            if (victim != null)
                                HurtMinion(victim, s.Damage);
                            else
                                HurtHero(s.Damage);
                        }

                        break;

                    case MonsterState.Return:
                        m.Charge = ChargePhase.None;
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
            Regroup(camp);
            TickRespawn(camp, dt);
        }

        // A camp beaten back but not wiped out resets whole: once every survivor has given up the
        // chase and is home again, its fallen come back at their posts too. Only finishing a camp
        // off -- then its lair -- makes any of it stick.
        static void Regroup(Camp camp)
        {
            var fallen = false;
            for (var i = 0; i < camp.Monsters.Count; i++)
            {
                var m = camp.Monsters[i];
                if (!m.Alive)
                    fallen = true;
                else if (m.State != MonsterState.Idle)
                    return; // someone is still fighting, or still on the way home
            }

            // Fallen but none standing is a cleared camp: that is the lair's countdown, not this.
            if (!fallen || camp.Cleared)
                return;
            for (var i = 0; i < camp.Monsters.Count; i++)
            {
                if (!camp.Monsters[i].Alive)
                    camp.Monsters[i].Revive();
            }
        }

        /// <summary>Closer than this, a charger just bites: no room to build up speed.</summary>
        const float ChargeMinDistance = 3f;

        /// <summary>Seconds a charger stands spent after its run.</summary>
        const float ChargeRecoverTime = 0.8f;

        // Wind-up, run, recover. The line is fixed at wind-up, so the hero can step off it; the run
        // stops early if it strikes him or runs into something solid.
        void TickCharge(Monster m, float dt)
        {
            var s = m.Stats;
            m.ChargeTimer -= dt;
            switch (m.Charge)
            {
                case ChargePhase.WindUp:
                    if (m.ChargeTimer <= 0f)
                    {
                        m.Charge = ChargePhase.Dashing;
                        m.ChargeTimer = s.ChargeDistance / s.ChargeSpeed;
                    }

                    break;

                case ChargePhase.Dashing:
                    var from = m.Position;
                    var stride = s.ChargeSpeed * dt;
                    m.Position = Move(from, m.ChargeDirection * stride, s.Half);
                    // Whatever it runs into first, hero or minion, takes the charge.
                    if (!m.ChargeLanded)
                    {
                        if (!HeroDead && (Hero - m.Position).Length - s.Half - HeroHalf <= 0.15f)
                        {
                            m.ChargeLanded = true;
                            HurtHero(s.ChargeDamage);
                            m.ChargeTimer = 0f;
                        }
                        else if (MinionAt(m.Position, s.Half + Balance.MinionHalf + 0.15f) is Minion struck)
                        {
                            m.ChargeLanded = true;
                            HurtMinion(struck, s.ChargeDamage);
                            m.ChargeTimer = 0f;
                        }
                    }

                    // Stopped dead by a wall or a tree: the run is over.
                    if ((m.Position - from).Length < stride * 0.5f)
                        m.ChargeTimer = 0f;
                    if (m.ChargeTimer <= 0f)
                    {
                        m.Charge = ChargePhase.Recover;
                        m.ChargeTimer = ChargeRecoverTime;
                    }

                    break;

                case ChargePhase.Recover:
                    if (m.ChargeTimer <= 0f)
                    {
                        m.Charge = ChargePhase.None;
                        m.ChargeCooldown = s.ChargeCooldown;
                    }

                    break;
            }
        }

        // The nearest thing to attack -- the hero or any minion -- that is still within the camp's
        // leash, so a monster never chases something it would only have to give up on. False when
        // there is nothing; victim is null when it is the hero.
        bool PickTarget(Monster m, out Vec2 at, out float half, out Minion? victim)
        {
            var leash = m.Stats.LeashRadius;
            var center = m.Camp.Center;
            var best = float.MaxValue;
            at = default;
            half = 0f;
            victim = null;
            if (!HeroDead && (Hero - center).Length <= leash)
            {
                best = (Hero - m.Position).Length;
                at = Hero;
                half = HeroHalf;
            }

            for (var w = 0; w < _waves.Count; w++)
            {
                var ms = _waves[w].MinionList;
                for (var i = 0; i < ms.Count; i++)
                {
                    var minion = ms[i];
                    if (!minion.Alive || (minion.Position - center).Length > leash)
                        continue;
                    var d = (minion.Position - m.Position).Length;
                    if (d >= best)
                        continue;
                    best = d;
                    at = minion.Position;
                    half = Balance.MinionHalf;
                    victim = minion;
                }
            }

            return best < float.MaxValue;
        }

        bool MinionWithin(Vec2 at, float radius) => MinionAt(at, radius) != null;

        // Any living minion within radius of at, the nearest; null when none is.
        Minion? MinionAt(Vec2 at, float radius)
        {
            Minion? nearest = null;
            var best = radius;
            for (var w = 0; w < _waves.Count; w++)
            {
                var ms = _waves[w].MinionList;
                for (var i = 0; i < ms.Count; i++)
                {
                    var d = (ms[i].Position - at).Length;
                    if (ms[i].Alive && d <= best)
                    {
                        best = d;
                        nearest = ms[i];
                    }
                }
            }

            return nearest;
        }

        void HurtMinion(Minion minion, float amount)
        {
            amount *= Balance.MinionArmourAt(minion.Wave.ArmourLevel);
            if (minion.Bearer && minion.Wave.Formation == Formation.Ring)
                amount *= Balance.RingBearerArmour;
            minion.Health -= amount;
            minion.SinceHurt = 0f;
            _hits.Add(new Hit(minion.Position, amount, onHero: false, onMinion: true));
        }

        // The hero's swing, sharpened by the sword upgrade.
        float HeroDamage => Balance.HeroDamageAt(UpgradeLevel(UpgradeKind.HeroSword));

        void HurtHero(float amount)
        {
            if (Invulnerable || HeroDead)
                return;
            amount *= Balance.HeroArmourAt(UpgradeLevel(UpgradeKind.HeroArmour));
            HeroHealth -= amount;
            SinceHurt = 0f;
            _hits.Add(new Hit(Hero, amount, onHero: true));
            if (HeroHealth <= 0f)
            {
                HeroHealth = 0f;
                HeroDeaths++;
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

        // Two camps per lane: a wolf den astride the lane halfway out, then a camp sitting on the
        // objective itself, in the open middle of the clearing that BuildProps leaves clear.
        // Who stands in each comes from Balance, so lanes are tuned there.
        // Lairs sit this far from their camp's centre: clear of its ring of posts (at most 2.4
        // out) and of the lane path (2 either side).
        const float LairOffset = 4.5f;
        const float LairHalf = 0.9f;

        static List<Camp> BuildCamps(IReadOnlyList<Objective> objectives, IReadOnlyList<Objective> wildSpots)
        {
            string[] sides = { "West", "East", "South", "North" };
            var camps = new List<Camp>();
            for (var i = 0; i < objectives.Count; i++)
            {
                var o = objectives[i];
                var dir = o.Center.Normalized();
                // The den's lair stands just off the lane to the right of the way out; the guard's
                // behind its camp, on the far side of the clearing from the keep.
                var side = new Vec2(dir.Y, -dir.X);
                var den = dir * Balance.HalfwayCampDistance;
                camps.Add(new Camp(sides[i] + " Wolf Den", den, i, Balance.HalfwayCamps[i],
                    new Lair(den + side * LairOffset, LairHalf, Balance.HalfwayLairHealth), Balance.HalfwayRespawnTime,
                    halfway: true));
                camps.Add(new Camp(o.Name + " Guard", o.Center, i, Balance.ObjectiveCamps[i],
                    new Lair(o.Center + dir * LairOffset, LairHalf, Balance.GuardLairHealth), Balance.GuardRespawnTime));
            }

            AddWildCamps(camps, wildSpots);
            return camps;
        }
    }
}
