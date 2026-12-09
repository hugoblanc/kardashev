using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Headless;

/// <summary>
/// --research segment_curtain@0,segment_mirrors@1: the players named research these technologies as soon as they can,
/// on top of their bot, like a human who picks them. The skirmish bots buy no upgrade of age 3 (BotContext.LastAge is 2),
/// so this is how the Light curtain's shade is measured in bot matches (lot 10). "@all" names every player.
/// Orders go through Command.Research like any player's: the simulation checks the price, the building and the prerequisites.
/// </summary>
internal static class ForcedResearch
{
    public static List<(string Tech, int Player)> Wanted = new();

    public static void Parse(string spec, int players)
    {
        Wanted.Clear();
        foreach (var item in spec.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split('@');
            if (parts.Length != 2) throw new ArgumentException($"--research : « {item} » (attendu techno@joueur ou techno@all)");
            if (parts[1] == "all") for (int p = 0; p < players; p++) Wanted.Add((parts[0], p));
            else Wanted.Add((parts[0], int.Parse(parts[1])));
        }
    }

    /// <summary>Every 5 seconds, one research order for each wanted technology the player lacks and can start now.</summary>
    public static void AddOrders(Simulation sim, List<Command> commands)
    {
        if (Wanted.Count == 0 || sim.Tick % (5 * Simulation.TicksPerSecond) != 0) return;
        foreach (var (key, player) in Wanted)
        {
            if (player >= sim.Players.Count || sim.Players[player].Defeated || !sim.Content.Techs.Contains(key)) continue;
            var tech = sim.Content.Techs[key];
            var me = sim.Players[player];
            if (me.HasTech(tech.Index) || !me.CanAfford(sim.TechCost(player, tech))) continue;
            foreach (var b in sim.Entities)
            {
                if (!b.Alive || b.Owner != player || b.Kind != EntityKind.Building || !b.IsComplete || b.ResearchQueue.Count > 0) continue;
                if (sim.BuildingDef(b).Key != tech.Building || sim.ResearchBlocker(player, b, tech) != null) continue;
                commands.Add(Command.Research(player, b.Id, tech.Index));
                break;
            }
        }
    }
}
