using System;
using System.Linq;
using Champ.Sim;
using Xunit;

public class MapTests
{
    // Walks the hero through each waypoint in turn, steering straight at it, and fails if a wall
    // stops him getting within reach of one.
    static void Walk(CastleWorld world, params Vec2[] waypoints)
    {
        const float dt = 1f / 60f;
        foreach (var target in waypoints)
        {
            var steps = 0;
            while ((target - world.Hero).Length > 0.2f)
            {
                world.Tick(dt, target - world.Hero);
                Assert.True(++steps < 60 * 60, $"stuck at ({world.Hero.X:0.0}, {world.Hero.Y:0.0}) heading for ({target.X}, {target.Y})");
            }
        }
    }

    [Theory]
    [InlineData("Forest")]
    [InlineData("Quarry")]
    [InlineData("Iron Mine")]
    [InlineData("Gold Mine")]
    public void Every_objective_is_reachable_from_the_start(string name)
    {
        // A layout test, not a fight: the camps along the way would otherwise kill him.
        var world = new CastleWorld { Invulnerable = true };
        var c = world.Objectives.Single(o => o.Name == name).Center;
        if (MathF.Abs(c.X) > MathF.Abs(c.Y))
        {
            // West/east: across the courtyard, up the side corridor, out the side gate.
            var side = MathF.Sign(c.X);
            Walk(world, new Vec2(side * 13f, -6f), new Vec2(side * 13f, 0f), c);
        }
        else
        {
            // South: straight along x = 0. North: through the dais opening, round the throne
            // and back to x = 0 for the north gate.
            if (c.Y > 0f)
                Walk(world, new Vec2(0f, 3f), new Vec2(2.2f, 3.6f), new Vec2(2.2f, 7f), new Vec2(0f, 7.5f), c);
            else
                Walk(world, c);
        }
    }

    [Fact]
    public void Props_block_the_hero()
    {
        var world = new CastleWorld();
        // A tree out in the wilds, approached from open ground beside it.
        var tree = world.Props.First(p => p.Kind == PropKind.Tree && MathF.Abs(p.Box.CenterX) > 40f && MathF.Abs(p.Box.CenterY) > 40f);
        var box = tree.Box;
        var start = new Vec2(box.CenterX, box.Bottom - 3f);
        var target = new Vec2(box.CenterX, box.Top + 3f);

        world.PlaceHero(start);
        for (var i = 0; i < 120; i++)
            world.Tick(1f / 60f, target - world.Hero);

        Assert.True(world.Hero.Y + CastleWorld.HeroHalf <= box.Bottom + 0.001f,
            $"hero at y={world.Hero.Y:0.00} walked into the tree spanning y={box.Bottom:0.00}..{box.Top:0.00}");
    }

    [Fact]
    public void Four_lanes_lead_to_four_different_resources()
    {
        var world = new CastleWorld();
        Assert.Equal(4, world.Objectives.Count);
        var seen = new System.Collections.Generic.HashSet<ResourceKind>();
        foreach (var o in world.Objectives)
            Assert.True(seen.Add(o.Resource));
    }
}

public class LayoutTests
{
    [Fact]
    public void No_prop_stands_on_a_torch()
    {
        var world = new CastleWorld();
        foreach (var t in world.Torches)
        foreach (var p in world.Props)
        {
            var b = p.Box;
            Assert.False(t.X > b.Left - 0.3f && t.X < b.Right + 0.3f && t.Y > b.Bottom - 0.3f && t.Y < b.Top + 0.3f,
                $"torch at ({t.X}, {t.Y}) is inside a {p.Kind}");
        }
    }
}
