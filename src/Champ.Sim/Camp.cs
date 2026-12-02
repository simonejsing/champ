using System;
using System.Collections.Generic;

namespace Champ.Sim
{
    /// <summary>
    /// A group of monsters guarding one spot. Its members chase together: when one notices the
    /// hero, the whole camp does.
    /// </summary>
    public sealed class Camp
    {
        public string Name { get; }
        public Vec2 Center { get; }

        /// <summary>
        /// Index into <see cref="CastleWorld.Objectives"/> of the objective whose lane this camp
        /// guards. That objective cannot be gathered from while the camp stands. -1 for a camp out
        /// in the wilds, which guards no lane.
        /// </summary>
        public int Objective { get; }

        /// <summary>
        /// Index into <see cref="CastleWorld.WildSpots"/> of the wild spot this camp sits on, or
        /// -1 for a lane camp.
        /// </summary>
        public int Wild { get; }

        readonly List<Monster> _monsters = new List<Monster>();
        public IReadOnlyList<Monster> Monsters => _monsters;

        public Lair Lair { get; }

        /// <summary>Seconds a cleared camp waits before coming back, while its lair stands.</summary>
        public float RespawnTime { get; }

        /// <summary>
        /// Seconds until a cleared camp comes back, or null when it is not counting down: still
        /// standing, or its lair destroyed.
        /// </summary>
        public float? Respawn { get; internal set; }

        /// <summary>Cleared with its lair destroyed: it will never come back.</summary>
        public bool Gone => Lair.Destroyed && Cleared;

        /// <summary>The lane's halfway camp, as opposed to the guard sitting on its objective.</summary>
        public bool Halfway { get; }

        /// <summary>Has been cleared at least once, whatever has come back since.</summary>
        public bool EverCleared { get; internal set; }

        /// <summary>True once every member is dead.</summary>
        public bool Cleared
        {
            get
            {
                for (var i = 0; i < _monsters.Count; i++)
                {
                    if (_monsters[i].Alive)
                        return false;
                }

                return true;
            }
        }

        /// <summary>
        /// A camp of <paramref name="members"/>, posted evenly round a small ring about
        /// <paramref name="center"/> -- wider for bigger groups, so nobody starts on top of anyone.
        /// </summary>
        public Camp(string name, Vec2 center, int objective, IReadOnlyList<MonsterKind> members, Lair lair, float respawnTime,
            bool halfway = false, int wild = -1)
        {
            Wild = wild;
            Halfway = halfway;
            Name = name;
            Objective = objective;
            Center = center;
            Lair = lair;
            RespawnTime = respawnTime;
            var radius = members.Count <= 1 ? 0f : members.Count <= 3 ? 1.6f : 2.4f;
            for (var i = 0; i < members.Count; i++)
            {
                var angle = MathF.PI * 0.5f + i * MathF.PI * 2f / members.Count;
                var post = center + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                _monsters.Add(new Monster(members[i], this, post));
            }
        }
    }
}
