using System.Linq;
using Champ.Sim;
using Xunit;

public class CombatTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    static (CastleWorld world, Camp den) AtDen(float distance)
    {
        var world = new CastleWorld();
        var den = world.Camps.Single(c => c.Name == "West Wolf Den");
        // East of the den, on the lane, looking back at it.
        world.PlaceHero(den.Center + new Vec2(distance, 0f));
        return (world, den);
    }

    static void Run(CastleWorld world, float seconds, Vec2 move = default, bool attack = false)
    {
        for (var t = 0f; t < seconds; t += Dt)
            world.Tick(Dt, move, attack: attack);
    }

    [Fact]
    public void Wolves_ignore_a_hero_out_of_range()
    {
        var (world, den) = AtDen(15f);
        Run(world, 3f);
        Assert.All(den.Monsters, m => Assert.Equal(MonsterState.Idle, m.State));
        Assert.Equal(Balance.HeroMaxHealth, world.HeroHealth);
    }

    [Fact]
    public void Wolves_close_in_and_bite_a_hero_in_range()
    {
        var (world, den) = AtDen(5f);
        Run(world, 3f);
        Assert.All(den.Monsters, m => Assert.Equal(MonsterState.Chase, m.State));
        Assert.True(world.HeroHealth < Balance.HeroMaxHealth);
    }

    [Fact]
    public void A_swing_hits_everything_in_reach_and_nothing_beyond()
    {
        var (world, den) = AtDen(30f);
        var near = den.Monsters[0];
        var far = den.Monsters[1];
        world.PlaceHero(near.Position + new Vec2(Balance.HeroAttackRadius * 0.8f, 0f));
        world.Tick(Dt, Still, attack: true);
        Assert.Equal(near.Stats.MaxHealth - Balance.HeroAttackDamage, near.Health);
        Assert.True((far.Position - world.Hero).Length > Balance.HeroAttackRadius + far.Stats.Half);
        Assert.Equal(far.Stats.MaxHealth, far.Health);
    }

    [Fact]
    public void Holding_attack_swings_at_the_cooldown_rate()
    {
        var (world, den) = AtDen(30f);
        var wolf = den.Monsters[0];
        world.Invulnerable = true;
        world.PlaceHero(wolf.Position + new Vec2(0.9f, 0f));
        Run(world, Balance.HeroAttackCooldown * 1.5f, attack: true);
        // Two swings: one at once, one after a cooldown.
        Assert.Equal(wolf.Stats.MaxHealth - 2 * Balance.HeroAttackDamage, wolf.Health);
    }

    [Fact]
    public void The_hero_can_clear_the_den()
    {
        var (world, den) = AtDen(1f);
        for (var t = 0f; t < 20f && !den.Cleared; t += Dt)
            world.Tick(Dt, Still, attack: true);
        Assert.True(den.Cleared);
        Assert.False(world.HeroDead);
    }

    [Fact]
    public void Wolves_give_up_past_their_leash_and_heal_at_home()
    {
        var (world, den) = AtDen(1f);
        world.Tick(Dt, Still, attack: true); // wound one so the heal shows
        var wounded = den.Monsters.First(m => m.Health < m.Stats.MaxHealth);
        Run(world, 8f, move: new Vec2(1f, 0f)); // run east, back towards the keep
        Run(world, 8f);
        Assert.All(den.Monsters, m => Assert.Equal(MonsterState.Idle, m.State));
        Assert.Equal(wounded.Stats.MaxHealth, wounded.Health);
        Assert.True((wounded.Position - wounded.Post).Length < 0.01f);
    }

    [Fact]
    public void A_dead_hero_gets_up_at_home_with_full_health()
    {
        var (world, _) = AtDen(1f);
        for (var t = 0f; t < 60f && !world.HeroDead; t += Dt)
            world.Tick(Dt, Still);
        Assert.True(world.HeroDead);

        Run(world, Balance.HeroRespawnTime + 0.1f);
        Assert.False(world.HeroDead);
        Assert.Equal(CastleWorld.Home.Y, world.Hero.Y);
        Assert.Equal(Balance.HeroMaxHealth, world.HeroHealth);
    }

    [Fact]
    public void Invulnerable_hero_takes_no_damage()
    {
        var (world, _) = AtDen(1f);
        world.Invulnerable = true;
        Run(world, 5f);
        Assert.Equal(Balance.HeroMaxHealth, world.HeroHealth);
    }

    [Fact]
    public void The_keep_heals_the_hero()
    {
        var (world, _) = AtDen(1f);
        Run(world, 2f);
        Assert.True(world.HeroHealth < Balance.HeroMaxHealth);
        world.PlaceHero(CastleWorld.Home);
        Run(world, Balance.HeroMaxHealth / Balance.HeroKeepRegen + 0.1f);
        Assert.Equal(Balance.HeroMaxHealth, world.HeroHealth);
    }

    [Fact]
    public void Attacking_cancels_a_recall()
    {
        var world = new CastleWorld();
        world.PlaceHero(new Vec2(0f, -60f));
        world.StartRecall();
        world.Tick(Dt, Still, attack: true);
        Assert.Null(world.Recall);
    }
}
