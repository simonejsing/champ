using System;

namespace Champ.Sim
{
    /// <summary>
    /// Every gameplay number worth tuning, in one place, so playtest feedback ("gathering is too
    /// slow") is a one-line change. Layout and rendering constants stay beside the code they shape.
    /// </summary>
    public static class Balance
    {
        /// <summary>Seconds the hero spends on one gathering swing.</summary>
        public const float HeroGatherTime = 1f;

        /// <summary>Resources one gathering swing by the hero yields.</summary>
        public const int HeroGatherAmount = 1;

        /// <summary>What the debug key (F1) adds of every resource.</summary>
        public const int DebugResourceGrant = 100;

        // ---- Hero combat ----

        public const float HeroMaxHealth = 100f;

        /// <summary>Damage one swing does to every enemy it reaches.</summary>
        public const float HeroAttackDamage = 20f;

        /// <summary>
        /// How far a swing reaches from the hero's centre. An enemy is hit when its own edge is
        /// inside this, so bigger monsters are hit from a little further away.
        /// </summary>
        public const float HeroAttackRadius = 1.8f;

        /// <summary>Seconds between swings. Holding the attack key swings at this rate.</summary>
        public const float HeroAttackCooldown = 0.6f;

        /// <summary>Seconds dead before the hero gets up again at the castle.</summary>
        public const float HeroRespawnTime = 5f;

        /// <summary>Health per second the hero recovers while inside the keep's walls.</summary>
        public const float HeroKeepRegen = 15f;

        // ---- Monsters ----

        /// <summary>
        /// Who guards each lane, by objective (Forest, Quarry, Iron Mine, Gold Mine): the wolf den
        /// halfway out. <see cref="ObjectiveCamps"/> is the camp on the objective itself. Lanes
        /// harden in that order, the Forest being the obvious first target.
        /// </summary>
        public static readonly MonsterKind[][] HalfwayCamps =
        {
            new[] { MonsterKind.Gloomwolf, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf },
            new[] { MonsterKind.Gloomwolf, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf },
            new[] { MonsterKind.Gloomwolf, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf },
            new[] { MonsterKind.Gloomwolf, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf },
        };

        /// <summary>The camp sitting on each objective, in the same order as <see cref="HalfwayCamps"/>.</summary>
        public static readonly MonsterKind[][] ObjectiveCamps =
        {
            new[] { MonsterKind.Bristleboar, MonsterKind.Bristleboar },
            new[] { MonsterKind.Bristleboar, MonsterKind.Bristleboar, MonsterKind.Gloomwolf },
            new[] { MonsterKind.Bristleboar, MonsterKind.Bristleboar, MonsterKind.Bristleboar },
            new[] { MonsterKind.Bristleboar, MonsterKind.Bristleboar, MonsterKind.Bristleboar, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf },
        };

        /// <summary>
        /// The troll camps on the wild spots: two trolls on each moonglade, a troll with two
        /// wolves at heel on each mire.
        /// </summary>
        public static readonly MonsterKind[] MoonstoneCamp = { MonsterKind.MossbackTroll, MonsterKind.MossbackTroll };
        public static readonly MonsterKind[] GhostcapCamp = { MonsterKind.MossbackTroll, MonsterKind.Gloomwolf, MonsterKind.Gloomwolf };

        /// <summary>Seconds the hero spends on one gathering swing at a wild spot: rare things come slowly.</summary>
        public const float WildGatherTime = 2.5f;

        /// <summary>Distance from the keep's centre to each lane's halfway camp.</summary>
        public const float HalfwayCampDistance = 60f;

        // ---- Minions ----

        /// <summary>Minions per wave.</summary>
        public const int WaveSize = 3;

        /// <summary>
        /// Minions per wave down a secured lane: one with both its lairs razed. Still
        /// <see cref="WaveBearers"/> bearers among them.
        /// </summary>
        public const int SecuredWaveSize = 6;

        /// <summary>
        /// Light bearers per wave. A wave whose bearers are all dead is lost in the dark: the rest
        /// of it fade away over <see cref="LostFadeTime"/>.
        /// </summary>
        public const int WaveBearers = 1;

        /// <summary>Seconds a wave lost in the dark takes to fade away.</summary>
        public const float LostFadeTime = 1.5f;

        /// <summary>Seconds between waves down each discovered lane.</summary>
        public const float WaveInterval = 30f;

        public const float MinionMaxHealth = 30f;

        /// <summary>
        /// Health a minion loses every second, from the moment it sets out. 30 health at 0.5 a
        /// second is a minute's life: some 20 s of it walking the lane, the rest gathering.
        /// </summary>
        public const float MinionDecay = 0.5f;

