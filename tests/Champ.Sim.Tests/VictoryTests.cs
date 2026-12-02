using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class VictoryTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    [Fact]
    public void Slaying_the_Gloam_wins_and_stops_the_clock_for_the_screen()
    {
        var world = new CastleWorld { Invulnerable = true, WavesPaused = true };
        for (var i = 0; i < 120; i++)
            world.Tick(Dt, Still);
        Assert.False(world.Won);
        Assert.Equal(2f, world.GameTime, 2);

        world.PlaceHero(CastleWorld.ArenaCenter + new Vec2(-2.6f, 0f));
        world.Gloam.Health = 1f;
        world.Tick(Dt, Still, attack: true);
        Assert.True(world.Won);
        Assert.Equal(world.GameTime, world.WonAt!.Value, 3);

        // The clock the screen reports is the moment it fell, however long the world runs on.
        var at = world.WonAt;
        world.Tick(Dt, Still);
        Assert.Equal(at, world.WonAt);
    }

    [Fact]
    public void The_debug_key_slays_it_from_anywhere()
    {
        var world = new CastleWorld();
        world.DebugSlayGloam();
        Assert.True(world.Won);
        Assert.False(world.Gloam.Alive);
    }

    [Fact]
    public void Deaths_waves_and_everything_gathered_are_counted()
    {
        var world = new CastleWorld { WavesPaused = true };
        // Gathered counts what came in, not what is left after spending.
        world.PlaceHero(world.Objectives[0].Center);
        foreach (var camp in world.Camps.Where(c => c.Objective >= 0))
        {
            foreach (var m in camp.Monsters)
                m.Health = 0f;
            camp.Lair.Health = 0f;
        }

        for (var t = 0f; t < Balance.HeroGatherTime * 2f + 0.1f; t += Dt)
            world.Tick(Dt, Still, gather: true);
        var wood = world.Gathered[ResourceKind.Wood];
        Assert.True(wood > 0);
        Assert.Equal(world.Stockpile[ResourceKind.Wood], wood);
        Assert.Equal(world.Camps.Count(c => c.Objective >= 0), world.LairsRazed);
        Assert.Equal(world.Objectives.Count, world.LanesSecured);

        // A discovered lane's first wave.
        world.WavesPaused = false;
        world.Tick(Dt, Still);
        Assert.Equal(1, world.WavesSent);
        Assert.Equal(world.Waves.Sum(w => w.Minions.Count), world.MinionsSent);

        // Struck down by a troll's club, again and again.
        world.PlaceHero(world.WildCamp(0).Center);
        for (var t = 0f; t < 60f && world.HeroDeaths == 0; t += Dt)
            world.Tick(Dt, Still);
        Assert.Equal(1, world.HeroDeaths);
    }
}
