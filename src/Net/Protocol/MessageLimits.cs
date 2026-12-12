using System;
using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Math;

namespace Kardashev.Net.Protocol;

/// <summary>
/// What a peer may send. A peer beyond these bounds is buggy or hostile: it is cut with a reason.
/// The command bounds are tied to <see cref="Simulation.CommandBudgetPerTick"/>: whatever exceeds the
/// budget is never executed, so cutting there changes nothing for an honest player. Measured peaks
/// and margins: docs/design/rapport-net-bornes.md.
/// </summary>
public static class MessageLimits
{
    /// <summary>Commands of one player in one tick.</summary>
    public const int MaxCommandsPerPlayer = Simulation.CommandBudgetPerTick;
    /// <summary>Units named by one command. The population is capped at 500 per map.</summary>
    public const int MaxUnitsPerCommand = Simulation.CommandBudgetPerTick;
    /// <summary>One point per command plus one per unit named, like the simulation's budget.</summary>
    public const int MaxPointsPerPlayer = 2 * Simulation.CommandBudgetPerTick;
    /// <summary>|x| and |y| of a target position, in tiles. The largest map is 208 tiles wide.</summary>
    public const int MaxCoordinate = 4096;
    /// <summary>Largest message accepted from a peer, checked before decoding. Fits 8 players at the bounds above (about 280 KB).</summary>
    public const int MaxMessageBytes = 384 * 1024;
    public const int MaxNameLength = 32;
    public const int MaxReasonLength = 300;
    /// <summary>Lobby text the host shows its guests (players, map, rules).</summary>
    public const int MaxInfoLength = 1000;
    /// <summary>
    /// A state dump sent after a desync (33 KB measured for a long 1v1). Sent in one go, so it must fit the 4 MB the host
    /// queues from a guest, or the host would cut the guest instead of receiving it.
    /// </summary>
    public const int MaxDumpBytes = 3 * 1024 * 1024;

    private static readonly Fix MaxCoordinateFix = Fix.FromInt(MaxCoordinate);

    public static string TooLarge(int bytes) => $"Message réseau trop grand ({bytes} octets, {MaxMessageBytes} au plus).";

    /// <summary>
    /// Cheap check of a command payload before decoding it: its announced command count.
    /// Returns the reason to cut the sender, or null.
    /// </summary>
    public static string? CheckCommandCount(ReadOnlySpan<byte> payload, int players)
    {
        if (payload.Length < 2) return null;
        int count = payload[0] | payload[1] << 8;
        int max = players * MaxCommandsPerPlayer;
        return count > max ? $"Trop d'ordres dans un tick ({count}, {max} au plus)." : null;
    }

    /// <summary>Checks the decoded commands one seat sent for one tick. Returns the reason to cut the sender, or null.</summary>
    public static string? CheckCommands(IReadOnlyList<Command> commands, IReadOnlyCollection<int> seatPlayers)
    {
        var commandsOf = new Dictionary<int, int>();
        var pointsOf = new Dictionary<int, int>();
        foreach (var c in commands)
        {
            if (!seatPlayers.Contains(c.Player)) return $"Ordre pour le joueur {c.Player}, qui n'est pas à ce siège.";
            if (CheckCommand(c) is { } reason) return reason;
            int n = commandsOf[c.Player] = commandsOf.GetValueOrDefault(c.Player) + 1;
            int points = pointsOf[c.Player] = pointsOf.GetValueOrDefault(c.Player) + Cost(c);
            if (n > MaxCommandsPerPlayer) return $"Trop d'ordres dans un tick pour le joueur {c.Player} ({MaxCommandsPerPlayer} au plus).";
            if (points > MaxPointsPerPlayer) return $"Ordres trop lourds dans un tick pour le joueur {c.Player} ({MaxPointsPerPlayer} points au plus).";
        }
        return null;
    }

    /// <summary>Orders waiting for a later tick on this machine; a runaway producer loses the rest.</summary>
    public const int MaxPendingCommands = 10 * Simulation.CommandBudgetPerTick;

    /// <summary>
    /// Moves out of <paramref name="pending"/> what this machine sends for one tick, in order. Each
    /// player sends at most the simulation's budget, so nothing sent is ignored there; the excess waits
    /// for the next tick instead of being lost. Dropped: orders for players not on this machine and
    /// orders the simulation would never run (unknown type, more units than the budget).
    /// Positions are clamped into the bounds, which the simulation clamps further to the map.
    /// </summary>
    public static List<Command> TakeSendable(List<Command> pending, IReadOnlyCollection<int> localPlayers)
    {
        var batch = new List<Command>();
        var rest = new List<Command>();
        var pointsOf = new Dictionary<int, int>();
        var overflowed = new HashSet<int>();
        foreach (var raw in pending)
        {
            var c = Clamped(raw);
            if (!localPlayers.Contains(c.Player) || CheckCommand(c) != null || Cost(c) > Simulation.CommandBudgetPerTick) continue;
            int points = pointsOf.GetValueOrDefault(c.Player) + Cost(c);
            // Once a player overflows, his later orders wait too, so they keep their order.
            if (overflowed.Contains(c.Player) || points > Simulation.CommandBudgetPerTick)
            {
                overflowed.Add(c.Player);
                if (rest.Count < MaxPendingCommands) rest.Add(c);
                continue;
            }
            pointsOf[c.Player] = points;
            batch.Add(c);
        }
        pending.Clear();
        pending.AddRange(rest);
        return batch;
    }

    /// <summary>Cuts to at most <paramref name="max"/> characters without splitting a surrogate pair.</summary>
    public static string TrimText(string text, int max)
    {
        if (text.Length <= max) return text;
        return text[..(char.IsHighSurrogate(text[max - 1]) ? max - 1 : max)];
    }

    private static int Cost(Command c) => 1 + c.Units.Length;

    private static string? CheckCommand(Command c)
    {
        if (!Enum.IsDefined(c.Type)) return $"Type d'ordre inconnu ({(int)c.Type}).";
        if (c.Units.Length > MaxUnitsPerCommand) return $"Ordre donné à {c.Units.Length} unités ({MaxUnitsPerCommand} au plus).";
        foreach (int id in c.Units)
            if (id < 0) return $"Identifiant d'unité invalide ({id}).";
        if (!InBounds(c.TargetPos.X) || !InBounds(c.TargetPos.Y)) return "Position cible hors de toute carte.";
        if (System.Math.Abs((long)c.TileX) > MaxCoordinate || System.Math.Abs((long)c.TileY) > MaxCoordinate) return "Case hors de toute carte.";
        return null;
    }

    private static bool InBounds(Fix v) => v >= -MaxCoordinateFix && v <= MaxCoordinateFix;

    private static Command Clamped(Command c)
    {
        var x = Fix.Clamp(c.TargetPos.X, -MaxCoordinateFix, MaxCoordinateFix);
        var y = Fix.Clamp(c.TargetPos.Y, -MaxCoordinateFix, MaxCoordinateFix);
        if (x == c.TargetPos.X && y == c.TargetPos.Y) return c;
        return new Command
        {
            Type = c.Type, Player = c.Player, Units = c.Units, TargetId = c.TargetId, TargetPos = new FixVec2(x, y),
            DefIndex = c.DefIndex, TileX = c.TileX, TileY = c.TileY, Queued = c.Queued,
        };
    }
}
