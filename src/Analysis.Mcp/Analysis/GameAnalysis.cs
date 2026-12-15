using System.Collections.Generic;
using System.Linq;

namespace Kardashev.Analysis;

/// <summary>Who sat at a seat: its nation, its team, and whether the player or an AI (with its level) played it.</summary>
public sealed record SeatInfo(int Seat, string Nation, int Team, bool IsPlayer, string Control)
{
    /// <summary>"J0 (États-Unis, vous)" or "J1 (Chine, IA Facile)".</summary>
    public string Label => $"J{Seat} ({Nation}, {Control})";
    public string Short => $"J{Seat}";
}

/// <summary>One player at one moment of the match.</summary>
public sealed record PlayerSample
{
    public int Workers { get; init; }
    public int IdleWorkers { get; init; }
    public int Army { get; init; }
    public int ArmyHp { get; init; }
    /// <summary>What the living army cost, every resource added up.</summary>
    public int ArmyValue { get; init; }
    /// <summary>Units that neither gather, fight nor heal.</summary>
    public int OtherUnits { get; init; }
    public int Buildings { get; init; }
    public int Sites { get; init; }
    public int Towers { get; init; }
    public int Food { get; init; }
    public int Materials { get; init; }
    public int Credits { get; init; }
    /// <summary>Age 2 and later stocks added up (compute, advanced materials, orbital mass, helium 3, flux, exotic matter).</summary>
    public int SpaceStock { get; init; }
    public int Gathered { get; init; }
    public int Kills { get; init; }
    public int Losses { get; init; }
    public int BuildingsLost { get; init; }
    public int Age { get; init; }
    public int Techs { get; init; }
    public int PopUsed { get; init; }
    public int PopCap { get; init; }
    public bool Defeated { get; init; }

    public int Bank => Food + Materials + Credits;
}

/// <summary>The state of every player at the end of one minute (or at the last tick for the last row).</summary>
public sealed record MinuteSample(int Tick, IReadOnlyList<PlayerSample> Players);

/// <summary>What a player did over the whole match, added up second by second.</summary>
public sealed class PlayerTotals
{
    public int Seconds { get; set; }
    /// <summary>Seconds of each producing building, and those it spent with an empty queue, per family.</summary>
    public int ArmyProducerSeconds { get; set; }
    public int ArmyProducerIdleSeconds { get; set; }
    public int WorkerProducerSeconds { get; set; }
    public int WorkerProducerIdleSeconds { get; set; }
    public int WorkerSeconds { get; set; }
    public int IdleWorkerSeconds { get; set; }
    /// <summary>Seconds when a building could not train because the population was full.</summary>
    public int PopCappedSeconds { get; set; }
    /// <summary>Sum over the seconds of food + materials + credits in stock, for the average.</summary>
    public long BankSeconds { get; set; }
    /// <summary>What was produced, valued at its cost: workers, army, other units, buildings, research.</summary>
    public long SpentWorkers { get; set; }
    public long SpentArmy { get; set; }
    public long SpentOtherUnits { get; set; }
    public long SpentBuildings { get; set; }
    public long SpentResearch { get; set; }
    public int PeakArmy { get; set; }
    public int PeakArmyValue { get; set; }
    public int PeakArmyTick { get; set; }
    public int FirstArmyTick { get; set; } = -1;
    public int FirstTowerTick { get; set; } = -1;
    public int FirstAttackTick { get; set; } = -1;
    public int FirstAttackedTick { get; set; } = -1;
    public int Age2Tick { get; set; } = -1;
    public int Age3Tick { get; set; } = -1;
    public int Age4Tick { get; set; } = -1;
    public int DefeatedTick { get; set; } = -1;
    /// <summary>When the player resigned (its defeat then), -1 when it did not: what it had left vanished, it was not lost in a fight.</summary>
    public int ResignedTick { get; set; } = -1;
    public int RiotSeconds { get; set; }

    public long Spent => SpentWorkers + SpentArmy + SpentOtherUnits + SpentBuildings + SpentResearch;
}

/// <summary>A moment of the match worth telling: an age, a fight, a disaster, a lost building.</summary>
/// <param name="Kind">age, attaque, bataille, catastrophe, batiment_perdu, recherche, genie, emeutes, projet, defaite, fin.</param>
/// <param name="Seats">Players concerned (empty for the whole match).</param>
public sealed record GameEvent(int Tick, string Kind, IReadOnlyList<int> Seats, string Text);

/// <summary>Everything the tools tell about one archived match, computed once by replaying it.</summary>
public sealed record GameAnalysis
{
    public required GameFile File { get; init; }
    public required IReadOnlyList<SeatInfo> Seats { get; init; }
    public required string Map { get; init; }
    public required int MaxAge { get; init; }
    public required string Scenario { get; init; }
    public required int FinalTick { get; init; }
    public required bool Finished { get; init; }
    /// <summary>The winning team, -1 when the match was left before its end.</summary>
    public required int WinningTeam { get; init; }
    /// <summary>Tick of the end of the match, -1 when it was left before.</summary>
    public required int EndTick { get; init; }
    /// <summary>"par abandon de J1", "par conquête", "par le Projet planétaire"...; "" when left or without a winner.</summary>
    public required string HowWon { get; init; }
    public required string ClimateEnd { get; init; }
    public required IReadOnlyList<MinuteSample> Minutes { get; init; }
    public required IReadOnlyList<PlayerTotals> Totals { get; init; }
    public required IReadOnlyList<GameEvent> Events { get; init; }
    public required string GameVersion { get; init; }

    /// <summary>The seat the player sat at, or -1 for a match watched (every seat played by an AI).</summary>
    public int PlayerSeat => Seats.FirstOrDefault(s => s.IsPlayer)?.Seat ?? -1;
}
