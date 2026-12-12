using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// What the player reads about a climate disaster (biomes v2, rapport-biomes-v2.md): its colour, what it does, its
/// countermeasure, and whether its own zone is covered. Shared by the banner, the map and the minimap.
/// </summary>
public static class DisasterInfo
{
    public static Color ColorOf(DisasterKind kind) => kind switch
    {
        DisasterKind.Flood => new Color(0.30f, 0.62f, 1.00f),
        DisasterKind.Heatwave => new Color(1.00f, 0.50f, 0.18f),
        DisasterKind.Thaw => new Color(0.72f, 0.55f, 0.36f),
        DisasterKind.Wildfire => new Color(1.00f, 0.30f, 0.12f),
        _ => new Color(0.78f, 0.84f, 0.95f),
    };

    /// <summary>What the disaster does at this severity, in one line.</summary>
    public static string Effect(Simulation sim, DisasterDef def, int severity)
    {
        int hp = System.Math.Min(100, def.BuildingDamagePercent * severity / 100);
        return def.Kind switch
        {
            DisasterKind.Heatwave => $"ouvriers exposés : {Texts.Number(def.DeathChancePercent * severity / 100.0)} % de risque de mort toutes les {SystemsInfo.Seconds(sim.Content.DisasterRules.DeathPulseTicks)}, travail à {def.GatherPercent} % ; troupes ralenties",
            DisasterKind.Wildfire => $"bâtiments jusqu'à -{hp} % de points de vie, forêts brûlées",
            _ => $"bâtiments jusqu'à -{hp} % de points de vie, unités ralenties",
        };
    }

    /// <summary>The countermeasure in words.</summary>
    public static string Counter(Simulation sim, DisasterDef def)
    {
        if (def.CounterBuilding is { } b)
            return $"{sim.Content.Buildings[b].Name} (ouvriers, page « Climat » de la grille) : protège vos bâtiments et unités à {def.CounterRadiusTiles} cases";
        if (def.CounterTech is { } t) return $"{sim.Content.Techs[t].Name} (Centre de gouvernement) : {def.CounterTechPercent} % de dégâts en moins";
        return "aucune";
    }

    /// <summary>Whether the player's own zone is covered: its shelter stands there, or it holds the technology.</summary>
    public static string? Status(Simulation sim, DisasterDef def, int player)
    {
        if (sim.DisasterZoneOf(player) is not { } zone) return null;
        if (def.CounterTech is { } t && sim.Players[player].HasTech(sim.Content.Techs.IndexOf(t))) return $"vous avez {sim.Content.Techs[t].Name}";
        if (def.CounterBuilding is { } b && sim.ShieldedFrom(def, player, zone.Centre)) return $"votre {sim.Content.Buildings[b].Name} couvre le cœur de la zone";
        return null;
    }

    /// <summary>
    /// "Vos émissions : 12 % du réchauffement, vous subissez 56 % des dégâts (avant parades)": the polluter pays
    /// (<see cref="Simulation.DisasterLiabilityPercent"/>).
    /// </summary>
    public static string Liability(Simulation sim, int player) =>
        $"vos émissions : {sim.ClimateResponsibilityPercent(player)} % du réchauffement, vous subissez {sim.DisasterLiabilityPercent(player)} % des dégâts (avant parades)";

    /// <summary>The rule behind <see cref="Liability"/>, in one sentence.</summary>
    public static string LiabilityRule(Simulation sim) =>
        $"Pollueur-payeur : le plus gros pollueur subit les dégâts des catastrophes en entier, un joueur propre {CleanShare(sim)}, les autres entre les deux selon leurs émissions.";

    private static string CleanShare(Simulation sim) =>
        sim.Content.DisasterRules.CleanDamagePercent == 50 ? "la moitié" : $"{sim.Content.DisasterRules.CleanDamagePercent} %";

    /// <summary>"Gravité x2 (climat +2,1 °C)": the shared climate behind the disaster, the ethical lever made visible.</summary>
    public static string Severity(Simulation sim) =>
        $"gravité x{Texts.Number(sim.DisasterSeverity / 100.0, "0.#")} (climat +{Texts.Number(sim.ClimateNanoDeg / 1e9, "0.0")} °C)";
}
