using Kardashev.Sim;

namespace Kardashev.Headless;

/// <summary>--series: every pairing of difficulty levels over many seeds, in parallel (one simulation per thread).</summary>
internal static class SeriesMode
{
    public static List<MatchResult> RunMany(List<(ulong Seed, string[] Bots, int NationShift)> matches, int minutes, int size)
    {
        var results = new MatchResult[matches.Count];
        Parallel.For(0, matches.Count, i => results[i] = MatchRunner.Run(matches[i].Seed, minutes, size, matches[i].Bots, nationShift: matches[i].NationShift));
        return results.ToList();
    }

    public static void Run(string[] levels, ulong seed, int games, int minutes, int size)
    {
        var pairings = new List<(string A, string B)>();
        for (int i = 0; i < levels.Length; i++)
            for (int j = i; j < levels.Length; j++) pairings.Add((levels[i], levels[j]));

        // Sides alternate with the seed so that neither level always gets the same seat, and the nations turn over the
        // seats every other game: with the nations fixed by seat, the first seat's wins were the first nation's
        // (rapport-biais-siege.md). Over 2 x (number of nations) games, each level plays each nation from each seat.
        var matches = new List<(ulong, string[], int)>();
        foreach (var (a, b) in pairings)
            for (int g = 0; g < games; g++)
                matches.Add((seed + (ulong)g, g % 2 == 0 ? [a, b] : [b, a], g / 2));
        var results = RunMany(matches, minutes, size);

        Console.WriteLine($"== Séries : {games} graines par affrontement, {minutes} min max, carte {size}");
        Console.WriteLine("affrontement         victoires A / B / nuls   durée moy. (min)  [min, max]   victoires côté p0");
        int k = 0;
        foreach (var (a, b) in pairings)
        {
            int winA = 0, winB = 0, draws = 0, p0Wins = 0;
            var durations = new List<double>();
            for (int g = 0; g < games; g++, k++)
            {
                var r = results[k];
                bool aIsP0 = g % 2 == 0;
                if (r.WinningTeam < 0) { draws++; continue; }
                durations.Add(r.Ticks / (double)Simulation.TicksPerSecond / 60);
                if (r.WinningTeam == 0) p0Wins++;
                if ((r.WinningTeam == 0) == aIsP0) winA++; else winB++;
            }
            string dur = durations.Count == 0 ? "   -" : $"{durations.Average(),5:0.0}  [{durations.Min():0.0}, {durations.Max():0.0}]";
            Console.WriteLine($"{a,-7} vs {b,-7}     {winA,3} / {winB,3} / {draws,3}          {dur}      {p0Wins}/{games - draws}");
        }

        Console.WriteLine();
        SeatReport.PrintHeader();
        k = 0;
        foreach (var (a, b) in pairings) { SeatReport.Print($"{a} vs {b}", results.Skip(k).Take(games).ToList()); k += games; }
        // Only the mirrors add up: a lopsided pairing is always won by the stronger level, 50/50 by construction, and would hide a bias.
        var mirrors = pairings.SelectMany((pair, i) => pair.A == pair.B ? results.Skip(i * games).Take(games) : []).ToList();
        if (mirrors.Count > 0) SeatReport.Print("miroirs", mirrors);

        Console.WriteLine();
        Console.WriteLine("== Jalons moyens par niveau (secondes de jeu ; - = jamais atteint)");
        Console.WriteLine("niveau   20 ouvriers  armée (10 pop)  1er coup sur bâtiment  crédits < 30 (% du temps)  attaques  pic armée  pic ouvriers");
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            string Avg(Func<PlayerStats, int> f)
            {
                var v = ps.Select(f).Where(x => x >= 0).ToList();
                return v.Count == 0 ? "  -  " : MatchRunner.Clock((int)v.Average()) + $" ({v.Count}/{ps.Count})";
            }
            double lowCredits = ps.Sum(p => p.LowCreditsSeconds) * 100.0 / Math.Max(1, ps.Sum(p => p.Seconds));
            Console.WriteLine($"{level,-8} {Avg(p => p.Workers20),-12} {Avg(p => p.FirstArmy),-15} {Avg(p => p.FirstBuildingHit),-22} {lowCredits,6:0}%" +
                              $"                   {ps.Average(p => p.Attacks),5:0.0}    {ps.Average(p => p.PeakArmyPop),5:0}     {ps.Average(p => p.PeakWorkers),5:0}");
        }

