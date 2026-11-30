namespace Champ.Sim
{
    /// <summary>
    /// Every gameplay number worth tuning, in one place, so playtest feedback ("gathering is too
    /// slow") is a one-line change. Layout and rendering constants stay beside the code they shape.
    /// </summary>
    public static class Balance
    {
        /// <summary>Seconds the hero spends on one gathering swing.</summary>
        public const float HeroGatherTime = 1f;

        /// <summary>Resources one gathering swing by the hero yields.</summary>
        public const int HeroGatherAmount = 1;

        /// <summary>What the debug key (F1) adds of every resource.</summary>
        public const int DebugResourceGrant = 100;
    }
}
