using System.Collections.Generic;
using System.Linq;

namespace Kardashev.Client.Audio;

/// <summary>The "Voix des unités" setting: every selection and order answered, fewer answers (default), or none.</summary>
public enum UnitVoiceMode { All, Reduced, None }

/// <summary>
/// Decides whether a unit answers a selection or an order (Hugo 11/12: too many lines in a long match). Reduced:
/// <list type="bullet">
/// <item>never two unit lines within <see cref="Gap"/> seconds;</item>
/// <item>a unit that answered a selection less than <see cref="SelectionMemory"/> s ago says nothing when selected again;</item>
/// <item>an order always answers when no order did for <see cref="OrderQuiet"/> s, even right after a selection's line;
/// then, in a burst of orders, an answer only after <see cref="OrdersPerLine"/> - 1 silent orders and <see cref="Gap"/> s.</item>
/// </list>
/// All answers every time (the per-cue intervals of <see cref="AudioCatalog"/> still apply); None never.
/// The clock is real time in seconds, passed by the caller. Announcements never come here.
/// </summary>
public sealed class UnitVoiceGate
{
    public const double Gap = 4, OrderQuiet = 8, SelectionMemory = 20;
    public const int OrdersPerLine = 3;

    private double _lastLine = double.NegativeInfinity, _lastOrderLine = double.NegativeInfinity;
    private int _ordersSilenced;
    private readonly Dictionary<int, double> _selectedLine = new();

    /// <summary>May the unit <paramref name="speaker"/>, newly selected, answer now?</summary>
    public bool MaySelect(UnitVoiceMode mode, int speaker, double now) => mode switch
    {
        UnitVoiceMode.All => true,
        UnitVoiceMode.None => false,
        _ => now - _lastLine >= Gap && (!_selectedLine.TryGetValue(speaker, out var at) || now - at >= SelectionMemory),
    };

    /// <summary>May an order be answered now? A refusal counts towards the next answer of a burst.</summary>
    public bool MayOrder(UnitVoiceMode mode, double now)
    {
        if (mode != UnitVoiceMode.Reduced) return mode == UnitVoiceMode.All;
        if (now - _lastOrderLine >= OrderQuiet || now - _lastLine >= Gap && _ordersSilenced >= OrdersPerLine - 1) return true;
        _ordersSilenced++;
        return false;
    }

    /// <summary>A unit line was heard: a selection's (<paramref name="selected"/> is its speaker) or an order's (null).</summary>
    public void Heard(int? selected, double now)
    {
        _lastLine = now;
        if (selected is { } id)
        {
            _selectedLine[id] = now;
            if (_selectedLine.Count > 200)
                foreach (var old in _selectedLine.Where(e => now - e.Value >= SelectionMemory).Select(e => e.Key).ToList()) _selectedLine.Remove(old);
            return;
        }
        _lastOrderLine = now;
        _ordersSilenced = 0;
    }
}
