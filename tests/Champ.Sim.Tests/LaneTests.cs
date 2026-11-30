using System.Linq;
using Champ.Sim;
using Xunit;

public class LaneTests
{
    [Fact]
    public void Every_lane_has_a_halfway_camp_and_one_on_its_objective()
    {
        var world = new CastleWorld();
        for (var i = 0; i < world.Objectives.Count; i++)
        {
            var o = world.Objectives[i];
            var camps = world.Camps.Where(c => c.Objective == i).ToList();
            Assert.Equal(2, camps.Count);
            Assert.Contains(camps, c => (c.Center - o.Center).Length < 0.01f);
            Assert.Contains(camps, c => System.MathF.Abs(c.Center.Length - Balance.HalfwayCampDistance) < 0.01f);
        }
    }

    [Fact]
    public void Monsters_get_tougher_further_out()
    {
        // Every lane's objective camp outweighs its halfway camp in total health.
        var world = new CastleWorld();
        for (var i = 0; i < world.Objectives.Count; i++)
        {
            var near = world.Camps.Single(c => c.Objective == i && c.Center.Length < 70f);
            var far = world.Camps.Single(c => c.Objective == i && c.Center.Length > 70f);
            Assert.True(far.Monsters.Sum(m => m.Stats.MaxHealth) > near.Monsters.Sum(m => m.Stats.MaxHealth));
        }
    }

    [Fact]
    public void Lanes_harden_from_the_forest_to_the_gold_mine()
    {
        var world = new CastleWorld();
        float Strength(int lane) => world.Camps.Where(c => c.Objective == lane)
            .SelectMany(c => c.Monsters).Sum(m => m.Stats.MaxHealth);
        for (var i = 1; i < world.Objectives.Count; i++)
            Assert.True(Strength(i) >= Strength(i - 1), $"lane {i} is weaker than lane {i - 1}");
    }

    [Fact]
    public void No_monster_starts_inside_a_prop()
    {
        var world = new CastleWorld();
        foreach (var m in world.Camps.SelectMany(c => c.Monsters))
        foreach (var p in world.Props)
        {
            var h = m.Stats.Half;
            var body = new Aabb(m.Position.X - h, m.Position.Y - h, h * 2f, h * 2f);
            Assert.False(body.Intersects(p.Box), $"{m.Stats.Name} in {m.Camp.Name} starts inside a {p.Kind}");
        }
    }
}

public class ChargeTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    // The Forest's guard, two boars; the hero placed in the clearing, a charge's length off.
    static (CastleWorld world, Monster boar) FacingABoar(float distance)
    {
        var world = new CastleWorld();
        var guard = world.Camps.Single(c => c.Name == "Forest Guard");
        var boar = guard.Monsters.First(m => m.Kind == MonsterKind.Bristleboar);
        // East of the boar, back along the lane: open ground.
        world.PlaceHero(boar.Position + new Vec2(distance, 0f));
        return (world, boar);
    }

    [Fact]
    public void A_boar_winds_up_before_it_charges()
    {
        var (world, boar) = FacingABoar(5f);
        world.Tick(Dt, Still); // notices him
        world.Tick(Dt, Still); // plants and aims
        Assert.Equal(ChargePhase.WindUp, boar.Charge);
        var planted = boar.Position;
        for (var t = 0f; t < boar.Stats.ChargeWindUp * 0.8f; t += Dt)
            world.Tick(Dt, Still);
        Assert.Equal(ChargePhase.WindUp, boar.Charge);
        Assert.True((boar.Position - planted).Length < 0.01f, "it moved during its wind-up");
    }

    [Fact]
    public void A_charge_that_connects_hurts()
    {
        var (world, boar) = FacingABoar(5f);
        for (var t = 0f; t < 2f && boar.Charge != ChargePhase.Recover; t += Dt)
            world.Tick(Dt, Still);
        Assert.Equal(ChargePhase.Recover, boar.Charge);
        Assert.True(Balance.HeroMaxHealth - world.HeroHealth >= boar.Stats.ChargeDamage);
    }

    [Fact]
    public void Stepping_off_the_line_dodges_the_charge()
    {
        var (world, boar) = FacingABoar(5f);
        while (boar.Charge != ChargePhase.WindUp)
            world.Tick(Dt, Still);
        // Sidestep north for the wind-up, then stand clear until the run is spent.
        for (var t = 0f; t < boar.Stats.ChargeWindUp; t += Dt)
            world.Tick(Dt, new Vec2(0f, 1f));
        while (boar.Charge == ChargePhase.Dashing)
            world.Tick(Dt, Still);
        Assert.True(world.HeroHealth > Balance.HeroMaxHealth - boar.Stats.ChargeDamage,
            "the charge hit a hero who stepped off its line");
    }
}
