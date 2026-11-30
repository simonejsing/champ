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

        /// <summary>
        /// Whether the hero has reached objective <paramref name="objective"/> on an open lane --
        /// from then on the castle sends minion waves down that lane.
        /// </summary>
        public bool Discovered(int objective) => _discovered[objective];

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

            // Discovery: the hero standing in an open lane's clearing.
            var here = HeroDead ? -1 : HeroObjective;
            if (here >= 0 && LaneOpen(here) && !_discovered[here])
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

                if (wave.MinionList.Count == 0)
                    _waves.RemoveAt(w);
            }
        }

        void SendWave(int lane)
        {
            var wave = new Wave(lane);
            var start = LaneStart(lane);
            for (var i = 0; i < Balance.WaveSize; i++)
            {
                var minion = new Minion(wave, i, Balance.MinionMaxHealth)
                {
                    // Single file: each one sets out a step behind the one before.
                    Along = -i * Balance.MinionSpacing,
                    Position = start,
                };
                minion.Spot = GatherSpot(lane, _sent[lane]++);
                wave.MinionList.Add(minion);
            }

            _waves.Add(wave);
        }

        void TickMinion(Minion m, float dt)
        {
            m.Health -= Balance.MinionDecay * dt;
            if (!m.Alive)
                return;

            var lane = m.Wave.Lane;
            switch (m.State)
            {
                case MinionState.Marching:
                    // Straight down the lane, which the layout keeps clear of anything solid.
                    var start = LaneStart(lane);
                    var end = Objectives[lane].Center;
                    var length = (end - start).Length;
                    m.Along += Balance.MinionSpeed * dt;
                    m.Position = start + (end - start) * (Math.Clamp(m.Along, 0f, length) / length);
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
                    // The same rule as the hero's: nothing comes out of a guarded objective.
                    if (GuardingCamp(lane) != null)
                        break;
                    m.Carry += Balance.MinionGatherRate * dt;
                    while (m.Carry >= 1f)
                    {
                        m.Carry -= 1f;
                        AddGain(m.Position, Objectives[lane].Resource, 1);
                    }

                    break;
            }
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
