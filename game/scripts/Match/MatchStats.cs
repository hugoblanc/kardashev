using System.Linq;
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
    int Kills, int Losses,
    double Flux, int SunPercent,
    int Stars = 0);

public enum MomentKind : byte { ClimateTier, FirstAttack, Genius, Planetary, Riots, End, Theatre }

/// <summary>Something worth a mark on the timeline. Player -1 means everyone (climate).</summary>
public readonly record struct MatchMoment(int Second, MomentKind Kind, int Player, string Label);

/// <summary>A technology researched or a decree adopted that carries an ethics tag.</summary>
public readonly record struct EthicsChoice(int Second, int Player, string Name, EthicsTag Tag);

/// <summary>
/// Client-side history of the match, sampled once per second of game time for every player.
/// It only reads the simulation (never feeds anything back), so it has no effect on determinism.
/// </summary>
public sealed partial class MatchStats
{
    private readonly Simulation _sim;
    private readonly List<StatSample>[] _samples;
    private readonly List<(int Second, double Degrees)> _climate = new();
    private readonly List<MatchMoment> _moments = new();
    private readonly List<EthicsChoice> _choices = new();
    private readonly MatchDriver _driver;
    private readonly bool[] _attacked;
    private readonly List<int>[] _lostMaps;
    private int _lastSecond = -1;
    private bool _finalSampled;

    public MatchStats(Simulation sim, MatchDriver driver)
    {
        _sim = sim;
        _driver = driver;
        int n = sim.Players.Count;
        _samples = new List<StatSample>[n];
        for (int i = 0; i < n; i++) _samples[i] = new List<StatSample>();
        _attacked = new bool[n];
        _lostMaps = new List<int>[n];
        for (int i = 0; i < n; i++) _lostMaps[i] = new List<int>();
    }

    /// <summary>The maps a player lost and did not regain, in order; the last ones fell with its elimination (age 2).</summary>
    public IReadOnlyList<int> LostMaps(int player) => _lostMaps[player];

