using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Headless;

/// <summary>
/// --inspect FILE.kdsave: replays a client save without rendering and prints each player's state
/// (age, stocks, Planetary project, buildings and units), to see what an AI did in a match played by hand.
/// </summary>
internal static class SaveInspect
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("inspect");

    public static int Run(Dictionary<string, string> opts)
    {
        var content = GameContent.CreateDefault();
        // A finished match (the replays of user://replays) names its winning team; the bots' orders are in the log.
        int winner = -1;
        var sim = SaveGame.Load(opts["inspect"]).Restore(content, afterStep: (s, _) =>
        {
            foreach (var e in s.Events) if (e.Type == SimEventType.MatchOver) winner = e.B;
        });
        int seconds = sim.Tick / Simulation.TicksPerSecond;
        Console.WriteLine($"Partie à {seconds / 60} min {seconds % 60:00} s, climat +{sim.ClimateDeg} °C"
            + (sim.IsOver ? $", terminée : victoire de l'équipe {winner}" : ", en cours"));
        foreach (var p in sim.Players)
        {
            Console.WriteLine();
            Console.WriteLine($"Joueur {p.Index} ({p.Nation}, équipe {p.Team}){(p.Defeated ? " VAINCU" : "")} : âge {p.Age}, cartes ouvertes {p.EnteredTheatres:b}");
            Console.WriteLine($"  Nourriture {p.Food}  Matériaux {p.Materials}  Crédits {p.Credits}  Mat. avancés {p.AdvancedMaterials}  Calcul {p.Compute}  Masse {p.OrbitalMass}  Flux {p.Flux}");
            Console.WriteLine($"  Population {p.PopUsed}/{p.PopCap}  Énergie {p.EnergyProduced}/{p.EnergyConsumed} MW  Cohésion {p.Cohesion}  Lancements {p.Launches}  Récolté {p.TotalGathered}  Tués {p.UnitsKilled}  Perdus {p.UnitsLost}");
            Console.WriteLine($"  Projet planétaire : {(p.PlanetaryDone ? "achevé" : p.PlanetaryActive ? $"en cours ({p.PlanetaryTicksDone / Simulation.TicksPerSecond} s)" : "non lancé")}  Pétale : {(p.PetalDone ? "achevé" : p.PetalActive ? "en cours" : "non")}");
            Console.WriteLine($"  Bâtiments : {Count(sim, p.Index, EntityKind.Building)}");
            Console.WriteLine($"  Unités : {Count(sim, p.Index, EntityKind.Unit)}");
        }
        return 0;
    }

    private static string Count(Simulation sim, int player, EntityKind kind)
    {
        var counts = new SortedDictionary<string, (int Done, int Building)>();
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Owner != player || e.Kind != kind) continue;
            string key = kind == EntityKind.Building ? sim.BuildingDef(e).Key : sim.UnitDef(e).Key;
            var c = counts.GetValueOrDefault(key);
            counts[key] = kind == EntityKind.Building && !e.IsComplete ? (c.Done, c.Building + 1) : (c.Done + 1, c.Building);
        }
        return string.Join(", ", counts.Select(kv => kv.Value.Building > 0 ? $"{kv.Key} {kv.Value.Done} (+{kv.Value.Building} en chantier)" : $"{kv.Key} {kv.Value.Done}"));
    }
}
