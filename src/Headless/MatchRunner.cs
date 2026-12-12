using System.Diagnostics;
using Kardashev.Bots;
using Kardashev.Bots.Skirmish;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Headless;

/// <summary>Per-player milestones of one match, in seconds (-1 = never).</summary>
internal sealed class PlayerStats
{
    public string Bot = "";
    /// <summary>Nation of the seat, for the fairness report (SeatReport).</summary>
    public string Nation = "";
    /// <summary>Strategy the bot drew at the start (SkirmishBot only).</summary>
    public string Strategy = "-";
    /// <summary>Its changes of plan and its scouting trips on the Earth, for the match lines.</summary>
    public string StrategyLog = "";
    /// <summary>At each wave's launch: the enemy army population on the Earth the bot believed in, and the real one.</summary>
    public List<(int Believed, int Real)> Estimates = new();
    public int Workers20 = -1, FirstArmy = -1, FirstBuildingHit = -1;
    public int LowCreditsSeconds, Seconds;
    public int PeakArmyPop, PeakWorkers, Attacks;
    /// <summary>Neutral objectives (M18): taken, first taken (second, -1 never), held at the end, and the bot squad's trips out.</summary>
    public int ObjectivesTaken, FirstObjective = -1, ObjectivesHeld, ObjectiveSorties;
    /// <summary>Lots bought and sold at the market (SkirmishBot only).</summary>
    public int MarketBought, MarketSold;
    public int UnitsKilled, UnitsLost;
    public int Gathered;
    /// <summary>Workers and army population at minute 10 (-1 = match over before).</summary>
    public int WorkersAt10 = -1, ArmyPopAt10 = -1;
    /// <summary>Army population at the start of each minute while the player is in the match (index = minute).</summary>
    public List<int> ArmyPopByMinute = new();
    /// <summary>Launch second and population of each attack wave (SkirmishBot only).</summary>
    public List<(int Second, int Pop)> Waves = new();
    /// <summary>Army units trained, and their value (food + materials + credits), by unit key.</summary>
    public Dictionary<string, int> Trained = new(), TrainedValue = new();
    public int Techs, DecreeChanges, Launches;
    /// <summary>Army tiers completed (M8): second and key, in order.</summary>
    public List<(int Second, string Key)> Tiers = new();
    /// <summary>Tourelles completed, and workers or soldiers who went into a shelter (Simulation.Garrison.cs).</summary>
    public int Towers, Sheltered;
    /// <summary>Second each level of the AI programme was reached (Simulation.ArtificialIntelligence.cs), and the AI chosen.</summary>
    public List<int> AiLevels = new();
    public string AiChoice = "-";
    /// <summary>Seconds of the drift warnings and of the drifts of its unbridled AI (Simulation.AiDrift.cs).</summary>
    public List<int> AiDriftWarnings = new(), AiDrifts = new();
    /// <summary>Second the genius arrived and the Planetary project first started (-1 = never).</summary>
    public int GeniusSecond = -1, PlanetarySecond = -1;
    /// <summary>Second the Petal site and a Grand Faisceau site were laid (-1 = never).</summary>
    public int PetalSecond = -1, BeamSecond = -1;
    /// <summary>Second the player first entered each map (index = theatre, -1 = never; a map open from the start counts as 0, the Earth stays -1).</summary>
    public int[] ArrivalSecond = [];
    public int ArrivedOn(int theatre) => theatre < ArrivalSecond.Length ? ArrivalSecond[theatre] : -1;
    /// <summary>Seconds its complete Grand Faisceau waited for the enemies, over the match (lot 0).</summary>
    public int BeamWaitSeconds;
    /// <summary>Times its complete Grand Faisceau was destroyed while it waited for the enemies, and while it counted down.</summary>
    public int BeamsLostWaiting, BeamsLostCounting;
    /// <summary>Times the player's Planetary project was cancelled (spaceport destroyed).</summary>
    public int PlanetaryCancelled;
    /// <summary>Maps held (bit per theatre) at the end, or at the last second before the player was beaten.</summary>
    public int Maps;
    /// <summary>Second, map and direction (lost, or opened/returned to) of every change in the maps held.</summary>
    public List<(int Second, int Theatre, bool Lost)> MapChanges = new();
    /// <summary>Strikes on an enemy Dock (SkirmishBot only).</summary>
    public int OrbitAttacks;
    /// <summary>Strikes on an enemy Forge in the solar system (SkirmishBot only).</summary>
    public int SolarAttacks;
    /// <summary>
    /// The Materials wall: first second (after the opening) that starts a full minute under <see cref="MatchRunner.LowMaterials"/>
    /// Materials (-1 = never), and the seconds spent under it from minute 5.
    /// </summary>
    public int MaterialsWall = -1, LowMaterialsSeconds, SecondsFrom5;
    /// <summary>Food and Credits in stock, summed each second from minute 10, to average what lies unused.</summary>
    public long IdleFoodSum, IdleCreditsSum, IdleFluxSum;
    /// <summary>Resources the gatherers brought to a drop-off on each map (index = theatre), whatever the kind (lot E2).</summary>
    public int[] GatheredOn = [];
    public int SecondsFrom10;
    public int LowMaterialsRun;
    /// <summary>Materials of the nodes around the start (forests and ore of the start kit) at the start, and the second they fall under a tenth (-1 = never).</summary>
    public int KitMaterials = -1, KitEmpty = -1;
    /// <summary>Most Centres de recyclage held at once, and the second the first one was finished (-1 = never).</summary>
    public int PeakRecyclers, FirstRecycler = -1;
    public FixVec2 Start;
    /// <summary>The solar system (matches with three maps only, see SystemObserver).</summary>
    public SystemStats? System;
    /// <summary>The galaxy (matches with four maps only, see GalaxyObserver).</summary>
    public GalaxyStats? Galaxy;
}

