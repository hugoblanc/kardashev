using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Kardashev.Sim.Content;

namespace Kardashev.Analysis;

/// <summary>
/// Replays each match once per run of the server and keeps the result in memory (never on disk): the tools of one
/// conversation ask about the same match again and again. A file rewritten since is replayed again.
/// </summary>
public sealed class AnalysisCache(GameLibrary library)
{
    private const int Kept = 12;
    internal static readonly Lazy<GameContent> Content = new(() => GameContent.CreateDefault());
    private readonly Dictionary<string, (long Size, DateTime Written, GameAnalysis Analysis)> _done = new(StringComparer.Ordinal);
    // One replay at a time: two tools asking for the same match wait for one replay, and the machine is not loaded twice.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public GameLibrary Library => library;

    public GameAnalysis Get(string? id, CancellationToken cancel = default)
    {
        var file = library.Resolve(id);
        _gate.Wait(cancel);
        try
        {
            if (Known(file) is { } known) return known;
            var analysis = GameAnalyzer.Analyze(file, Content.Value, cancel);
            lock (_done)
            {
                if (_done.Count >= Kept) _done.Remove(_done.OrderBy(kv => kv.Value.Written).First().Key);
                _done[file.Path] = (file.Size, file.WrittenUtc, analysis);
            }
            return analysis;
        }
        finally { _gate.Release(); }
    }

    /// <summary>The analysis of this file if it was already made and the file did not change since; never replays.</summary>
    public GameAnalysis? Known(GameFile file)
    {
        lock (_done)
            return _done.TryGetValue(file.Path, out var d) && d.Size == file.Size && d.Written == file.WrittenUtc ? d.Analysis : null;
    }
}
