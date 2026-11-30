namespace Champ.Sim
{
    /// <summary>
    /// The den a camp comes back from. While it stands, a cleared camp respawns after a countdown;
    /// destroyed, the camp is gone for good. Solid, and tough enough that tearing one down is a
    /// commitment rather than something done in passing.
    /// </summary>
    public sealed class Lair
    {
        public Vec2 Position { get; }

        /// <summary>Half the side of its square footprint.</summary>
        public float Half { get; }

        public float MaxHealth { get; }
        public float Health { get; internal set; }

        public bool Destroyed => Health <= 0f;

        /// <summary>Seconds since it last took damage; large when it never has. For hit flashes.</summary>
        public float SinceHurt { get; internal set; } = float.MaxValue;

        public Aabb Box => new Aabb(Position.X - Half, Position.Y - Half, Half * 2f, Half * 2f);

        public Lair(Vec2 position, float half, float maxHealth)
        {
            Position = position;
            Half = half;
            MaxHealth = maxHealth;
            Health = maxHealth;
        }
    }
}
