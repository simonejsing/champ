using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class UpgradeTests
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
    public void The_shop_opens_only_beside_the_throne()
    {
        var world = new CastleWorld();
        Assert.False(world.HeroAtThrone); // Home is in the courtyard
        world.PlaceHero(new Vec2(0f, 2.2f)); // in the throne room, just inside the dais opening
        Assert.False(world.HeroAtThrone);
        world.PlaceHero(new Vec2(0f, 3.6f)); // in front of the seat
        Assert.True(world.HeroAtThrone);
    }

    [Fact]
    public void The_throne_is_solid()
    {
        var world = new CastleWorld();
        world.PlaceHero(new Vec2(0f, 3.4f));
        for (var t = 0f; t < 2f; t += Dt)
            world.Tick(Dt, new Vec2(0f, 1f));
        Assert.True(world.Hero.Y < CastleWorld.Throne.Bottom);
    }

    [Fact]
    public void Buying_needs_the_price_and_spends_it()
    {
        var world = new CastleWorld();
        Assert.False(world.Buy(UpgradeKind.Weapons));
        Assert.Equal(0, world.UpgradeLevel(UpgradeKind.Weapons));

        world.Stockpile.AddAll(100);
        Assert.True(world.Buy(UpgradeKind.Weapons));
        Assert.Equal(1, world.UpgradeLevel(UpgradeKind.Weapons));
        foreach (var c in Balance.UpgradeCost(UpgradeKind.Weapons, 1))
            Assert.Equal(100 - c.Amount, world.Stockpile[c.Kind]);
        Assert.Equal(0, world.UpgradeLevel(UpgradeKind.Armour));
    }

    [Fact]
    public void Upgrades_stop_at_the_top_level()
    {
        var world = new CastleWorld();
        world.Stockpile.AddAll(10000);
        for (var i = 0; i < Balance.UpgradeLevels; i++)
            Assert.True(world.Buy(UpgradeKind.Armour));
        Assert.Null(world.UpgradeCost(UpgradeKind.Armour));
        Assert.False(world.Buy(UpgradeKind.Armour));
        Assert.Equal(Balance.UpgradeLevels, world.UpgradeLevel(UpgradeKind.Armour));
    }

    [Fact]
    public void Only_waves_sent_after_a_purchase_carry_it()
    {
        var world = Discovered();
        var old = world.Waves.Single();
        world.Stockpile.AddAll(1000);
        world.Buy(UpgradeKind.Weapons);
        world.Buy(UpgradeKind.Armour);

        var fresh = NextWave(world);
        Assert.Equal(0, old.WeaponLevel);
        Assert.Equal(0, old.ArmourLevel);
        Assert.Equal(1, fresh.WeaponLevel);
        Assert.Equal(1, fresh.ArmourLevel);
    }

    [Fact]
    public void Upgraded_minions_hit_harder_and_take_less()
    {
        Assert.True(Balance.MinionDamageAt(1) > Balance.MinionDamageAt(0));
        Assert.True(Balance.MinionArmourAt(1) < Balance.MinionArmourAt(0));

        // A wolf biting an armoured minion: the hit it records is cut by the armour.
        var world = new CastleWorld { Invulnerable = true, WavesPaused = false };
        world.Stockpile.AddAll(1000);
        world.Buy(UpgradeKind.Armour);
        foreach (var m in world.HalfwayCamp(Forest)!.Monsters)
            m.Health = 0f;
        world.PlaceHero(world.Objectives[Forest].Center);
        world.Tick(Dt, Still);
        world.PlaceHero(CastleWorld.Home);
        var wave = world.Waves.Single();
        Assert.Equal(1, wave.ArmourLevel);

        // Run until the guard boars bite; every hit on a minion is the armoured amount.
        var bites = new System.Collections.Generic.List<float>();
        for (var t = 0f; t < 60f && bites.Count == 0; t += Dt)
        {
            world.Tick(Dt, Still);
            bites.AddRange(world.Hits.Where(h => h.OnMinion).Select(h => h.Amount));
        }

        Assert.NotEmpty(bites);
        var boar = Balance.For(MonsterKind.Bristleboar);
        Assert.Contains(bites[0], new[] { boar.Damage * 0.8f, boar.ChargeDamage * 0.8f });
    }

    [Fact]
    public void Every_upgraded_look_differs_from_the_plain_one()
    {
        var plain = MinionPixels.CreateArgb();
        for (var w = 0; w <= Balance.UpgradeLevels; w++)
        for (var a = 0; a <= Balance.UpgradeLevels; a++)
        {
            if (w == 0 && a == 0)
                continue;
            Assert.NotEqual(plain, MinionPixels.CreateArgb(false, w, a));
            Assert.NotEqual(MinionPixels.CreateArgb(true), MinionPixels.CreateArgb(true, w, System.Math.Max(a, 1)));
        }
    }

    [Fact]
    public void Extra_lights_stop_at_two()
    {
        var world = new CastleWorld();
        world.Stockpile.AddAll(10000);
        Assert.True(world.Buy(UpgradeKind.Lights));
        Assert.True(world.Buy(UpgradeKind.Lights));
        Assert.False(world.Buy(UpgradeKind.Lights));
        Assert.Equal(3, Balance.WaveBearersAt(world.UpgradeLevel(UpgradeKind.Lights)));
    }

    [Fact]
    public void Later_waves_carry_more_lights_more_minions_and_mine_faster()
    {
        var world = Discovered();
        var old = world.Waves.Single();
        world.Stockpile.AddAll(1000);
        world.Buy(UpgradeKind.Lights);
        world.Buy(UpgradeKind.WaveSize);
        world.Buy(UpgradeKind.Mining);

        var fresh = NextWave(world);
        Assert.Equal(0, old.MiningLevel);
        Assert.Equal(Balance.WaveSize + 1, fresh.Minions.Count);
        Assert.Equal(2, fresh.Minions.Count(m => m.Bearer));
        Assert.Equal(1, fresh.MiningLevel);
        Assert.True(Balance.MinionGatherRateAt(1) > Balance.MinionGatherRate);
    }

    [Fact]
    public void A_wave_with_two_lights_survives_losing_one()
    {
        var world = Discovered();
        world.Stockpile.AddAll(1000);
        world.Buy(UpgradeKind.Lights);
        var wave = NextWave(world);
        wave.Minions.First(m => m.Bearer).Health = 0f;
        world.Tick(Dt, Still);
        Assert.False(wave.Lost);
        wave.Minions.First(m => m.Bearer).Health = 0f;
        world.Tick(Dt, Still);
        Assert.True(wave.Lost);
    }

    [Fact]
    public void The_hero_sword_hits_harder_at_once()
    {
        var world = new CastleWorld();
        world.Stockpile.AddAll(1000);
        world.Buy(UpgradeKind.HeroSword);
        var wolf = world.HalfwayCamp(Forest)!.Monsters[0];
        world.PlaceHero(wolf.Position + new Vec2(0.8f, 0f));
        world.Tick(Dt, Still, attack: true);
        Assert.Equal(Balance.HeroDamageAt(1), world.Hits.First(h => !h.OnHero && !h.OnMinion).Amount, 3);
    }

    [Fact]
    public void Hero_armour_softens_every_blow_at_once()
    {
        var world = new CastleWorld();
        world.Stockpile.AddAll(1000);
        world.Buy(UpgradeKind.HeroArmour);
        var wolf = world.HalfwayCamp(Forest)!.Monsters[0];
        world.PlaceHero(wolf.Position + new Vec2(0.8f, 0f));
        float? bite = null;
        for (var t = 0f; t < 5f && bite == null; t += Dt)
        {
            world.Tick(Dt, Still);
            foreach (var h in world.Hits)
            {
                if (h.OnHero)
                    bite = h.Amount;
            }
        }

        Assert.Equal(Balance.For(MonsterKind.Gloomwolf).Damage * Balance.HeroArmourAt(1), bite!.Value, 3);
    }
}
