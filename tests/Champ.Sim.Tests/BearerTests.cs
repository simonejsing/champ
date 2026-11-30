using System.Linq;
using Champ.Sim;
using Xunit;

public class BearerTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);
    const int Forest = 0;

    static void Run(CastleWorld world, float seconds)
    {
        for (var t = 0f; t < seconds; t += Dt)
            world.Tick(Dt, Still);
    }

    // The Forest discovered with its camps removed, so nothing but the test touches the wave.
    static (CastleWorld world, Wave wave) WaveOnAnEmptyLane()
    {
        var world = new CastleWorld { Invulnerable = true };
        foreach (var camp in world.Camps.Where(c => c.Objective == Forest))
        {
            foreach (var m in camp.Monsters)
                m.Health = 0f;
            camp.Lair.Health = 0f;
        }

        world.PlaceHero(world.Objectives[Forest].Center);
        world.Tick(Dt, Still);
        world.PlaceHero(CastleWorld.Home);
        world.WavesPaused = true;
        return (world, world.Waves.Single());
    }

    [Fact]
    public void Each_wave_has_one_bearer_walking_in_the_middle()
    {
        var (_, wave) = WaveOnAnEmptyLane();
        var bearer = Assert.Single(wave.Minions, m => m.Bearer);
        Assert.Equal(wave.Minions.Count / 2, bearer.Index);
    }

    [Fact]
    public void Losing_the_bearer_loses_the_wave()
    {
        var (world, wave) = WaveOnAnEmptyLane();
        var size = wave.Minions.Count;
        Run(world, 5f);
        wave.Minions.Single(m => m.Bearer).Health = 0f;
        world.Tick(Dt, Still);
        Assert.True(wave.Lost);
        Assert.Equal(size - 1, wave.Minions.Count);

        Run(world, Balance.LostFadeTime + 0.1f);
        Assert.Empty(wave.Minions);
        Assert.DoesNotContain(wave, world.Waves);
    }

    [Fact]
    public void Losing_anyone_else_does_not()
    {
        var (world, wave) = WaveOnAnEmptyLane();
        var size = wave.Minions.Count;
        Run(world, 5f);
        wave.Minions.First(m => !m.Bearer).Health = 0f;
        Run(world, 3f);
        Assert.False(wave.Lost);
        Assert.Equal(size - 1, wave.Minions.Count);
    }

    [Fact]
    public void A_lost_wave_stands_still_and_gathers_nothing()
    {
        var (world, wave) = WaveOnAnEmptyLane();
        // At the Forest and gathering, then the light goes out.
        Run(world, 30f);
        Assert.All(wave.Minions, m => Assert.Equal(MinionState.Gathering, m.State));
        var wood = world.Stockpile[ResourceKind.Wood];
        var where = wave.Minions.Where(m => !m.Bearer).Select(m => m.Position).ToList();
        wave.Minions.Single(m => m.Bearer).Health = 0f;
        // Within the fade: half-worn minions, as these are, take half of LostFadeTime to go.
        Run(world, Balance.LostFadeTime * 0.3f);
        Assert.Equal(wood, world.Stockpile[ResourceKind.Wood]);
        Assert.Equal(where, wave.Minions.Select(m => m.Position).ToList());
    }
}
