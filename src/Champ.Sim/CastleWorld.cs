using System;
using System.Collections.Generic;

namespace Champ.Sim
{
    /// <summary>
    /// Top-down world: Y-up, X-right, origin at the courtyard centre. The keep sits in
    /// the middle of a much larger outdoor map -- see <see cref="Bounds"/>.
    /// </summary>
    public sealed partial class CastleWorld
    {
        public const float HeroHalf = 0.4f;
        public const float Speed = 7.5f;

        /// <summary>How far a torch's light reaches.</summary>
        public const float TorchRange = 7f;

        /// <summary>
        /// Light reaching every point regardless of torches, so nothing renders pure black and
        /// the map stays navigable away from the keep. The renderer tints it with the torch
        /// colour, so unlit ground reads as the same firelight, only fainter.
        /// </summary>
        public const float AmbientLight = 0.35f;

        /// <summary>How bright one torch is at its own post.</summary>
        public const float TorchIntensity = 1.5f;

        public Vec2 Hero { get; private set; }

        /// <summary>Full extent of the map. The hero is clamped inside it.</summary>
        public Aabb Bounds { get; }

        /// <summary>
        /// Ground patches ordered back-to-front: later entries paint over earlier ones.
        /// 3D renderers should lift entry i by i * step so overlapping patches do not
        /// z-fight -- deriving elevation from the index keeps it in step with paint order.
        /// </summary>
        public IReadOnlyList<Surface> Surfaces { get; }

        public IReadOnlyList<Aabb> Walls { get; }

        /// <summary>
        /// Torch posts: around all four outer walls, flanking every gate, down the first stretch of
        /// each lane, at the corners of each objective clearing, and through the rooms inside the
        /// keep. Decoration only -- they don't block the hero.
        /// </summary>
        public IReadOnlyList<Vec2> Torches { get; }

        /// <summary>
        /// One neutral objective per lane, in gate order: west (forest), east (quarry),
        /// south (iron mine), north (gold mine).
        /// </summary>
        public IReadOnlyList<Objective> Objectives { get; }

        /// <summary>Scenery: trees, rocks and ore around the objectives and out in the wilds.</summary>
        public IReadOnlyList<Prop> Props { get; }

        /// <summary>Half the map's side. The keep sits at the centre, lanes run out to near the edge.</summary>
        public const float MapHalf = 130f;

        /// <summary>Distance from the keep's centre to each objective's centre.</summary>
        public const float ObjectiveDistance = 110f;

        /// <summary>Side of each square objective clearing.</summary>
        public const float ObjectiveSize = 24f;

        /// <summary>Half the width of every lane path and gate opening.</summary>
        public const float LaneHalfWidth = 2f;

        // The keep's outer wall faces.
        const float KeepHalfW = 16f;
        const float KeepHalfH = 10f;

        /// <summary>Where the hero starts, and where a recall lands: just inside the south gate.</summary>
        public static readonly Vec2 Home = new Vec2(0f, -7.2f);

        /// <summary>Seconds a recall channels before the hero is home. Moving cancels it.</summary>
        public const float RecallTime = 2f;

        /// <summary>
        /// Seconds into a recall, or null when not recalling. The channel is what keeps recall from
        /// being an instant escape: it has to be started somewhere safe enough to stand still.
        /// </summary>
        public float? Recall { get; private set; }

        /// <summary>Starts recalling to <see cref="Home"/>. Pressing it again mid-channel does nothing.</summary>
        public void StartRecall() => Recall ??= 0f;

        public CastleWorld()
        {
            Hero = Home;
            Bounds = new Aabb(-MapHalf, -MapHalf, MapHalf * 2f, MapHalf * 2f);
            Objectives = BuildObjectives();
            WildSpots = BuildWildSpots();
            Surfaces = BuildSurfaces(Bounds, Objectives, WildSpots);
            Walls = BuildKeep();
            Torches = BuildTorches(Objectives);
            _torchOut = new float[Torches.Count];
            Ruins = BuildRuins();
            Props = BuildProps(Objectives, WildSpots);
            Camps = BuildCamps(Objectives, WildSpots);
            Gloam = new Gloam(ArenaCenter);
            _lanesOpen = new bool[Objectives.Count];
            _lanesOpen[0] = true; // the Forest: where every game starts
            _discovered = new bool[Objectives.Count];
            _nextWave = new float[Objectives.Count];
            _sent = new int[Objectives.Count];
            _secured = new bool[Objectives.Count];
        }

