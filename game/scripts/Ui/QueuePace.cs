using System.Collections.Generic;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// Why a building's research or production runs slower than its nominal time, read from the simulation without
/// changing it: a strike or riots stop it, an energy deficit, the cohesion and the speed modifiers slow or speed it
/// (Simulation.Pace.cs gives the exact progress per tick). <see cref="Line"/> is the main cause, shown under the bar;
/// <see cref="Causes"/> lists them all for the tooltip.
/// </summary>
public readonly record struct QueuePace(int Percent, bool Stopped, string? Line, IReadOnlyList<string> Causes, double SecondsLeft)
{
    /// <summary>Slower than nominal, or stopped: the bar takes the warning colours.</summary>
    public bool Slowed => Stopped || Percent < 100;

    public Color BarColor => Stopped ? UiTheme.Warning : Percent < 100 ? SlowColor : Percent > 100 ? UiTheme.Good : UiTheme.Accent;

    /// <summary>The orange of the cohesion malus band (SystemsInfo): slowed, not stopped.</summary>
    public static readonly Color SlowColor = new(1f, 0.75f, 0.4f);

    public string Tooltip => Causes.Count == 0 ? "Vitesse normale." : string.Join("\n", Causes);

    public static QueuePace Research(Simulation sim, Entity b)
    {
        var tech = sim.Content.Techs[b.ResearchQueue[0]];
        var me = sim.Players[b.Owner];
        var causes = new List<string>();
        string? stop = StrikeLine(sim, b);
        SpeedCauses(sim, me, Stat.ResearchSpeed, causes, "Recherche");
                Energy(me, b, causes);
        return Build(stop, sim.ResearchPace(b), causes, tech.ResearchTicks - SimBridge.ToFloat(b.ResearchProgress));
    }

    public static QueuePace Production(Simulation sim, Entity b)
    {
        var unit = sim.Content.Units[b.ProductionQueue[0]];
        var me = sim.Players[b.Owner];
        var causes = new List<string>();
        string? stop = StrikeLine(sim, b)
            ?? (me.Rioting ? $"À l'arrêt : émeutes (cohésion sous {sim.Content.Rules.RiotsBelow})" : null)
            ?? Waiting(sim, me, b, unit);
        SpeedCauses(sim, me, Stat.UnitProductionSpeed, causes, "Production");
        int own = sim.UnitProductionPercent(b.Owner, sim.BuildingDef(b), unit) - 100;
        if (own != 0) causes.Add($"{unit.Name} : production {Texts.Signed(own)} % (améliorations militaires et du bâtiment)");
        Energy(me, b, causes);
        return Build(stop, sim.ProductionPace(b, unit), causes, unit.TrainTicks - SimBridge.ToFloat(b.ProductionProgress));
    }

    private static QueuePace Build(string? stop, Kardashev.Sim.Math.Fix pace, List<string> causes, double ticksLeft)
    {
        int percent = ToPercent(pace);
        if (stop != null) causes.Insert(0, stop);
        string? line = stop ?? (percent < 100 ? $"Ralentie : {MainSlowdown(causes)}" : percent > 100 ? $"Accélérée : {percent} %" : null);
        return new QueuePace(percent, stop != null, line, causes, stop != null ? double.PositiveInfinity : Left(pace, ticksLeft));
    }

    /// <summary>The cause named under the bar: the energy first (the one a player fixes by building), else the overall pace.</summary>
    private static string MainSlowdown(List<string> causes)
    {
        foreach (var c in causes)
            if (c.StartsWith(EnergyHead)) return c[..c.IndexOf(" (")].Replace(EnergyHead, "énergie à ");
        foreach (var c in causes)
            if (c.StartsWith("Cohésion basse")) return "cohésion basse";
        return "modificateurs de vitesse";
    }

    private const string EnergyHead = "Énergie à ";

    private static void Energy(PlayerState me, Entity b, List<string> causes)
    {
        var grid = me.EconomyIn(b.Theatre);
        if (grid.EnergyConsumed <= grid.EnergyProduced) return;
        int ratio = ToPercent(grid.EnergyRatio);
        causes.Add($"{EnergyHead}{ratio} % ({grid.EnergyProduced} MW produits pour {grid.EnergyConsumed} consommés) : tout ce qui consomme tourne à {ratio} %. Construisez une centrale.");
    }

    /// <summary>The cohesion band and the other modifiers of a speed stat (techs, decrees, genius, nation, climate).</summary>
    private static void SpeedCauses(Simulation sim, PlayerState me, Stat stat, List<string> causes, string what)
    {
        var r = sim.Content.Rules;
        int cohesion = me.Cohesion.ToIntFloor();
        int band = me.Cohesion > Kardashev.Sim.Math.Fix.FromInt(r.CohesionBonusAbove) ? r.CohesionBonusPercent
            : me.Cohesion < Kardashev.Sim.Math.Fix.FromInt(r.CohesionMalusBelow) ? -r.CohesionMalusPercent : 0;
        if (band < 0) causes.Add($"Cohésion basse ({cohesion}, sous {r.CohesionMalusBelow}) : {what.ToLowerInvariant()} {band} %");
        if (band > 0) causes.Add($"Cohésion haute ({cohesion}, au-dessus de {r.CohesionBonusAbove}) : {what.ToLowerInvariant()} +{band} %");
        int others = me.Modifier(stat) - band;
        if (others != 0) causes.Add($"{what} {Texts.Signed(others)} % (technologies, décrets, génie, nation, climat)");
    }

    private static string? StrikeLine(Simulation sim, Entity b) =>
        b.IsOnStrike(sim.Tick) ? $"À l'arrêt : grève (encore {SystemsInfo.Seconds(b.StrikeUntilTick - sim.Tick)})" : null;

    /// <summary>The unit is ready but has no room: the population of its map (or of the map it lands on) is full.</summary>
    private static string? Waiting(Simulation sim, PlayerState me, Entity b, UnitDef unit)
    {
        if (b.ProductionProgress < Kardashev.Sim.Math.Fix.FromInt(unit.TrainTicks)) return null;
        if (unit.Delivers != Delivery.None) return "En attente : population pleine à l'arrivée";
        var grid = me.EconomyIn(b.Theatre);
        return grid.PopUsed + unit.Pop > grid.PopCap ? "En attente : population maximale, construisez des logements" : null;
    }

    private static int ToPercent(Kardashev.Sim.Math.Fix perTick) => (int)System.Math.Round(SimBridge.ToFloat(perTick) * 100);

    /// <summary>Seconds to finish at the current pace (infinite when nothing moves).</summary>
    private static double Left(Kardashev.Sim.Math.Fix pace, double ticksLeft)
    {
        double perTick = SimBridge.ToFloat(pace);
        return perTick <= 0 ? double.PositiveInfinity : System.Math.Max(0, ticksLeft) / perTick / Simulation.TicksPerSecond;
    }

    /// <summary>"12 s", or "--" when the queue does not move.</summary>
    public string LeftText => double.IsInfinity(SecondsLeft) ? "--" : $"{(int)System.Math.Ceiling(SecondsLeft)} s";
}
