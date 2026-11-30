using System.Linq;
using Champ.Sim;
using Xunit;

public class RegroupTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    static void Run(CastleWorld world, float seconds, Vec2 move = default)
    {
        for (var t = 0f; t < seconds; t += Dt)
            world.Tick(Dt, move);
    }

    // The West Wolf Den with one wolf killed and the other two still after the hero.
    static (CastleWorld world, Camp den) OneDown()
    {
        var world = new CastleWorld { WavesPaused = true, Invulnerable = true };
        var den = world.Camps.Single(c => c.Name == "West Wolf Den");
        // One wolf down -- a swing reaches the whole pack at once, so set it up directly -- and
        // the hero in their midst, so the other two are on him.
        den.Monsters[0].Health = 0f;
        world.PlaceHero(den.Center);
        world.Tick(Dt, Still);
        Assert.All(den.Monsters.Where(m => m.Alive), m => Assert.Equal(MonsterState.Chase, m.State));
        return (world, den);
    }

    [Fact]
    public void Survivors_who_give_up_bring_the_fallen_back_with_them()
    {
        var (world, den) = OneDown();
        Assert.Contains(den.Monsters, m => !m.Alive);
        // Run off east, back to the keep, well past the leash; give them time to get home.
        Run(world, 6f, new Vec2(1f, 0f));
        Run(world, 8f);
        Assert.All(den.Monsters, m =>
        {
            Assert.True(m.Alive);
            Assert.Equal(m.Stats.MaxHealth, m.Health);
            Assert.Equal(MonsterState.Idle, m.State);
        });
    }

    [Fact]
    public void The_fallen_stay_down_while_the_fight_goes_on()
    {
        var (world, den) = OneDown();
        // Standing in the den, not swinging: the survivors keep biting.
        Run(world, 5f);
        Assert.Contains(den.Monsters, m => !m.Alive);
    }

    [Fact]
    public void A_cleared_camp_waits_for_its_lair_instead()
    {
        var world = new CastleWorld { WavesPaused = true, Invulnerable = true };
        var den = world.Camps.Single(c => c.Name == "West Wolf Den");
        world.PlaceHero(den.Center);
        while (!den.Cleared)
            world.Tick(Dt, Still, attack: true);
        world.PlaceHero(CastleWorld.Home);
        Run(world, 5f);
        Assert.True(den.Cleared);
        Assert.NotNull(den.Respawn);
    }
}
