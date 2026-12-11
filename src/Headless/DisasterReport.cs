using Kardashev.Bots;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Headless;

/// <summary>
/// --disasters: every match played twice on the same seed, with and without the climate disasters (biomes v2), to measure
/// what they change: length, wins by level, losses, countermeasures, and how often the winner differs between the two.
///   --maps continent,lakes,...         map types (default: all nine)
///   --pairs normal,normal/hard,hard     bot pairings, p0 then p1 (default normal,normal/hard,hard/easy,hard/normal,hard)
///   --games G --seed N --minutes M      G seeds per map and pairing
/// </summary>
internal static class DisasterReport
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("disasters");

    private sealed record Side(int Lost, int LostValue, int DamageValue, int Deaths, int Counters, int Techs);

    private sealed record Run(int Winner, int Ticks, long ClimateNano, int Warnings, int Strikes, Side[] Sides);

    private enum Variant { Disasters, Without, BotNoise }

    public static void Report(Dictionary<string, string> opts)
    {
        var maps = opts.GetValueOrDefault("maps", "continent,lakes,highlands,desert,tundra,jungle,savanna,archipelago,pangaea")
            .Split(',').Select(m => Enum.Parse<MapType>(m, ignoreCase: true)).ToArray();
        var pairs = opts.GetValueOrDefault("pairs", "normal,normal/hard,hard/easy,hard/normal,hard").Split('/').Select(p => p.Split(',')).ToArray();
        int games = int.Parse(opts.GetValueOrDefault("games", "10"));
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", "45"));
        ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));

        var jobs = new List<(MapType Map, string[] Bots, ulong Seed, Variant V)>();
        foreach (var map in maps)
            foreach (var bots in pairs)
                for (int g = 0; g < games; g++)
                    foreach (var v in Enum.GetValues<Variant>()) jobs.Add((map, bots, seed + (ulong)g, v));
        var results = new Run[jobs.Count];
        Parallel.For(0, jobs.Count, i => results[i] = Play(jobs[i].Map, jobs[i].Bots, jobs[i].Seed, jobs[i].V, minutes));

        Console.WriteLine($"== Catastrophes : {games} graines par carte et affrontement, {minutes} min max ; chaque partie jouée avec, sans, et sans avec un ordre du joueur 0 retardé d'un tick à 9 min (bruit)");
        Console.WriteLine("Valeurs en Nourriture + Matériaux + Crédits : bâtiments détruits et unités tuées par les catastrophes, dégâts au prorata des points de vie.");
        Console.WriteLine("carte        affrontement     victoires p0/p1/nuls avec | sans   durée avec | sans   climat fin  frappes  bât. détruits p0/p1  dégâts p0/p1  morts p0/p1  parades p0/p1  issue changée : catastrophes / bruit");
        int k = 0, flips = 0, total = 0, flipsByLosses = 0, noiseFlips = 0;
        var all = new List<Run>();
        foreach (var map in maps)
            foreach (var bots in pairs)
            {
                var on = new List<Run>();
                var off = new List<Run>();
                var noise = new List<Run>();
                for (int g = 0; g < games; g++) { on.Add(results[k++]); off.Add(results[k++]); noise.Add(results[k++]); }
                int changed = 0, byLosses = 0, noisy = 0;
                for (int g = 0; g < games; g++)
                {
                    if (noise[g].Winner != off[g].Winner) noisy++;
                    if (on[g].Winner == off[g].Winner) continue;
                    changed++;
                    // The loser with disasters lost more to them than the winner: the disaster plausibly decided.
                    if (on[g].Winner >= 0 && on[g].Sides[1 - on[g].Winner].LostValue > on[g].Sides[on[g].Winner].LostValue) byLosses++;
                }
                flips += changed; flipsByLosses += byLosses; noiseFlips += noisy; total += games;
                all.AddRange(on);
                Console.WriteLine($"{map,-12} {string.Join(" vs ", bots),-16} {Wins(on),-10} | {Wins(off),-10}  {Minutes(on),5:0.0} | {Minutes(off),5:0.0}   +{on.Average(r => r.ClimateNano) / 1e9:0.00} °C  {on.Average(r => r.Strikes),5:0.0}" +
                                  $"    {on.Average(r => r.Sides[0].Lost),4:0.0}/{on.Average(r => r.Sides[1].Lost),-4:0.0} ({on.Average(r => r.Sides[0].LostValue),3:0}/{on.Average(r => r.Sides[1].LostValue),-3:0})" +
                                  $"  {on.Average(r => r.Sides[0].DamageValue),4:0}/{on.Average(r => r.Sides[1].DamageValue),-4:0}" +
                                  $"  {on.Average(r => r.Sides[0].Deaths),4:0.0}/{on.Average(r => r.Sides[1].Deaths),-4:0.0}" +
                                  $"   {on.Average(r => r.Sides[0].Counters + r.Sides[0].Techs),3:0.0}/{on.Average(r => r.Sides[1].Counters + r.Sides[1].Techs),-3:0.0}      {changed}/{games} ({byLosses} perdues par la plus touchée) / {noisy}/{games}");
            }
        Console.WriteLine();
        Console.WriteLine($"== Bilan : issue changée par les catastrophes dans {flips} parties sur {total} ({100.0 * flips / Math.Max(1, total):0}%), " +
                          $"dont {flipsByLosses} gagnées par le camp le moins touché ; par ce seul tick de retard dans {noiseFlips} ({100.0 * noiseFlips / Math.Max(1, total):0}%) ; climat moyen en fin de partie +{all.Average(r => r.ClimateNano) / 1e9:0.00} °C, " +
                          $"{all.Average(r => r.Strikes):0.0} catastrophes par partie");
    }

    private static string Wins(List<Run> runs) => $"{runs.Count(r => r.Winner == 0)}/{runs.Count(r => r.Winner == 1)}/{runs.Count(r => r.Winner < 0)}";

    private static double Minutes(List<Run> runs) => runs.Average(r => r.Ticks) / Simulation.TicksPerSecond / 60.0;

    private static Run Play(MapType map, string[] botSpecs, ulong seed, Variant variant, int minutes)
    {
        var content = GameContent.CreateDefault();
        if (variant != Variant.Disasters) content.DisasterRules = new DisasterRules { Enabled = false };
        var setup = new MatchSetup
        {
            Seed = seed, MapType = map, MapSize = MapSizes.Small,
            Players = botSpecs.Select((_, p) => new PlayerSetup(MatchRunner.Nations[p % MatchRunner.Nations.Length], p)).ToList(),
        };
        var sim = Simulation.Create(setup, content);
        var bots = botSpecs.Select((spec, p) => MatchRunner.CreateBot(spec, p, seed)).ToArray();
        // The noise run has no disaster either: player 0's orders of one tick arrive one tick late, when the first disaster
        // would have been announced. How often that alone changes the outcome is the butterfly effect any disturbance has.
        int noiseTick = variant == Variant.BotNoise ? content.DisasterRules.Interval(0) : -1;
        var held = new List<Command>();
        var damage = new long[bots.Length];
        var lost = new int[bots.Length];
        var lostValue = new int[bots.Length];
        var deaths = new int[bots.Length];
        int warnings = 0, strikes = 0;
        var commands = new List<Command>();
        int maxTicks = minutes * 60 * Simulation.TicksPerSecond;
        while (!sim.IsOver && sim.Tick < maxTicks)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            commands.AddRange(held);
            held.Clear();
            if (sim.Tick == noiseTick)
            {
                held.AddRange(commands.Where(c => c.Player == 0));
                commands.RemoveAll(c => c.Player == 0);
            }
            // The dead are gone after the step: what each entity was is noted before, only while a disaster strikes.
            var before = sim.Disaster != null ? sim.Entities.ToDictionary(e => e.Id) : null;
            sim.Step(commands);
            foreach (var ev in sim.Events)
            {
                if (ev.Type == SimEventType.DisasterWarning) warnings++;
                else if (ev.Type == SimEventType.DisasterStarted) strikes++;
                else if (ev.Type == SimEventType.DisasterDamaged && ev.B >= 0 && ev.B < bots.Length && before != null && before.TryGetValue(ev.A, out var hit))
                {
                    var def = sim.BuildingDef(hit);
                    damage[ev.B] += (long)(def.Cost.Food + def.Cost.Materials + def.Cost.Credits) * ev.C / Math.Max(1, def.Hp);
                }
                else if (ev.Type == SimEventType.DisasterKilled && ev.B >= 0 && ev.B < bots.Length && before != null && before.TryGetValue(ev.A, out var dead))
                {
                    if (dead.Kind == EntityKind.Building)
                    {
                        lost[ev.B]++;
                        var cost = sim.BuildingDef(dead).Cost;
                        lostValue[ev.B] += cost.Food + cost.Materials + cost.Credits;
                    }
                    else
                    {
                        deaths[ev.B]++;
                        var cost = sim.UnitDef(dead).Cost;
                        lostValue[ev.B] += cost.Food + cost.Materials + cost.Credits;
                    }
                }
            }
        }
        var sides = new Side[bots.Length];
        for (int p = 0; p < bots.Length; p++)
        {
            int counters = sim.Entities.Count(e => e.Owner == p && e.Kind == EntityKind.Building
                                                   && sim.BuildingDef(e).Key is GameContent.DikeKey or GameContent.CoolingKey);
            int techs = new[] { GameContent.FirebreakTechKey, GameContent.FoundationsTechKey }.Count(t => sim.Players[p].HasTech(sim.Content.Techs.IndexOf(t)));
            sides[p] = new Side(lost[p], lostValue[p], (int)damage[p], deaths[p], counters, techs);
        }
        return new Run(sim.WinningTeam, sim.Tick, sim.ClimateNanoDeg, warnings, strikes, sides);
    }
}