        public const float MinionSpeed = 4.5f;

        /// <summary>Resources one gathering minion adds per second.</summary>
        public const float MinionGatherRate = 0.25f;

        /// <summary>Gap between minions walking in file.</summary>
        public const float MinionSpacing = 1.2f;

        /// <summary>Half the side of a minion's square body.</summary>
        public const float MinionHalf = 0.25f;

        /// <summary>Damage one minion's blow does.</summary>
        public const float MinionDamage = 4f;

        /// <summary>Seconds between a minion's blows.</summary>
        public const float MinionAttackInterval = 1f;

        /// <summary>Gap between a minion's edge and a monster's at which it can strike.</summary>
        public const float MinionAttackRange = 0.4f;

        /// <summary>
        /// How close a monster must come before a minion drops what it is doing to fight it. Short:
        /// they are workers, not hunters, and only fight what is on top of them.
        /// </summary>
        public const float MinionAggroRadius = 4f;

        // ---- Upgrades ----

        /// <summary>Levels each upgrade in the throne room goes up to.</summary>
        public const int UpgradeLevels = 3;

        /// <summary>Levels <paramref name="kind"/> goes up to. Extra lights stop at two (three bearers).</summary>
        public static int UpgradeMax(UpgradeKind kind) => kind == UpgradeKind.Lights ? 2 : UpgradeLevels;

        /// <summary>A gathering minion's rate at mining level <paramref name="level"/>: +1/3 a level, 0.25 to 0.5 a second.</summary>
        public static float MinionGatherRateAt(int level) => MinionGatherRate * (1f + level / 3f);

        /// <summary>Light bearers per wave at lights level <paramref name="level"/>: 1, 2, 3.</summary>
        public static int WaveBearersAt(int level) => WaveBearers + level;

        /// <summary>Extra minions per wave at wave-size level <paramref name="level"/>, on top of either size.</summary>
        public static int WaveSizeBonusAt(int level) => level;

        /// <summary>The hero's swing at sword level <paramref name="level"/>: 20, 26, 32, 38.</summary>
        public static float HeroDamageAt(int level) => HeroAttackDamage * (1f + 0.3f * level);

        /// <summary>The share of every blow the hero still takes at armour level <paramref name="level"/>: 100%, 85%, 70%, 55%.</summary>
        public static float HeroArmourAt(int level) => 1f - 0.15f * level;

        /// <summary>A minion's blow at weapons level <paramref name="level"/>: 4, 6, 8, 10.</summary>
        public static float MinionDamageAt(int level) => MinionDamage * (1f + 0.5f * level);

        /// <summary>
        /// The share of every blow a minion still takes at armour level <paramref name="level"/>:
        /// 100%, 80%, 65%, 50%.
        /// </summary>
        public static float MinionArmourAt(int level) => level switch
        {
            0 => 1f,
            1 => 0.8f,
            2 => 0.65f,
            _ => 0.5f,
        };

        /// <summary>
        /// The price of level <paramref name="level"/> (1-based): early levels in the first lanes'
        /// wood and stone, later ones in iron and gold, and the top level of each also takes a
        /// rare resource from the wilds (<see cref="TopTierRare"/>).
        /// </summary>
        public static ResourceCost[] UpgradeCost(UpgradeKind kind, int level)
        {
            var basic = BasicUpgradeCost(kind, level);
            if (level < UpgradeMax(kind))
                return basic;
            var withRare = new ResourceCost[basic.Length + 1];
            basic.CopyTo(withRare, 0);
            withRare[basic.Length] = new ResourceCost(TopTierRare(kind), TopTierRareAmount);
            return withRare;
        }

        /// <summary>Rare resource every upgrade's top level adds to its price.</summary>
        public const int TopTierRareAmount = 10;

        /// <summary>
        /// Which rare resource an upgrade's top level takes: Moonstone for striking power and
        /// numbers, Ghostcap for protection and endurance.
        /// </summary>
        public static ResourceKind TopTierRare(UpgradeKind kind) => kind switch
        {
            UpgradeKind.Weapons or UpgradeKind.HeroSword or UpgradeKind.WaveSize => ResourceKind.Moonstone,
            _ => ResourceKind.Ghostcap,
        };

