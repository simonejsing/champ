using Champ.Sim;
using Xunit;

public class RecallTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    static CastleWorld AwayFromHome()
    {
        var world = new CastleWorld();
        world.PlaceHero(new Vec2(0f, -60f)); // out on the south lane
        return world;
    }

    [Fact]
    public void Standing_still_through_the_channel_lands_at_home()
    {
        var world = AwayFromHome();
        world.StartRecall();
        for (var t = 0f; t < CastleWorld.RecallTime + 0.1f; t += Dt)
            world.Tick(Dt, Still);

        Assert.Equal(CastleWorld.Home.X, world.Hero.X);
        Assert.Equal(CastleWorld.Home.Y, world.Hero.Y);
        Assert.Null(world.Recall);
    }

    [Fact]
    public void Nothing_happens_before_the_channel_finishes()
    {
        var world = AwayFromHome();
        world.StartRecall();
        for (var t = 0f; t < CastleWorld.RecallTime * 0.5f; t += Dt)
            world.Tick(Dt, Still);

        Assert.Equal(-60f, world.Hero.Y);
        Assert.NotNull(world.Recall);
    }

    [Fact]
    public void Moving_cancels_the_recall()
    {
        var world = AwayFromHome();
        world.StartRecall();
        world.Tick(Dt, Still);
        world.Tick(Dt, new Vec2(0f, 1f));
        Assert.Null(world.Recall);

        for (var t = 0f; t < CastleWorld.RecallTime + 0.1f; t += Dt)
            world.Tick(Dt, Still);
        Assert.True(world.Hero.Y < -50f, "a cancelled recall still took the hero home");
    }
}
