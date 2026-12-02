namespace Champ.Sim
{
    public enum GloamState
    {
        /// <summary>Crouched in the middle of its arena, waiting.</summary>
        Idle,

        /// <summary>Awake and after whoever is in its arena.</summary>
        Fight,

        /// <summary>
        /// Lost its quarry -- the hero fled the arena or fell -- and going back to the middle,
        /// where it heals in full. The fight has to be won in one go.
        /// </summary>
        Return
    }

    /// <summary>
    /// What the Gloam is doing with its turn. Every attack is telegraphed: it plants itself and
    /// shows where the blow will land for <see cref="Gloam.AttackTimer"/> seconds before it comes.
    /// </summary>
    public enum GloamAttack
    {
        /// <summary>Walking after its quarry.</summary>
        None,

        /// <summary>Rearing up: everything within <see cref="Balance.GloamSlamRadius"/> of it is about to be crushed.</summary>
        Slam,

        /// <summary>Aimed along <see cref="Gloam.LungeDirection"/>, about to lunge.</summary>
        LungeWindUp,

        /// <summary>Lunging flat out along <see cref="Gloam.LungeDirection"/>.</summary>
        Lunging,

        /// <summary>Spent after a lunge, standing still for a moment: the hero's opening.</summary>
        LungeRecover,

        /// <summary>
        /// Drawing the dark in: every light within <see cref="Balance.GloamSnuffRadius"/> is about
        /// to go out -- braziers, light bearers' lanterns, and the hero's own.
        /// </summary>
        Snuff
    }

    /// <summary>
    /// The boss: a huge shadow beast in the ruined arena out in the north-east wilds. It cannot be
    /// warded off or reasoned with, only beaten -- and it puts out lights, so waves brought to
    /// fight it need more than one bearer.
    /// </summary>
    public sealed class Gloam
    {
        public Vec2 Position { get; internal set; }
        public float Health { get; internal set; }
        public float MaxHealth => Balance.GloamMaxHealth;
        public float Half => Balance.GloamHalf;
        public bool Alive => Health > 0f;

        public GloamState State { get; internal set; }
        public GloamAttack Attack { get; internal set; }

        /// <summary>Seconds left in the current attack's phase: the wind-up, the lunge, or the recovery.</summary>
        public float AttackTimer { get; internal set; }

        /// <summary>The line a lunge runs along, fixed when it winds up so the hero can step off it.</summary>
        public Vec2 LungeDirection { get; internal set; }

        /// <summary>Below <see cref="Balance.GloamEnrageAt"/> of its health it attacks faster.</summary>
        public bool Enraged => Health < MaxHealth * Balance.GloamEnrageAt;

        /// <summary>Seconds since it last took damage; large when it never has. For hit flashes.</summary>
        public float SinceHurt { get; internal set; } = float.MaxValue;

        internal float SlamCooldown { get; set; }
        internal float LungeCooldown { get; set; }
        internal float SnuffCooldown { get; set; }
        internal bool LungeLanded { get; set; }

        public Gloam(Vec2 home)
        {
            Position = home;
            Health = Balance.GloamMaxHealth;
        }
    }
}