        // Each level's own price, in what the lanes yield in the order they open: the Forest's wood,
        // then the Quarry's stone, then iron and gold. So the first level of the hero's sword and
        // armour and of faster mining takes wood alone, the next few wood and stone, and only the
        // later ones wait on the Iron Mine and the Gold Mine.
        static ResourceCost[] BasicUpgradeCost(UpgradeKind kind, int level) => (kind, level) switch
        {
            (UpgradeKind.HeroSword, 1) => Cost(ResourceKind.Wood, 40),
            (UpgradeKind.HeroSword, 2) => Cost(ResourceKind.Wood, 60, ResourceKind.Stone, 40),
            (UpgradeKind.HeroSword, _) => Cost(ResourceKind.Iron, 80, ResourceKind.Stone, 40),

            (UpgradeKind.HeroArmour, 1) => Cost(ResourceKind.Wood, 40),
            (UpgradeKind.HeroArmour, 2) => Cost(ResourceKind.Wood, 40, ResourceKind.Stone, 60),
            (UpgradeKind.HeroArmour, _) => Cost(ResourceKind.Iron, 80, ResourceKind.Wood, 40),

            (UpgradeKind.Mining, 1) => Cost(ResourceKind.Wood, 50),
            (UpgradeKind.Mining, 2) => Cost(ResourceKind.Wood, 50, ResourceKind.Stone, 50),
            (UpgradeKind.Mining, _) => Cost(ResourceKind.Stone, 70, ResourceKind.Iron, 50),

            (UpgradeKind.Weapons, 1) => Cost(ResourceKind.Wood, 40, ResourceKind.Stone, 30),
            (UpgradeKind.Weapons, 2) => Cost(ResourceKind.Iron, 50, ResourceKind.Wood, 40),
            (UpgradeKind.Weapons, _) => Cost(ResourceKind.Iron, 60, ResourceKind.Gold, 40),

            (UpgradeKind.Armour, 1) => Cost(ResourceKind.Stone, 40, ResourceKind.Wood, 30),
            (UpgradeKind.Armour, 2) => Cost(ResourceKind.Iron, 50, ResourceKind.Stone, 40),
            (UpgradeKind.Armour, _) => Cost(ResourceKind.Iron, 60, ResourceKind.Gold, 40),

            (UpgradeKind.WaveSize, 1) => Cost(ResourceKind.Wood, 50, ResourceKind.Stone, 40),
            (UpgradeKind.WaveSize, 2) => Cost(ResourceKind.Gold, 50, ResourceKind.Stone, 50),
            (UpgradeKind.WaveSize, _) => Cost(ResourceKind.Gold, 70, ResourceKind.Iron, 50),

            (UpgradeKind.Lights, 1) => Cost(ResourceKind.Gold, 40, ResourceKind.Wood, 30),
            (_, _) => Cost(ResourceKind.Gold, 60, ResourceKind.Stone, 40),
        };

        static ResourceCost[] Cost(ResourceKind a, int amountA) => new[] { new ResourceCost(a, amountA) };

        static ResourceCost[] Cost(ResourceKind a, int amountA, ResourceKind b, int amountB) =>
            new[] { new ResourceCost(a, amountA), new ResourceCost(b, amountB) };

        // ---- Formations ----

        /// <summary>
        /// Damage multiplier for minions' blows on the Gloam. Without it the rally was little more
        /// than a show: every wave together, unupgraded, did some 4 damage a second.
        /// </summary>
        public const float RallyDamageBonus = 2f;

        /// <summary>Damage multiplier for minions of a wave marching in a Wedge.</summary>
        public const float WedgeDamageBonus = 1.25f;

        /// <summary>The share of every blow a bearer in a Ring still takes.</summary>
        public const float RingBearerArmour = 0.5f;

        /// <summary>
        /// The price of researching <paramref name="formation"/>: the wilds' rare resources, as
        /// the design has it, with some gold. The Wedge strikes, so Moonstone; the Ring shelters,
        /// so Ghostcap.
        /// </summary>
        public static ResourceCost[] FormationCost(Formation formation) => formation switch
        {
            Formation.Wedge => Cost(ResourceKind.Moonstone, 15, ResourceKind.Gold, 30),
            Formation.Ring => Cost(ResourceKind.Ghostcap, 15, ResourceKind.Gold, 30),
            _ => Array.Empty<ResourceCost>(),
        };

        // ---- The Gloam ----

        public const float GloamMaxHealth = 2000f;

        /// <summary>Half the side of its body: huge.</summary>
        public const float GloamHalf = 1.4f;

        /// <summary>Slower than the hero, who can always walk away from it.</summary>
        public const float GloamSpeed = 4.5f;

        /// <summary>How far past its ring it will follow before giving up, going home and healing in full.</summary>
        public const float GloamLeashSlack = 4f;

        /// <summary>Below this share of its health it is enraged: every wind-up and cooldown shrinks to <see cref="GloamEnragedPace"/>.</summary>
        public const float GloamEnrageAt = 0.4f;
        public const float GloamEnragedPace = 0.7f;

