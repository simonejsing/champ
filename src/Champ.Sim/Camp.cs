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
        /// guards. That objective cannot be gathered from while the camp stands.
        /// </summary>
        public int Objective { get; }

        readonly List<Monster> _monsters = new List<Monster>();
        public IReadOnlyList<Monster> Monsters => _monsters;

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

        public Camp(string name, Vec2 center, int objective, MonsterKind kind, IReadOnlyList<Vec2> postOffsets)
        {
            Name = name;
            Objective = objective;
            Center = center;
            for (var i = 0; i < postOffsets.Count; i++)
                _monsters.Add(new Monster(kind, this, center + postOffsets[i]));
        }
    }
}