        Console.WriteLine();
        Console.WriteLine("== Objectifs neutres de la Terre (M18 ; moyennes par joueur et par partie)");
        Console.WriteLine("niveau   sorties  prises  1re prise          tenus à la fin");
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            var first = ps.Where(p => p.FirstObjective >= 0).Select(p => p.FirstObjective).ToList();
            string firstText = first.Count == 0 ? "  -  " : MatchRunner.Clock((int)first.Average()) + $" ({first.Count}/{ps.Count})";
            Console.WriteLine($"{level,-8} {ps.Average(p => p.ObjectiveSorties),6:0.0}  {ps.Average(p => p.ObjectivesTaken),6:0.0}  {firstText,-18} {ps.Average(p => p.ObjectivesHeld),5:0.0}");
        }

        Console.WriteLine();
        Console.WriteLine("== Pression ressentie par un adversaire (moyennes par niveau, toutes parties confondues)");
        Console.WriteLine("niveau   1re vague (moy. / plus tôt)  pop par vague  écart entre vagues  vagues avant 15 min  ouvriers à 10 min  armée à 10 min");
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            var first = ps.Where(p => p.Waves.Count > 0).Select(p => p.Waves[0].Second).ToList();
            var pops = ps.SelectMany(p => p.Waves).Select(w => w.Pop).ToList();
            var gaps = ps.SelectMany(p => p.Waves.Zip(p.Waves.Skip(1), (a, b) => b.Second - a.Second)).ToList();
            var at10 = ps.Where(p => p.WorkersAt10 >= 0).ToList();
            string firstText = first.Count == 0 ? "-" : $"{MatchRunner.Clock((int)first.Average())} / {MatchRunner.Clock(first.Min())}";
            Console.WriteLine($"{level,-8} {firstText,-28} {(pops.Count == 0 ? 0 : pops.Average()),8:0}      {(gaps.Count == 0 ? "-" : MatchRunner.Clock((int)gaps.Average())),10}" +
                              $"          {ps.Average(p => p.Waves.Count(w => w.Second < 900)),8:0.0}          {(at10.Count == 0 ? 0 : at10.Average(p => p.WorkersAt10)),8:0}        {(at10.Count == 0 ? 0 : at10.Average(p => p.ArmyPopAt10)),8:0}");
        }

        Console.WriteLine();
        PrintArmyCurve(levels, results);
        Console.WriteLine();
        PrintFirstAttacks(levels, results);
        Console.WriteLine();
        PrintSystems(levels, results);
        Console.WriteLine();
        PrintArmies(levels, results);
        Console.WriteLine();
        PrintMaterials(levels, results);

        if (results.Any(r => r.MapNames.Length > 1))
        {
            Console.WriteLine();
            PrintAges(levels, results);
            Console.WriteLine();
            PrintMaps(pairings, games, results);
            Console.WriteLine();
            RaceReport.Print(results);
        }
        if (SystemReport.HasSystem(results))
        {
            Console.WriteLine();
            SystemReport.PrintLevels(levels, results);
            Console.WriteLine();
            SystemReport.PrintAnchors(pairings, games, results);
            Console.WriteLine();
            WonderReport.Print(results);
            Console.WriteLine();
            SystemReport.PrintCurtain(results);
        }
        if (GalaxyReport.HasGalaxy(results))
        {
            Console.WriteLine();
            GalaxyReport.PrintLevels(levels, results);
            Console.WriteLine();
            GalaxyReport.PrintCap(results, minutes);
        }

        Console.WriteLine();
        Console.WriteLine($"== Perf : {results.Average(r => r.AvgTickMs):0.000} ms/tick en moyenne, pire tick {results.Max(r => r.WorstTickMs):0.00} ms (matchs en parallèle, donc pessimiste)");
        Console.WriteLine();
        Console.WriteLine("== Exemple de partie (première graine de chaque affrontement)");
        k = 0;
        foreach (var _ in pairings) { PrintMatch(results[k]); k += games; }

        // Every final hash, so that a change meant to keep the bots' play identical can be diffed against a previous run.
        Console.WriteLine();
        Console.WriteLine("== Empreintes finales (graine:empreinte, par affrontement)");
        k = 0;
        foreach (var (a, b) in pairings)
        {
            Console.WriteLine($"{a} vs {b}: {string.Join(" ", results.Skip(k).Take(games).Select(r => $"{r.Seed}:{r.Hash:x16}"))}");
            k += games;
        }
    }

    /// <summary>
    /// Matches with several maps (age 2): how each pairing ended, where the beaten player made its last stand,
    /// the maps lost and won back on the way, then one line per match with the maps each player held at the end.
    /// </summary>
    private static void PrintMaps(List<(string A, string B)> pairings, int games, List<MatchResult> results)
    {
        var names = results.First(r => r.MapNames.Length > 1).MapNames;
        bool galaxy = names.Length > 3;
        Console.WriteLine($"== Cartes par affrontement (fins : conquête / planétaire / pétale / Grand Faisceau{(galaxy ? " / type III / transcendance" : "")} / temps écoulé ; dernière carte du vaincu ; pertes et reprises, toutes parties)");
        Console.WriteLine($"affrontement         fins                    dernière carte du vaincu              {string.Join("  ", names.Select(n => $"{n} perdue / reprise"))}   frappes sur Dock{(names.Length > 2 ? " / Forge" : "")}");
        int k = 0;
        foreach (var (a, b) in pairings)
        {
            var batch = results.Skip(k).Take(games).ToList();
            k += games;
            int conquest = batch.Count(r => r.Victory == VictoryKind.Conquest), planetary = batch.Count(r => r.Victory == VictoryKind.Planetary),
                petal = batch.Count(r => r.Victory == VictoryKind.Petal), beam = batch.Count(r => r.Victory == VictoryKind.GreatBeam),
                typeIII = batch.Count(r => r.Victory == VictoryKind.TypeIII), transcendence = batch.Count(r => r.Victory == VictoryKind.Transcendence);
            string galaxyEnds = galaxy ? $" / {typeIII,2} / {transcendence,2}" : "";
            var lastStand = batch.Where(r => r.WinningTeam >= 0).SelectMany(r => r.Players.Where((_, i) => i != r.WinningTeam))
                .GroupBy(p => Maps(p.Maps, names)).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}={g.Count()}");
            var perMap = names.Select((n, t) =>
            {
                var players = batch.SelectMany(r => r.Players).ToList();
                return $"{players.Sum(p => p.MapChanges.Count(c => c.Lost && c.Theatre == t)),8} / {players.Sum(p => Returns(p, t)),-8}";
            });
            int strikes = batch.SelectMany(r => r.Players).Sum(p => p.OrbitAttacks);
            string forge = names.Length > 2 ? $" / {batch.SelectMany(r => r.Players).Sum(p => p.SolarAttacks)}" : "";
            Console.WriteLine($"{a,-7} vs {b,-7}     {conquest,2} / {planetary,2} / {petal,2} / {beam,2}{galaxyEnds} / {games - conquest - planetary - petal - beam - typeIII - transcendence,2}    {string.Join(" ", lastStand),-36}  {string.Join("      ", perMap)}       {strikes}{forge}");
        }
        Console.WriteLine();
        Console.WriteLine("== Cartes tenues à la fin de chaque partie (vaincu : celles qu'il tenait juste avant sa défaite)");
        k = 0;
        foreach (var (a, b) in pairings)
            for (int g = 0; g < games; g++, k++)
            {
                var r = results[k];
                string end = r.WinningTeam >= 0 ? $"p{r.WinningTeam} gagne ({r.Victory})" : "temps écoulé";
                var players = r.Players.Select((p, i) =>
                {
                    string changes = string.Join(" ", Changes(p).Select(c => $"{(c.Lost ? "-" : "+")}{names[c.Theatre]} {MatchRunner.Clock(c.Second).Trim()}"));
                    return $"p{i} {p.Bot} [{Maps(p.Maps, names)}]{(changes.Length > 0 ? " " + changes : "")}";
                });
                Console.WriteLine($"{a} vs {b} graine {r.Seed}: {end} en {MatchRunner.Clock(r.Ticks / Simulation.TicksPerSecond).Trim()} ; {string.Join(" ; ", players)}");
            }
    }

    /// <summary>Map changes during play: an opening at second 0 is the starting point (the orbit start), not news.</summary>
    private static IEnumerable<(int Second, int Theatre, bool Lost)> Changes(PlayerStats p) =>
        p.MapChanges.Where(c => c.Lost || c.Second > 0);

    /// <summary>Times the player came back to a map it had lost (the first opening of the orbit is no return).</summary>
    private static int Returns(PlayerStats p, int theatre)
    {
        int returns = 0;
        bool lost = false;
        foreach (var c in p.MapChanges)
        {
            if (c.Theatre != theatre) continue;
            if (c.Lost) lost = true;
            else if (lost) { returns++; lost = false; }
        }
        return returns;
    }

    private static string Maps(int mask, string[] names)
    {
        var held = names.Where((_, t) => (mask & (1 << t)) != 0).ToList();
        return held.Count == 0 ? "aucune" : string.Join("+", held);
    }

    /// <summary>
    /// When the first attack comes, by level and by the strategy the bot drew (Hugo's 2026-12-11 match: the Normal bot
    /// always came around minute 18): median, earliest and latest minute, and the players that never attacked.
    /// </summary>
    public static void PrintFirstAttacks(IEnumerable<string> levels, List<MatchResult> results)
    {
        Console.WriteLine("== Première attaque par niveau et stratégie (minute : médiane [min, max] ; joueurs qui attaquent / joueurs ; victoires)");
        Console.WriteLine("niveau   stratégie        1re attaque               attaquent   victoires");
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players.Select((p, i) => (r, p, i))).Where(x => x.p.Bot == level).ToList();
            if (ps.Count == 0) continue;
            var groups = new List<(string Name, List<(MatchResult r, PlayerStats p, int i)> Batch)> { ("(toutes)", ps) };
            groups.AddRange(ps.GroupBy(x => x.p.Strategy).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (g.Key, g.ToList())));
            foreach (var (name, batch) in groups)
            {
                var minutes = batch.Where(x => x.p.Waves.Count > 0).Select(x => x.p.Waves[0].Second / 60.0).OrderBy(m => m).ToList();
                int wins = batch.Count(x => x.r.WinningTeam >= 0 && x.r.Teams[x.i] == x.r.WinningTeam);
                string when = minutes.Count == 0 ? "-" : $"{minutes[minutes.Count / 2],4:0.0} [{minutes[0]:0.0}, {minutes[^1]:0.0}]";
                Console.WriteLine($"{level,-8} {name,-16} {when,-25} {minutes.Count,3}/{batch.Count,-3}     {wins,3}/{batch.Count}");
            }
        }
        Console.WriteLine();
        Console.WriteLine("== Ce que l'IA croyait de l'armée ennemie au départ de chaque vague (population crue / réelle sur la Terre ; part des vagues)");
        Console.WriteLine("niveau   vagues  crue / réelle (médiane)  sous-estimée de moitié ou plus  surestimée");
        foreach (var level in levels)
        {
            var est = results.SelectMany(r => r.Players).Where(p => p.Bot == level).SelectMany(p => p.Estimates).ToList();
            if (est.Count == 0) continue;
            var ratios = est.Select(e => (e.Believed + 1.0) / (e.Real + 1.0)).OrderBy(x => x).ToList();
            Console.WriteLine($"{level,-8} {est.Count,6}  {ratios[ratios.Count / 2],10:0.00}               {est.Count(e => e.Believed * 2 <= e.Real) * 100 / est.Count,8}%                       {est.Count(e => e.Believed > e.Real) * 100 / est.Count,4}%");
        }
    }

    /// <summary>Age 1 systems by level: research, decrees, genius, launches, Planetary project.</summary>
    public static void PrintSystems(IEnumerable<string> levels, List<MatchResult> results)
    {
        Console.WriteLine("== Systèmes de l'âge 1 par niveau (moyennes par partie)");
        Console.WriteLine("niveau            technos  décrets changés  génie (parties / heure moy.)  lancements  projet lancé (parties / heure moy.)  annulés  victoires planétaires  paliers d'armée (moy. / 1er à)");
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players.Select((p, i) => (r, p, i))).Where(x => x.p.Bot == level).ToList();
            if (ps.Count == 0) continue;
            var genius = ps.Where(x => x.p.GeniusSecond >= 0).Select(x => x.p.GeniusSecond).ToList();
            var project = ps.Where(x => x.p.PlanetarySecond >= 0).Select(x => x.p.PlanetarySecond).ToList();
            int planetaryWins = ps.Count(x => x.r.Victory == VictoryKind.Planetary && x.r.WinningTeam == x.i);
            string When(List<int> v) => v.Count == 0 ? $"0/{ps.Count}" : $"{v.Count}/{ps.Count} {MatchRunner.Clock((int)v.Average())}";
            Console.WriteLine($"{level,-17} {ps.Average(x => x.p.Techs),5:0.0}  {ps.Average(x => x.p.DecreeChanges),10:0.0}       {When(genius),-28} {ps.Average(x => x.p.Launches),6:0.0}      " +
                              $"{When(project),-36} {ps.Sum(x => x.p.PlanetaryCancelled),5}    {planetaryWins,5}                  " +
                              $"{ps.Average(x => x.p.Tiers.Count),4:0.0} / {When(ps.Where(x => x.p.Tiers.Count > 0).Select(x => x.p.Tiers[0].Second).ToList())}");
        }
    }

    /// <summary>
    /// How fast each level climbs the ages (Hugo's 2026-12-09 match: the Easy bot never reached space), and the Credits
    /// it leaves unused on the way: players who reach each milestone, and its average time. A milestone already reached
    /// by the --scenario start (a Petal or a project done) is not counted.
    /// </summary>
    public static void PrintAges(IEnumerable<string> levels, List<MatchResult> results)
    {
        Console.WriteLine("== Jalons des âges par niveau (joueurs qui l'atteignent / heure moyenne ; stocks inutilisés : moyenne à partir de 10 min ; récolté : par joueur et par partie)");
        // The galaxy's column only in matches with four maps: the age 3 tables keep their shape.
        int galaxy = results.SelectMany(r => r.Players).Select(p => p.Galaxy).OfType<GalaxyStats>().FirstOrDefault()?.Theatre ?? -1;
        Console.WriteLine("niveau            projet planétaire   orbite ouverte      chantier du Pétale  système ouvert      Grand Faisceau      " +
                          (galaxy >= 0 ? "galaxie ouverte     " : "") +
                          "Crédits inutilisés  Nourriture inutilisée  Flux inutilisé  récolté orbite / système" + (galaxy >= 0 ? " / galaxie" : ""));
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            if (ps.Count == 0) continue;
            string When(Func<PlayerStats, int> f)
            {
                var v = ps.Select(f).Where(x => x >= 0).ToList();
                return v.Count == 0 ? $"0/{ps.Count}" : $"{v.Count}/{ps.Count} {MatchRunner.Clock((int)v.Average()).Trim()}";
            }
            long from10 = Math.Max(1, ps.Sum(p => (long)p.SecondsFrom10));
            Console.WriteLine($"{level,-17} {When(p => p.PlanetarySecond),-19} {When(p => p.ArrivedOn(1)),-19} {When(p => p.PetalSecond),-19} " +
                              $"{When(p => p.ArrivedOn(2)),-19} {When(p => p.BeamSecond),-19} " + (galaxy >= 0 ? $"{When(p => p.ArrivedOn(galaxy)),-19} " : "") +
                              $"{ps.Sum(p => p.IdleCreditsSum) / from10,8}            " +
                              $"{ps.Sum(p => p.IdleFoodSum) / from10,8}              {ps.Sum(p => p.IdleFluxSum) / from10,8}     {ps.Average(p => p.GatheredOn.ElementAtOrDefault(1)),6:0} / {ps.Average(p => p.GatheredOn.ElementAtOrDefault(2)),6:0}" +
                              (galaxy >= 0 ? $" / {ps.Average(p => p.GatheredOn.ElementAtOrDefault(galaxy)),6:0}" : ""));
        }
    }

    private static readonly int[] CurveMinutes = [5, 8, 10, 12, 15, 20, 25, 30];

    /// <summary>Army population by minute, averaged over the players of a level still in their match at that minute.</summary>
    private static void PrintArmyCurve(string[] levels, List<MatchResult> results)
    {
        Console.WriteLine("== Armée par minute (population moyenne des joueurs encore en jeu)");
        Console.WriteLine("niveau   " + string.Join("", CurveMinutes.Select(m => $"{m + " min",8}")));
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            var cells = CurveMinutes.Select(m =>
            {
                var v = ps.Where(p => p.ArmyPopByMinute.Count > m).Select(p => p.ArmyPopByMinute[m]).ToList();
                return v.Count == 0 ? "-" : $"{v.Average():0}";
            });
            Console.WriteLine($"{level,-8} " + string.Join("", cells.Select(c => $"{c,8}")));
        }
    }

    /// <summary>Army mix by level: share of the trained value per unit type, and vehicles among trained units.</summary>
    public static void PrintArmies(IEnumerable<string> levels, List<MatchResult> results)
    {
        Console.WriteLine("== Composition des armées produites (part de la valeur ; véhicules = blindés + drones + artillerie)");
        Console.WriteLine("niveau            fantassins  blindés  drones  artillerie  tireurs  infirmiers  éclaireurs  antiaériens  véhicules (valeur / unités)  unités produites par partie");
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            if (ps.Count == 0) continue;
            double total = Math.Max(1, ps.Sum(p => p.TrainedValue.Values.Sum()));
            int units = Math.Max(1, ps.Sum(p => p.Trained.Values.Sum()));
            double Share(string key) => ps.Sum(p => p.TrainedValue.GetValueOrDefault(key)) * 100 / total;
            int vehicles = ps.Sum(p => p.Trained.GetValueOrDefault("tank") + p.Trained.GetValueOrDefault("drone") + p.Trained.GetValueOrDefault("artillery"));
            double vehicleValue = Share("tank") + Share("drone") + Share("artillery");
            Console.WriteLine($"{level,-17} {Share("infantry"),7:0}%   {Share("tank"),5:0}%  {Share("drone"),5:0}%  {Share("artillery"),7:0}%  " +
                              $"{Share("sniper"),6:0}%  {Share("medic"),8:0}%  {Share("recon"),8:0}%  {Share("antiair"),9:0}%     " +
                              $"{vehicleValue,5:0}% / {vehicles * 100.0 / units,3:0}%                  {units / (double)ps.Count,6:0}");
        }
    }

    /// <summary>
    /// The Materials wall by level (Hugo's 2026-12-08 match): when a bot first spends a full minute unable to build,
    /// the share of time it stays so from minute 5, and the Food and Credits it leaves unused from minute 10.
    /// </summary>
    public static void PrintMaterials(IEnumerable<string> levels, List<MatchResult> results)
    {
        Console.WriteLine($"== Mur des matériaux (moins de {MatchRunner.LowMaterials} Matériaux ; stocks moyens à partir de 10 min)");
        Console.WriteLine("niveau            1er blocage d'une minute (joueurs / heure moy.)  temps bloqué dès 5 min  Nourriture inutilisée  Crédits inutilisés  départ épuisé à 90 % (joueurs / heure moy.)  Centre de recyclage (joueurs / 1er / pic moy.)  marché (lots achetés / vendus par joueur)");
        foreach (var level in levels)
        {
            var ps = results.SelectMany(r => r.Players).Where(p => p.Bot == level).ToList();
            if (ps.Count == 0) continue;
            var walls = ps.Where(p => p.MaterialsWall >= 0).Select(p => p.MaterialsWall).ToList();
            string wall = walls.Count == 0 ? $"0/{ps.Count}" : $"{walls.Count}/{ps.Count} {MatchRunner.Clock((int)walls.Average())}";
            double low = ps.Sum(p => p.LowMaterialsSeconds) * 100.0 / Math.Max(1, ps.Sum(p => p.SecondsFrom5));
            long from10 = Math.Max(1, ps.Sum(p => (long)p.SecondsFrom10));
            var empty = ps.Where(p => p.KitEmpty >= 0).Select(p => p.KitEmpty).ToList();
            string kit = empty.Count == 0 ? $"0/{ps.Count}" : $"{empty.Count}/{ps.Count} {MatchRunner.Clock((int)empty.Average())}";
            var built = ps.Where(p => p.FirstRecycler >= 0).ToList();
            string recycling = built.Count == 0 ? $"0/{ps.Count}" : $"{built.Count}/{ps.Count} {MatchRunner.Clock((int)built.Average(p => p.FirstRecycler))} {built.Average(p => p.PeakRecyclers):0.0}";
            Console.WriteLine($"{level,-17} {wall,-48} {low,8:0}%            {ps.Sum(p => p.IdleFoodSum) / from10,8}             {ps.Sum(p => p.IdleCreditsSum) / from10,8}         {kit,-42}  {recycling,-30}  {ps.Average(p => p.MarketBought):0.0} / {ps.Average(p => p.MarketSold):0.0}");
        }
    }

    public static void PrintMatch(MatchResult r)
    {
        string winner = r.WinningTeam >= 0 ? $"p{r.WinningTeam} ({r.Players[r.WinningTeam].Bot}, {r.Victory})" : "aucun";
        Console.WriteLine($"graine {r.Seed}: vainqueur {winner} en {MatchRunner.Clock(r.Ticks / Simulation.TicksPerSecond)}, hash={r.Hash:x16}");
        for (int p = 0; p < r.Players.Length; p++)
        {
            var s = r.Players[p];
            Console.WriteLine($"   p{p} {s.Bot,-7} 20 ouvriers {MatchRunner.Clock(s.Workers20)}, armée {MatchRunner.Clock(s.FirstArmy)}, " +
                              $"1er coup sur bâtiment {MatchRunner.Clock(s.FirstBuildingHit)}, attaques {s.Attacks}, pic armée {s.PeakArmyPop} pop, " +
                              $"tués {s.UnitsKilled} perdus {s.UnitsLost}, collecté {s.Gathered}, crédits bas {s.LowCreditsSeconds * 100 / Math.Max(1, s.Seconds)}%, " +
                              $"mur des matériaux {MatchRunner.Clock(s.MaterialsWall)}, départ épuisé {MatchRunner.Clock(s.KitEmpty)}, recyclage {MatchRunner.Clock(s.FirstRecycler)} (pic {s.PeakRecyclers}), marché {s.MarketBought} lots achetés {s.MarketSold} vendus");
            string army = string.Join(" ", s.Trained.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}"));
            if (s.Strategy != "-")
                Console.WriteLine($"      stratégie {s.Strategy} ; vagues {string.Join(" ", s.Waves.Select(w => $"{MatchRunner.Clock(w.Second).Trim()}:{w.Pop}"))} ; {s.StrategyLog}");
            Console.WriteLine($"      technos {s.Techs}, décrets {s.DecreeChanges}, génie {MatchRunner.Clock(s.GeniusSecond)}, lancements {s.Launches}, tourelles {s.Towers}, abrités {s.Sheltered}, " +
                              $"projet {MatchRunner.Clock(s.PlanetarySecond)}{(s.PlanetaryCancelled > 0 ? $" (annulé {s.PlanetaryCancelled})" : "")}, produit : {army}");
            if (s.AiLevels.Count > 0)
                Console.WriteLine($"      programme d'IA : niveaux {string.Join(" ", s.AiLevels.Select(t => MatchRunner.Clock(t).Trim()))}, choix {s.AiChoice}"
                                  + (s.AiDriftWarnings.Count > 0 ? $", alertes de dérive {string.Join(" ", s.AiDriftWarnings.Select(t => MatchRunner.Clock(t).Trim()))}" : "")
                                  + (s.AiDrifts.Count > 0 ? $", dérives {string.Join(" ", s.AiDrifts.Select(t => MatchRunner.Clock(t).Trim()))}" : ""));
            if (s.Tiers.Count > 0)
                Console.WriteLine($"      paliers d'armée : {string.Join(", ", s.Tiers.Select(t => $"{MatchRunner.Clock(t.Second).Trim()} {TierLabel(t.Key)}"))}");
            SystemReport.PrintPlayer(s, r.MapNames);
            GalaxyReport.PrintPlayer(s);
        }
    }

    /// <summary>"tier_infantry_attack_2" reads "inf. attaque 2".</summary>
    private static string TierLabel(string key)
    {
        var p = key.Split('_');
        return $"{(p[1] == "infantry" ? "inf." : "véh.")} {(p[2] == "attack" ? "attaque" : "armure")} {p[3]}";
    }
}
