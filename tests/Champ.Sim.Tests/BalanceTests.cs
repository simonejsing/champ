using System;
using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class BalanceTests
{
    [Fact]
    public void Each_lane_s_monsters_are_tougher_than_the_last_s()
    {
        var world = new CastleWorld();
        for (var lane = 1; lane < world.Objectives.Count; lane++)
        {
            var wolf = Balance.For(MonsterKind.Gloomwolf, lane);
            var before = Balance.For(MonsterKind.Gloomwolf, lane - 1);
            Assert.True(wolf.MaxHealth > before.MaxHealth);
            Assert.True(wolf.Damage > before.Damage);
        }

        // In the world too: the Gold Mine's wolves outlast the Forest's.
        var forest = world.HalfwayCamp(0)!.Monsters[0];
        var gold = world.HalfwayCamp(3)!.Monsters[0];
        Assert.True(gold.Health > forest.Health);
    }

    [Fact]
    public void The_forest_and_the_wilds_fight_at_base_strength()
    {
        Assert.Equal(Balance.For(MonsterKind.Gloomwolf).MaxHealth, Balance.For(MonsterKind.Gloomwolf, 0).MaxHealth);
        var world = new CastleWorld();
        var troll = world.Camps.Where(c => c.Objective < 0).SelectMany(c => c.Monsters)
            .First(m => m.Kind == MonsterKind.MossbackTroll);
        Assert.Equal(Balance.For(MonsterKind.MossbackTroll).MaxHealth, troll.Health);
    }

    [Fact]
    public void A_boar_s_charge_hardens_with_its_lane_but_keeps_its_timing()
    {
        var forest = Balance.For(MonsterKind.Bristleboar, 0);
        var gold = Balance.For(MonsterKind.Bristleboar, 3);
        Assert.True(gold.ChargeDamage > forest.ChargeDamage);
        Assert.Equal(forest.ChargeWindUp, gold.ChargeWindUp);
        Assert.Equal(forest.Speed, gold.Speed);
    }

    [Fact]
    public void Each_upgrade_level_costs_more_than_the_last_and_steeper_each_time()
    {
        foreach (UpgradeKind kind in Enum.GetValues(typeof(UpgradeKind)))
        {
            var prices = Enumerable.Range(1, Balance.UpgradeMax(kind))
                .Select(l => Balance.UpgradeCost(kind, l).Where(c => c.Kind < ResourceKind.Moonstone).Sum(c => c.Amount))
                .ToArray();
            for (var l = 1; l < prices.Length; l++)
                Assert.True(prices[l] > prices[l - 1], kind + " level " + (l + 1));
            for (var l = 2; l < prices.Length; l++)
                Assert.True(prices[l] - prices[l - 1] > prices[l - 1] - prices[l - 2], kind + " is not steepening");
            Assert.All(Balance.UpgradeCost(kind, 1), c => Assert.Equal(0, c.Amount % 5));
        }
    }

    [Fact]
    public void A_cleared_lane_camp_stays_down_long_enough_for_waves_to_earn()
    {
        // A wave walks a lane in under half a minute; several get through before a camp returns.
        Assert.True(Balance.HalfwayRespawnTime >= 3f * Balance.WaveInterval);
        Assert.True(Balance.GuardRespawnTime >= 3f * Balance.WaveInterval);
    }
}
