using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>Technologies and satellite launches, queued in a building like units.</summary>
public sealed partial class Simulation
{
    /// <summary>Why a technology cannot be queued right now, or null if it can (for tooltips and bots).</summary>
    public string? ResearchBlocker(int player, Entity building, TechDef tech)
    {
        var p = _players[player];
        if (building.Owner != player || building.Kind != EntityKind.Building || !building.IsComplete) return "Bâtiment indisponible";
        if (BuildingDef(building).Key != tech.Building) return "Pas dans ce bâtiment";
        if (!GameContent.ForNation(tech.Nation, p.Nation)) return "Réservée à une autre nation";
        if (tech.Age > p.Age) return AgeRequirement(tech.Age);
        if (DisasterCounterUseless(tech.Key)) return "Aucune catastrophe de ce type sur cette carte";
        if (!tech.Repeatable && (p.HasTech(tech.Index) || IsQueuedAnywhere(player, tech.Index))) return "Déjà recherchée";
        if (tech.Requires != null && !p.HasTech(Content.Techs.IndexOf(tech.Requires))) return $"Nécessite {Content.Techs[tech.Requires].Name}";
        if (tech.RequiresBuilding != null && !HasCompletedBuilding(player, tech.RequiresBuilding)) return $"Nécessite : {Content.Buildings[tech.RequiresBuilding].Name}";
        if (tech.RequiresAiLevel > p.AiLevel) return AiLevelRequirement(tech.RequiresAiLevel);
        if (ClimateTier < tech.RequiresClimateTier) return $"Nécessite un Climat au palier {Content.ClimateTiers[tech.RequiresClimateTier - 1].Name}";
        if (ExcludedBy(player, tech) is { } rival) return $"Incompatible avec {rival.Name}";
        if (tech.ExcludesGenius && p.GeniusHosted && GeniusOf(p) is { } genius) return $"Incompatible avec le génie accueilli, {genius.Name}";
        if (building.ResearchQueue.Count >= MaxQueue) return "File pleine";
        if (!p.CanAfford(TechCost(player, tech))) return "Ressources insuffisantes";
        return null;
    }

    /// <summary>The acquired or queued technology that rules this one out, or null.</summary>
    public TechDef? ExcludedBy(int player, TechDef tech)
    {
        foreach (var other in Content.Techs.All)
        {
            bool rivals = other.Key == tech.Excludes || other.Excludes == tech.Key;
            if (rivals && (_players[player].HasTech(other.Index) || IsQueuedAnywhere(player, other.Index))) return other;
        }
        return null;
    }

    private bool IsQueuedAnywhere(int player, int tech)
    {
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.ResearchItems.Contains(tech)) return true;
        return false;
    }

    private void ApplyResearch(Command cmd)
    {
        var b = OwnBuilding(cmd);
        if (b == null || cmd.DefIndex < 0 || cmd.DefIndex >= Content.Techs.Count) return;
        var tech = Content.Techs[cmd.DefIndex];
        if (ResearchBlocker(cmd.Player, b, tech) != null)
        {
            Emit(SimEventType.NotEnoughResources, b, cmd.Player);
            return;
        }
        var cost = TechCost(cmd.Player, tech);
        _players[cmd.Player].Pay(cost);
        b.ResearchItems.Add(tech.Index);
        b.ResearchPaidItems.Add(cost);
    }

    private void ApplyCancelResearch(Command cmd)
    {
        var b = OwnBuilding(cmd);
        if (b == null || b.ResearchQueue.Count == 0) return;
        int slot = cmd.TargetId > 0 ? cmd.TargetId - 1 : b.ResearchQueue.Count - 1;
        if (slot >= b.ResearchQueue.Count) return;
        var paid = b.ResearchPaid[slot];
        b.ResearchItems.RemoveAt(slot);
        b.ResearchPaidItems.RemoveAt(slot);
        if (slot == 0) b.ResearchProgress = Fix.Zero;
        _players[cmd.Player].Refund(paid);
    }

    /// <summary>Research runs at the grid ratio: an energy deficit slows it like everything else.</summary>
    private void UpdateResearch(Entity b, PlayerState player)
    {
        var tech = Content.Techs[b.ResearchQueue[0]];
        b.ResearchProgress += ResearchPace(b);
        if (b.ResearchProgress < Fix.FromInt(tech.ResearchTicks)) return;

        b.ResearchItems.RemoveAt(0);
        b.ResearchPaidItems.RemoveAt(0);
        b.ResearchProgress = Fix.Zero;
        if (tech.IsLaunch)
        {
            player.Launches++;
            Emit(SimEventType.SatelliteLaunched, b, player.Index, player.Launches);
            PlaceConstellation(player);
            return;
        }
        player.TechTicks[tech.Index] = Tick;
        Emit(SimEventType.ResearchCompleted, b, player.Index, tech.Index);
    }

    public bool HasTech(int player, string techKey) => _players[player].HasTech(Content.Techs.IndexOf(techKey));
}