        /// <summary>
        /// Puts the hero at <paramref name="position"/> without walking there -- respawning at the
        /// keep, debug jumps and tests. No collision check: the caller picks open ground.
        /// </summary>
        public void PlaceHero(Vec2 position) => Hero = position;

        /// <summary>Everything gathered so far, by the hero now and by minions later.</summary>
        public Stockpile Stockpile { get; } = new Stockpile();

        /// <summary>
        /// Index into <see cref="Objectives"/> of the clearing the hero stands in, or -1 outside
        /// them all. Gathering works anywhere inside a clearing.
        /// </summary>
        public int HeroObjective
        {
            get
            {
                for (var i = 0; i < Objectives.Count; i++)
                {
                    var a = Objectives[i].Area;
                    if (Hero.X >= a.Left && Hero.X <= a.Right && Hero.Y >= a.Bottom && Hero.Y <= a.Top)
                        return i;
                }

                return -1;
            }
        }

        /// <summary>
        /// Seconds into the current gathering swing, or null when not gathering. A swing needs the
        /// gather key held, the hero standing still inside a clearing, and every camp on that
        /// clearing's lane defeated (see <see cref="GuardingCamp"/>); letting go, stepping or
        /// leaving throws the swing away.
        /// </summary>
        public float? Gather { get; private set; }

        // The living hero's turn: gathering, recall and movement. Attacking and everything the
        // monsters do happen in Tick (CastleWorld.Combat.cs) around this.
        void TickHero(float dt, Vec2 input, bool gather)
        {
            var still = input.LengthSquared <= 0f;
            if (gather && still && Recall == null && GatherSite(out var kind, out var swingTime))
            {
                var swing = (Gather ?? 0f) + dt;
                if (swing >= swingTime)
                {
                    AddGain(Hero, kind, Balance.HeroGatherAmount);
                    swing -= swingTime;
                }

                Gather = swing;
            }
            else
            {
                Gather = null;
            }

            if (Recall is float recall)
            {
                if (!still)
                {
                    // Walking off breaks the channel; the step below still happens.
                    Recall = null;
                }
                else
                {
                    recall += dt;
                    if (recall >= RecallTime)
                    {
                        Recall = null;
                        Hero = Home;
                    }
                    else
                    {
                        Recall = recall;
                    }

                    return;
                }
            }

            Hero = Move(Hero, input.Normalized() * (Speed * dt), HeroHalf);
        }

        /// <summary>
        /// Steps a square body of half-size <paramref name="half"/> by <paramref name="delta"/>,
        /// one axis at a time so it slides along whatever it runs into. Shared by the hero and
        /// monsters, so everything collides with the world the same way.
        /// </summary>
        Vec2 Move(Vec2 from, Vec2 delta, float half)
        {
            // Clamp each candidate to the map before testing it, so running into the world
            // edge slides along it the same way running into a wall does.
            var at = from;
            var x = Math.Clamp(at.X + delta.X, Bounds.Left + half, Bounds.Right - half);
            if (!Collides(new Vec2(x, at.Y), half))
                at = new Vec2(x, at.Y);
            var y = Math.Clamp(at.Y + delta.Y, Bounds.Bottom + half, Bounds.Top - half);
            if (!Collides(new Vec2(at.X, y), half))
                at = new Vec2(at.X, y);
            return at;
        }

        /// <summary>
        /// Distance from <paramref name="origin"/> along the unit <paramref name="direction"/> to
        /// the first wall, or <paramref name="maxDistance"/> if nothing is hit sooner. A ray that
        /// only grazes a wall face does not count as a hit.
        /// </summary>
        public float CastRay(Vec2 origin, Vec2 direction, float maxDistance)
        {
            var nearest = maxDistance;
            for (var i = 0; i < Walls.Count; i++)
            {
                var wall = Walls[i];
                var enter = 0f;
                var exit = nearest;
                if (Slab(origin.X, direction.X, wall.Left, wall.Right, ref enter, ref exit) &&
                    Slab(origin.Y, direction.Y, wall.Bottom, wall.Top, ref enter, ref exit))
                    nearest = enter;
            }

            return nearest;
        }

        // Narrows [enter, exit] to where the ray is between min and max on one axis.
        static bool Slab(float origin, float direction, float min, float max, ref float enter, ref float exit)
        {
            if (MathF.Abs(direction) < 1e-6f)
                return origin > min && origin < max;

            var t1 = (min - origin) / direction;
            var t2 = (max - origin) / direction;
            if (t1 > t2)
            {
                var swap = t1;
                t1 = t2;
                t2 = swap;
            }

            if (t1 > enter)
                enter = t1;
            if (t2 < exit)
                exit = t2;
            return enter < exit;
        }

