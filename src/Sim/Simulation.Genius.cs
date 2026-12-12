using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>One genius per nation: an emergence gauge filled by the University, then a hosting cost.</summary>
public sealed partial class Simulation
{
    public GeniusDef? GeniusOf(int player) => GeniusOf(_players[player]);

    private GeniusDef? GeniusOf(PlayerState p) =>
        p.NationIndex < 0 ? null : Content.Geniuses[Content.Nations[p.NationIndex].Genius];

    public bool GeniusCanBeHosted(int player)
    {
        var p = _players[player];
        var genius = GeniusOf(p);
        return genius != null && !p.GeniusHosted && GaugeFull(p) && p.CanAfford(genius.HostCost);
    }

    /// <summary>True while the nation's condition doubles the emergence speed.</summary>
    public bool GeniusAccelerated(int player)
    {
        var genius = GeniusOf(player);
        return genius?.Accelerator switch
        {
            GeniusCondition.HasSpaceport => HasCompletedBuilding(player, Content.Rules.SpaceportKey),
            GeniusCondition.ThreeRenewableParks => CountCompleted(player, b => BuildingDef(b).Source == EnergySource.Renewable) >= 3,
            GeniusCondition.ThreeMines => CountCompleted(player, b => b.DefIndex == Content.Buildings.IndexOf(Content.Rules.MineKey)) >= 3,
            GeniusCondition.Buildings => CountCompleted(player, b => ConditionBuilding(genius, BuildingDef(b))) >= genius.AcceleratorCount,
            GeniusCondition.Workers => LivingWorkers(player) >= genius.AcceleratorCount,
            _ => false,
        };
    }

    /// <summary>A building <see cref="GeniusCondition.Buildings"/> counts: of the genius' key, or else of its energy source.</summary>
    private static bool ConditionBuilding(GeniusDef genius, BuildingDef def) =>
        genius.AcceleratorBuilding != null ? def.Key == genius.AcceleratorBuilding : def.Source == genius.AcceleratorSource && def.Source != EnergySource.Grid;

    /// <summary>The player's living workers on the Earth, those sheltered in a building left out.</summary>
    public int LivingWorkers(int player)
    {
        int n = 0;
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Unit && e.Theatre == Ground && UnitDef(e).CanGather) n++;
        return n;
    }

    /// <summary>
    /// Once a second, the most workers a player whose genius' signature counts them has had at once
    /// (<see cref="GeniusDef.SignatureWorkers"/>): reached once, the signature stays in service.
    /// </summary>
    private void UpdatePeakWorkers()
    {
        if (Tick % TicksPerSecond != 0) return;
        foreach (var p in _players)
            if (!p.Defeated && GeniusOf(p) is { SignatureWorkers: > 0 }) p.PeakWorkers = System.Math.Max(p.PeakWorkers, LivingWorkers(p.Index));
    }

    /// <summary>Low cohesion stops the gauge: talents leave the country (brain drain).</summary>
    public bool GeniusBrainDrain(int player) =>
        _players[player].Cohesion < Fix.FromInt(Content.Rules.GeniusBlockedBelowCohesion);

    private bool GaugeFull(PlayerState p) => p.GeniusGauge >= Fix.FromInt(Content.Rules.GeniusGaugeMax);

    private void UpdateGenius()
    {
        UpdatePeakWorkers();
        foreach (var p in _players)
        {
            if (p.Defeated || p.GeniusHosted || GeniusOf(p) == null || GeniusBrainDrain(p.Index)) continue;
            int universities = CountCompleted(p.Index, b => BuildingDef(b).IsHeadquarters && !b.IsOnStrike(Tick));
            int points = universities * (GeniusAccelerated(p.Index) ? 2 : 1);
            var max = Fix.FromInt(Content.Rules.GeniusGaugeMax);
            p.GeniusGauge = Fix.Min(max, p.GeniusGauge + Fix.Ratio(points, Content.Rules.GeniusTicksPerPoint));
            if (!GaugeFull(p) || p.GeniusReadyAnnounced) continue;
            p.GeniusReadyAnnounced = true;
            _events.Add(new SimEvent(SimEventType.GeniusReady, 0, p.Index, Tick));
        }
    }

    private void ApplyHostGenius(int player)
    {
        if (!GeniusCanBeHosted(player)) return;
        var p = _players[player];
        var genius = GeniusOf(p)!;
        p.Pay(genius.HostCost);
        p.GeniusHosted = true;
        p.GeniusHostedTick = Tick;
        _events.Add(new SimEvent(SimEventType.GeniusArrived, 0, player, Tick, genius.Index));
    }

    private int CountCompleted(int player, System.Func<Entity, bool> filter)
    {
        int n = 0;
        foreach (var e in _entities) if (IsCandidate(e, player, filter)) n++;
        return n;
    }
}
