using System;
using System.Collections.Generic;
using System.Linq;
using Champ.Sim;

/// <summary>
/// A bot that plays a whole game in the real sim, start to the Gloam's death, and logs when each
/// thing happened: the lanes in order (wolf den, objective guard, discovery, both lairs razed), a
/// trip home to the throne after each to heal and buy what it can afford, a moonglade and a mire
/// for rare resources, then the Gloam. It walks at the hero's speed (straight lines between a few
/// waypoints round the keep), fights for real -- closing in, swinging, sidestepping boar charges
/// and the Gloam's slams and lunges, heading home when badly hurt -- and the waves run as they
/// would. It plays briskly and never wanders, so a person's first game takes longer.
/// </summary>
sealed class Playthrough
{
    const float Dt = 1f / 60f;
    const float GiveUpAfter = 30f * 60f;
    static readonly Vec2 Still = new(0f, 0f);

    // Below this the bot breaks off a camp fight and goes home to heal.
    const float RetreatHealth = 25f;

    // What it buys, most wanted first, whenever it stands at the throne.
    static readonly UpgradeKind[] Wishlist =
    {
        UpgradeKind.HeroSword, UpgradeKind.HeroArmour, UpgradeKind.Mining, UpgradeKind.WaveSize,
        UpgradeKind.Weapons, UpgradeKind.Armour, UpgradeKind.Lights,
    };

    readonly CastleWorld _w = new();
    readonly List<(float At, string What)> _log = new();
    int _retreats;

    public float Seconds => _w.GameTime;
    public bool Won => _w.Won;
    public IReadOnlyList<(float At, string What)> Log => _log;
    public int Deaths => _w.HeroDeaths;
    public int Retreats => _retreats;
    public CastleWorld World => _w;

    public void Play()
    {
        // The first three lanes, the wilds' rare resources for the top upgrades, the Gold Mine,
        // then the Gloam.
        for (var lane = 0; lane < 3 && !OutOfTime; lane++)
            TakeLane(lane);
        GatherRare();
        TakeLane(3);
        GoHomeAndShop();
        FightGloam();
    }

    static readonly string[] LaneNames = { "Forest", "Quarry", "Iron Mine", "Gold Mine" };

    void TakeLane(int lane)
    {
        var den = _w.HalfwayCamp(lane)!;
        var guard = _w.Camps.Single(c => c.Objective == lane && !c.Halfway);
        Clear(den);
        Clear(guard);
        Travel(_w.Objectives[lane].Center);
        Note(LaneNames[lane] + " discovered");
        Raze(guard);
        Raze(den);
        Note(LaneNames[lane] + " secured");
        GoHomeAndShop();
    }

    void GatherRare()
    {
        foreach (var rare in new[] { ResourceKind.Moonstone, ResourceKind.Ghostcap })
        {
            var need = RareWanted(rare);
            if (need <= 0)
                continue;
            var spot = NearestWild(rare);
            Clear(_w.WildCamp(spot));
            Travel(_w.WildSpots[spot].Center);
            while (_w.Stockpile[rare] < need && !OutOfTime)
            {
                if (_w.HeroDead)
                    WaitForRespawn();
                Step(Still, gather: true);
            }

            Note($"{_w.Stockpile[rare]} {rare} gathered");
        }

        GoHomeAndShop();
    }

    bool OutOfTime => _w.GameTime > GiveUpAfter;

    void Note(string what) => _log.Add((_w.GameTime, what));

    void Step(Vec2 input, bool attack = false, bool gather = false) => _w.Tick(Dt, input, gather, attack);

    void WaitForRespawn()
    {
        if (_w.HeroDead)
            Note($"died near ({_w.Hero.X:0}, {_w.Hero.Y:0})");
        while (_w.HeroDead)
            Step(Still);
    }

    // ---- Getting about ----