        bool Collides(Vec2 position, float half)
        {
            var box = new Aabb(
                position.X - half,
                position.Y - half,
                half * 2f,
                half * 2f);
            for (var i = 0; i < Walls.Count; i++)
            {
                if (box.Intersects(Walls[i]))
                    return true;
            }

            if (box.Intersects(Throne))
                return true;
            for (var i = 0; i < Ruins.Count; i++)
            {
                if (box.Intersects(Ruins[i]))
                    return true;
            }

            // Props are solid too. A plain scan is cheap at a few hundred boxes; a spatial grid
            // can replace it once monsters and minions start asking the same question.
            for (var i = 0; i < Props.Count; i++)
            {
                if (box.Intersects(Props[i].Box))
                    return true;
            }

            // So is every lair still standing.
            for (var i = 0; i < Camps.Count; i++)
            {
                var lair = Camps[i].Lair;
                if (!lair.Destroyed && box.Intersects(lair.Box))
                    return true;
            }

            return false;
        }

        static List<Objective> BuildObjectives()
        {
            const float d = ObjectiveDistance;
            const float half = ObjectiveSize * 0.5f;
            return new List<Objective>
            {
                new("Forest", ResourceKind.Wood, new Aabb(-d - half, -half, ObjectiveSize, ObjectiveSize),
                    SurfaceKind.Forest, PropKind.Tree),
                new("Quarry", ResourceKind.Stone, new Aabb(d - half, -half, ObjectiveSize, ObjectiveSize),
                    SurfaceKind.Quarry, PropKind.Rock),
                new("Iron Mine", ResourceKind.Iron, new Aabb(-half, -d - half, ObjectiveSize, ObjectiveSize),
                    SurfaceKind.IronMine, PropKind.IronOre),
                new("Gold Mine", ResourceKind.Gold, new Aabb(-half, d - half, ObjectiveSize, ObjectiveSize),
                    SurfaceKind.GoldMine, PropKind.GoldOre),
            };
        }

        static List<Surface> BuildSurfaces(Aabb bounds, IReadOnlyList<Objective> objectives, IReadOnlyList<Objective> wildSpots)
        {
            // Back-to-front: grass everywhere, the objective clearings, the four lane paths
            // (4 wide, matching the gate openings) from each wall face to its clearing's near
            // edge, and the keep's stone floor on top.
            const float w = LaneHalfWidth * 2f;
            const float reach = ObjectiveDistance - ObjectiveSize * 0.5f;
            var surfaces = new List<Surface> { new(bounds, SurfaceKind.Grass) };
            for (var i = 0; i < objectives.Count; i++)
                surfaces.Add(new Surface(objectives[i].Area, objectives[i].Ground));
            for (var i = 0; i < wildSpots.Count; i++)
                surfaces.Add(new Surface(wildSpots[i].Area, wildSpots[i].Ground));
            surfaces.Add(new Surface(ArenaFloor, SurfaceKind.Ruins));
            surfaces.Add(new Surface(new Aabb(-reach, -LaneHalfWidth, reach - KeepHalfW, w), SurfaceKind.Path));
            surfaces.Add(new Surface(new Aabb(KeepHalfW, -LaneHalfWidth, reach - KeepHalfW, w), SurfaceKind.Path));
            surfaces.Add(new Surface(new Aabb(-LaneHalfWidth, -reach, w, reach - KeepHalfH), SurfaceKind.Path));
            surfaces.Add(new Surface(new Aabb(-LaneHalfWidth, KeepHalfH, w, reach - KeepHalfH), SurfaceKind.Path));
            surfaces.Add(new Surface(new Aabb(-KeepHalfW, -KeepHalfH, KeepHalfW * 2f, KeepHalfH * 2f), SurfaceKind.Stone));
            return surfaces;
        }