internal sealed record MatchResult(ulong Seed, int WinningTeam, int Ticks, ulong Hash, PlayerStats[] Players,
                                   double AvgTickMs, double WorstTickMs, long SlowTicks, int PeakEntities, VictoryKind Victory,
                                   string[] MapNames, List<WonderSite> Wonders, int[] Teams);

/// <summary>Runs one bot match to the end (or the time limit), collecting balance milestones.</summary>
internal static class MatchRunner
{
    /// <summary>Each bot's seat with its level's gathering bonus, as the game menu gives it (Extreme only).</summary>
    public static MatchSetup WithBonuses(MatchSetup setup, IReadOnlyList<string> botSpecs) =>
        setup with { Players = setup.Players.Select((s, p) => p < botSpecs.Count ? s with { GatherBonusPercent = GatherBonus(botSpecs[p]) } : s).ToList() };

    private static int GatherBonus(string spec)
    {
        if (!BotLevels.TryParse(spec.Split('-')[0].Split(':')[0], out var level)) return 0;
        return BotLevels.GatherBonusPercent(level);
    }

    /// <summary>"level" or "level:profile", e.g. "hard" or "normal:virtuous" (basic, veryeasy, easy, normal, hard, extreme or their French names; balanced, virtuous, predator).</summary>
    public static IBot CreateBot(string spec, int player, ulong seed)
    {
        // "normal-housing_raise-mine_tailings": the bot never researches the technologies after the dashes.
        var banned = spec.Split('-');
        spec = banned[0];
        var parts = spec.Split(':');
        if (!BotLevels.TryParse(parts[0], out var level)) throw new ArgumentException($"niveau inconnu : {parts[0]} (veryeasy, easy, normal, hard, extreme, basic)");
        var profile = parts.Length > 1 ? Enum.Parse<BotProfile>(parts[1], ignoreCase: true) : BotProfile.Balanced;
        var bot = BotFactory.CreateBot(level, player, profile, seed);
        // "normal-nomarket": the bot never trades at the market (what the market is worth to it).
        bool noMarket = banned.Contains(NoMarketToken);
        return (banned.Length > 1 || Peaceful) && bot is SkirmishBot sb
            ? new SkirmishBot(player, sb.Profile.Level, seed, profile)
            {
                ForbiddenTechs = banned[1..].Where(t => t != NoMarketToken).ToArray(), Peaceful = Peaceful, NoMarket = noMarket,
            }
            : bot;
    }

    /// <summary>
    /// Nations by seat, repeated past the last one. Nations have different bonuses: use one nation for
    /// all seats to measure the bots alone. Only nations of the content: an unknown key silently
    /// plays without nation bonus nor genius, which skewed the free-for-all measures (seats 2 and 3).
    /// </summary>
    public static string[] Nations = [.. Kardashev.Sim.Content.GameContent.CreateDefault().Nations.All.Select(n => n.Key)];

