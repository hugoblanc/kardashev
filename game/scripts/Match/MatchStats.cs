using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Match;

/// <summary>One player's state at one second of game, for the end-of-match charts.</summary>
public readonly record struct StatSample(
    int Second,
    double Food, double Materials, double Credits, double Gathered,
    int Population, int Army, int Buildings,
    int EnergyProduced, int CleanPercent,
    double EmittedDeg, int Responsibility,
    double Cohesion, double Kardashev,
    int Kills, int Losses);

public enum MomentKind : byte { ClimateTier, FirstAttack, Genius, Planetary, Riots, End }

/// <summary>Something worth a mark on the timeline. Player -1 means everyone (climate).</summary>
public readonly record struct MatchMoment(int Second, MomentKind Kind, int Player, string Label);

/// <summary>A technology researched or a decree adopted that carries an ethics tag.</summary>
public readonly record struct EthicsChoice(int Second, int Player, string Name, EthicsTag Tag);

/// <summary>
/// Client-side history of the match, sampled once per second of game time for every player.
/// It only reads the simulation (never feeds anything back), so it has no effect on determinism.
/// </summary>
public sealed class MatchStats
{
    private readonly Simulation _sim;
    private readonly List<StatSample>[] _samples;
    private readonly List<(int Second, double Degrees)> _climate = new();
    private readonly List<MatchMoment> _moments = new();
    private readonly List<EthicsChoice> _choices = new();
    private readonly bool[] _attacked;
    private readonly float[] _hqHealth;
    private int _lastSecond = -1;
    private bool _finalSampled;

    public MatchStats(Simulation sim)
    {
        _sim = sim;
        int n = sim.Players.Count;
        _samples = new List<StatSample>[n];
        for (int i = 0; i < n; i++) _samples[i] = new List<StatSample>();
        _attacked = new bool[n];
        _hqHealth = new float[n];
        System.Array.Fill(_hqHealth, 1f);
    }

    public IReadOnlyList<StatSample> Of(int player) => _samples[player];
    public IReadOnlyList<(int Second, double Degrees)> Climate => _climate;
    public IReadOnlyList<MatchMoment> Moments => _moments;
    public IReadOnlyList<EthicsChoice> Choices => _choices;
    /// <summary>Players who gave up with their headquarters still standing.</summary>
    public HashSet<int> Resigned { get; } = new();
    public int LastSecond => _lastSecond;

    /// <summary>Call once per frame with the events of the ticks that just ran.</summary>
    public void Observe(IReadOnlyList<SimEvent> events)
    {
        foreach (var ev in events) Note(ev);
        int second = _sim.Tick / Simulation.TicksPerSecond;
        if (second > _lastSecond || (_sim.IsOver && !_finalSampled))
        {
            _finalSampled = _sim.IsOver;
            _lastSecond = second;
            TakeSample(second);
        }
        TrackHeadquarters();
    }

    private void Note(SimEvent ev)
    {
        int s = ev.Tick / Simulation.TicksPerSecond;
        switch (ev.Type)
        {
            case SimEventType.ClimateTierCrossed:
                var tier = _sim.Content.ClimateTiers[ev.C];
                _moments.Add(new(s, MomentKind.ClimateTier, -1, $"Climat {Ui.ClimateGauge.TierDegrees(tier)} : {tier.Name}"));
                break;
            case SimEventType.Attack:
                if (_sim.Get(ev.A) is { } a && _sim.Get(ev.B) is { } t && a.Owner >= 0 && t.Owner >= 0
                    && _sim.AreEnemies(a.Owner, t.Owner) && !_attacked[a.Owner])
                {
                    _attacked[a.Owner] = true;
                    _moments.Add(new(s, MomentKind.FirstAttack, a.Owner, $"Première attaque : {Nation(a.Owner)}"));
                }
                break;
            case SimEventType.GeniusArrived:
                _moments.Add(new(s, MomentKind.Genius, ev.B, $"{Nation(ev.B)} accueille son génie"));
                break;
            case SimEventType.PlanetaryProjectStarted:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"{Nation(ev.B)} lance le Projet planétaire"));
                break;
            case SimEventType.PlanetaryProjectCancelled:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Projet planétaire détruit : {Nation(ev.B)}"));
                break;
            case SimEventType.RiotsStarted:
                _moments.Add(new(s, MomentKind.Riots, ev.B, $"Émeutes : {Nation(ev.B)}"));
                break;
            case SimEventType.ResearchCompleted:
                var tech = _sim.Content.Techs[ev.C];
                if (tech.Tag != EthicsTag.Neutral) _choices.Add(new(s, ev.B, tech.Name, tech.Tag));
                break;
            case SimEventType.DecreeChanged:
                var decree = _sim.Content.Decrees[ev.C];
                var option = decree.Options[_sim.Players[ev.B].DecreeOption(ev.C)];
                if (option.Tag != EthicsTag.Neutral) _choices.Add(new(s, ev.B, option.Name, option.Tag));
                break;
            case SimEventType.PlayerDefeated:
                if (_hqHealth[ev.B] > 0.3f) Resigned.Add(ev.B);
                break;
            case SimEventType.MatchOver:
                if (ev.B >= 0)
                    foreach (var p in _sim.Players)
                        if (p.Team == ev.B) { _moments.Add(new(s, MomentKind.End, p.Index, $"Victoire : {Nation(p.Index)}")); break; }
                break;
        }
    }

    private void TakeSample(int second)
    {
        int n = _sim.Players.Count;
        var army = new int[n];
        var buildings = new int[n];
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Owner < 0) continue;
            if (e.Kind == EntityKind.Building && e.IsComplete) buildings[e.Owner]++;
            else if (e.Kind == EntityKind.Unit && IsMilitary(_sim.UnitDef(e))) army[e.Owner]++;
        }
        _climate.Add((second, _sim.ClimateNanoDeg / 1e9));
        foreach (var p in _sim.Players)
        {
            _samples[p.Index].Add(new StatSample(
                second,
                SimBridge.ToFloat(p.Food), SimBridge.ToFloat(p.Materials), SimBridge.ToFloat(p.Credits), SimBridge.ToFloat(p.TotalGathered),
                p.PopUsed, army[p.Index], buildings[p.Index],
                p.EnergyProduced, p.CleanEnergyPercent,
                p.EmittedNanoDeg / 1e9, _sim.ClimateResponsibilityPercent(p.Index),
                SimBridge.ToFloat(p.Cohesion), SimBridge.ToFloat(_sim.KardashevIndex(p.Index)),
                p.UnitsKilled, p.UnitsLost));
        }
    }

    /// <summary>Remembers how healthy each headquarters was, to tell a resignation from a fall.</summary>
    private void TrackHeadquarters()
    {
        var best = new float[_sim.Players.Count];
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Owner < 0 || e.Kind != EntityKind.Building) continue;
            var d = _sim.BuildingDef(e);
            if (d.IsHeadquarters) best[e.Owner] = System.Math.Max(best[e.Owner], (float)e.Hp / d.Hp);
        }
        for (int i = 0; i < best.Length; i++)
            if (!_sim.Players[i].Defeated) _hqHealth[i] = best[i];
    }

    public static bool IsMilitary(UnitDef u) => !u.CanBuild && u.Damage > 0;

    private string Nation(int player) => Ui.Texts.Nation(_sim.Players[player].Nation);
}