    // Walked at the hero's speed along straight legs, the world going on meanwhile; anything met on
    // the way may give chase. Leaves the keep by its south gate and goes round its corners.
    void Travel(Vec2 to)
    {
        foreach (var leg in Route(_w.Hero, to))
        {
            while (!OutOfTime)
            {
                if (_w.HeroDead)
                {
                    WaitForRespawn();
                    Travel(to);
                    return;
                }

                var d = leg - _w.Hero;
                var step = CastleWorld.Speed * Dt;
                if (d.Length <= step)
                {
                    _w.PlaceHero(leg);
                    Step(Still);
                    break;
                }

                _w.PlaceHero(_w.Hero + d * (step / d.Length));
                Step(Still);
            }
        }
    }

    static bool Inside(Vec2 p) => MathF.Abs(p.X) < 17f && MathF.Abs(p.Y) < 11f;

    static IEnumerable<Vec2> Route(Vec2 from, Vec2 to)
    {
        var southGate = new Vec2(0f, -12f);
        if (Inside(from) && !Inside(to))
        {
            yield return new Vec2(0f, -8f);
            yield return southGate;
            from = southGate;
        }

        if (!Inside(from) && Inside(to))
        {
            foreach (var p in AroundKeep(from, southGate))
                yield return p;
            yield return new Vec2(0f, -8f);
            yield return to;
            yield break;
        }

        foreach (var p in AroundKeep(from, to))
            yield return p;
        yield return to;
    }

    // Corners to pass so a leg outside never cuts through the keep: none when the straight line
    // clears it, else the shortest way round by one corner or two.
    static IEnumerable<Vec2> AroundKeep(Vec2 from, Vec2 to)
    {
        if (!CrossesKeep(from, to))
            return Array.Empty<Vec2>();
        var corners = new[] { new Vec2(-20f, -14f), new Vec2(20f, -14f), new Vec2(20f, 14f), new Vec2(-20f, 14f) };
        Vec2[]? best = null;
        var bestLength = float.MaxValue;
        foreach (var a in corners)
        {
            if (!CrossesKeep(from, a) && !CrossesKeep(a, to) && Length(from, a, to) < bestLength)
            {
                best = new[] { a };
                bestLength = Length(from, a, to);
            }

            foreach (var b in corners)
            {
                if (a.X != b.X && a.Y != b.Y)
                    continue; // only along a side
                if (!CrossesKeep(from, a) && !CrossesKeep(a, b) && !CrossesKeep(b, to) && Length(from, a, b, to) < bestLength)
                {
                    best = new[] { a, b };
                    bestLength = Length(from, a, b, to);
                }
            }
        }

        return best ?? Array.Empty<Vec2>();
    }

    static float Length(params Vec2[] points)
    {
        var total = 0f;
        for (var i = 1; i < points.Length; i++)
            total += (points[i] - points[i - 1]).Length;
        return total;
    }

    // Whether the segment passes through the keep's walls (a little padded).
    static bool CrossesKeep(Vec2 a, Vec2 b)
    {
        const float hw = 17f, hh = 11f;
        for (var i = 0; i <= 40; i++)
        {
            var t = i / 40f;
            var p = a + (b - a) * t;
            if (MathF.Abs(p.X) < hw && MathF.Abs(p.Y) < hh)
                return true;
        }

        return false;
    }

    void GoHomeAndShop()
    {
        _w.StartRecall();
        var start = _w.GameTime;
        while (_w.Recall != null && !_w.HeroDead && _w.GameTime - start < CastleWorld.RecallTime + 1f)
            Step(Still);
        if (_w.HeroDead)
            WaitForRespawn();
        if (!Inside(_w.Hero))
            Travel(CastleWorld.Home);
        Travel(new Vec2(0f, 3.2f)); // beside the throne
        Shop();
        while (_w.HeroHealth < Balance.HeroMaxHealth && !OutOfTime)
            Step(Still);
    }

