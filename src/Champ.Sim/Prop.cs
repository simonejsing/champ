namespace Champ.Sim
{
    public enum PropKind
    {
        Tree,
        Rock,
        IronOre,
        GoldOre,
        Moonstone,
        Ghostcap
    }

    /// <summary>
    /// Scenery standing on the ground. Props are solid, like walls; the layout keeps them off the
    /// lanes, out of each objective's centre and away from the keep, so none can wall off a route.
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
