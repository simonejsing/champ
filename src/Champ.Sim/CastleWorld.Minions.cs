#nullable enable

using System;
using System.Collections.Generic;

namespace Champ.Sim
{
    public sealed partial class CastleWorld
    {
        readonly List<Wave> _waves = new List<Wave>();

        /// <summary>Every wave with a minion still alive.</summary>
        public IReadOnlyList<Wave> Waves => _waves;

        bool[] _discovered = Array.Empty<bool>();
        float[] _nextWave = Array.Empty<float>();

        // Minions ever sent down each lane, numbering the spots they take round the objective.
        int[] _sent = Array.Empty<int>();

        bool[] _secured = Array.Empty<bool>();

        /// <summary>
        /// Whether every lair on objective <paramref name="objective"/>'s lane has been razed.
        /// Waves down a secured lane are <see cref="Balance.SecuredWaveSize"/> strong.
        /// </summary>
        public bool Secured(int objective) => _secured[objective];

        /// <summary>How many minions the next wave down <paramref name="lane"/> will have.</summary>
        public int WaveSizeFor(int lane) =>
            (_secured[lane] ? Balance.SecuredWaveSize : Balance.WaveSize) +
            Balance.WaveSizeBonusAt(UpgradeLevel(UpgradeKind.WaveSize));

