using System;
using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class FormationTests
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);
    const int Forest = 0;

    static CastleWorld Discovered()
    {
        var world = new CastleWorld { Invulnerable = true };
        foreach (var m in world.HalfwayCamp(Forest)!.Monsters)
            m.Health = 0f;
        world.PlaceHero(world.Objectives[Forest].Center);
        world.Tick(Dt, Still);
        world.PlaceHero(CastleWorld.Home);
        return world;
    }

    static Wave NextWave(CastleWorld world)
    {
        var before = world.Waves.ToList();
        for (var t = 0f; t < Balance.WaveInterval + 1f; t += Dt)
        {
            world.Tick(Dt, Still);
            var fresh = world.Waves.FirstOrDefault(w => !before.Contains(w));
            if (fresh != null)
                return fresh;
        }

        throw new Xunit.Sdk.XunitException("no wave set out");
    }

    [Fact]
    public void Only_line_is_known_at_the_start()
    {
        var world = new CastleWorld();
        Assert.True(world.Researched(Formation.Line));
        Assert.False(world.Researched(Formation.Wedge));
        Assert.False(world.Choose(Formation.Wedge));
        Assert.Equal(Formation.Line, world.ChosenFormation);
    }

    [Fact]
    public void Research_costs_its_price_and_does_not_choose()
    {
        var world = new CastleWorld();
        Assert.False(world.Research(Formation.Ring));
        world.Stockpile.AddAll(100);
        Assert.True(world.Research(Formation.Ring));
        foreach (var c in Balance.FormationCost(Formation.Ring))
            Assert.Equal(100 - c.Amount, world.Stockpile[c.Kind]);
        Assert.Equal(Formation.Line, world.ChosenFormation);
        Assert.False(world.Research(Formation.Ring)); // once only
        Assert.True(world.Choose(Formation.Ring));
        Assert.Equal(Formation.Ring, world.ChosenFormation);
    }

    [Fact]
    public void Only_waves_sent_after_choosing_use_it()
    {
        var world = Discovered();
        var old = world.Waves.Single();
        world.Stockpile.AddAll(1000);
        world.Research(Formation.Wedge);
        world.Choose(Formation.Wedge);
        var fresh = NextWave(world);
        Assert.Equal(Formation.Line, old.Formation);
        Assert.Equal(Formation.Wedge, fresh.Formation);
    }

    [Theory]
    [InlineData(Formation.Line)]
    [InlineData(Formation.Wedge)]
    [InlineData(Formation.Ring)]
    public void Every_formation_reaches_the_objective(Formation formation)
    {
        var world = Discovered();
        world.Stockpile.AddAll(10000);
        world.Research(formation);
        world.Choose(formation);
        world.Buy(UpgradeKind.WaveSize);
        world.Buy(UpgradeKind.Lights);
        var wave = NextWave(world);
        for (var t = 0f; t < 40f; t += Dt)
            world.Tick(Dt, Still);
        Assert.All(wave.Minions, m => Assert.Equal(MinionState.Gathering, m.State));
    }

    [Fact]
    public void A_ring_keeps_its_bearers_in_the_middle()
    {
        var bearer = new[] { false, false, false, true, false, false };
        var slots = CastleWorldSlots(Formation.Ring, bearer);
        var cx = slots.Average(s => s.Along);
        var cy = slots.Average(s => s.Lateral);
        float D((float Along, float Lateral) s) => MathF.Sqrt((s.Along - cx) * (s.Along - cx) + (s.Lateral - cy) * (s.Lateral - cy));
        var bearerDistance = D(slots[3]);
        Assert.All(slots.Where((_, i) => !bearer[i]), s => Assert.True(D(s) > bearerDistance));
    }

    [Theory]
    [InlineData(Formation.Wedge)]
    [InlineData(Formation.Ring)]
    public void Formations_stay_inside_the_lane(Formation formation)
    {
        var bearer = Enumerable.Range(0, 12).Select(i => i % 4 == 2).ToArray();
        Assert.All(CastleWorldSlots(formation, bearer), s => Assert.True(MathF.Abs(s.Lateral) < CastleWorld.LaneHalfWidth));
    }

    [Fact]
    public void Wedge_minions_hit_harder()
    {
        var world = Discovered();
        world.Stockpile.AddAll(1000);
        world.Research(Formation.Wedge);
        world.Choose(Formation.Wedge);
        var wave = NextWave(world);
        // Wake the guard camp against the arriving wave and look at the minions' blows.
        for (var t = 0f; t < 60f; t += Dt)
        {
            world.Tick(Dt, Still);
            var blow = world.Hits.FirstOrDefault(h => h.ByMinion && h.Amount > 0f);
            if (blow.ByMinion)
            {
                Assert.Equal(Balance.MinionDamage * Balance.WedgeDamageBonus, blow.Amount, 3);
                return;
            }
        }

        Assert.Fail("no minion struck");
    }

    static (float Along, float Lateral)[] CastleWorldSlots(Formation f, bool[] bearer)
    {
        var method = typeof(CastleWorld).GetMethod("FormationSlots",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        return ((float, float)[])method.Invoke(null, new object[] { f, bearer })!;
    }
}
