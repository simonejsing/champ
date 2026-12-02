using System;
using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class WildsTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);

    static void Run(CastleWorld world, float seconds, bool gather = false, bool attack = false)
    {
        for (var t = 0f; t < seconds; t += Dt)
            world.Tick(Dt, Still, gather, attack);
    }

    static void Beat(Camp camp)
    {
        foreach (var m in camp.Monsters)
            m.Health = 0f;
    }

    [Fact]
    public void Four_spots_two_of_each_rare_resource_off_every_lane()
    {
        var world = new CastleWorld();
        Assert.Equal(4, world.WildSpots.Count);
        Assert.Equal(2, world.WildSpots.Count(s => s.Resource == ResourceKind.Moonstone));
        Assert.Equal(2, world.WildSpots.Count(s => s.Resource == ResourceKind.Ghostcap));
        foreach (var s in world.WildSpots)
        {
            // Well clear of both lanes it sits between, and inside the map.
            Assert.True(MathF.Abs(s.Center.X) - CastleWorld.WildSpotSize > CastleWorld.LaneHalfWidth + 20f);
            Assert.True(MathF.Abs(s.Center.Y) - CastleWorld.WildSpotSize > CastleWorld.LaneHalfWidth + 20f);
            Assert.True(s.Area.Right < CastleWorld.MapHalf && s.Area.Left > -CastleWorld.MapHalf);
        }
    }

    [Fact]
    public void Every_spot_has_a_troll_camp_with_a_lair()
    {
        var world = new CastleWorld();
        for (var i = 0; i < world.WildSpots.Count; i++)
        {
            var camp = world.WildCamp(i);
            Assert.Equal(-1, camp.Objective);
            Assert.Contains(camp.Monsters, m => m.Kind == MonsterKind.MossbackTroll);
            Assert.False(camp.Lair.Destroyed);
            Assert.Same(camp, world.WildGuard(i));
        }
    }

    [Fact]
    public void Trolls_are_never_warded()
    {
        var world = new CastleWorld();
        var camp = world.WildCamp(0);
        var troll = camp.Monsters.First(m => m.Kind == MonsterKind.MossbackTroll);
        world.Invulnerable = true;
        world.PlaceHero(troll.Position + new Vec2(1.6f, 0f));
        world.Tick(Dt, Still, attack: true);
        Assert.Contains(world.Hits, h => !h.OnHero && !h.Warded && h.Amount > 0f);
    }

    [Fact]
    public void A_troll_hits_hard_and_reaches_as_far_as_the_hero_swings()
    {
        var troll = Balance.For(MonsterKind.MossbackTroll);
        var boar = Balance.For(MonsterKind.Bristleboar);
        Assert.True(troll.MaxHealth > boar.MaxHealth);
        Assert.True(troll.Damage > boar.Damage);
        Assert.True(troll.Speed < CastleWorld.Speed);
        // Centre-to-centre reach of its club against the hero's swing on it.
        var clubReach = troll.Half + troll.AttackRange + CastleWorld.HeroHalf;
        var swingReach = Balance.HeroAttackRadius + troll.Half;
        Assert.True(clubReach >= swingReach - 0.2f);
    }

    [Fact]
    public void No_gathering_while_the_trolls_stand()
    {
        var world = new CastleWorld { Invulnerable = true };
        var spot = world.WildSpots[0];
        // Wait for the trolls in the clearing but out of their sight.
        world.PlaceHero(new Vec2(spot.Area.Left + 0.6f, spot.Area.Top - 0.6f));
        Assert.Equal(0, world.HeroWild);
        Run(world, 6f, gather: true);
        Assert.Equal(0, world.Stockpile[ResourceKind.Moonstone]);
    }

    [Fact]
    public void Beaten_trolls_let_the_hero_gather_slowly()
    {
        var world = new CastleWorld();
        Beat(world.WildCamp(2));
        world.PlaceHero(world.WildSpots[2].Center + new Vec2(0f, -2.5f));
        Assert.Null(world.WildGuard(2));
        Run(world, Balance.WildGatherTime * 4f + 0.1f, gather: true);
        Assert.Equal(4, world.Stockpile[ResourceKind.Ghostcap]);
        Assert.Equal(0, world.Stockpile[ResourceKind.Moonstone]);
    }

    [Fact]
    public void A_beaten_troll_camp_comes_back_unless_its_lair_is_razed()
    {
        var world = new CastleWorld();
        var camp = world.WildCamp(1);
        Beat(camp);
        Run(world, Balance.WildRespawnTime + 1f);
        Assert.False(camp.Cleared);

        Beat(camp);
        camp.Lair.Health = 0f;
        Run(world, Balance.WildRespawnTime + 1f);
        Assert.True(camp.Gone);
        Assert.Null(world.WildGuard(1));
    }

    [Fact]
    public void Spots_are_open_on_every_side()
    {
        var world = new CastleWorld();
        foreach (var s in world.WildSpots)
        {
            var c = s.Center;
            // Walk in from each side, straight at the middle, starting outside the clearing.
            foreach (var dir in new[] { new Vec2(1f, 0f), new Vec2(-1f, 0f), new Vec2(0f, 1f), new Vec2(0f, -1f) })
            {
                var w = new CastleWorld { Invulnerable = true };
                foreach (var camp in w.Camps)
                    Beat(camp);
                w.Camps.ToList().ForEach(camp => camp.Lair.Health = 0f);
                w.PlaceHero(c + dir * (CastleWorld.WildSpotSize * 0.5f + 2f));
                for (var t = 0f; t < 4f; t += Dt)
                    w.Tick(Dt, c - w.Hero);
                Assert.True((w.Hero - c).Length < 6f, $"stuck outside {s.Name} coming from {dir.X},{dir.Y}: at {w.Hero.X:0.0},{w.Hero.Y:0.0}");
            }
        }
    }

    [Fact]
    public void Formations_and_top_upgrades_need_rare_resources()
    {
        Assert.Contains(Balance.FormationCost(Formation.Wedge), c => c.Kind == ResourceKind.Moonstone);
        Assert.Contains(Balance.FormationCost(Formation.Ring), c => c.Kind == ResourceKind.Ghostcap);
        foreach (UpgradeKind kind in Enum.GetValues(typeof(UpgradeKind)))
        {
            var top = Balance.UpgradeMax(kind);
            Assert.Contains(Balance.UpgradeCost(kind, top), c => c.Kind is ResourceKind.Moonstone or ResourceKind.Ghostcap);
            Assert.DoesNotContain(Balance.UpgradeCost(kind, 1), c => c.Kind is ResourceKind.Moonstone or ResourceKind.Ghostcap);
        }

        var world = new CastleWorld();
        world.Stockpile.Add(ResourceKind.Gold, 1000);
        world.Stockpile.Add(ResourceKind.Iron, 1000);
        Assert.False(world.Research(Formation.Wedge));
        world.Stockpile.Add(ResourceKind.Moonstone, 25);
        Assert.True(world.Research(Formation.Wedge));
    }
}
