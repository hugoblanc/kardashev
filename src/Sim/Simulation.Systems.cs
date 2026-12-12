using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// Petal: the First Petal of age 2 completed its countdown (Simulation.Petal.cs); GreatBeam: the Grand Faisceau of age 3
/// did (Simulation.GreatBeam.cs); TypeIII and Transcendence: the victories of the galaxy (Simulation.GalaxyVictory.cs).
/// </summary>
public enum VictoryKind : byte { None, Conquest, Planetary, Petal, GreatBeam, TypeIII, Transcendence }

/// <summary>Entry points of the age 1 systems: commands, per-tick update and setup.</summary>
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
            case CommandType.Trade: ApplyTrade(cmd); break;
            case CommandType.Donate: ApplyDonate(cmd); break;
            case CommandType.SetAiPolicy: ApplySetAiPolicy(cmd); break;
        }
    }

    private void UpdateSystems()
    {
        UpdateCohesion();
        UpdateMarket();
        UpdateAi();
        UpdateGenius();
        UpdatePlanetary();
        UpdatePetals();
        UpdateGreatBeams();
        UpdateGalaxyVictories();
        UpdateSiphons();
    }

    private void InitPlayerSystems(PlayerState p)
    {
        p.InitSystems(Content);
        p.InitMarket(Content.Market);
        p.AiCapacityStep = Content.Ai.DefaultCapacityStep;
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

}
