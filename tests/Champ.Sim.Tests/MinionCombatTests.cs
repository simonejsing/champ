using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class MinionCombatTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);
    const int Forest = 0;

    static void Run(CastleWorld world, float seconds, bool attack = false)
    {
        for (var t = 0f; t < seconds; t += Dt)
            world.Tick(Dt, Still, attack: attack);
    }

    // Every hit landed over the next few seconds (Hits only holds the last tick's).
    static System.Collections.Generic.List<Hit> HitsOver(CastleWorld world, float seconds)
    {
        var all = new System.Collections.Generic.List<Hit>();
        for (var t = 0f; t < seconds; t += Dt)
        {
            world.Tick(Dt, Still);
            all.AddRange(world.Hits);
        }

        return all;
    }

    // The Forest discovered the proper way -- its den beaten first -- and then the den back at
    // full strength, as if it had respawned; the hero parked at home, out of everything.
    static CastleWorld Discovered()
    {
        var world = new CastleWorld { Invulnerable = true };
        var den = world.HalfwayCamp(Forest)!;
        foreach (var m in den.Monsters)
            m.Health = 0f;
        world.PlaceHero(world.Objectives[Forest].Center);
        world.Tick(Dt, Still);
        Assert.True(world.Discovered(Forest));
        den.Respawn = 0.001f;
        world.PlaceHero(CastleWorld.Home);
        world.Tick(Dt, Still);
        Assert.False(den.Cleared);
        world.Invulnerable = false;
        return world;
    }

    static Camp Den(CastleWorld world) => world.Camps.Single(c => c.Name == "West Wolf Den");

    [Fact]
    public void Wolves_fall_on_a_wave_marching_past_their_den()
    {
        var world = Discovered();
        var wave = world.Waves.Single();
        // 41 m from the gate to the den at 4.5 m/s, then the fight.
        var hits = HitsOver(world, 13f);
        Assert.Contains(hits, h => h.OnMinion);
        Run(world, 10f);
        Assert.True(wave.Minions.Count < Balance.WaveSize || wave.Minions.All(m => m.Health < m.MaxHealth - 10f));
    }

    [Fact]
    public void Minions_fight_back()
    {
        var world = Discovered();
        var hits = HitsOver(world, 16f);
        Assert.Contains(hits, h => h.ByMinion);
    }

    [Fact]
    public void A_fresh_wave_cannot_beat_a_full_den_alone()
    {
        var world = Discovered();
        var first = world.Waves.Single();
        Run(world, 25f);
        Assert.DoesNotContain(first, world.Waves);
        Assert.False(Den(world).Cleared);
    }

    [Fact]
    public void With_the_hero_beside_them_minions_get_through()
    {
        // The hero clears the den; the wave walks on to the Forest.
        var world = Discovered();
        world.Invulnerable = true;
        var den = Den(world);
        world.PlaceHero(den.Center + new Vec2(3f, 0f));
        for (var t = 0f; t < 30f && !den.Cleared; t += Dt)
            world.Tick(Dt, Still, attack: true);
        Assert.True(den.Cleared);
        Run(world, 15f);
        Assert.Contains(world.Waves.SelectMany(w => w.Minions), m => m.State != MinionState.Marching ||
            (m.Position - world.LaneStart(Forest)).Length > Balance.HalfwayCampDistance);
    }

    [Fact]
    public void A_monster_goes_for_the_nearest_target()
    {
        var world = Discovered();
        var den = Den(world);
        // The hero right on top of the den, before the wave gets anywhere near it.
        world.PlaceHero(den.Center + new Vec2(1.5f, 0f));
        var hits = HitsOver(world, 1.5f);
        Assert.Contains(hits, h => h.OnHero);
        Assert.DoesNotContain(hits, h => h.OnMinion);
    }

    [Fact]
    public void Minions_kills_clear_a_camp_and_count()
    {
        // A wolf already wounded nearly to death, finished by the wave.
        var world = Discovered();
        var den = Den(world);
        world.Invulnerable = true;
        world.PlaceHero(den.Center);
        // Two of the three to the hero's sword; leave one, hurt, for the minions.
        while (den.Monsters.Count(m => m.Alive) > 1)
            world.Tick(Dt, Still, attack: true);
        world.PlaceHero(CastleWorld.Home);
        Run(world, 30f);
        Assert.True(den.Cleared);
    }
}