    /// <summary>"usa,china" from the command line; an unknown nation stops the run instead of playing without bonus nor genius.</summary>
    public static string[] ParseNations(string csv)
    {
        var known = Kardashev.Sim.Content.GameContent.CreateDefault().Nations;
        var keys = csv.Split(',');
        foreach (var k in keys)
            if (!known.Contains(k)) throw new ArgumentException($"--nations : pays inconnu « {k} »");
        return keys;
    }

    public const string NoMarketToken = "nomarket";

    /// <summary>Skirmish bots never attack (--peaceful): long matches that measure an economy once the map runs dry.</summary>
    public static bool Peaceful;

    /// <summary>Starting point of every match (--scenario), see ScenarioCatalog.</summary>
    public static string Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.Default;
    /// <summary>Last age of every match (--max-age), see MatchSetup.MaxAge.</summary>
    public static int MaxAge = MatchSetup.FirstAge;

    /// <summary>
    /// A warning when --max-age goes beyond the last map of the content (age 4 before the galaxy exists, lot 1 of
    /// plan-technique-age4.md): the match is created without the missing maps and plays as the last age that has one.
    /// </summary>
    public static string? MissingMapsWarning(int maxAge)
    {
        int last = GameContent.CreateDefault().Theatres.All.Max(t => t.Age);
        return maxAge <= last ? null
            : $"avertissement : --max-age {maxAge}, mais le contenu n'a aucune carte au-delà de l'âge {last} : la partie se crée sans elles et se joue comme une partie d'âge {last}.";
    }

    /// <summary>"--max-age N": null with the reason when this build cannot play that age.</summary>
    public static int? ParseMaxAge(string value, out string? error)
    {
        error = null;
        if (int.TryParse(value, out int age) && age >= MatchSetup.FirstAge && age <= MatchSetup.MaxSupportedAge) return age;
        error = $"--max-age {value} non pris en charge (âges jouables : {MatchSetup.FirstAge} à {MatchSetup.MaxSupportedAge})";
        return null;
    }

    /// <param name="nationShift">Turns the nations over the seats: seat p plays <see cref="Nations"/>[(p + shift) % count].</param>
    public static MatchResult Run(ulong seed, int minutes, int size, string[] botSpecs, Action<Simulation, IBot[]>? perMinute = null, int nationShift = 0)
    {
        var players = new List<PlayerSetup>();
        var nations = Nations;
        for (int p = 0; p < botSpecs.Length; p++) players.Add(new PlayerSetup(nations[(p + nationShift) % nations.Length], p));
        return Run(new MatchSetup { Seed = seed, MapSize = size, Players = players, Scenario = Scenario, MaxAge = MaxAge }, minutes, botSpecs, perMinute);
    }