    void Shop()
    {
        var bought = new List<string>();
        for (var again = true; again;)
        {
            again = false;
            foreach (var kind in Wishlist)
            {
                if (_w.Buy(kind))
                {
                    bought.Add(kind + " " + _w.UpgradeLevel(kind));
                    again = true;
                }
            }
        }

        if (bought.Count > 0)
            Note("bought " + string.Join(", ", bought));
    }

    // The rare resource still owed for the top level of the hero's sword or armour, if the bot
    // will be able to pay the rest.
    int RareWanted(ResourceKind rare)
    {
        var need = 0;
        foreach (var kind in new[] { UpgradeKind.HeroSword, UpgradeKind.HeroArmour })
        {
            if (Balance.TopTierRare(kind) != rare || _w.UpgradeLevel(kind) >= Balance.UpgradeMax(kind))
                continue;
            need += Balance.TopTierRareAmount;
        }

        return need;
    }

    int NearestWild(ResourceKind kind)
    {
        var best = -1;
        for (var i = 0; i < _w.WildSpots.Count; i++)
        {
            if (_w.WildSpots[i].Resource == kind &&
                (best < 0 || (_w.WildSpots[i].Center - _w.Hero).Length < (_w.WildSpots[best].Center - _w.Hero).Length))
                best = i;
        }

        return best;
    }

    // ---- Fighting ----

    // Walks up to the camp and fights it to the last, going home to heal (and shop) when hurt.
    void Clear(Camp camp)
    {
        while (!camp.Cleared && !OutOfTime)
        {
            var toCamp = camp.Center - _w.Hero;
            if (toCamp.Length > 8f)
                Travel(camp.Center - toCamp * (6f / toCamp.Length));
            if (!FightCamp(camp))
            {
                _retreats++;
                Note("fell back from " + camp.Name + (_w.HeroDead ? " (died)" : ""));
                GoHomeAndShop();
            }
        }

        Note("beat " + camp.Name);
    }

    public static bool Trace;

    // True once the camp is beaten; false when the bot had to break off.
    bool FightCamp(Camp camp)
    {
        var start = _w.GameTime;
        while (!camp.Cleared && !OutOfTime && _w.GameTime - start < 120f)
        {
            if (_w.HeroDead)
                return false;

            // Hurt, and not about to finish them: back home, as a player would.
            if (_w.HeroHealth < RetreatHealth && SwingsLeft(camp) > 2)
                return false;
            Monster? target = null;
            foreach (var m in camp.Monsters)
            {
                if (m.Alive && (target == null || (m.Position - _w.Hero).Length < (target.Position - _w.Hero).Length))
                    target = m;
            }

            if (target == null)
                break;
            if (Trace && (int)(_w.GameTime * 2f) != (int)((_w.GameTime - Dt) * 2f))
                Console.WriteLine($"{_w.GameTime:0.0} hp {_w.HeroHealth:0} target {target.Kind} " + string.Join("  ",
                    camp.Monsters.Select(m => $"{m.Kind.ToString()[0]} {m.Health:0} {m.State} {m.Charge} d{(m.Position - _w.Hero).Length:0.0}")));
            Step(CampMove(camp, target), attack: true);
        }

        return camp.Cleared;
    }

    // Swings the toughest monster left still needs (one swing hits everything in reach).
    int SwingsLeft(Camp camp)
    {
        var most = 0f;
        foreach (var m in camp.Monsters)
        {
            if (m.Alive)
                most = MathF.Max(most, m.Health);
        }

        return (int)MathF.Ceiling(most / Balance.HeroDamageAt(_w.UpgradeLevel(UpgradeKind.HeroSword)));
    }

