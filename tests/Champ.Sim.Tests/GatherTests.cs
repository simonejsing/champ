using System.Linq;
using Champ.Sim;
using Xunit;

public class GatherTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    static CastleWorld AtObjective(string name, out ResourceKind resource, bool clearLane = true)
    {
        var world = new CastleWorld { WavesPaused = true }; // the hero's gathering alone
        if (clearLane)
            ClearAllCamps(world);
        var o = world.Objectives.Single(x => x.Name == name);
        world.PlaceHero(o.Center);
        resource = o.Resource;
        return world;
    }

    // Fights every lane camp to the last monster: invulnerable, swinging on the spot at its
    // centre. The wilds' troll camps guard no objective, and take long enough to beat that the
    // first lane camps would be back before the last fell.
    static void ClearAllCamps(CastleWorld world)
    {
        world.Invulnerable = true;
        foreach (var camp in world.Camps.Where(c => c.Objective >= 0))
        {
            world.PlaceHero(camp.Center);
            for (var t = 0f; t < 30f && !camp.Cleared; t += Dt)
                world.Tick(Dt, Still, attack: true);
            Assert.True(camp.Cleared, camp.Name + " survived");
        }

        world.Invulnerable = false;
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
    public void A_guarded_objective_yields_nothing_until_its_lane_is_cleared()
    {
        var world = AtObjective("Forest", out _, clearLane: false);
        var forest = world.HeroObjective;
        Assert.NotNull(world.GuardingCamp(forest));
        world.Invulnerable = true; // the den is 50 m away, but be safe
        Hold(world, Balance.HeroGatherTime * 3f, Still, gather: true);
        Assert.Equal(0, world.Stockpile[ResourceKind.Wood]);
        Assert.Null(world.Gather);

        ClearAllCamps(world);
        Assert.Null(world.GuardingCamp(forest));
        world.PlaceHero(world.Objectives[forest].Center);
        Hold(world, Balance.HeroGatherTime + 0.05f, Still, gather: true);
        Assert.Equal(Balance.HeroGatherAmount, world.Stockpile[ResourceKind.Wood]);
    }

    [Fact]
    public void An_objective_with_no_camps_on_its_lane_is_open_from_the_start()
    {
        var world = new CastleWorld { WavesPaused = true }; // the hero's gathering alone
        for (var i = 0; i < world.Objectives.Count; i++)
        {
            var guarded = world.Camps.Any(c => c.Objective == i);
            Assert.Equal(guarded, world.GuardingCamp(i) != null);
        }
    }

    [Fact]
    public void Nothing_is_gathered_outside_a_clearing()
    {
        var world = new CastleWorld { WavesPaused = true }; // the hero's gathering alone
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
        var world = new CastleWorld { WavesPaused = true }; // the hero's gathering alone
        world.Stockpile.AddAll(Balance.DebugResourceGrant);
        foreach (ResourceKind kind in System.Enum.GetValues(typeof(ResourceKind)))
            Assert.Equal(Balance.DebugResourceGrant, world.Stockpile[kind]);
    }
}
