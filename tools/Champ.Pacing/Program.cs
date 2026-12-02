using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Champ.Sim;

// The pacing report: plays the real sim headless and prints the numbers a balance pass works
// from -- what each lane earns a minute, how stand-up fights with each camp go at each upgrade
// level, how long the whole upgrade tree takes to pay for, and how the Gloam fight runs. Nothing
// here plays like a person: the hero stands and swings, which is the worst a fight can go, and
// the waves are left to themselves. Use the numbers side by side with playtest notes.
//
//   dotnet run -c Release --project tools/Champ.Pacing
static class Program
{
    const float Dt = 1f / 60f;
    static readonly Vec2 Still = new(0f, 0f);
    static readonly string[] LaneNames = { "Forest", "Quarry", "Iron Mine", "Gold Mine" };
    const int Lanes = 4;

    static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "game")
        {
            Playthrough.Trace = args.Length > 1 && args[1] == "trace";
            WholeGame();
            return;
        }

        Console.WriteLine("# Champ pacing report");
        Console.WriteLine();
        WholeGame();
        var secured = LaneIncome();
        HeroGathering();
        Fights();
        Lairs();
        UpgradeBudget(secured);
        Gloam();
    }

    // ---- A whole game ----

    // The bot plays from the start to the Gloam's death; see Playthrough.
    static void WholeGame()
    {
        var bot = new Playthrough();
        bot.Play();
        var w = bot.World;
        Console.WriteLine($"## A whole game: {(bot.Won ? "won" : "NOT won")} in {Clock(bot.Seconds)}");
        Console.WriteLine();
        Console.WriteLine($"A brisk bot that never wanders; a person's first game takes longer. Hero deaths {bot.Deaths}, retreats to heal {bot.Retreats}, waves sent {w.WavesSent}.");
        Console.WriteLine();
        Console.WriteLine("| Time | What |");
        Console.WriteLine("|---|---|");
        foreach (var (at, what) in bot.Log)
            Console.WriteLine($"| {Clock(at)} | {what} |");
        Console.WriteLine();
        var levels = string.Join(", ", Enum.GetValues(typeof(UpgradeKind)).Cast<UpgradeKind>()
            .Select(k => $"{k} {w.UpgradeLevel(k)}/{Balance.UpgradeMax(k)}"));
        Console.WriteLine("Upgrades at the end: " + levels + ".");
        var gathered = string.Join(", ", Enum.GetValues(typeof(ResourceKind)).Cast<ResourceKind>()
            .Select(k => $"{w.Gathered[k]} {k}"));
        Console.WriteLine();
        Console.WriteLine("Gathered in all: " + gathered + ".");
        Console.WriteLine();
    }

    static string Clock(float seconds) => $"{(int)(seconds / 60f)}:{(int)(seconds % 60f):00}";

    // ---- Lanes ----

    // Each lane alone, for six minutes: every camp on it beaten once and left to come back (counted
    // from the moment they fall), then secured, alone and with upgrades (after a two-minute warm-up).
    static float[] LaneIncome()
    {
        Console.WriteLine("## Lane income (resources a minute from that lane's waves alone)");
        Console.WriteLine();
        Console.WriteLine("| Lane | Camps beaten once, lairs standing | Secured | Secured, mining 3 | Secured, every minion upgrade |");
        Console.WriteLine("|---|---|---|---|---|");
        var secured = new float[Lanes];
        for (var lane = 0; lane < Lanes; lane++)
        {
            var guarded = Income(lane, secure: false, level: 0, mining: 0);
            var plain = Income(lane, secure: true, level: 0, mining: 0);
            var mined = Income(lane, secure: true, level: 0, mining: 3);
            var all = Income(lane, secure: true, level: 3, mining: 3);
            secured[lane] = plain.PerMinute;
            Console.WriteLine($"| {LaneNames[lane]} | {guarded} | {plain} | {mined} | {all} |");
        }

        Console.WriteLine();
        Console.WriteLine("Waves lost: those whose every light bearer died, so the rest faded in the dark.");
        Console.WriteLine();
        return secured;
    }

    readonly struct LaneRun
    {
        public readonly float PerMinute;
        public readonly int Waves;
        public readonly int Lost;

        public LaneRun(float perMinute, int waves, int lost)
        {
            PerMinute = perMinute;
            Waves = waves;
            Lost = lost;
        }

        public override string ToString() => $"{PerMinute:0}/min ({Lost} of {Waves} waves lost)";
    }

    static LaneRun Income(int lane, bool secure, int level, int mining)
    {
        var w = NewWorld();
        SetLevel(w, level, UpgradeKind.Weapons, UpgradeKind.Armour, UpgradeKind.Lights, UpgradeKind.WaveSize);
        SetLevel(w, mining, UpgradeKind.Mining);
        Discover(w, lane);
        foreach (var camp in w.Camps.Where(c => c.Objective == lane))
        {
            if (secure)
                Raze(w, camp);
            else
                Kill(w, camp);
        }

        if (secure)
            Run(w, 120f);
        var resource = w.Objectives[lane].Resource;
        var before = w.Gathered[resource];
        var seen = new HashSet<Wave>();
        var lost = new HashSet<Wave>();
        const float Minutes = 6f;
        for (var t = 0f; t < Minutes * 60f; t += Dt)
        {
            w.Tick(Dt, Still);
            foreach (var wave in w.Waves)
            {
                seen.Add(wave);
                if (wave.Lost)
                    lost.Add(wave);
            }
        }

        return new LaneRun((w.Gathered[resource] - before) / Minutes, seen.Count, lost.Count);
    }

    // ---- The hero's own hands ----

    static void HeroGathering()
    {
        Console.WriteLine("## The hero gathering (a minute holding E)");
        Console.WriteLine();
        var w = NewWorld();
        w.Invulnerable = true;
        w.WavesPaused = true; // the hero's hands only, not the waves the discovery sets going
        foreach (var camp in w.Camps.Where(c => c.Objective == 0))
            Raze(w, camp);
        w.PlaceHero(w.Objectives[0].Center);
        var before = w.Gathered[ResourceKind.Wood];
        Run(w, 60f, gather: true);
        Console.WriteLine($"- At an objective: {w.Gathered[ResourceKind.Wood] - before} a minute.");

        for (var i = 0; i < w.WildSpots.Count; i++)
        {
            var spot = w.WildSpots[i];
            if (spot.Resource != ResourceKind.Moonstone)
                continue;
            Raze(w, w.WildCamp(i));
            w.PlaceHero(spot.Center);
            var had = w.Gathered[spot.Resource];
            Run(w, 60f, gather: true);
            Console.WriteLine($"- At a wild spot: {w.Gathered[spot.Resource] - had} a minute.");
            break;
        }

        Console.WriteLine();
    }

    // ---- Fights ----

    // The hero dropped into the middle of each camp, standing and swinging until one side falls:
    // the worst a fight goes. Sword and armour levels move together.
    static void Fights()
    {
        Console.WriteLine("## Standing and swinging in the middle of a camp");
        Console.WriteLine();
        Console.WriteLine("Sword and armour at the same level. Time to clear and the hero's health left, or when he falls and how much of the camp's health is left.");
        Console.WriteLine();
        Console.WriteLine("| Camp | Level 0 | Level 1 | Level 2 | Level 3 |");
        Console.WriteLine("|---|---|---|---|---|");
        var picks = new (string Name, Func<CastleWorld, Camp> Camp)[]
        {
            ("Forest den (3 wolves)", w => w.HalfwayCamp(0)!),
            ("Gold den (5 wolves)", w => w.HalfwayCamp(3)!),
            ("Forest guard (2 boars)", w => Guard(w, 0)),
            ("Iron guard (3 boars)", w => Guard(w, 2)),
            ("Gold guard (3 boars, 2 wolves)", w => Guard(w, 3)),
            ("Moonglade (2 trolls)", w => Wild(w, ResourceKind.Moonstone)),
            ("Mire (troll, 2 wolves)", w => Wild(w, ResourceKind.Ghostcap)),
        };

        foreach (var (name, pick) in picks)
        {
            var cells = new List<string>();
            for (var level = 0; level <= 3; level++)
            {
                var w = NewWorld();
                SetLevel(w, level, UpgradeKind.HeroSword, UpgradeKind.HeroArmour);
                var camp = pick(w);
                var full = camp.Monsters.Sum(m => m.Health);
                w.PlaceHero(camp.Center);
                var t = 0f;
                for (; t < 90f && !camp.Cleared && !w.HeroDead; t += Dt)
                    w.Tick(Dt, Still, attack: true);
                cells.Add(w.HeroDead
                    ? $"**falls** at {t:0}s, camp at {camp.Monsters.Sum(m => MathF.Max(0f, m.Health)) / full:P0}"
                    : camp.Cleared ? $"{t:0}s, {w.HeroHealth:0} hp left" : "stalemate");
            }

            Console.WriteLine($"| {name} | {string.Join(" | ", cells)} |");
        }

        Console.WriteLine();
    }

    static void Lairs()
    {
        Console.WriteLine("## Razing a lair (seconds of swinging)");
        Console.WriteLine();
        Console.WriteLine("| Lair | Health | Sword 0 | Sword 1 | Sword 2 | Sword 3 |");
        Console.WriteLine("|---|---|---|---|---|---|");
        foreach (var (name, health) in new[]
                 {
                     ("Den", Balance.HalfwayLairHealth), ("Guard", Balance.GuardLairHealth), ("Wild", Balance.WildLairHealth),
                 })
        {
            var cells = Enumerable.Range(0, 4).Select(l =>
                $"{MathF.Ceiling(health / Balance.HeroDamageAt(l)) * Balance.HeroAttackCooldown:0}");
            Console.WriteLine($"| {name} | {health:0} | {string.Join(" | ", cells)} |");
        }

        Console.WriteLine();
    }

    // ---- The upgrade tree ----

    static void UpgradeBudget(float[] secured)
    {
        Console.WriteLine("## Paying for everything");
        Console.WriteLine();
        var total = new Dictionary<ResourceKind, int>();
        foreach (UpgradeKind kind in Enum.GetValues(typeof(UpgradeKind)))
        {
            for (var level = 1; level <= Balance.UpgradeMax(kind); level++)
            {
                foreach (var c in Balance.UpgradeCost(kind, level))
                    total[c.Kind] = total.GetValueOrDefault(c.Kind) + c.Amount;
            }
        }

        foreach (var f in new[] { Formation.Wedge, Formation.Ring })
        {
            foreach (var c in Balance.FormationCost(f))
                total[c.Kind] = total.GetValueOrDefault(c.Kind) + c.Amount;
        }

        Console.WriteLine("| Resource | Every upgrade and formation | Minutes of its secured lane (mining 0) |");
        Console.WriteLine("|---|---|---|");
        foreach (ResourceKind kind in Enum.GetValues(typeof(ResourceKind)))
        {
            var amount = total.GetValueOrDefault(kind);
            var minutes = (int)kind < Lanes && secured[(int)kind] > 0f ? $"{amount / secured[(int)kind]:0.0}" : "hero only";
            Console.WriteLine($"| {kind} | {amount} | {minutes} |");
        }

        var rare = total.GetValueOrDefault(ResourceKind.Moonstone) + total.GetValueOrDefault(ResourceKind.Ghostcap);
        Console.WriteLine();
        Console.WriteLine($"Rare resources come only from the hero: {rare} in all is {rare * Balance.WildGatherTime / 60f:0.0} minutes holding E in the wilds.");
        Console.WriteLine();
    }

    // ---- The Gloam ----

    static void Gloam()
    {
        Console.WriteLine("## The Gloam");
        Console.WriteLine();
        Console.WriteLine("The hero stands just inside the arena and is kept alive; the damage he takes is counted. Rally: every lane discovered and secured, waves out for two minutes first.");
        Console.WriteLine();
        Console.WriteLine("| Upgrades | Who fights | Gloam slain after | Damage the hero takes a second | His 100 hp lasts |");
        Console.WriteLine("|---|---|---|---|---|");
        foreach (var level in new[] { 0, 2, 3 })
        {
            foreach (var (who, swing, rally) in new[] { ("Hero alone", true, false), ("Rally alone", false, true), ("Hero and rally", true, true) })
            {
                var w = NewWorld();
                foreach (UpgradeKind kind in Enum.GetValues(typeof(UpgradeKind)))
                    SetLevel(w, level, kind);
                if (rally)
                {
                    for (var lane = 0; lane < Lanes; lane++)
                    {
                        Discover(w, lane);
                        foreach (var camp in w.Camps.Where(c => c.Objective == lane))
                            Raze(w, camp);
                    }

                    w.Invulnerable = false;
                    Run(w, 120f);
                }
                else
                {
                    w.WavesPaused = true;
                }

                w.Invulnerable = false;
                w.PlaceHero(CastleWorld.ArenaCenter + new Vec2(-1f, -1f).Normalized() * (CastleWorld.ArenaRadius - 2f));
                var taken = 0f;
                var t = 0f;
                const float Limit = 300f;
                for (; t < Limit && w.Gloam.Alive; t += Dt)
                {
                    w.Tick(Dt, Still, attack: swing);
                    foreach (var hit in w.Hits)
                    {
                        if (hit.OnHero)
                            taken += hit.Amount;
                    }

                    if (w.HeroHealth < Balance.HeroMaxHealth)
                        SetHeroHealth(w, Balance.HeroMaxHealth);
                }

                var slain = w.Gloam.Alive ? $"not in {Limit:0}s ({w.Gloam.Health / w.Gloam.MaxHealth:P0} left)" : $"{t:0}s";
                var rate = taken / t;
                var lasts = rate > 0f ? $"{Balance.HeroMaxHealth / rate:0}s" : "-";
                Console.WriteLine($"| {level} | {who} | {slain} | {rate:0.0} | {lasts} |");
            }
        }

        Console.WriteLine();
        Console.WriteLine("Standing still is the worst case: every slam lands. A player stepping out of the telegraphed rings takes far less.");
    }

    // ---- Setting up ----

    static CastleWorld NewWorld()
    {
        var w = new CastleWorld();
        var open = (bool[])Field(w, "_lanesOpen");
        for (var i = 0; i < open.Length; i++)
            open[i] = true; // no warded monsters: every lane fought on its own terms
        return w;
    }

    static void SetLevel(CastleWorld w, int level, params UpgradeKind[] kinds)
    {
        var levels = (int[])Field(w, "_upgrades");
        foreach (var kind in kinds)
            levels[(int)kind] = Math.Min(level, Balance.UpgradeMax(kind));
    }

    // The den beaten once, then the hero walks into the objective and goes home.
    static void Discover(CastleWorld w, int lane)
    {
        Kill(w, w.HalfwayCamp(lane)!);
        w.Invulnerable = true;
        w.PlaceHero(w.Objectives[lane].Center);
        w.Tick(Dt, Still);
        w.PlaceHero(CastleWorld.Home);
        if (!w.Discovered(lane))
            throw new InvalidOperationException(LaneNames[lane] + " was not discovered");
    }

    static void Kill(CastleWorld w, Camp camp)
    {
        foreach (var m in camp.Monsters)
            m.Health = 0f;
        w.Tick(Dt, Still);
    }

    static void Raze(CastleWorld w, Camp camp)
    {
        foreach (var m in camp.Monsters)
            m.Health = 0f;
        camp.Lair.Health = 0f;
        w.Tick(Dt, Still);
    }

    static Camp Guard(CastleWorld w, int lane) => w.Camps.Single(c => c.Objective == lane && !c.Halfway);

    static Camp Wild(CastleWorld w, ResourceKind kind)
    {
        for (var i = 0; i < w.WildSpots.Count; i++)
        {
            if (w.WildSpots[i].Resource == kind)
                return w.WildCamp(i);
        }

        throw new InvalidOperationException("no wild spot of " + kind);
    }

    static void Run(CastleWorld w, float seconds, bool gather = false)
    {
        for (var t = 0f; t < seconds; t += Dt)
            w.Tick(Dt, Still, gather: gather);
    }

    static object Field(object o, string name) =>
        o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    static void SetHeroHealth(CastleWorld w, float health) =>
        typeof(CastleWorld).GetProperty(nameof(CastleWorld.HeroHealth))!.SetValue(w, health);
}
