using System;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// Checks, at start-up, the numbers of the generic rules the civilisations ask for (docs/design/civilisations/GABARIT.md,
/// section 11): regeneration and repair, camouflage, the genius' conditions and signatures, the technologies tied to the
/// climate. A definition the simulation could not play is refused with a message, rather than played wrong.
/// </summary>
public sealed partial class GameContent
{
    internal static void CheckGenericRules(GameContent c)
    {
        foreach (var u in c.Units.All)
        {
            if (u.RegenPerSecond < 0 || u.RegenDelayTicks < 0) throw Bad(u.Key, "régénération négative");
            if (u.RepairPerSecond < 0 || u.RepairPerSecond > 0 && u.RepairRange <= Fix.Zero) throw Bad(u.Key, "réparation sans portée (RepairRange)");
            if (u.CamouflageForestTiles < 0 || u.CamouflageForestTiles > 0 && (u.CamouflageSpotTiles <= 0 || u.CamouflageRevealTicks < 0))
                throw Bad(u.Key, "camouflage sans distance de repérage (CamouflageSpotTiles)");
        }
        foreach (var t in c.Techs.All)
            if (t.RequiresClimateTier < 0 || t.RequiresClimateTier > c.ClimateTiers.Count) throw Bad(t.Key, $"palier de Climat {t.RequiresClimateTier} inconnu");
        foreach (var g in c.Geniuses.All)
        {
            if (g.Accelerator is GeniusCondition.Buildings or GeniusCondition.Workers && g.AcceleratorCount <= 0) throw Bad(g.Key, "condition sans seuil (AcceleratorCount)");
            if (g.Accelerator == GeniusCondition.Buildings && (g.AcceleratorBuilding is { } key ? !c.Buildings.Contains(key) : g.AcceleratorSource == EnergySource.Grid))
                throw Bad(g.Key, "condition de bâtiments sans bâtiment connu ni source d'énergie");
            if (g.SignatureWorkers < 0) throw Bad(g.Key, "signature à un nombre d'ouvriers négatif");
            if (g.SignatureTech is { } tech && !c.Techs.Contains(tech)) throw Bad(g.Key, $"signature à une technologie inconnue {tech}");
        }
    }

    private static InvalidOperationException Bad(string key, string why) => new($"{key} : {why}.");
}
