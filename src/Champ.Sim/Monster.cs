namespace Champ.Sim
{
    public enum MonsterKind
    {
        /// <summary>Tier 1: fast, weak, hunts in packs.</summary>
        Gloomwolf,

        /// <summary>Tier 2: slow and tough, and charges from a distance.</summary>
        Bristleboar,

        /// <summary>Tier 3: lives in the wilds. Slow to swing, long in reach, and hits hard.</summary>
        MossbackTroll
    }

    /// <summary>The fixed numbers behind one kind of monster. See <see cref="Balance.For"/>.</summary>
    public readonly struct MonsterStats
    {
        public string Name { get; }
        public float MaxHealth { get; }

        /// <summary>Damage per bite.</summary>
        public float Damage { get; }

        /// <summary>Seconds between bites.</summary>
        public float AttackInterval { get; }

        /// <summary>Gap between its edge and its target's edge at which it can bite.</summary>
        public float AttackRange { get; }

        public float Speed { get; }

        /// <summary>How close the hero must come, centre to centre, before it notices him.</summary>
        public float AggroRadius { get; }

        /// <summary>How far from its camp it will chase before giving up and going home.</summary>
        public float LeashRadius { get; }

        /// <summary>Half the side of its square collision body.</summary>
        public float Half { get; }

        /// <summary>Damage a charge does if it connects. Zero for monsters that never charge.</summary>
        public float ChargeDamage { get; }

        public float ChargeSpeed { get; }

        /// <summary>How far a charge runs before it gives out.</summary>
        public float ChargeDistance { get; }

        /// <summary>Seconds it stands still, aimed, before it goes: the hero's cue to sidestep.</summary>
        public float ChargeWindUp { get; }

        /// <summary>Seconds after a charge before it can charge again.</summary>
        public float ChargeCooldown { get; }

        public bool Charges => ChargeDamage > 0f;

        /// <summary>These stats with health and every blow's damage multiplied by <paramref name="by"/>.</summary>
        public MonsterStats Toughened(float by) => by == 1f
            ? this
            : new MonsterStats(Name, MaxHealth * by, Damage * by, AttackInterval, AttackRange, Speed, AggroRadius,
                LeashRadius, Half, ChargeDamage * by, ChargeSpeed, ChargeDistance, ChargeWindUp, ChargeCooldown);

        public MonsterStats(string name, float maxHealth, float damage, float attackInterval, float attackRange,
            float speed, float aggroRadius, float leashRadius, float half,
            float chargeDamage = 0f, float chargeSpeed = 0f, float chargeDistance = 0f,
            float chargeWindUp = 0f, float chargeCooldown = 0f)
        {
            ChargeDamage = chargeDamage;
            ChargeSpeed = chargeSpeed;
            ChargeDistance = chargeDistance;
            ChargeWindUp = chargeWindUp;
            ChargeCooldown = chargeCooldown;
            Name = name;
            MaxHealth = maxHealth;
            Damage = damage;
            AttackInterval = attackInterval;
            AttackRange = attackRange;
            Speed = speed;
            AggroRadius = aggroRadius;
            LeashRadius = leashRadius;
            Half = half;
        }
    }

    public enum MonsterState
    {
        /// <summary>At its post, watching for the hero.</summary>
        Idle,

        /// <summary>After the hero, biting whenever it is in reach.</summary>
        Chase,

        /// <summary>
        /// Gave up the chase and heading back to its post, ignoring the hero; it heals in full on
        /// arrival. This is what stops a monster being kited across the map.
        /// </summary>
        Return
    }

    public enum ChargePhase
    {
        /// <summary>Not charging: chasing and biting as usual.</summary>
        None,

        /// <summary>Planted and aimed along <see cref="Monster.ChargeDirection"/>, about to go.</summary>
        WindUp,

        /// <summary>Running flat out along <see cref="Monster.ChargeDirection"/>.</summary>
        Dashing,

        /// <summary>Spent after a charge, standing still for a moment: the hero's opening.</summary>
        Recover
    }

    public sealed class Monster
    {
        public MonsterKind Kind { get; }
        public MonsterStats Stats { get; }
        public Camp Camp { get; }

        /// <summary>Where it stands when idle, near its camp's centre.</summary>
        public Vec2 Post { get; }

        public Vec2 Position { get; internal set; }
        public float Health { get; internal set; }
        public MonsterState State { get; internal set; }

        /// <summary>Seconds until it can bite again.</summary>
        internal float AttackCooldown { get; set; }

        public ChargePhase Charge { get; internal set; }

        /// <summary>Unit direction of the current charge, fixed when it winds up.</summary>
        public Vec2 ChargeDirection { get; internal set; }

        /// <summary>Seconds left in the current charge phase.</summary>
        internal float ChargeTimer { get; set; }

        /// <summary>Seconds until it may charge again.</summary>
        internal float ChargeCooldown { get; set; }

        /// <summary>Whether the current charge has already struck the hero; one hit per charge.</summary>
        internal bool ChargeLanded { get; set; }

        /// <summary>Seconds since it last took damage; large when it never has. For hit flashes.</summary>
        public float SinceHurt { get; internal set; } = float.MaxValue;

        public bool Alive => Health > 0f;

        /// <summary>Back at its post at full health, as when the camp was first made.</summary>
        internal void Revive()
        {
            Position = Post;
            Health = Stats.MaxHealth;
            State = MonsterState.Idle;
            Charge = ChargePhase.None;
            AttackCooldown = 0f;
            ChargeCooldown = 0f;
            SinceHurt = float.MaxValue;
        }

        public Monster(MonsterKind kind, Camp camp, Vec2 post)
        {
            Kind = kind;
            Stats = Balance.For(kind, camp.Objective);
            Camp = camp;
            Post = post;
            Position = post;
            Health = Stats.MaxHealth;
        }
    }
}
