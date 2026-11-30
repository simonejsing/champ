using System.Linq;
using Champ.Sim;
using Xunit;

public class GatherTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    static CastleWorld AtObjective(string name, out ResourceKind resource)
    {
        var world = new CastleWorld();
        var o = world.Objectives.Single(x => x.Name == name);
        world.PlaceHero(o.Center);
        resource = o.Resource;
        return world;
    }

    static void Hold(CastleWorld world, float seconds, Vec2 move, bool gather)
    {
        for (var t = 0f; t < seconds; t += Dt)
            world.Tick(Dt, move, gather);
    }

    [Theory]
    [InlineData("Forest", ResourceKind.Wood)]
    [InlineData("Quarry", ResourceKind.Stone)]
    [InlineData("Iron Mine", ResourceKind.Iron)]
    [InlineData("Gold Mine", ResourceKind.Gold)]
    public void Each_objective_yields_its_own_resource(string name, ResourceKind expected)
    {
        var world = AtObjective(name, out var resource);
        Assert.Equal(expected, resource);
        Hold(world, Balance.HeroGatherTime * 3f + 0.05f, Still, gather: true);
        Assert.Equal(Balance.HeroGatherAmount * 3, world.Stockpile[expected]);
    }

    [Fact]
    public void Nothing_is_gathered_outside_a_clearing()
    {
        var world = new CastleWorld();
        world.PlaceHero(new Vec2(0f, -60f));
        Hold(world, Balance.HeroGatherTime * 3f, Still, gather: true);
        Assert.Equal(0, world.Stockpile[ResourceKind.Iron]);
        Assert.Null(world.Gather);
    }

    [Fact]
    public void Releasing_the_key_or_moving_throws_the_swing_away()
    {
        var world = AtObjective("Forest", out _);
        Hold(world, Balance.HeroGatherTime * 0.8f, Still, gather: true);
        world.Tick(Dt, Still, gather: false);
        Hold(world, Balance.HeroGatherTime * 0.8f, Still, gather: true);
        Assert.Equal(0, world.Stockpile[ResourceKind.Wood]);

        world.Tick(Dt, new Vec2(1f, 0f), gather: true);
        Hold(world, Balance.HeroGatherTime * 0.8f, Still, gather: true);
        Assert.Equal(0, world.Stockpile[ResourceKind.Wood]);
    }

    [Fact]
    public void Debug_grant_adds_every_resource()
    {
        var world = new CastleWorld();
        world.Stockpile.AddAll(Balance.DebugResourceGrant);
        foreach (ResourceKind kind in System.Enum.GetValues(typeof(ResourceKind)))
            Assert.Equal(Balance.DebugResourceGrant, world.Stockpile[kind]);
    }
}
