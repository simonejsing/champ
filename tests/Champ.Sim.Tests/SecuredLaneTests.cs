using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class SecuredLaneTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);
    const int Forest = 0;

    // The Forest discovered the proper way (its den beaten first); hero parked at home.
    static CastleWorld Discovered()
    {
        var world = new CastleWorld { Invulnerable = true };
        foreach (var m in world.HalfwayCamp(Forest)!.Monsters)
            m.Health = 0f;
        world.PlaceHero(world.Objectives[Forest].Center);
        world.Tick(Dt, Still);
        world.PlaceHero(CastleWorld.Home);
        Assert.True(world.Discovered(Forest));
        return world;
    }

    static void Raze(CastleWorld world, Camp camp)
    {
        foreach (var m in camp.Monsters)
            m.Health = 0f;
        camp.Lair.Health = 0f;
        world.Tick(Dt, Still);
    }

    // Runs until the next regular wave sets out and returns it.
    static Wave NextWave(CastleWorld world)
    {
        var before = world.Waves.ToList();
        for (var t = 0f; t < Balance.WaveInterval + 1f; t += Dt)
        {
            world.Tick(Dt, Still);
            var fresh = world.Waves.FirstOrDefault(w => !before.Contains(w));
            if (fresh != null)
                return fresh;
        }

        throw new Xunit.Sdk.XunitException("no wave set out");
    }

    [Fact]
    public void Waves_are_three_strong_until_the_lane_is_secured()
    {
        var world = Discovered();
        Assert.False(world.Secured(Forest));
        Assert.Equal(Balance.WaveSize, world.Waves.Single().Minions.Count);
    }

    [Fact]
    public void Razing_both_lairs_makes_every_later_wave_six_strong_with_one_bearer()
    {
        var world = Discovered();
        foreach (var camp in world.Camps.Where(c => c.Objective == Forest))
            Raze(world, camp);
        Assert.True(world.Secured(Forest));
        Assert.Contains(world.Announcements, a => a.Contains("secured"));

        var wave = NextWave(world);
        Assert.Equal(Balance.SecuredWaveSize, wave.Minions.Count);
        Assert.Single(wave.Minions, m => m.Bearer);
    }

    [Fact]
    public void One_lair_is_not_enough()
    {
        var world = Discovered();
        Raze(world, world.HalfwayCamp(Forest)!);
        Assert.False(world.Secured(Forest));
        Assert.Equal(Balance.WaveSize, NextWave(world).Minions.Count);
    }

    [Fact]
    public void Waves_already_out_keep_their_size()
    {
        var world = Discovered();
        var first = world.Waves.Single();
        foreach (var camp in world.Camps.Where(c => c.Objective == Forest))
            Raze(world, camp);
        Assert.Equal(Balance.WaveSize, first.Minions.Count);
    }

    [Fact]
    public void Securing_one_lane_leaves_the_others_alone()
    {
        var world = Discovered();
        foreach (var camp in world.Camps.Where(c => c.Objective == Forest))
            Raze(world, camp);
        for (var lane = 1; lane < world.Objectives.Count; lane++)
            Assert.Equal(Balance.WaveSize, world.WaveSizeFor(lane));
    }
}
