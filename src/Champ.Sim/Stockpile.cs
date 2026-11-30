using System;

namespace Champ.Sim
{
    /// <summary>The castle's store of every resource. Whatever the hero or minions gather lands here.</summary>
    public sealed class Stockpile
    {
        static readonly int KindCount = Enum.GetValues(typeof(ResourceKind)).Length;

        readonly int[] _amounts = new int[KindCount];

        public int this[ResourceKind kind] => _amounts[(int)kind];

        public void Add(ResourceKind kind, int amount) => _amounts[(int)kind] += amount;

        /// <summary>Adds <paramref name="amount"/> of every resource -- the debug grant.</summary>
        public void AddAll(int amount)
        {
            for (var i = 0; i < _amounts.Length; i++)
                _amounts[i] += amount;
        }
    }
}