    // Out of the path of a boar winding up or running its charge, as a player watching its line
    // would; otherwise straight at the nearest monster not charging, then stand and swing.
    Vec2 CampMove(Camp camp, Monster target)
    {
        foreach (var m in camp.Monsters)
        {
            if (m.Alive && m.Charge is ChargePhase.WindUp or ChargePhase.Dashing && InChargePath(m))
                return Side(m.ChargeDirection, _w.Hero - m.Position);
        }

        Monster? calm = null;
        foreach (var m in camp.Monsters)
        {
            if (m.Alive && m.Charge is not (ChargePhase.WindUp or ChargePhase.Dashing) &&
                (calm == null || (m.Position - _w.Hero).Length < (calm.Position - _w.Hero).Length))
                calm = m;
        }

        target = calm ?? target;
        var to = target.Position - _w.Hero;
        return to.Length > Balance.HeroAttackRadius + target.Stats.Half - 0.3f ? to.Normalized() : Still;
    }

    // Whether the hero stands where m's charge will run.
    bool InChargePath(Monster m)
    {
        var toHero = _w.Hero - m.Position;
        var along = Dot(toHero, m.ChargeDirection);
        if (along < -0.5f || along > m.Stats.ChargeDistance + 1f)
            return false;
        var across = MathF.Abs(toHero.X * m.ChargeDirection.Y - toHero.Y * m.ChargeDirection.X);
        return across < m.Stats.Half + CastleWorld.HeroHalf + 0.5f;
    }

    void Raze(Camp camp)
    {
        var lair = camp.Lair;
        while (!lair.Destroyed && !OutOfTime)
        {
            if (!camp.Cleared)
                Clear(camp);
            var away = (camp.Center - lair.Position).Length > 0.01f ? (camp.Center - lair.Position).Normalized() : new Vec2(1f, 0f);
            var spot = lair.Position + away * (lair.Half + 1f);
            if ((spot - _w.Hero).Length > 0.5f)
                Travel(spot);
            if (_w.HeroDead)
            {
                WaitForRespawn();
                continue;
            }

            Step(Still, attack: true);
        }

        Note("razed " + camp.Name + "'s lair");
    }

    void FightGloam()
    {
        var attempts = 0;
        while (_w.Gloam.Alive && !OutOfTime && attempts < 6)
        {
            attempts++;
            Travel(CastleWorld.ArenaGate);
            Note("Gloam fight " + attempts + " begins");
            while (_w.Gloam.Alive && !_w.HeroDead && !OutOfTime)
                Step(GloamMove(), attack: true);
            if (_w.Gloam.Alive)
            {
                Note("fell to the Gloam");
                WaitForRespawn();
                GoHomeAndShop();
            }
        }

        if (!_w.Gloam.Alive)
            Note("the Gloam is slain");
    }

    Vec2 GloamMove()
    {
        var g = _w.Gloam;
        var toG = g.Position - _w.Hero;
        var dist = toG.Length;
        Vec2 move;
        switch (g.Attack)
        {
            case GloamAttack.Slam when dist < Balance.GloamSlamRadius + 1.5f:
                move = (toG * -1f).Normalized();
                break;
            case GloamAttack.LungeWindUp or GloamAttack.Lunging:
                move = Side(g.LungeDirection, _w.Hero - g.Position);
                break;
            default:
                // Only walks in while the lunge is spent or on cooldown; otherwise keeps to reach.
                move = dist > Balance.HeroAttackRadius + g.Half - 0.3f ? toG.Normalized() : Still;
                break;
        }

        // Stay inside the arena, or it gives up the chase and heals.
        var fromCentre = _w.Hero - CastleWorld.ArenaCenter;
        if (fromCentre.Length > CastleWorld.ArenaRadius - 1.5f)
            move = (move + (fromCentre * -1f).Normalized()).Normalized();
        return move;
    }

    // ---- Geometry ----

    static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;

    // Perpendicular to dir, on the side the hero already stands.
    static Vec2 Side(Vec2 dir, Vec2 fromLineToHero)
    {
        var perp = new Vec2(-dir.Y, dir.X);
        return Dot(perp, fromLineToHero) >= 0f ? perp : perp * -1f;
    }
}