        bool AllLairsRazed(int lane)
        {
            for (var i = 0; i < Camps.Count; i++)
            {
                if (Camps[i].Objective == lane && !Camps[i].Lair.Destroyed)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Whether the hero has reached objective <paramref name="objective"/> on an open lane after
        /// beating its halfway camp at least once -- from then on the castle sends minion waves down
        /// that lane. See <see cref="CanDiscover"/>.
        /// </summary>
        public bool Discovered(int objective) => _discovered[objective];

        /// <summary>
        /// Whether walking into objective <paramref name="objective"/> now would discover it: its
        /// lane open and its halfway camp beaten at least once. The hero has to have fought his way
        /// down the lane, not slipped past, before the castle will send minions down it.
        /// </summary>
        public bool CanDiscover(int objective)
        {
            if (!LaneOpen(objective))
                return false;
            for (var i = 0; i < Camps.Count; i++)
            {
                var camp = Camps[i];
                if (camp.Objective == objective && camp.Halfway && !camp.EverCleared)
                    return false;
            }

            return true;
        }

        /// <summary>The halfway camp on objective <paramref name="objective"/>'s lane.</summary>
        public Camp? HalfwayCamp(int objective)
        {
            for (var i = 0; i < Camps.Count; i++)
            {
                if (Camps[i].Objective == objective && Camps[i].Halfway)
                    return Camps[i];
            }

            return null;
        }

        /// <summary>Seconds until the next wave sets out for a discovered objective.</summary>
        public float NextWave(int objective) => _nextWave[objective];

        /// <summary>
        /// Holds every lane's waves at the gate while set; minions already out carry on. For tests
        /// that need the hero's own gathering on its own.
        /// </summary>
        public bool WavesPaused { get; set; }

        readonly List<string> _announcements = new List<string>();

        /// <summary>Things worth telling the player that happened during the last <see cref="Tick"/>.</summary>
        public IReadOnlyList<string> Announcements => _announcements;

        void TickMinions(float dt)
        {
            AnnounceRally();

            // A lane whose lairs are all razed is secured, for good: bigger waves from now on.
            for (var i = 0; i < _secured.Length; i++)
            {
                if (_secured[i] || !AllLairsRazed(i))
                    continue;
                _secured[i] = true;
                _announcements.Add(Objectives[i].Name + " lane secured: waves of " + Balance.SecuredWaveSize +
                                   " will march there");
            }

            // Discovery: the hero standing in an open lane's clearing.
            var here = HeroDead ? -1 : HeroObjective;
            if (here >= 0 && !_discovered[here] && CanDiscover(here))
            {
                _discovered[here] = true;
                _nextWave[here] = 0f; // the first wave sets out at once
                _announcements.Add(Objectives[here].Name + " discovered: minions will now march there");
            }

            for (var i = 0; i < _discovered.Length; i++)
            {
                if (!_discovered[i] || WavesPaused)
                    continue;
                _nextWave[i] -= dt;
                if (_nextWave[i] <= 0f)
                {
                    _nextWave[i] += Balance.WaveInterval;
                    SendWave(i);
                }
            }

            for (var w = _waves.Count - 1; w >= 0; w--)
            {
                var wave = _waves[w];
                for (var m = wave.MinionList.Count - 1; m >= 0; m--)
                {
                    var minion = wave.MinionList[m];
                    TickMinion(minion, dt);
                    if (!minion.Alive)
                        wave.MinionList.RemoveAt(m);
                }

                if (!wave.Lost && !HasBearer(wave))
                    wave.Lost = true;
                if (wave.MinionList.Count == 0)
                    _waves.RemoveAt(w);
            }
        }

        void SendWave(int lane)
        {
            var wave = new Wave(lane, UpgradeLevel(UpgradeKind.Weapons), UpgradeLevel(UpgradeKind.Armour),
                UpgradeLevel(UpgradeKind.Mining), ChosenFormation);
            var bearers = Balance.WaveBearersAt(UpgradeLevel(UpgradeKind.Lights));
            var start = LaneStart(lane);
            var size = WaveSizeFor(lane);
            var isBearer = new bool[size];
            for (var i = 0; i < size; i++)
                isBearer[i] = IsBearer(i, size, bearers);
            var slots = FormationSlots(wave.Formation, isBearer);
            var ordinal = 0;
            for (var i = 0; i < size; i++)
            {
                var minion = new Minion(wave, i, Balance.MinionMaxHealth, isBearer[i])
                {
                    BearerOrdinal = isBearer[i] ? ordinal++ : 0,
                    // Each takes its place in the formation; those behind the front wait at the
                    // gate until the march reaches them, so the shape forms as it sets out.
                    Along = slots[i].Along,
                    Lateral = slots[i].Lateral,
                    Position = start + LaneSide(lane) * slots[i].Lateral,
                };
                minion.Spot = GatherSpot(lane, _sent[lane]++);
                wave.MinionList.Add(minion);
            }

            wave.BearerCount = Math.Max(1, ordinal);
            _waves.Add(wave);
            WavesSent++;
            MinionsSent += size;
        }

        void TickMinion(Minion m, float dt)
        {
            m.SinceHurt += dt;
            m.AttackCooldown -= dt;
            if (m.Wave.Lost)
            {
                // Lost in the dark: it stops where it stands and fades away.
                m.Foe = null;
                m.Health -= m.MaxHealth / Balance.LostFadeTime * dt;
                return;
            }

            // The Gloam fighting calls every wave to its arena; the fight over, they go home.
            var rallying = Rallying;
            if (rallying && m.State != MinionState.Rallying)
                StartRally(m);
            else if (!rallying && m.State == MinionState.Rallying)
                m.State = MinionState.Returning;

            // Called to arms, a minion stops wearing down until the fight is over.
            if (m.State != MinionState.Rallying)
                m.Health -= Balance.MinionDecay * dt;
            if (!m.Alive)
                return;

            // Anything that comes at it is fought first, whatever it was doing.
            m.Foe = NearestFoe(m.Position);
            if (m.Foe != null)
            {
                Fight(m, m.Foe, dt);
                return;
            }

            var lane = m.Wave.Lane;
            switch (m.State)
            {
                case MinionState.Rallying:
                    TickRally(m, dt);
                    break;

                case MinionState.Returning:
                    TickReturn(m, dt);
                    break;

                case MinionState.Marching:
                    // Straight down the lane, which the layout keeps clear of anything solid. A
                    // minion knocked off its line by a fight walks back to it before going on.
                    var start = LaneStart(lane);
                    var end = Objectives[lane].Center;
                    var length = (end - start).Length;
                    var side = LaneSide(lane) * m.Lateral;
                    var onLine = start + (end - start) * (Math.Clamp(m.Along, 0f, length) / length) + side;
                    var back = onLine - m.Position;
                    var stride = Balance.MinionSpeed * dt;
                    if (back.Length > stride)
                    {
                        m.Position = Move(m.Position, back * (stride / back.Length), Balance.MinionHalf);
                        break;
                    }

                    m.Along += stride;
                    m.Position = start + (end - start) * (Math.Clamp(m.Along, 0f, length) / length) + side;
                    if (m.Along >= length - ArriveDistance)
                        m.State = MinionState.Settling;
                    break;

                case MinionState.Settling:
                    // Across the open middle of the clearing, which BuildProps and the lair's
                    // placement keep clear, so no collision is needed -- or could strand it.
                    var toSpot = m.Spot - m.Position;
                    var step = Balance.MinionSpeed * dt;
                    if (toSpot.Length <= step)
                    {
                        m.Position = m.Spot;
                        m.State = MinionState.Gathering;
                    }
                    else
                    {
                        m.Position = m.Position + toSpot * (step / toSpot.Length);
                    }

                    break;

                case MinionState.Gathering:
                    // Pulled off its spot by a fight: back to it first.
                    if ((m.Spot - m.Position).Length > 0.05f)
                    {
                        m.State = MinionState.Settling;
                        break;
                    }

                    // The same rule as the hero's: nothing comes out of a guarded objective.
                    if (GuardingCamp(lane) != null)
                        break;
                    m.Carry += Balance.MinionGatherRateAt(m.Wave.MiningLevel) * dt;
                    while (m.Carry >= 1f)
                    {
                        m.Carry -= 1f;
                        AddGain(m.Position, Objectives[lane].Resource, 1);
                    }

                    break;
            }
        }

        // The nearest monster close enough to fight: alive, on an open lane (a warded one would
        // only shrug the blows off) and not on its way home, when it is no threat.
        Monster? NearestFoe(Vec2 at)
        {
            Monster? nearest = null;
            var best = Balance.MinionAggroRadius;
            for (var c = 0; c < Camps.Count; c++)
            {
                var camp = Camps[c];
                if (!LaneOpen(camp.Objective))
                    continue;
                for (var i = 0; i < camp.Monsters.Count; i++)
                {
                    var monster = camp.Monsters[i];
                    if (!monster.Alive || monster.State == MonsterState.Return)
                        continue;
                    var d = (monster.Position - at).Length;
                    if (d <= best)
                    {
                        best = d;
                        nearest = monster;
                    }
                }
            }

            return nearest;
        }

        // Close with the foe and strike it whenever the blow is ready. A struck camp turns on its
        // attackers like one struck by the hero.
        void Fight(Minion m, Monster foe, float dt)
        {
            var toFoe = foe.Position - m.Position;
            var gap = toFoe.Length - Balance.MinionHalf - foe.Stats.Half;
            if (gap > Balance.MinionAttackRange)
            {
                var step = MathF.Min(Balance.MinionSpeed * dt, gap - Balance.MinionAttackRange * 0.5f);
                m.Position = Move(m.Position, toFoe.Normalized() * step, Balance.MinionHalf);
                return;
            }

            if (m.AttackCooldown > 0f)
                return;
            m.AttackCooldown = Balance.MinionAttackInterval;
            var damage = Balance.MinionDamageAt(m.Wave.WeaponLevel) *
                         (m.Wave.Formation == Formation.Wedge ? Balance.WedgeDamageBonus : 1f);
            foe.Health -= damage;
            foe.SinceHurt = 0f;
            _hits.Add(new Hit(foe.Position, damage, onHero: false, byMinion: true));
            if (foe.Alive && foe.State == MonsterState.Idle)
                Alert(foe.Camp);
        }

        static bool HasBearer(Wave wave)
        {
            for (var i = 0; i < wave.MinionList.Count; i++)
            {
                if (wave.MinionList[i].Lit)
                    return true;
            }

            return false;
        }

        // Which places in a file of size carry the wave's lights: spread evenly, each in the middle
        // of its share -- one bearer walks in the middle of the file, not at its exposed head.
        static bool IsBearer(int index, int size, int bearers)
        {
            for (var j = 0; j < bearers && j < size; j++)
            {
                if ((2 * j + 1) * size / (2 * bearers) == index)
                    return true;
            }

            return false;
        }

        /// <summary>The unit vector across <paramref name="lane"/>, to the left of the way out.</summary>
        Vec2 LaneSide(int lane)
        {
            var dir = Objectives[lane].Center.Normalized();
            return new Vec2(-dir.Y, dir.X);
        }

        /// <summary>How far short of the objective's centre a marching minion peels off to its spot.</summary>
        const float ArriveDistance = 4f;

        /// <summary>
        /// Where waves for <paramref name="lane"/> set out: on the lane just outside its gate, where
        /// the torches flank it.
        /// </summary>
        public Vec2 LaneStart(int lane)
        {
            var dir = Objectives[lane].Center.Normalized();
            var wall = MathF.Abs(dir.X) > 0.5f ? KeepHalfW : KeepHalfH;
            return dir * (wall + 2.5f);
        }

        // Spots round the objective's centre, on a ring just outside the guard camp's posts (2.4
        // out at most) and short of its lair (whose near edge is 3.6 out), turning by a golden angle
        // per minion so successive waves fill it out evenly.
        Vec2 GatherSpot(int lane, int n)
        {
            const float golden = 2.39996f;
            var angle = n * golden;
            var radius = 2.6f + (n % 3) * 0.3f;
            return Objectives[lane].Center + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }
    }
}
