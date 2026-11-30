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
        var world = new CastleWorld();
        var c = world.Objectives.Single(o => o.Name == name).Center;
        if (MathF.Abs(c.X) > MathF.Abs(c.Y))
        {
            // West/east: across the courtyard, up the side corridor, out the side gate.
            var side = MathF.Sign(c.X);
            Walk(world, new Vec2(side * 13f, -6f), new Vec2(side * 13f, 0f), c);
        }
        else
        {
            // South/north: straight along x = 0, through the dais opening for the north gate.
            Walk(world, c);
        }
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
