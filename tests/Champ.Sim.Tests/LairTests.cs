using System.Linq;
using Champ.Sim;
using Xunit;

public class LairTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    static void Run(CastleWorld world, float seconds, bool attack = false)
    {
        for (var t = 0f; t < seconds; t += Dt)
            world.Tick(Dt, Still, attack: attack);
    }

    // Clears one camp: invulnerable, swinging at its centre.
    static void Clear(CastleWorld world, Camp camp)
    {
        world.Invulnerable = true;
        world.PlaceHero(camp.Center);
        for (var t = 0f; t < 30f && !camp.Cleared; t += Dt)
            world.Tick(Dt, Still, attack: true);
        Assert.True(camp.Cleared, camp.Name + " survived");
    }

    // Tears down a camp's lair: invulnerable, swinging beside it.
    static void Raze(CastleWorld world, Camp camp)
    {
        world.Invulnerable = true;
        var lair = camp.Lair;
        // Stand off the side of the lair facing the camp, within reach of its edge.
        var towardCamp = (camp.Center - lair.Position).Normalized();
        world.PlaceHero(lair.Position + towardCamp * (lair.Half + 0.9f));
        for (var t = 0f; t < 120f && !lair.Destroyed; t += Dt)
            world.Tick(Dt, Still, attack: true);
        Assert.True(lair.Destroyed, camp.Name + "'s lair stood");
    }

    static Camp Den(CastleWorld world) => world.Camps.Single(c => c.Name == "West Wolf Den");

    [Fact]
    public void A_cleared_camp_comes_back_while_its_lair_stands()
    {
        var world = new CastleWorld();
        var den = Den(world);
        Clear(world, den);
        world.PlaceHero(CastleWorld.Home);
        Run(world, 1f);
        Assert.NotNull(den.Respawn);

        Run(world, den.RespawnTime);
        Assert.False(den.Cleared);
        Assert.All(den.Monsters, m =>
        {
            Assert.Equal(m.Stats.MaxHealth, m.Health);
            Assert.Equal(m.Post.X, m.Position.X);
            Assert.Equal(MonsterState.Idle, m.State);
        });
    }

    [Fact]
    public void A_camp_whose_lair_is_destroyed_never_comes_back()
    {
        var world = new CastleWorld();
        var den = Den(world);
        Clear(world, den);
        Raze(world, den);
        world.PlaceHero(CastleWorld.Home);
        Run(world, den.RespawnTime * 3f);
        Assert.True(den.Cleared);
        Assert.True(den.Gone);
        Assert.Null(den.Respawn);
    }

    [Fact]
    public void Striking_a_lair_sets_its_camp_on_the_hero()
    {
        var world = new CastleWorld { Invulnerable = true };
        var den = Den(world);
        var lair = den.Lair;
        // From the far side of the lair, out of the wolves' sight.
        var away = (lair.Position - den.Center).Normalized();
        world.PlaceHero(lair.Position + away * (lair.Half + 0.9f));
        Assert.True((world.Hero - den.Center).Length > den.Monsters[0].Stats.AggroRadius - 1.5f);
        world.Tick(Dt, Still, attack: true);
        Assert.True(lair.Health < lair.MaxHealth);
        Assert.All(den.Monsters, m => Assert.Equal(MonsterState.Chase, m.State));
    }

    [Fact]
    public void A_lair_on_a_locked_lane_is_warded()
    {
        var world = new CastleWorld { Invulnerable = true };
        var quarryDen = world.Camps.Single(c => c.Name == "East Wolf Den");
        var lair = quarryDen.Lair;
        world.PlaceHero(lair.Position + (quarryDen.Center - lair.Position).Normalized() * (lair.Half + 0.9f));
        world.Tick(Dt, Still, attack: true);
        Assert.Equal(lair.MaxHealth, lair.Health);
    }

    [Fact]
    public void A_respawned_guard_guards_its_objective_again()
    {
        var world = new CastleWorld();
        foreach (var camp in world.Camps.Where(c => c.Objective == 0))
            Clear(world, camp);
        Assert.Null(world.GuardingCamp(0));

        var guard = world.Camps.Single(c => c.Name == "Forest Guard");
        world.PlaceHero(CastleWorld.Home);
        Run(world, guard.RespawnTime + 1f);
        Assert.False(guard.Cleared);
        Assert.NotNull(world.GuardingCamp(0));
        // The lane, once open, stays open.
        Assert.True(world.LaneOpen(1));
    }

    [Fact]
    public void Lairs_are_solid()
    {
        var world = new CastleWorld();
        var lair = Den(world).Lair;
        // From just south of the lair, walk north into it.
        world.PlaceHero(new Vec2(lair.Position.X, lair.Position.Y - lair.Half - 2f));
        world.Invulnerable = true;
        for (var t = 0f; t < 1f; t += Dt)
            world.Tick(Dt, new Vec2(0f, 1f));
        Assert.True(world.Hero.Y + CastleWorld.HeroHalf <= lair.Box.Bottom + 0.001f);
    }

    [Fact]
    public void Nothing_starts_inside_a_lair_and_no_lair_sits_in_a_prop()
    {
        var world = new CastleWorld();
        foreach (var camp in world.Camps)
        {
            var box = camp.Lair.Box;
            foreach (var p in world.Props)
                Assert.False(box.Intersects(p.Box), $"{camp.Name}'s lair overlaps a {p.Kind}");
            foreach (var other in world.Camps)
            foreach (var m in other.Monsters)
            {
                var h = m.Stats.Half;
                Assert.False(box.Intersects(new Aabb(m.Post.X - h, m.Post.Y - h, h * 2f, h * 2f)),
                    $"{other.Name}'s {m.Stats.Name} is posted inside {camp.Name}'s lair");
            }

            // Clear of every lane path, so it never blocks the way.
            foreach (var s in world.Surfaces.Where(s => s.Kind == SurfaceKind.Path))
                Assert.False(box.Intersects(s.Box), $"{camp.Name}'s lair sits on a lane");
        }
    }
}
