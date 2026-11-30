namespace Champ.Sim
{
    public enum PropKind
    {
        Tree,
        Rock,
        IronOre,
        GoldOre
    }

    /// <summary>
    /// Scenery standing on the ground. Decoration only for now: props do not block anyone, so
    /// they can never wall off a lane or trap the hero.
    /// </summary>
    public readonly struct Prop
    {
        public Aabb Box { get; }
        public PropKind Kind { get; }

        public Prop(Aabb box, PropKind kind)
        {
            Box = box;
            Kind = kind;
        }
    }
}