    /// <summary>Any setup (teams, map type): one bot per player, in player order.</summary>
    public static MatchResult Run(MatchSetup setup, int minutes, string[] botSpecs, Action<Simulation, IBot[]>? perMinute = null)
    {
        setup = WithBonuses(setup, botSpecs);
        ulong seed = setup.Seed;
        var sim = Simulation.Create(setup);
        var bots = new IBot[botSpecs.Length];
        var stats = new PlayerStats[botSpecs.Length];
        for (int p = 0; p < bots.Length; p++) { bots[p] = CreateBot(botSpecs[p], p, seed); stats[p] = new PlayerStats { Bot = botSpecs[p], Nation = setup.Players[p].Nation, GatheredOn = new int[sim.Theatres.Count], ArrivalSecond = Enumerable.Repeat(-1, sim.Theatres.Count).ToArray() }; }

        var commands = new List<Command>();
        int maxTicks = minutes * 60 * Simulation.TicksPerSecond;
        var sw = new Stopwatch();
        long worst = 0, total = 0, slow = 0;
        long slowThreshold = Stopwatch.Frequency * 5 / 1000;
        int peakEntities = 0;
        var wonders = new List<WonderSite>();
        var carried = new Dictionary<int, int>();
        while (!sim.IsOver && sim.Tick < maxTicks)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            ForcedResearch.AddOrders(sim, commands);
            var waiting = RaceReport.BeamsWaiting(sim);
            sw.Restart();
            sim.Step(commands);
            long el = sw.ElapsedTicks;
            total += el;
            worst = Math.Max(worst, el);
            if (el > slowThreshold) slow++;
            peakEntities = Math.Max(peakEntities, sim.Entities.Count);
            Observe(sim, stats);
            ObserveEstimates(sim, bots, stats);
            RaceReport.CountBeamLosses(sim, waiting, stats);
            if (sim.Theatres.Count > 1) ObserveGathering(sim, stats, carried);
            foreach (var ev in sim.Events)
                if (ev.Type == SimEventType.ObjectiveCaptured && ev.B >= 0 && ev.B < stats.Length)
                {
                    stats[ev.B].ObjectivesTaken++;
                    if (stats[ev.B].FirstObjective < 0) stats[ev.B].FirstObjective = sim.Tick / Simulation.TicksPerSecond;
                }
            foreach (var ev in sim.Events)
                if (ev.Type == SimEventType.GreatBeamStarted && ev.B >= 0 && ev.B < stats.Length)
                    wonders.Add(new WonderSite(sim.Tick / Simulation.TicksPerSecond, ev.B, WonderReport.Snapshot(sim, stats)));
            if (perMinute != null && sim.Tick % (60 * Simulation.TicksPerSecond) == 0) perMinute(sim, bots);
        }
        for (int p = 0; p < bots.Length; p++)
        {
            var ps = sim.Players[p];
            stats[p].UnitsKilled = ps.UnitsKilled;
            stats[p].UnitsLost = ps.UnitsLost;
            stats[p].Gathered = ps.TotalGathered.ToIntFloor();
            stats[p].BeamWaitSeconds = ps.GreatBeamWaitTicks / Simulation.TicksPerSecond;
            if (bots[p] is SkirmishBot sb) { stats[p].Attacks = sb.Attacks; stats[p].Waves = sb.Waves.ToList(); stats[p].Strategy = sb.StrategyName;
                stats[p].StrategyLog = $"{sb.ScoutTrips} sorties d'éclaireur" + string.Concat(sb.StrategyChanges.Select(ch => $" ; {Clock(ch.Second).Trim()} {ch.What}")); stats[p].OrbitAttacks = sb.OrbitAttacks; stats[p].SolarAttacks = sb.SolarAttacks;
                (stats[p].MarketBought, stats[p].MarketSold) = sb.MarketLots; stats[p].ObjectiveSorties = sb.ObjectiveTrips.Sorties; }
            stats[p].ObjectivesHeld = sim.Objectives.Count(o => o.Holder == p && !o.Emptied);
            if (!ps.Defeated) stats[p].Maps = ps.EnteredTheatres;
        }
        double toMs = 1000.0 / Stopwatch.Frequency;
        return new MatchResult(seed, sim.WinningTeam, sim.Tick, sim.ComputeHash(), stats,
            total * toMs / Math.Max(1, sim.Tick), worst * toMs, slow, peakEntities, sim.Victory,
            sim.Theatres.Select(t => t.Def.Name).ToArray(), wonders, sim.Players.Select(p => p.Team).ToArray());
    }

    /// <summary>
    /// A wave left during this tick: what its bot believed the enemy army was (it sees through the fog only what its units
    /// saw) next to the real army of every enemy on the Earth, read here by the runner, never by the bot.
    /// </summary>
    private static void ObserveEstimates(Simulation sim, IBot[] bots, PlayerStats[] stats)
    {
        for (int p = 0; p < bots.Length; p++)
        {
            if (bots[p] is not SkirmishBot sb || sb.EstimatedAtLaunch.Count <= stats[p].Estimates.Count) continue;
            int real = 0;
            foreach (var e in sim.Entities)
                if (e.Alive && e.Kind == EntityKind.Unit && e.Theatre == Simulation.Ground && e.Owner >= 0 && sim.AreEnemies(p, e.Owner) && !sim.UnitDef(e).CanGather)
                    real += sim.UnitDef(e).Pop;
            while (stats[p].Estimates.Count < sb.EstimatedAtLaunch.Count) stats[p].Estimates.Add((sb.EstimatedAtLaunch[stats[p].Estimates.Count], real));
        }
    }

    private static void Observe(Simulation sim, PlayerStats[] stats)
    {
        int second = sim.Tick / Simulation.TicksPerSecond;
        foreach (var ev in sim.Events)
        {
            ObserveSystems(sim, stats, ev, second);
            if (ev.Type is SimEventType.TheatreLost or SimEventType.TheatreOpened && ev.B >= 0 && ev.B < stats.Length)
                stats[ev.B].MapChanges.Add((second, ev.C, ev.Type == SimEventType.TheatreLost));
            if (ev.Type != SimEventType.Attack) continue;
            var attacker = sim.Get(ev.A);
            var target = sim.Get(ev.B);
            if (attacker == null || target == null || attacker.Owner < 0 || attacker.Kind != EntityKind.Unit || target.Kind != EntityKind.Building) continue;
            var s = stats[attacker.Owner];
            if (s.FirstBuildingHit < 0) s.FirstBuildingHit = second;
        }
        if (sim.Tick % Simulation.TicksPerSecond != 0) return;
        if (second % 10 == 1) ObserveStartKits(sim, stats);
        var workers = new int[stats.Length];
        var armyPop = new int[stats.Length];
        var recyclers = new int[stats.Length];
        foreach (var e in sim.Entities)
        {
            if (e.Alive && e.Kind == EntityKind.Building && e.IsComplete && e.Owner >= 0 && sim.BuildingDef(e).Key == GameContent.RecyclingKey) recyclers[e.Owner]++;
            if (!e.Alive || e.Kind != EntityKind.Unit || e.Owner < 0) continue;
            var def = sim.UnitDef(e);
            if (def.CanGather) workers[e.Owner]++; else armyPop[e.Owner] += def.Pop;
        }
        for (int p = 0; p < stats.Length; p++)
        {
            var s = stats[p];
            if (sim.Players[p].Defeated) continue;
            s.Seconds = second;
            s.Maps = sim.Players[p].EnteredTheatres;
            if (s.Workers20 < 0 && workers[p] >= 20) s.Workers20 = second;
            if (s.FirstArmy < 0 && armyPop[p] >= 10) s.FirstArmy = second;
            if (second == 600) { s.WorkersAt10 = workers[p]; s.ArmyPopAt10 = armyPop[p]; }
            if (second % 60 == 0)
                while (s.ArmyPopByMinute.Count <= second / 60) s.ArmyPopByMinute.Add(armyPop[p]);
            if (sim.Players[p].Credits.ToIntFloor() < 30) s.LowCreditsSeconds++;
            ObserveStocks(sim.Players[p], s, second);
            s.PeakRecyclers = Math.Max(s.PeakRecyclers, recyclers[p]);
            if (s.FirstRecycler < 0 && recyclers[p] > 0) s.FirstRecycler = second;
            s.PeakArmyPop = Math.Max(s.PeakArmyPop, armyPop[p]);
            s.PeakWorkers = Math.Max(s.PeakWorkers, workers[p]);
        }
        if (sim.TheatreIndex(GameContent.SolarTheatre) >= 0) SystemObserver.Observe(sim, stats, second);
        GalaxyObserver.Observe(sim, stats, second);
    }

    /// <summary>Under this many Materials the bot can raise nothing but a farm: it is stuck.</summary>
    public const int LowMaterials = 80;

    private const int KitRadius = 26;

    private static void ObserveStartKits(Simulation sim, PlayerStats[] stats)
    {
        for (int p = 0; p < stats.Length; p++)
        {
            var s = stats[p];
            if (s.KitMaterials < 0)
            {
                var hq = sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == p && e.Kind == EntityKind.Building && sim.BuildingDef(e).IsHeadquarters);
                if (hq == null) continue;
                s.Start = hq.Position;
            }
            int left = 0;
            foreach (var n in sim.Entities)
                if (n.Alive && n.Kind == EntityKind.ResourceNode && n.Theatre == Simulation.Ground && FixVec2.Distance(n.Position, s.Start) < Fix.FromInt(KitRadius)) left += n.Amount;
            if (s.KitMaterials < 0) s.KitMaterials = left;
            else if (s.KitEmpty < 0 && left * 10 < s.KitMaterials) s.KitEmpty = sim.Tick / Simulation.TicksPerSecond;
        }
    }

    private static void ObserveStocks(PlayerState p, PlayerStats s, int second)
    {
        bool low = p.Materials.ToIntFloor() < LowMaterials;
        s.LowMaterialsRun = low ? s.LowMaterialsRun + 1 : 0;
        if (s.MaterialsWall < 0 && s.LowMaterialsRun >= 60 && second - 60 >= 180) s.MaterialsWall = second - 60;
        if (second >= 300) { s.SecondsFrom5++; if (low) s.LowMaterialsSeconds++; }
        if (second < 600) return;
        s.SecondsFrom10++;
        s.IdleFoodSum += p.Food.ToIntFloor();
        s.IdleCreditsSum += p.Credits.ToIntFloor();
        s.IdleFluxSum += p.Flux.ToIntFloor();
    }

    /// <summary>
    /// What each gatherer beyond the Earth carried, tick by tick: a load that drops to nothing while the gatherer lives
    /// was delivered (Simulation.UpdateReturnCargo empties it at the drop-off). Read only, like every observer.
    /// </summary>
    private static void ObserveGathering(Simulation sim, PlayerStats[] stats, Dictionary<int, int> carried)
    {
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Unit || e.Theatre == Simulation.Ground || e.Owner < 0 || e.Owner >= stats.Length) continue;
            if (!sim.UnitDef(e).CanGather) continue;
            int now = e.CarryAmount.ToIntFloor();
            if (carried.TryGetValue(e.Id, out int before) && now == 0 && before > 0 && e.Theatre < stats[e.Owner].GatheredOn.Length)
                stats[e.Owner].GatheredOn[e.Theatre] += before;
            carried[e.Id] = now;
        }
    }

    private static void ObserveSystems(Simulation sim, PlayerStats[] stats, SimEvent ev, int second)
    {
        if (ev.Type == SimEventType.UnitTrained)
        {
            if (sim.Get(ev.A) is not { } unit || unit.Owner < 0 || unit.Owner >= stats.Length) return;
            var def = sim.UnitDef(unit);
            if (def.CanGather) return;
            var s = stats[unit.Owner];
            // A nation's version counts in its family (the Marine in "fantassins").
            string family = def.BaseUnit ?? def.Key;
            s.Trained[family] = s.Trained.GetValueOrDefault(family) + 1;
            s.TrainedValue[family] = s.TrainedValue.GetValueOrDefault(family) + def.Cost.Food + def.Cost.Materials + def.Cost.Credits;
            return;
        }
        if (ev.Type == SimEventType.BuildingCompleted && sim.Get(ev.A) is { Owner: >= 0 } built && built.Owner < stats.Length
            && sim.BuildingDef(built).Key == GameContent.TowerKey) { stats[built.Owner].Towers++; return; }
        if (ev.Type == SimEventType.Sheltered && sim.Get(ev.B) is { Owner: >= 0 } shelter && shelter.Owner < stats.Length) { stats[shelter.Owner].Sheltered++; return; }
        if (ev.B < 0 || ev.B >= stats.Length) return;
        var p = stats[ev.B];
        switch (ev.Type)
        {
            case SimEventType.ResearchCompleted:
                p.Techs++;
                if (ev.C >= 0 && ev.C < sim.Content.Techs.Count && sim.Content.Techs[ev.C].Tier > 0) p.Tiers.Add((second, sim.Content.Techs[ev.C].Key));
                if (ev.C >= 0 && ev.C < sim.Content.Techs.Count && sim.Content.Techs[ev.C].RequiresAiLevel > 0) p.AiChoice = sim.Content.Techs[ev.C].Name;
                break;
            case SimEventType.DecreeChanged: p.DecreeChanges++; break;
            case SimEventType.AiLevelReached: p.AiLevels.Add(second); break;
            case SimEventType.AiDriftWarning: p.AiDriftWarnings.Add(second); break;
            case SimEventType.AiDrifted: p.AiDrifts.Add(second); break;
            case SimEventType.SatelliteLaunched: p.Launches++; break;
            case SimEventType.GeniusArrived: p.GeniusSecond = second; break;
            case SimEventType.PlanetaryProjectStarted: if (p.PlanetarySecond < 0) p.PlanetarySecond = second; break;
            case SimEventType.PlanetaryProjectCancelled: p.PlanetaryCancelled++; break;
            case SimEventType.PetalStarted: if (p.PetalSecond < 0) p.PetalSecond = second; break;
            case SimEventType.GreatBeamStarted: if (p.BeamSecond < 0) p.BeamSecond = second; break;
            case SimEventType.TheatreOpened when ev.C != Simulation.Ground && ev.C < p.ArrivalSecond.Length: if (p.ArrivalSecond[ev.C] < 0) p.ArrivalSecond[ev.C] = second; break;
        }
    }

    public static void PrintStatus(Simulation sim, IBot[] bots)
    {
        Console.WriteLine($"-- t={sim.Tick / Simulation.TicksPerSecond / 60}m climate=+{sim.ClimateDeg}°C");
        foreach (var p in sim.Players)
        {
            int workers = 0, army = 0, blds = 0;
            foreach (var e in sim.Entities)
            {
                if (!e.Alive || e.Owner != p.Index) continue;
                if (e.Kind == EntityKind.Building) blds++;
                else if (e.Kind == EntityKind.Unit) { if (sim.UnitDef(e).CanGather) workers++; else army++; }
            }
            string phase = bots[p.Index] is SkirmishBot sb ? $" {sb.Phase}" : "";
            Console.WriteLine($"   p{p.Index} {p.Nation,-6} F={p.Food.ToIntFloor(),5} M={p.Materials.ToIntFloor(),5} C={p.Credits.ToIntFloor(),5} " +
                              $"pop={p.PopUsed}/{p.PopCap} MW={p.EnergyProduced}/{p.EnergyConsumed} workers={workers} army={army} bld={blds} " +
                              $"kills={p.UnitsKilled} lost={p.UnitsLost}{phase}{(p.Defeated ? " DEFEATED" : "")}");
            if (p.Age >= 2) PrintAge2(sim, p);
            if (sim.TheatreIndex(GameContent.SolarTheatre) >= 0) SystemReport.PrintStatus(sim, p);
            if (sim.TheatreIndex(GameContent.GalaxyTheatre) >= 0) GalaxyReport.PrintStatus(sim, p);
            if (p.PlanetaryDone)
            {
                var petal = sim.FindPetal(p.Index);
                string status = p.PetalDone ? "achevé, système ouvert" : p.PetalActive ? $"décompte {Clock(sim.PetalTicksRemaining(p.Index) / Simulation.TicksPerSecond)}"
                    : petal != null ? $"chantier {petal.BuildProgress.ToIntFloor() * 100 / sim.BuildingDef(petal).BuildTicks}%" : sim.PetalBlocker(p.Index) ?? "prêt";
                Console.WriteLine($"      pétale {status}");
            }
            if (bots[p.Index] is not SkirmishBot bot) continue;
            string decrees = string.Join(",", sim.Content.Decrees.All.Select(d => p.DecreeOption(d.Index)));
            string techs = string.Join(",", sim.Content.Techs.All.Where(t => p.HasTech(t.Index)).Select(t => t.Key));
            Console.WriteLine($"      cohésion {p.Cohesion.ToIntFloor()}/{p.CohesionTarget.ToIntFloor()} décrets {decrees} génie {p.GeniusGauge.ToIntFloor()}{(p.GeniusHosted ? "+" : "")} " +
                              $"lancements {p.Launches} projet {(p.PlanetaryActive ? sim.PlanetaryProgressPercent(p.Index) + "%" : sim.PlanetaryBlocker(p.Index) ?? "prêt")} " +
                              $"plan {bot.PlanetaryStatus} technos {techs}");
        }
    }

    /// <summary>The age 2 stocks and what turns them: converters on the Earth, Cargos, ships and Docks in orbit.</summary>
    private static void PrintAge2(Simulation sim, PlayerState p)
    {
        var counts = new SortedDictionary<string, int>();
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Owner != p.Index || e.Kind == EntityKind.ResourceNode) continue;
            string key = e.Kind == EntityKind.Building ? sim.BuildingDef(e).Key : sim.UnitDef(e).Key;
            bool age2 = sim.TheatreOf(e).Def.Age > 1 || e.Kind == EntityKind.Building && sim.BuildingDef(e).Age > 1;
            if (age2) counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        Console.WriteLine($"      âge 2 : mat.av {p.AdvancedMaterials.ToIntFloor()} masse {p.OrbitalMass.ToIntFloor()} he3 {p.Helium3.ToIntFloor()} " +
                          $"calcul {p.Compute.ToIntFloor()} | {string.Join(" ", counts.Select(k => $"{k.Key}={k.Value}"))}");
    }

    public static string Clock(int seconds) => seconds < 0 ? "  -  " : $"{seconds / 60,2}m{seconds % 60:00}";
}
