namespace Champ.Sim
{
    /// <summary>What an objective yields once someone gathers there.</summary>
    public enum ResourceKind
    {
        Wood,
        Stone,
        Iron,
        Gold,

        /// <summary>Rare: gathered by the hero from the moonglades in the northern wilds.</summary>
        Moonstone,

        /// <summary>Rare: gathered by the hero from the mires in the southern wilds.</summary>
        Ghostcap
    }

    /// <summary>
    /// A neutral objective at the far end of one lane: a clearing whose ground kind marks what
    /// can be gathered there. One lane leaves each castle gate and ends at one of these.
    /// </summary>
    public readonly struct Objective
    {
        public string Name { get; }
        public ResourceKind Resource { get; }

        /// <summary>The clearing itself, painted as <see cref="Ground"/>.</summary>
        public Aabb Area { get; }

        public SurfaceKind Ground { get; }

        /// <summary>The kind of prop scattered around the clearing (trees in the forest, etc.).</summary>
        public PropKind Props { get; }

        public Vec2 Center => new Vec2(Area.CenterX, Area.CenterY);

        public Objective(string name, ResourceKind resource, Aabb area, SurfaceKind ground, PropKind props)
        {
            Name = name;
            Resource = resource;
            Area = area;
            Ground = ground;
            Props = props;
        }
    }
}
