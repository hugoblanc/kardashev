using System.Collections.Generic;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// When to say that resources sleep (Hugo's 2026-12-11 match: up to 6 000 Food and 7 000 Credits unused while the Easy
/// bot fielded four times his army). A stock counts once it has stayed above <see cref="Threshold"/> for
/// <see cref="SustainSeconds"/> (saving up for a big building is not sleeping), and two alerts stand at least
/// <see cref="CooldownSeconds"/> apart. A production building counts as stopped once its queue has stayed empty for
/// <see cref="StoppedSeconds"/>, so a queue fed one unit at a time does not blink. Seconds are the match's, so a paused or
/// sped-up match keeps the same rhythm. The earliest date seen wins, which lets the self-test skip the waits by telling
/// it an earlier one. Display only: it reads the simulation and never writes to it.
/// </summary>
public sealed class SurplusWatch
{
    public const int Threshold = 3000;
    public const int SustainSeconds = 60;
    public const int CooldownSeconds = 240;
    public const int StoppedSeconds = 20;

    /// <summary>The stocks watched, in the order of the top bar.</summary>
    public static readonly ResourceKind[] Watched = [ResourceKind.Food, ResourceKind.Materials, ResourceKind.Credits];

    private readonly Dictionary<ResourceKind, int> _aboveSince = new();
    private readonly Dictionary<int, int> _idleSince = new();
    private int _lastAlert = int.MinValue / 2;

    public int Alerts { get; private set; }

    /// <summary>
    /// The stock to warn about now, if any: the biggest one that has slept long enough, once the last alert is old enough.
    /// Raising it counts as an alert.
    /// </summary>
    public ResourceKind? Update(int second, IReadOnlyDictionary<ResourceKind, int> stocks)
    {
        ResourceKind? pick = null;
        int best = 0;
        foreach (var kind in Watched)
        {
            int amount = stocks.TryGetValue(kind, out int v) ? v : 0;
            if (amount < Threshold) { _aboveSince.Remove(kind); continue; }
            if (!_aboveSince.TryGetValue(kind, out int since) || second < since) _aboveSince[kind] = since = second;
            if (second - since >= SustainSeconds && amount > best) { best = amount; pick = kind; }
        }
        if (pick == null || second - _lastAlert < CooldownSeconds) return null;
        _lastAlert = second;
        Alerts++;
        return pick;
    }

    /// <summary>The producers whose queue has been empty long enough, among those given (Id and whether its queue is empty).</summary>
    public List<int> Stopped(int second, IEnumerable<(int Id, bool Empty)> producers)
    {
        var stopped = new List<int>();
        var seen = new HashSet<int>();
        foreach (var (id, empty) in producers)
        {
            seen.Add(id);
            if (!empty) { _idleSince.Remove(id); continue; }
            if (!_idleSince.TryGetValue(id, out int since) || second < since) _idleSince[id] = since = second;
            if (second - since >= StoppedSeconds) stopped.Add(id);
        }
        // Destroyed or given-away buildings leave the watch.
        var gone = new List<int>();
        foreach (var id in _idleSince.Keys) if (!seen.Contains(id)) gone.Add(id);
        foreach (var id in gone) _idleSince.Remove(id);
        return stopped;
    }

    /// <summary>The amount as the alert says it: rounded down to the hundred, French thousands.</summary>
    public static string Amount(int amount) => Texts.Count(amount / 100 * 100);

    /// <summary>« 3 000 Nourriture inutilisée : produisez des unités », the advice fitting what the stock buys.</summary>
    public static string Line(ResourceKind kind, int amount) => kind switch
    {
        ResourceKind.Food => $"{Amount(amount)} Nourriture inutilisée : produisez des unités",
        ResourceKind.Materials => $"{Amount(amount)} Matériaux inutilisés : construisez, ou produisez des blindés",
        _ => $"{Amount(amount)} Crédits inutilisés : recherchez ou produisez des unités",
    };
}
