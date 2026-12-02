using System;
using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class GloamTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    // Steps until the Gloam starts the given attack (or gives up after a while), the hero
    // standing still where he was put.
    static bool RunUntil(CastleWorld world, Func<Gloam, bool> done, float seconds = 30f, bool attack = false)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            world.Tick(Dt, Still, attack: attack);
            if (done(world.Gloam))
                return true;
        }

        return false;
    }

    static CastleWorld InArena(Vec2 offset, bool invulnerable = true)
    {
        var world = new CastleWorld { Invulnerable = invulnerable, WavesPaused = true };
        world.PlaceHero(CastleWorld.ArenaCenter + offset);
        return world;
    }

    [Fact]
    public void The_arena_lies_in_the_wilds_away_from_every_lane_and_spot()
    {
        var c = CastleWorld.ArenaCenter;
        var world = new CastleWorld();
        Assert.True(CastleWorld.ArenaFloor.Right < CastleWorld.MapHalf);
        Assert.True(CastleWorld.ArenaFloor.Top < CastleWorld.MapHalf);
        Assert.True(MathF.Min(MathF.Abs(c.X), MathF.Abs(c.Y)) - CastleWorld.ArenaRadius > 40f);
        foreach (var s in world.WildSpots)
            Assert.False(s.Area.Intersects(CastleWorld.ArenaFloor));
        // Nothing grows inside it.
        Assert.DoesNotContain(world.Props, p => p.Box.Intersects(CastleWorld.ArenaFloor));
    }

    [Fact]
    public void The_way_in_faces_the_keep()
    {
        var world = new CastleWorld();
        // Walk from outside the gap, towards the keep side, straight to the middle.
        var outside = CastleWorld.ArenaCenter + new Vec2(-1f, -1f).Normalized() * (CastleWorld.ArenaRadius + 4f);
        world.Invulnerable = true;
        world.PlaceHero(outside);
        for (var t = 0f; t < 4f; t += Dt)
            world.Tick(Dt, CastleWorld.ArenaCenter + new Vec2(-4f, -4f) - world.Hero);
        Assert.True((world.Hero - CastleWorld.ArenaCenter).Length < CastleWorld.ArenaRadius - 2f);
    }

    [Fact]
    public void It_sleeps_until_the_hero_enters_its_arena()
    {
        var world = InArena(new Vec2(-CastleWorld.ArenaRadius - 3f, 0f));
        RunUntil(world, _ => false, 2f);
        Assert.Equal(GloamState.Idle, world.Gloam.State);
        world.PlaceHero(CastleWorld.ArenaCenter + new Vec2(-8f, 0f));
        world.Tick(Dt, Still);
        Assert.Equal(GloamState.Fight, world.Gloam.State);
        Assert.Contains("The Gloam stirs in the ruins", world.Announcements);
    }

    [Fact]
    public void A_slam_is_telegraphed_and_can_be_stepped_out_of()
    {
        // Close by, so it slams rather than lunges.
        var world = InArena(new Vec2(-3.5f, 0f), invulnerable: false);
        Assert.True(RunUntil(world, g => g.Attack == GloamAttack.Slam));
        Assert.True(world.Gloam.AttackTimer > 0.5f);
        var health = world.HeroHealth;
        // Step clear before it lands.
        world.PlaceHero(world.Gloam.Position + new Vec2(-Balance.GloamSlamRadius - 2f, 0f));
        RunUntil(world, g => g.Attack != GloamAttack.Slam, 2f);
        Assert.Equal(health, world.HeroHealth);
    }

    [Fact]
    public void A_slam_stood_in_lands_hard()
    {
        var world = InArena(new Vec2(-3.5f, 0f), invulnerable: false);
        Assert.True(RunUntil(world, g => g.Attack == GloamAttack.Slam));
        var health = world.HeroHealth;
        RunUntil(world, g => g.Attack != GloamAttack.Slam, 2f);
        Assert.Equal(health - Balance.GloamSlamDamage, world.HeroHealth, 2);
    }

    [Fact]
    public void A_lunge_is_aimed_at_wind_up_and_runs_its_line()
    {
        // Down the diagonal from the gate, clear of the pillars.
        var world = InArena(new Vec2(-6.5f, -6.5f), invulnerable: false);
        Assert.True(RunUntil(world, g => g.Attack == GloamAttack.LungeWindUp, 3f));
        var dir = world.Gloam.LungeDirection;
        Assert.True(dir.X < -0.6f && dir.Y < -0.6f); // at the hero
        // Sidestep off the line: it runs past.
        var health = world.HeroHealth;
        world.PlaceHero(world.Hero + new Vec2(-3f, 3f));
        Assert.True(RunUntil(world, g => g.Attack == GloamAttack.LungeRecover, 3f));
        Assert.Equal(health, world.HeroHealth);
    }

    [Fact]
    public void Its_snuff_puts_out_the_braziers_and_the_heros_light()
    {
        var world = InArena(new Vec2(-6f, 0f));
        var braziers = Enumerable.Range(0, world.Torches.Count)
            .Where(i => (world.Torches[i] - CastleWorld.ArenaCenter).Length < CastleWorld.ArenaRadius).ToList();
        Assert.Equal(4, braziers.Count);
        Assert.All(braziers, i => Assert.True(world.TorchLit(i)));

        Assert.True(RunUntil(world, g => g.Attack == GloamAttack.Snuff));
        RunUntil(world, g => g.Attack != GloamAttack.Snuff, 3f);
        Assert.Contains(braziers, i => !world.TorchLit(i));
        Assert.True(world.HeroLightOut > 0f);

        // Out of the arena, so it snuffs no more: the hero's light comes back first, the braziers
        // in time.
        world.PlaceHero(CastleWorld.ArenaCenter + new Vec2(-CastleWorld.ArenaRadius - Balance.GloamLeashSlack - 8f, -12f));
        RunUntil(world, _ => false, Balance.GloamHeroLightOutTime + 0.1f);
        Assert.Equal(0f, world.HeroLightOut);
        Assert.Contains(braziers, i => !world.TorchLit(i));
        RunUntil(world, _ => false, Balance.GloamBrazierOutTime);
        Assert.All(braziers, i => Assert.True(world.TorchLit(i)));
    }

    [Fact]
    public void Its_snuff_puts_out_lanterns_and_a_wave_without_light_is_lost()
    {
        var world = InArena(new Vec2(-12f, 0f));
        // A one-bearer wave brought into the arena, its lantern posted right where the hero stands
        // and so where the Gloam comes to fight.
        var wave = new Wave(0) { RallyAngle = MathF.PI };
        var bearer = new Minion(wave, 0, Balance.MinionMaxHealth, bearer: true) { Position = CastleWorld.ArenaCenter + new Vec2(-12f, 1f), State = MinionState.Gathering };
        var other = new Minion(wave, 1, Balance.MinionMaxHealth) { Position = CastleWorld.ArenaCenter + new Vec2(-5f, -2f), State = MinionState.Gathering };
        bearer.Spot = bearer.Position;
        other.Spot = other.Position;
        wave.MinionList.Add(bearer);
        wave.MinionList.Add(other);
        AddWave(world, wave);

        Assert.True(RunUntil(world, g => g.Attack == GloamAttack.Snuff));
        RunUntil(world, g => g.Attack != GloamAttack.Snuff, 3f);
        Assert.True(bearer.LightOut);
        Assert.True(bearer.Alive || wave.Lost);
        Assert.True(wave.Lost);
    }

    [Fact]
    public void Leaving_the_arena_resets_the_fight()
    {
        var world = InArena(new Vec2(-8f, 0f));
        world.Tick(Dt, Still);
        world.Gloam.Health = 1000f;
        world.PlaceHero(CastleWorld.ArenaCenter + new Vec2(-CastleWorld.ArenaRadius - Balance.GloamLeashSlack - 6f, -10f));
        RunUntil(world, g => g.State == GloamState.Idle, 30f);
        Assert.Equal(GloamState.Idle, world.Gloam.State);
        Assert.Equal(Balance.GloamMaxHealth, world.Gloam.Health);
        Assert.Equal(CastleWorld.ArenaCenter.X, world.Gloam.Position.X, 2);
    }

    [Fact]
    public void It_can_be_slain_and_stays_dead()
    {
        var world = InArena(new Vec2(-2.6f, 0f));
        world.Gloam.Health = 1f;
        world.Tick(Dt, Still, attack: true);
        Assert.False(world.Gloam.Alive);
        Assert.Contains("The Gloam is slain!", world.Announcements);
        RunUntil(world, _ => false, 120f);
        Assert.False(world.Gloam.Alive);
    }

    [Fact]
    public void Enraged_it_winds_up_faster()
    {
        var world = InArena(new Vec2(-3.5f, 0f));
        world.Gloam.Health = Balance.GloamMaxHealth * (Balance.GloamEnrageAt - 0.05f);
        Assert.True(world.Gloam.Enraged);
        Assert.True(RunUntil(world, g => g.Attack == GloamAttack.Slam));
        Assert.True(world.Gloam.AttackTimer <= Balance.GloamSlamWindUp * Balance.GloamEnragedPace + 0.01f);
    }

    static void AddWave(CastleWorld world, Wave wave)
    {
        var field = typeof(CastleWorld).GetField("_waves",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((System.Collections.Generic.List<Wave>)field.GetValue(world)!).Add(wave);
    }
}
