using System;
using System.Collections.Generic;
using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class RallyTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    // A world with every lane camp gone for good, so only the rally moves the minions, and the
    // hero standing just inside the arena's gate with the Gloam awake but holding its attacks.
    static CastleWorld Fighting()
    {
        var world = new CastleWorld { Invulnerable = true, WavesPaused = true };
        foreach (var camp in world.Camps.Where(c => c.Objective >= 0))
        {
            foreach (var m in camp.Monsters)
                m.Health = 0f;
            camp.Lair.Health = 0f;
        }

        world.PlaceHero(CastleWorld.ArenaCenter + new Vec2(-8f, -8f));
        world.Tick(Dt, Still);
        Assert.True(world.Rallying);
        Hold(world.Gloam);
        return world;
    }

    // The Gloam keeps fighting but never attacks: the rally alone is under test.
    static void Hold(Gloam g)
    {
        g.SlamCooldown = 1e6f;
        g.LungeCooldown = 1e6f;
        g.SnuffCooldown = 1e6f;
    }

    // A wave gathering at objective lane's spot, its bearers first.
    static Wave Gathering(CastleWorld world, int lane, int size = 3, int bearers = 1)
    {
        var wave = new Wave(lane) { BearerCount = bearers };
        var spot = world.Objectives[lane].Center + new Vec2(2.6f, 0f);
        for (var i = 0; i < size; i++)
        {
            var m = new Minion(wave, i, Balance.MinionMaxHealth, bearer: i < bearers)
            {
                Position = spot, Spot = spot, State = MinionState.Gathering, BearerOrdinal = i < bearers ? i : 0,
            };
            wave.MinionList.Add(m);
        }

        var field = typeof(CastleWorld).GetField("_waves",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<Wave>)field.GetValue(world)!).Add(wave);
        return wave;
    }

    static bool RunUntil(CastleWorld world, Func<bool> done, float seconds, Vec2? move = null)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            world.Tick(Dt, move ?? Still);
            if (done())
                return true;
        }

        return false;
    }

    static bool InArena(Minion m) => (m.Position - CastleWorld.ArenaCenter).Length < CastleWorld.ArenaRadius - 0.5f;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_gathering_wave_rallies_into_the_arena_from_any_lane(int lane)
    {
        var world = Fighting();
        var wave = Gathering(world, lane);
        Assert.True(RunUntil(world, () => wave.Minions.All(InArena), 90f), world.Objectives[lane].Name + " never arrived");
        Assert.All(wave.Minions, m => Assert.Equal(MinionState.Rallying, m.State));
        // Called to arms, they did not wear down on the long walk.
        Assert.All(wave.Minions, m => Assert.Equal(Balance.MinionMaxHealth, m.Health));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Lanterns_take_posts_too_far_apart_for_one_snuff(int bearers)
    {
        var world = Fighting();
        var wave = Gathering(world, 3, size: 5, bearers: bearers);
        var lanterns = wave.Minions.Where(m => m.Bearer).ToList();
        Assert.True(RunUntil(world, () => lanterns.All(m => (m.Position - world.LanternPost(m)).Length < 0.5f), 60f));
        for (var i = 0; i < lanterns.Count; i++)
        for (var j = i + 1; j < lanterns.Count; j++)
            Assert.True((lanterns[i].Position - lanterns[j].Position).Length > 2f * Balance.GloamSnuffRadius);
    }

    [Fact]
    public void Rallied_minions_fall_on_the_Gloam_and_can_finish_it()
    {
        var world = Fighting();
        var wave = Gathering(world, 3, size: 4);
        Assert.True(RunUntil(world, () => world.Gloam.Health < Balance.GloamMaxHealth, 60f));
        world.Gloam.Health = 1f;
        Assert.True(RunUntil(world, () => !world.Gloam.Alive, 5f));
        Assert.Contains("The Gloam is slain!", world.Announcements);
        world.Tick(Dt, Still);
        Assert.False(world.Rallying);
        Assert.All(wave.Minions, m => Assert.Equal(MinionState.Returning, m.State));
    }

    [Fact]
    public void A_rallied_minion_strikes_the_Gloam_with_the_rally_bonus()
    {
        var world = Fighting();
        Gathering(world, 3, size: 2); // the bearer holds a lantern post; the other fights
        Assert.True(RunUntil(world, () => world.Gloam.Health < Balance.GloamMaxHealth, 60f));
        Assert.Equal(Balance.MinionDamageAt(0) * Balance.RallyDamageBonus, Balance.GloamMaxHealth - world.Gloam.Health, 3);
    }

    [Fact]
    public void When_the_fight_ends_they_go_back_to_work()
    {
        var world = Fighting();
        var wave = Gathering(world, 3);
        Assert.True(RunUntil(world, () => wave.Minions.All(InArena), 60f));
        // The hero walks out: the Gloam gives up, and the waves go home.
        world.PlaceHero(CastleWorld.ArenaGate + new Vec2(-20f, -20f));
        Assert.True(RunUntil(world, () => !world.Rallying, 10f));
        Assert.True(RunUntil(world, () => wave.Minions.All(m => m.State == MinionState.Gathering), 60f));
        var gold = world.Stockpile[ResourceKind.Gold];
        RunUntil(world, () => false, 5f);
        Assert.True(world.Stockpile[ResourceKind.Gold] > gold);
    }

    [Fact]
    public void A_wave_sent_during_the_fight_goes_straight_to_the_arena()
    {
        var world = Fighting();
        var discovered = (bool[])typeof(CastleWorld).GetField("_discovered",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(world)!;
        discovered[3] = true;
        world.WavesPaused = false;
        world.Tick(Dt, Still);
        Hold(world.Gloam);
        var wave = Assert.Single(world.Waves);
        Assert.All(wave.Minions, m => Assert.Equal(MinionState.Rallying, m.State));
        Assert.True(RunUntil(world, () => wave.Minions.All(InArena), 60f));
    }

    [Fact]
    public void The_call_is_announced()
    {
        var world = new CastleWorld { Invulnerable = true, WavesPaused = true };
        Gathering(world, 0);
        world.PlaceHero(CastleWorld.ArenaCenter + new Vec2(-8f, -8f));
        world.Tick(Dt, Still);
        Assert.Contains("Every wave rallies to the Gloam's arena", world.Announcements);
    }
}