        static List<Vec2> BuildTorches(IReadOnlyList<Objective> objectives)
        {
            // Outside, 2.5 units clear of the outer wall faces (the walls span x +-16, y +-10);
            // inside, one in each room. The renderer's lights cast shadows, so a torch on
            // one side of a wall never lights the other.
            var torches = new List<Vec2>
            {
                // South and north walls; the +-3 pairs flank the 4-wide gates.
                new(-14f, -12.5f), new(-8f, -12.5f), new(-3f, -12.5f), new(3f, -12.5f), new(8f, -12.5f), new(14f, -12.5f),
                new(-14f, 12.5f), new(-8f, 12.5f), new(-3f, 12.5f), new(3f, 12.5f), new(8f, 12.5f), new(14f, 12.5f),
                // West and east walls, again flanking the gates at +-3.
                new(-18.5f, -7f), new(-18.5f, -3f), new(-18.5f, 3f), new(-18.5f, 7f),
                new(18.5f, -7f), new(18.5f, -3f), new(18.5f, 3f), new(18.5f, 7f),
                // Corners
                new(-18.5f, -12.5f), new(18.5f, -12.5f), new(-18.5f, 12.5f), new(18.5f, 12.5f),
                // Inside the keep: courtyard, both side chambers, the throne area between them, the
                // two side corridors and the north room.
                new(-7f, -6f), new(7f, -6f), new(-7f, 0f), new(7f, 0f),
                new(-7f, 4.3f), new(7f, 4.3f),
                new(-2.6f, 5f), new(2.6f, 5f), // flanking the throne
                new(-13f, 3f), new(13f, 3f),
                new(-9f, 8f), new(9f, 8f),
            };

            // Both sides of each lane for its first stretch out of the gate, so leaving the keep
            // feels like walking a road rather than stepping off into the dark.
            for (var step = 8f; step <= 22f; step += 7f)
            {
                torches.Add(new Vec2(-KeepHalfW - step, -3f));
                torches.Add(new Vec2(-KeepHalfW - step, 3f));
                torches.Add(new Vec2(KeepHalfW + step, -3f));
                torches.Add(new Vec2(KeepHalfW + step, 3f));
                torches.Add(new Vec2(-3f, -KeepHalfH - step));
                torches.Add(new Vec2(3f, -KeepHalfH - step));
                torches.Add(new Vec2(-3f, KeepHalfH + step));
                torches.Add(new Vec2(3f, KeepHalfH + step));
            }

            // A beacon at each corner of every objective clearing, so the lane's end shows
            // from a distance.
            const float inset = 3f;
            for (var i = 0; i < objectives.Count; i++)
            {
                var a = objectives[i].Area;
                torches.Add(new Vec2(a.Left + inset, a.Bottom + inset));
                torches.Add(new Vec2(a.Right - inset, a.Bottom + inset));
                torches.Add(new Vec2(a.Left + inset, a.Top - inset));
                torches.Add(new Vec2(a.Right - inset, a.Top - inset));
            }

            // The arena's braziers: the only light out in the ruins, and the Gloam's to put out.
            torches.AddRange(ArenaBraziers());

            return torches;
        }