    public IReadOnlyList<StatSample> Of(int player) => _samples[player];
    public IReadOnlyList<(int Second, double Degrees)> Climate => _climate;
    public IReadOnlyList<MatchMoment> Moments => _moments;
    public IReadOnlyList<EthicsChoice> Choices => _choices;
    /// <summary>Players who gave up (a Resign command), rather than lost their headquarters.</summary>
    public IReadOnlySet<int> Resigned => _driver.Resigned;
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
            case SimEventType.GeniusArrived when ev.Tick > 0:
                _moments.Add(new(s, MomentKind.Genius, ev.B, $"{Nation(ev.B)} accueille son génie"));
                break;
            case SimEventType.PlanetaryProjectStarted:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"{Nation(ev.B)} lance le Projet planétaire"));
                break;
            case SimEventType.PlanetaryProjectCancelled:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Projet planétaire détruit : {Nation(ev.B)}"));
                break;
            case SimEventType.PlanetaryProjectCompleted when _sim.Setup.MaxAge > MatchSetup.FirstAge:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"{Nation(ev.B)} achève le Projet planétaire"));
                break;
            case SimEventType.TheatreOpened:
                // A first entry comes with the Project (its own moment); only a return to a lost map is told here.
                if (_lostMaps[ev.B].Remove(ev.C))
                    _moments.Add(new(s, MomentKind.Theatre, ev.B, $"{Nation(ev.B)} revient sur la carte « {_sim.Theatres[ev.C].Def.Name} »"));
                break;
            case SimEventType.TheatreLost:
                _lostMaps[ev.B].Add(ev.C);
                _moments.Add(new(s, MomentKind.Theatre, ev.B, $"{Nation(ev.B)} perd la carte « {_sim.Theatres[ev.C].Def.Name} »"));
                break;
            // The First Petal (lot 6c) is the Planetary project of the orbit: same marker on the timeline.
            case SimEventType.PetalStarted:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"{Nation(ev.B)} ouvre le chantier du Premier Pétale"));
                break;
            case SimEventType.PetalCountdownStarted:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Premier Pétale achevé : {Nation(ev.B)}"));
                break;
            // In a match of age 3 the Petal opens the solar system: the first entry there is that moment.
            case SimEventType.PetalCompleted when Ui.SystemsInfo.HasSolarSystem(_sim):
                _moments.Add(new(s, MomentKind.Theatre, ev.B, $"{Nation(ev.B)} entre dans le système solaire"));
                break;
            case SimEventType.PetalCancelled:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Premier Pétale détruit : {Nation(ev.B)}"));
                break;
            // The Grand Faisceau (age 3, lot 6c): the same marker again.
            case SimEventType.GreatBeamStarted:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"{Nation(ev.B)} ouvre le chantier du Grand Faisceau"));
                break;
            case SimEventType.GreatBeamCountdownStarted:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Grand Faisceau achevé : {Nation(ev.B)}"));
                break;
            // In a match of age 4 the Grand Faisceau opens the galaxy (lot 4 of plan-technique-age4.md): the first entry there.
            case SimEventType.GreatBeamCompleted when _sim.GreatBeamOpensGalaxy:
                _moments.Add(new(s, MomentKind.Theatre, ev.B, $"{Nation(ev.B)} entre dans le bras galactique"));
                break;
            case SimEventType.GreatBeamCancelled:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Grand Faisceau détruit : {Nation(ev.B)}"));
                break;
            // The victories of the galaxy (lot 6c of plan-technique-age4.md).
            case SimEventType.TypeIIIStarted:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Seuil du type III atteint : {Nation(ev.B)}"));
                break;
            case SimEventType.TypeIIICancelled:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Type III brisé, sous le seuil : {Nation(ev.B)}"));
                break;
            case SimEventType.LayeredBrainStarted:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"{Nation(ev.B)} ouvre le chantier du Cerveau en couches"));
                break;
            case SimEventType.LayeredBrainCountdownStarted:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Cerveau en couches achevé : {Nation(ev.B)}"));
                break;
            case SimEventType.LayeredBrainCancelled:
                _moments.Add(new(s, MomentKind.Planetary, ev.B, $"Cerveau en couches détruit : {Nation(ev.B)}"));
                break;
            case SimEventType.RiotsStarted:
                _moments.Add(new(s, MomentKind.Riots, ev.B, $"Émeutes : {Nation(ev.B)}"));
                break;
            case SimEventType.ResearchCompleted:
                var tech = _sim.Content.Techs[ev.C];
                // Building upgrades weigh through Cohesion only: nine of them would drown the decrees and the climate in the verdict.
                if (tech.Tag != EthicsTag.Neutral && !tech.IsUpgrade) _choices.Add(new(s, ev.B, tech.Name, tech.Tag));
                break;
            case SimEventType.DecreeChanged:
                var decree = _sim.Content.Decrees[ev.C];
                var option = decree.Options[_sim.Players[ev.B].DecreeOption(ev.C)];
                // Going back and forth on a decree is one choice, not one per change.
                if (option.Tag != EthicsTag.Neutral && !_choices.Exists(c => c.Player == ev.B && c.Name == option.Name))
                    _choices.Add(new(s, ev.B, option.Name, option.Tag));
                break;
            case SimEventType.PlayerDefeated:
                // Defeat keeps the maps the player still held: they all fell at once.
                for (int m = 0; m < _sim.Theatres.Count; m++)
                    if (_sim.Players[ev.B].InTheatre(m)) _lostMaps[ev.B].Add(m);
                break;
            case SimEventType.MatchOver:
                if (ev.B >= 0)
                {
                    var winners = _sim.Players.Where(p => p.Team == ev.B).ToList();
                    _moments.Add(new(s, MomentKind.End, winners[0].Index, $"Victoire : {string.Join(" et ", winners.Select(p => Ui.Texts.SeatName(_sim, p.Index, Game.MatchScene.LocalPlayer)))}"));
                }
                break;
        }
    }

    private void TakeSample(int second)
    {
        int n = _sim.Players.Count;
        var army = new int[n];
        var buildings = new int[n];
        var segments = new int[n];
        int segment = _sim.Content.Buildings.Contains(GameContent.SwarmSegmentKey) ? _sim.Content.Buildings.IndexOf(GameContent.SwarmSegmentKey) : -1;
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Owner < 0) continue;
            if (e.Kind == EntityKind.Building && e.IsComplete)
            {
                buildings[e.Owner]++;
                if (e.DefIndex == segment) segments[e.Owner]++;
            }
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
                p.UnitsKilled, p.UnitsLost,
                SimBridge.ToFloat(p.Flux), segments[p.Index] * Ui.SystemsInfo.SunPercentPerSegment,
                _sim.StarsHeld(p.Index)));
        }
    }

    public static bool IsMilitary(UnitDef u) => !u.CanBuild && (u.Damage > 0 || u.Heal > 0);

    private string Nation(int player) => Ui.Texts.Nation(_sim.Players[player].Nation);
}
