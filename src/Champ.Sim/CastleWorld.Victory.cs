#nullable enable

namespace Champ.Sim
{
    public sealed partial class CastleWorld
    {
        /// <summary>Seconds of play so far: the clock the victory screen reports.</summary>
        public float GameTime { get; private set; }

        /// <summary>The <see cref="GameTime"/> the Gloam fell at, or null while it stands. The game is won.</summary>
        public float? WonAt { get; private set; }

        public bool Won => WonAt != null;

        /// <summary>How many times the hero has fallen.</summary>
        public int HeroDeaths { get; private set; }

        /// <summary>Waves the castle has sent out, down every lane together.</summary>
        public int WavesSent { get; private set; }

        /// <summary>Minions in all those waves.</summary>
        public int MinionsSent { get; private set; }

        /// <summary>Everything ever gathered, by the hero and minions alike -- spending does not take from it.</summary>
        public Stockpile Gathered { get; } = new Stockpile();

        /// <summary>Lairs razed, on the lanes and in the wilds.</summary>
        public int LairsRazed
        {
            get
            {
                var n = 0;
                for (var i = 0; i < Camps.Count; i++)
                {
                    if (Camps[i].Lair.Destroyed)
                        n++;
                }

                return n;
            }
        }

        /// <summary>Lanes whose every lair is razed.</summary>
        public int LanesSecured
        {
            get
            {
                var n = 0;
                for (var i = 0; i < _secured.Length; i++)
                {
                    if (_secured[i])
                        n++;
                }

                return n;
            }
        }

        /// <summary>Upgrade levels bought, every kind together.</summary>
        public int UpgradesBought
        {
            get
            {
                var n = 0;
                foreach (UpgradeKind kind in System.Enum.GetValues(typeof(UpgradeKind)))
                    n += UpgradeLevel(kind);
                return n;
            }
        }

        /// <summary>Debug: fells the Gloam on the spot, wherever it is, to reach the victory screen quickly.</summary>
        public void DebugSlayGloam()
        {
            if (Gloam.Alive)
                HurtGloam(Gloam.Health, byMinion: false);
        }
    }
}
