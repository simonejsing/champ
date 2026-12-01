#nullable enable

using System;

namespace Champ.Sim
{
    /// <summary>What the castle can buy for its minions in the throne room.</summary>
    public enum UpgradeKind
    {
        /// <summary>Harder blows: <see cref="Balance.MinionDamageAt"/>.</summary>
        Weapons,

        /// <summary>Lighter wounds: <see cref="Balance.MinionArmourAt"/>.</summary>
        Armour
    }

    /// <summary>An amount of one resource, as an upgrade's price.</summary>
    public readonly struct ResourceCost
    {
        public ResourceKind Kind { get; }
        public int Amount { get; }

        public ResourceCost(ResourceKind kind, int amount)
        {
            Kind = kind;
            Amount = amount;
        }
    }

    public sealed partial class CastleWorld
    {
        static readonly int UpgradeKindCount = Enum.GetValues(typeof(UpgradeKind)).Length;

        readonly int[] _upgrades = new int[UpgradeKindCount];

        /// <summary>
        /// The throne room: between the two inner chambers, north of the dais wall. Upgrades are
        /// bought standing in it.
        /// </summary>
        public static readonly Aabb ThroneRoom = new Aabb(-3.75f, 1.75f, 7.5f, 4.25f);

        /// <summary>
        /// The throne itself, at the back of the throne room facing the dais opening. Solid, like
        /// a wall.
        /// </summary>
        public static readonly Aabb Throne = new Aabb(-0.75f, 4.5f, 1.5f, 1.5f);

        /// <summary>How close to the throne's edge the hero must stand to open the upgrade menu.</summary>
        public const float ThroneReach = 1.5f;

        /// <summary>The hero is alive and within <see cref="ThroneReach"/> of the throne: E opens the upgrades.</summary>
        public bool HeroAtThrone
        {
            get
            {
                if (HeroDead)
                    return false;
                var dx = MathF.Max(0f, MathF.Max(Throne.Left - Hero.X, Hero.X - Throne.Right));
                var dy = MathF.Max(0f, MathF.Max(Throne.Bottom - Hero.Y, Hero.Y - Throne.Top));
                return dx * dx + dy * dy <= ThroneReach * ThroneReach;
            }
        }

        /// <summary>Levels bought of <paramref name="kind"/>, 0 to <see cref="Balance.UpgradeLevels"/>.</summary>
        public int UpgradeLevel(UpgradeKind kind) => _upgrades[(int)kind];

        /// <summary>The price of the next level of <paramref name="kind"/>; null once it is maxed.</summary>
        public ResourceCost[]? UpgradeCost(UpgradeKind kind)
        {
            var next = _upgrades[(int)kind] + 1;
            return next > Balance.UpgradeLevels ? null : Balance.UpgradeCost(kind, next);
        }

        public bool CanBuy(UpgradeKind kind)
        {
            var cost = UpgradeCost(kind);
            if (cost == null)
                return false;
            foreach (var c in cost)
            {
                if (Stockpile[c.Kind] < c.Amount)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Buys the next level of <paramref name="kind"/> if the stockpile covers it. Only waves
        /// sent after the purchase carry it; those already out keep what they set out with.
        /// </summary>
        public bool Buy(UpgradeKind kind)
        {
            if (!CanBuy(kind))
                return false;
            foreach (var c in UpgradeCost(kind)!)
                Stockpile.Add(c.Kind, -c.Amount);
            _upgrades[(int)kind]++;
            return true;
        }
    }
}
