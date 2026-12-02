#nullable enable

using System.Collections.Generic;

namespace Champ.Sim
{
    public enum MinionState
    {
        /// <summary>Walking the lane in file behind the wave's leader.</summary>
        Marching,

        /// <summary>Arrived; heading for its own spot round the objective.</summary>
        Settling,

        /// <summary>At its spot, gathering whenever the objective is unguarded.</summary>
        Gathering,

        /// <summary>Called to the Gloam's arena while it fights: marching there, or fighting in it.</summary>
        Rallying,

        /// <summary>The rally over: walking back the way it came to its lane, to work again.</summary>
        Returning
    }

    /// <summary>
    /// One of the castle's workers. It walks its lane to the objective and gathers there until it
    /// expires: it loses health steadily from the moment it sets out, so the healthier it arrives,
    /// the longer it works.
    /// </summary>
    public sealed class Minion
    {
        public Wave Wave { get; }

        /// <summary>Its place in the file: 0 leads.</summary>
        public int Index { get; }

        /// <summary>Carries one of its wave's lights. When the last bearer dies, the wave is lost.</summary>
        public bool Bearer { get; }

        /// <summary>
        /// A bearer whose lantern the Gloam has snuffed out. It lives on, but its light is gone for
        /// good: a wave whose every lantern is out is lost in the dark, as if its bearers had died.
        /// </summary>
        public bool LightOut { get; internal set; }

        /// <summary>Carries a lantern that still burns.</summary>
        public bool Lit => Bearer && !LightOut;

        /// <summary>Which of its wave's bearers it is, counting from 0: spreads their posts in a rally.</summary>
        internal int BearerOrdinal { get; set; }

        /// <summary>How far along its way to the arena a rallying minion is (see CastleWorld.RallyPoint).</summary>
        internal int RallyLeg { get; set; }

        /// <summary>Where it turned off its lane to rally, and turns back onto it after.</summary>
        internal Vec2 RallyExit { get; set; }

        public Vec2 Position { get; internal set; }
        public float Health { get; internal set; }
        public float MaxHealth { get; }
        public MinionState State { get; internal set; }

        public bool Alive => Health > 0f;

        /// <summary>Distance walked along the lane; negative while still waiting its turn to set out.</summary>
        internal float Along { get; set; }

        /// <summary>Metres to the side of the lane's line it marches, for its place in the formation.</summary>
        internal float Lateral { get; set; }

        /// <summary>Where round the objective it works.</summary>
        internal Vec2 Spot { get; set; }

        /// <summary>Gathered so far but not yet a whole unit; whole units go straight to the stockpile.</summary>
        internal float Carry { get; set; }

        /// <summary>The monster it is fighting, or null when it is not fighting.</summary>
        public Monster? Foe { get; internal set; }

        /// <summary>Seconds until it can strike again.</summary>
        internal float AttackCooldown { get; set; }

        /// <summary>Seconds since it last took damage; large when it never has. For hit flashes.</summary>
        public float SinceHurt { get; internal set; } = float.MaxValue;

        public Minion(Wave wave, int index, float maxHealth, bool bearer = false)
        {
            Wave = wave;
            Index = index;
            Bearer = bearer;
            MaxHealth = maxHealth;
            Health = maxHealth;
        }
    }

    /// <summary>A group of minions sent down one lane together.</summary>
    public sealed class Wave
    {
        /// <summary>Index into <see cref="CastleWorld.Objectives"/> of the lane it walks.</summary>
        public int Lane { get; }

        internal readonly List<Minion> MinionList = new List<Minion>();
        public IReadOnlyList<Minion> Minions => MinionList;

        /// <summary>
        /// Every light bearer is dead: the rest are lost in the dark, working no more, and fade away
        /// over <see cref="Balance.LostFadeTime"/>.
        /// </summary>
        public bool Lost { get; internal set; }

        /// <summary>Weapons level the castle had bought when it set out; it keeps it for life.</summary>
        public int WeaponLevel { get; }

        /// <summary>Armour level the castle had bought when it set out.</summary>
        public int ArmourLevel { get; }

        /// <summary>Mining level the castle had bought when it set out.</summary>
        public int MiningLevel { get; }

        /// <summary>The formation it marches in, chosen in the castle when it set out.</summary>
        public Formation Formation { get; }

        /// <summary>How many light bearers it set out with.</summary>
        internal int BearerCount { get; set; } = 1;

        /// <summary>Where round the arena its lanterns' posts start, once it has rallied; NaN before.</summary>
        internal float RallyAngle { get; set; } = float.NaN;

        public Wave(int lane, int weaponLevel = 0, int armourLevel = 0, int miningLevel = 0,
            Formation formation = Formation.Line)
        {
            Lane = lane;
            Formation = formation;
            WeaponLevel = weaponLevel;
            ArmourLevel = armourLevel;
            MiningLevel = miningLevel;
        }
    }
}