        static List<Prop> BuildProps(IReadOnlyList<Objective> objectives, IReadOnlyList<Objective> wildSpots)
        {
            var props = new List<Prop>();

            // Around each objective: a loose grid of its own prop, jittered, with the middle
            // left open as the gathering spot and the lane's approach kept clear.
            const float spacing = 3.2f;
            for (var i = 0; i < objectives.Count; i++)
            {
                var o = objectives[i];
                var c = o.Center;
                var a = o.Area;
                // Unit vector from the clearing back towards the keep -- the side the lane enters.
                var home = (new Vec2(0f, 0f) - c).Normalized();
                var cell = 0;
                for (var y = a.Bottom + 2f; y <= a.Top - 2f; y += spacing)
                for (var x = a.Left + 2f; x <= a.Right - 2f; x += spacing)
                {
                    cell++;
                    var h = Hash(cell, i, 7u);
                    var px = x + ((h & 0xFF) / 255f - 0.5f) * 1.6f;
                    var py = y + (((h >> 8) & 0xFF) / 255f - 0.5f) * 1.6f;
                    var off = new Vec2(px - c.X, py - c.Y);
                    // The open middle: the gathering spot, its guard camp and the camp's lair.
                    if (off.Length < 7f)
                        continue;
                    // Keep the lane's line into the clearing open on the keep side.
                    var along = off.X * home.X + off.Y * home.Y;
                    var across = MathF.Abs(off.X * home.Y - off.Y * home.X);
                    if (along > 0f && across < LaneHalfWidth + 1.5f)
                        continue;
                    if ((h >> 16) % 4 == 0)
                        continue;
                    // Clear of the corner beacons (see BuildTorches), or a torch ends up inside one.
                    if (MathF.Min(px - a.Left, a.Right - px) < 5f && MathF.Min(py - a.Bottom, a.Top - py) < 5f)
                        continue;
                    var size = PropSize(o.Props) * (0.8f + ((h >> 20) & 0xFF) / 255f * 0.4f);
                    props.Add(new Prop(new Aabb(px - size * 0.5f, py - size * 0.5f, size, size), o.Props));
                }
            }

            // The wilds between the lanes: scattered trees and the odd boulder, so the open
            // ground has landmarks and movement across it reads. Kept off the lanes, out of the
            // clearings and clear of the keep.
            for (var n = 0; n < 900; n++)
            {
                var h = Hash(n, 0, 31u);
                var px = ((h & 0xFFFF) / 65535f * 2f - 1f) * (MapHalf - 3f);
                var py = (((h >> 16) & 0xFFFF) / 65535f * 2f - 1f) * (MapHalf - 3f);
                if (MathF.Abs(px) < LaneHalfWidth + 6f || MathF.Abs(py) < LaneHalfWidth + 6f)
                    continue;
                if (MathF.Abs(px) < KeepHalfW + 12f && MathF.Abs(py) < KeepHalfH + 12f)
                    continue;
                var inClearing = false;
                for (var i = 0; i < objectives.Count && !inClearing; i++)
                {
                    var a = objectives[i].Area;
                    inClearing = px > a.Left - 2f && px < a.Right + 2f && py > a.Bottom - 2f && py < a.Top + 2f;
                }

                for (var i = 0; i < wildSpots.Count && !inClearing; i++)
                {
                    var a = wildSpots[i].Area;
                    inClearing = px > a.Left - 3f && px < a.Right + 3f && py > a.Bottom - 3f && py < a.Top + 3f;
                }

                // The arena keeps its own ground clear: nothing grows in the ruins.
                var arena = ArenaFloor;
                if (px > arena.Left - 3f && px < arena.Right + 3f && py > arena.Bottom - 3f && py < arena.Top + 3f)
                    inClearing = true;

                if (inClearing)
                    continue;
                var g = Hash(n, 1, 59u);
                // Thin the scatter, a little denser further out.
                var far = MathF.Max(MathF.Abs(px), MathF.Abs(py)) / MapHalf;
                if ((g & 0xFF) / 255f > 0.12f + far * 0.15f)
                    continue;
                var kind = (g >> 8) % 6 == 0 ? PropKind.Rock : PropKind.Tree;
                var size = PropSize(kind) * (0.8f + ((g >> 16) & 0xFF) / 255f * 0.5f);
                props.Add(new Prop(new Aabb(px - size * 0.5f, py - size * 0.5f, size, size), kind));
            }

            AddWildProps(props, wildSpots);
            return props;
        }

        static float PropSize(PropKind kind) => kind switch
        {
            PropKind.Tree => 1.6f,
            PropKind.Rock => 1.4f,
            PropKind.Moonstone => 0.9f,
            PropKind.Ghostcap => 0.8f,
            _ => 1.1f,
        };

        // Deterministic layout hash -- System.Random's sequence differs between .NET and Unity's
        // Mono, and the map must come out the same everywhere.
        static uint Hash(int x, int y, uint seed)
        {
            var h = (uint)(x * 374761393) + (uint)(y * 668265263) + seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        static List<Aabb> BuildKeep()
        {
            const float t = 1.2f;
            var walls = new List<Aabb>
            {
                // Outer shell with a 4-wide gate in the middle of each side, one per lane.
                new(-16f, -10f, 14f, t),          // south, either side of the gate
                new(2f, -10f, 14f, t),
                new(-16f, 10f - t, 14f, t),       // north
                new(2f, 10f - t, 14f, t),
                new(-16f, -10f, t, 8f),           // west
                new(-16f, 2f, t, 8f),
                new(16f - t, -10f, t, 8f),        // east
                new(16f - t, 2f, t, 8f),
                // Inner west chamber
                new(-11f, -3f, t, 9f),
                new(-11f, 6f, 7f, t),
                new(-4f, 2f, t, 4f + t),
                // Inner east chamber (mirror of west: outer face at x = 11)
                new(11f - t, -3f, t, 9f),
                new(4f, 6f, 7f, t),
                new(4f - t, 2f, t, 4f + t),
                // Throne dais wall with a centre opening
                new(-8f, 1.5f, 6.2f, t),
                new(1.8f, 1.5f, 6.2f, t),
            };
            return walls;
        }
    }
}