        /// <summary>The slam: a ring round it shown for the wind-up, then everything inside takes the blow.</summary>
        public const float GloamSlamRadius = 4.5f;
        public const float GloamSlamWindUp = 1f;
        public const float GloamSlamDamage = 30f;
        public const float GloamSlamCooldown = 2.5f;

        /// <summary>The lunge: its line shown for the wind-up, then a run along it like a boar's charge.</summary>
        public const float GloamLungeWindUp = 0.9f;
        public const float GloamLungeSpeed = 20f;
        public const float GloamLungeDistance = 13f;
        public const float GloamLungeMin = 5f;
        public const float GloamLungeDamage = 35f;
        public const float GloamLungeRecover = 1f;
        public const float GloamLungeCooldown = 6f;

        /// <summary>
        /// The snuff: a dark ring drawn in round it for the wind-up, then every light inside goes
        /// out -- braziers for <see cref="GloamBrazierOutTime"/>, the hero's own for
        /// <see cref="GloamHeroLightOutTime"/>, bearers' lanterns for good.
        /// </summary>
        public const float GloamSnuffRadius = 10f;
        public const float GloamSnuffWindUp = 1.6f;
        public const float GloamSnuffCooldown = 14f;
        public const float GloamFirstSnuff = 6f;
        public const float GloamBrazierOutTime = 15f;
        public const float GloamHeroLightOutTime = 5f;

        // ---- Lairs ----

        /// <summary>Lair health: a wolf den's, then an objective guard's.</summary>
        public const float HalfwayLairHealth = 250f;
        public const float GuardLairHealth = 450f;

        /// <summary>
        /// Seconds a cleared camp waits before coming back, while its lair stands. Long enough that
        /// a cleared lane's waves earn for a few minutes before it needs clearing again (at 45 and
        /// 60 s nearly every wave walked into the returned camp); razing the lairs ends it for good.
        /// </summary>
        public const float HalfwayRespawnTime = 180f;
        public const float GuardRespawnTime = 180f;

        /// <summary>A wild troll camp's lair, and how long a beaten troll camp takes to come back.</summary>
        public const float WildLairHealth = 600f;
        public const float WildRespawnTime = 90f;

        /// <summary>
        /// How much tougher a lane's monsters are than their kind's base, by objective (Forest,
        /// Quarry, Iron Mine, Gold Mine): their health and every blow's damage. The wilds (-1) are
        /// at base. Camp sizes already grow down the lanes; this makes each lane a real step up.
        /// </summary>
        public static float LaneToughness(int objective) => objective switch
        {
            1 => 1.15f,
            2 => 1.3f,
            3 => 1.5f,
            _ => 1f,
        };

        /// <summary>Stats for <paramref name="kind"/> in a camp on <paramref name="objective"/>'s lane.</summary>
        public static MonsterStats For(MonsterKind kind, int objective) => For(kind).Toughened(LaneToughness(objective));

        /// <summary>Stats for each kind of monster.</summary>
        public static MonsterStats For(MonsterKind kind) => kind switch
        {
            // Tier 3, from the wilds: a hulk with a club. Slower than the hero, but its long reach
            // matches his swing's, so it cannot simply be poked from outside its own; each blow
            // is slow to come and lands hard.
            MonsterKind.MossbackTroll => new MonsterStats(
                name: "Mossback Troll",
                maxHealth: 280f,
                damage: 18f,
                attackInterval: 2f,
                attackRange: 1.2f,
                speed: 5.5f,
                aggroRadius: 7f,
                leashRadius: 14f,
                half: 0.7f),
            // Slow and tough, with a telegraphed charge: it plants itself and shows its line for
            // ChargeWindUp seconds, then runs it. Sidestep and it stands spent for a moment.
            MonsterKind.Bristleboar => new MonsterStats(
                name: "Bristleboar",
                maxHealth: 140f,
                damage: 8f,
                attackInterval: 1.4f,
                attackRange: 0.5f,
                speed: 5f,
                aggroRadius: 7f,
                leashRadius: 18f,
                half: 0.5f,
                chargeDamage: 18f,
                chargeSpeed: 18f,
                chargeDistance: 9f,
                chargeWindUp: 0.7f,
                chargeCooldown: 4f),
            // Pack hunter: weak alone, a little slower than the hero so he can always run.
            _ => new MonsterStats(
                name: "Gloomwolf",
                maxHealth: 50f,
                damage: 6f,
                attackInterval: 1f,
                attackRange: 0.5f,
                speed: 6.2f,
                aggroRadius: 7f,
                leashRadius: 16f,
                half: 0.35f),
        };
    }
}
