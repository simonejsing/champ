using System.Linq;
using Champ.Sim;
using Xunit;

public class LaneOrderTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    static int Lane(CastleWorld world, string objective) =>
        world.Objectives.ToList().FindIndex(o => o.Name == objective);

    // Fights every camp on one lane to the last monster: invulnerable, swinging at each centre.
    static void ClearLane(CastleWorld world, int lane)
    {
        world.Invulnerable = true;
        foreach (var camp in world.Camps.Where(c => c.Objective == lane))
        {
            world.PlaceHero(camp.Center);
            for (var t = 0f; t < 30f && !camp.Cleared; t += Dt)
                world.Tick(Dt, Still, attack: true);
            Assert.True(camp.Cleared, camp.Name + " survived");
        }

        world.Invulnerable = false;
    }

    // One swing at the first monster of a camp, from right beside it; returns the damage done.
    static float SwingAt(CastleWorld world, Camp camp)
    {
        var target = camp.Monsters.First(m => m.Alive);
        var before = target.Health;
        world.PlaceHero(target.Position + new Vec2(0.5f, 0f));
        world.Invulnerable = true;
        // Past any cooldown left from an earlier fight, then one swing.
        for (var t = 0f; t < Balance.HeroAttackCooldown; t += Dt)
            world.Tick(Dt, Still);
        world.Tick(Dt, Still, attack: true);
        world.Invulnerable = false;
        return before - target.Health;
    }

    [Fact]
    public void Only_the_forest_is_open_at_the_start()
    {
        var world = new CastleWorld();
        for (var i = 0; i < world.Objectives.Count; i++)
            Assert.Equal(world.Objectives[i].Name == "Forest", world.LaneOpen(i));
    }

    [Fact]
    public void Quarry_monsters_shrug_off_blows_until_the_forest_is_cleared()
    {
        var world = new CastleWorld();
        var quarryDen = world.Camps.Single(c => c.Name == "East Wolf Den");
        Assert.Equal(0f, SwingAt(world, quarryDen));
        Assert.Contains(world.Hits, h => h.Warded);

        ClearLane(world, Lane(world, "Forest"));
        Assert.True(world.LaneOpen(Lane(world, "Quarry")));
        Assert.Equal(Balance.HeroAttackDamage, SwingAt(world, quarryDen));
    }

    [Fact]
    public void Clearing_part_of_the_forest_is_not_enough()
    {
        var world = new CastleWorld();
        world.Invulnerable = true;
        var den = world.Camps.Single(c => c.Name == "West Wolf Den");
        world.PlaceHero(den.Center);
        for (var t = 0f; t < 30f && !den.Cleared; t += Dt)
            world.Tick(Dt, Still, attack: true);
        Assert.True(den.Cleared);
        Assert.False(world.LaneOpen(Lane(world, "Quarry")));
    }

    [Fact]
    public void Lanes_open_one_after_another()
    {
        var world = new CastleWorld();
        string[] order = { "Forest", "Quarry", "Iron Mine", "Gold Mine" };
        for (var i = 0; i < order.Length; i++)
        {
            for (var j = 0; j < order.Length; j++)
                Assert.Equal(j <= i, world.LaneOpen(Lane(world, order[j])));
            ClearLane(world, Lane(world, order[i]));
        }
    }

    [Fact]
    public void A_locked_lane_cannot_be_gathered_from()
    {
        var world = new CastleWorld();
        var quarry = Lane(world, "Quarry");
        world.PlaceHero(world.Objectives[quarry].Center);
        world.Invulnerable = true;
        for (var t = 0f; t < 3f; t += Dt)
            world.Tick(Dt, Still, gather: true);
        Assert.Equal(0, world.Stockpile[ResourceKind.Stone]);
    }
}
