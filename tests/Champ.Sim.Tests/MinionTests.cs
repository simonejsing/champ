using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class MinionTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);
    const int Forest = 0;

    static void Run(CastleWorld world, float seconds)
    {
        for (var t = 0f; t < seconds; t += Dt)
            world.Tick(Dt, Still);
    }

    // Clears every camp on the Forest lane (but one named to spare), invulnerable, swinging at
    // each camp's centre, then razes their lairs so nothing comes back mid-test. Waves are held
    // meanwhile, so none is out when it returns.
    static void SecureForest(CastleWorld world, string? spare = null)
    {
        world.Invulnerable = true;
        world.WavesPaused = true;
        foreach (var camp in world.Camps.Where(c => c.Objective == Forest && c.Name != spare))
        {
            world.PlaceHero(camp.Center);
            for (var t = 0f; t < 30f && !camp.Cleared; t += Dt)
                world.Tick(Dt, Still, attack: true);
            var lair = camp.Lair;
            world.PlaceHero(lair.Position + (camp.Center - lair.Position).Normalized() * (lair.Half + 0.9f));
            for (var t = 0f; t < 120f && !lair.Destroyed; t += Dt)
                world.Tick(Dt, Still, attack: true);
            Assert.True(camp.Gone, camp.Name + " still stands");
        }

        world.Invulnerable = false;
        world.WavesPaused = false;
        world.PlaceHero(CastleWorld.Home);
    }

    // Beats the lane's halfway camp (set up directly), then walks the hero into the objective.
    static void Discover(CastleWorld world, int lane)
    {
        var den = world.HalfwayCamp(lane)!;
        if (!den.EverCleared)
        {
            foreach (var m in den.Monsters)
                m.Health = 0f;
            world.Tick(Dt, Still);
        }

        world.Invulnerable = true;
        world.PlaceHero(world.Objectives[lane].Center);
        world.Tick(Dt, Still);
        world.PlaceHero(CastleWorld.Home);
        world.Invulnerable = false;
    }

    [Fact]
    public void No_waves_march_before_an_objective_is_discovered()
    {
        var world = new CastleWorld();
        Run(world, Balance.WaveInterval * 2f);
        Assert.Empty(world.Waves);
        Assert.False(world.Discovered(Forest));
    }

    [Fact]
    public void Reaching_the_forest_discovers_it_and_sends_a_wave_at_once()
    {
        var world = new CastleWorld();
        Discover(world, Forest);
        Assert.True(world.Discovered(Forest));
        Assert.Contains(world.Announcements, a => a.Contains("Forest"));
        var wave = Assert.Single(world.Waves);
        Assert.Equal(Forest, wave.Lane);
        Assert.Equal(Balance.WaveSize, wave.Minions.Count);
    }

    [Fact]
    public void Reaching_the_objective_before_beating_the_den_does_not_count()
    {
        var world = new CastleWorld { Invulnerable = true };
        world.PlaceHero(world.Objectives[Forest].Center);
        world.Tick(Dt, Still);
        Assert.False(world.CanDiscover(Forest));
        Assert.False(world.Discovered(Forest));
        Assert.Empty(world.Waves);

        // Beat the den, and the next visit counts.
        foreach (var m in world.HalfwayCamp(Forest)!.Monsters)
            m.Health = 0f;
        world.PlaceHero(CastleWorld.Home);
        world.Tick(Dt, Still);
        Assert.False(world.Discovered(Forest));
        world.PlaceHero(world.Objectives[Forest].Center);
        world.Tick(Dt, Still);
        Assert.True(world.Discovered(Forest));
    }

    [Fact]
    public void A_den_come_back_after_being_beaten_does_not_undo_it()
    {
        var world = new CastleWorld { Invulnerable = true, WavesPaused = true };
        var den = world.HalfwayCamp(Forest)!;
        foreach (var m in den.Monsters)
            m.Health = 0f;
        world.Tick(Dt, Still);
        den.Respawn = 0.001f;
        world.Tick(Dt, Still);
        Assert.False(den.Cleared);
        Assert.True(world.CanDiscover(Forest));
    }

    [Fact]
    public void A_locked_lane_cannot_be_discovered()
    {
        var world = new CastleWorld();
        const int quarry = 1;
        Discover(world, quarry);
        Assert.False(world.Discovered(quarry));
        Assert.Empty(world.Waves);
    }

    [Fact]
    public void Waves_keep_coming_at_the_interval()
    {
        var world = new CastleWorld();
        SecureForest(world);
        Discover(world, Forest);
        Run(world, Balance.WaveInterval + 0.1f);
        Assert.Equal(2, world.Waves.Count);
    }

    [Fact]
    public void Minions_march_in_file_from_the_gate()
    {
        var world = new CastleWorld();
        Discover(world, Forest);
        Run(world, 3f);
        var m = world.Waves[0].Minions;
        var start = world.LaneStart(Forest);
        // On the lane, in order, the leader furthest out.
        Assert.All(m, x => Assert.True(System.MathF.Abs(x.Position.Y) < 0.01f));
        Assert.True((m[0].Position - start).Length > (m[1].Position - start).Length);
        Assert.True((m[1].Position - start).Length > (m[2].Position - start).Length);
        Assert.Equal(Balance.MinionSpacing, (m[0].Position - m[1].Position).Length, 2);
    }

    [Fact]
    public void Minions_gather_at_a_secured_objective()
    {
        var world = new CastleWorld();
        SecureForest(world);
        var before = world.Stockpile[ResourceKind.Wood];
        Discover(world, Forest);
        Run(world, 40f);
        Assert.Contains(world.Waves.SelectMany(w => w.Minions), x => x.State == MinionState.Gathering);
        Assert.True(world.Stockpile[ResourceKind.Wood] > before);
    }

    [Fact]
    public void Minions_gather_nothing_while_the_objective_is_guarded()
    {
        var world = new CastleWorld();
        // The den is gone, but the guard still sits on the Forest: it falls on the minions.
        SecureForest(world, spare: "Forest Guard");
        Discover(world, Forest);
        Run(world, 50f);
        Assert.Equal(0, world.Stockpile[ResourceKind.Wood]);
    }

    [Fact]
    public void Minions_wither_and_die_and_their_wave_goes_with_them()
    {
        var world = new CastleWorld();
        SecureForest(world);
        Discover(world, Forest);
        var first = world.Waves[0];
        var m = first.Minions[0];
        Run(world, 10f);
        Assert.Equal(Balance.MinionMaxHealth - Balance.MinionDecay * 10f, m.Health, 1);
        Run(world, Balance.MinionMaxHealth / Balance.MinionDecay);
        Assert.False(m.Alive);
        Assert.DoesNotContain(first, world.Waves);
    }

    [Fact]
    public void A_whole_wave_brings_in_a_steady_haul()
    {
        // One wave's lifetime of gathering, from a secured lane: whatever health is left on arrival
        // is spent gathering, so the haul is the gathering time times the rate, per minion.
        var world = new CastleWorld();
        SecureForest(world);
        Discover(world, Forest);
        Run(world, Balance.MinionMaxHealth / Balance.MinionDecay + 1f);
        var wood = world.Stockpile[ResourceKind.Wood];
        // Two waves overlap in that time; each minion works roughly 35-40 s at 0.25/s. Razing the
        // lane's lairs above secured it, so its waves are the bigger kind.
        var scale = world.WaveSizeFor(Forest) / (float)Balance.WaveSize;
        Assert.InRange(wood, 20 * scale, 60 * scale);
    }
}
