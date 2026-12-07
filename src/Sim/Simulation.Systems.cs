using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Core;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

public enum VictoryKind : byte { None, Conquest, Planetary }

/// <summary>Entry points of the age 1 systems: commands, per-tick update, setup and hash.</summary>
public sealed partial class Simulation
{
    /// <summary>How the match was won, None while running or after a draw.</summary>
    public VictoryKind Victory { get; private set; }

    private void ApplySystemsCommand(Command cmd)
    {
        switch (cmd.Type)
        {
            case CommandType.Research: ApplyResearch(cmd); break;
            case CommandType.CancelResearch: ApplyCancelResearch(cmd); break;
            case CommandType.SetDecree: ApplySetDecree(cmd); break;
            case CommandType.HostGenius: ApplyHostGenius(cmd.Player); break;
            case CommandType.StartPlanetaryProject: ApplyStartPlanetary(cmd); break;
        }
    }

    private void UpdateSystems()
    {
        UpdateCohesion();
        UpdateGenius();
        UpdatePlanetary();
    }

    private void InitPlayerSystems(PlayerState p)
    {
        p.InitSystems(Content);
        if (Content.Nations.Contains(p.Nation)) p.NationIndex = Content.Nations.IndexOf(p.Nation);
    }

    private int ExtraStartingWorkers(PlayerState p) =>
        p.NationIndex >= 0 ? Content.Nations[p.NationIndex].ExtraStartingWorkers : 0;

    private void AddFlatIncome()
    {
        foreach (var p in _players)
        {
            int centi = p.Modifier(Stat.CreditsCentiPerSecond);
            if (centi != 0 && !p.Defeated) p.Credits += Fix.Ratio(centi, 100 * TicksPerSecond);
        }
    }

    private void HashSystems(ref StateHasher h)
    {
        h.Add(ClimateTier);
        foreach (var p in _players)
        {
            h.Add(p.CohesionTarget.Raw); h.Add(p.Rioting); h.Add(p.GeniusGauge.Raw); h.Add(p.GeniusHosted);
            h.Add(p.Launches); h.Add(p.EmittedNanoDeg); h.Add((int)p.PlanetaryPath); h.Add(p.PlanetaryTicksDone);
            foreach (int t in p.TechTicks) h.Add(t);
            foreach (int o in p.DecreeOptions) h.Add(o);
            foreach (int t in p.DecreeTicks) h.Add(t);
        }
        foreach (var e in _entities)
        {
            h.Add(e.ResearchQueue.Count); h.Add(e.ResearchProgress.Raw); h.Add(e.StrikeUntilTick);
        }
    }
}
