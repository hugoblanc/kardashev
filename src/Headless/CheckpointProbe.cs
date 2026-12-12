using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Headless;

/// <summary>
/// --checkpoint-probe N: what bots really own when they open age N (the orbit for 2, the system for 3, the galaxy for 4),
/// averaged over many games. Calibrates the age starts of ScenarioCatalog (docs: rapport-depart-age.md): run it from
/// the previous age start, for example --checkpoint-probe 3 --scenario orbite --max-age 3 --bots normal,hard --games 16.
/// </summary>
internal static class CheckpointProbe
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("checkpoint-probe");

    private sealed class Snapshot
    {
        public int Second;
        public readonly Dictionary<string, int> Counts = new();
        public readonly Dictionary<string, int> Stocks = new();
        public readonly List<string> Techs = new();
    }

    public static void Run(Dictionary<string, string> opts)
    {
        int age = int.Parse(opts["checkpoint-probe"]);
        ulong seed = ulong.Parse(opts.GetValueOrDefault("seed", "1"));
        int games = int.Parse(opts.GetValueOrDefault("games", "16"));
        int minutes = int.Parse(opts.GetValueOrDefault("minutes", "60"));
        var levels = opts.GetValueOrDefault("bots", "normal,hard").Split(',');
        var snaps = new List<Snapshot>[games];
        Parallel.For(0, games, g => snaps[g] = Play(seed + (ulong)g, levels[g % levels.Length], age, minutes));
        var all = snaps.SelectMany(s => s).ToList();
        Console.WriteLine($"== Ce que possède un bot quand il ouvre l'âge {age} ({all.Count} joueurs sur {games} parties, niveaux {string.Join(",", levels)}, départ {MatchRunner.Scenario})");
        if (all.Count == 0) return;
        Console.WriteLine($"heure moyenne {MatchRunner.Clock((int)all.Average(s => s.Second))}");
        Console.WriteLine("-- stocks (moyenne)");
        foreach (var k in all.SelectMany(s => s.Stocks.Keys).Distinct().OrderBy(k => k))
            Console.WriteLine($"   {k,-22} {all.Average(s => s.Stocks.GetValueOrDefault(k)),8:0}");
        Console.WriteLine("-- entités par carte (moyenne, médiane)");
        foreach (var k in all.SelectMany(s => s.Counts.Keys).Distinct().OrderBy(k => k))
        {
            var v = all.Select(s => s.Counts.GetValueOrDefault(k)).OrderBy(x => x).ToList();
            Console.WriteLine($"   {k,-40} {v.Average(),6:0.0} {v[v.Count / 2],5}");
        }
        Console.WriteLine("-- technologies (part des joueurs qui l'ont)");
        foreach (var t in all.SelectMany(s => s.Techs).GroupBy(t => t).OrderByDescending(g => g.Count()))
            Console.WriteLine($"   {t.Key,-32} {t.Count() * 100 / all.Count,4} %");
    }

    private static List<Snapshot> Play(ulong seed, string level, int age, int minutes)
    {
        var bots = new[] { level, level };
        var players = new List<PlayerSetup> { new(MatchRunner.Nations[0], 0), new(MatchRunner.Nations[1 % MatchRunner.Nations.Length], 1) };
        var setup = MatchRunner.WithBonuses(new MatchSetup { Seed = seed, Players = players, Scenario = MatchRunner.Scenario, MaxAge = MatchRunner.MaxAge }, bots);
        var sim = Simulation.Create(setup);
        var ai = bots.Select((b, p) => MatchRunner.CreateBot(b, p, seed)).ToArray();
        int target = sim.Theatres.FirstOrDefault(t => t.Def.Age == age)?.Index ?? -1;
        var found = new List<Snapshot>();
        var done = new bool[2];
        var commands = new List<Command>();
        int maxTicks = minutes * 60 * Simulation.TicksPerSecond;
        while (!sim.IsOver && sim.Tick < maxTicks && target >= 0 && !(done[0] && done[1]))
        {
            commands.Clear();
            foreach (var bot in ai) commands.AddRange(bot.Think(sim));
            sim.Step(commands);
            foreach (var ev in sim.Events)
                if (ev.Type == SimEventType.TheatreOpened && ev.C == target && ev.B is 0 or 1 && !done[ev.B])
                {
                    done[ev.B] = true;
                    found.Add(Take(sim, ev.B));
                }
        }
        return found;
    }

    private static Snapshot Take(Simulation sim, int player)
    {
        var s = new Snapshot { Second = sim.Tick / Simulation.TicksPerSecond };
        var p = sim.Players[player];
        foreach (ResourceKind kind in Enum.GetValues<ResourceKind>()) s.Stocks[kind.ToString()] = p.Get(kind).ToIntFloor();
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Owner != player || e.Kind == EntityKind.ResourceNode) continue;
            string key = e.Kind == EntityKind.Unit ? sim.UnitDef(e).Key : sim.BuildingDef(e).Key;
            key = $"{sim.Theatres[e.Theatre].Def.Key}/{(e.Kind == EntityKind.Unit ? "u" : "b")}/{key}";
            s.Counts[key] = s.Counts.GetValueOrDefault(key) + 1;
        }
        foreach (var t in sim.Content.Techs.All)
            if (p.HasTech(t.Index)) s.Techs.Add(t.Key);
        return s;
    }
}
