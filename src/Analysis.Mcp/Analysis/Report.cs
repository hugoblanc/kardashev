using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Kardashev.Sim;

namespace Kardashev.Analysis;

/// <summary>The tools' answers, in French, as Markdown tables a model reads well and a player can read too.</summary>
public static class Report
{
    private const int TicksPerMinute = 60 * Simulation.TicksPerSecond;
    /// <summary>Above this many rows, the timeline widens its step by itself.</summary>
    private const int MaxTimelineRows = 160;
    private const int MaxEvents = 400;

    public static string Clock(int tick)
    {
        int s = tick / Simulation.TicksPerSecond;
        return $"{s / 60}:{s % 60:00}";
    }

    public static string Duration(int ticks)
    {
        int s = ticks / Simulation.TicksPerSecond;
        return s < 60 ? $"{s} s" : s % 60 == 0 ? $"{s / 60} min" : $"{s / 60} min {s % 60:00} s";
    }

    private static readonly NumberFormatInfo French = new() { NumberGroupSeparator = " ", NumberDecimalSeparator = ",", NumberGroupSizes = [3] };
    public static string Number(long n) => n.ToString("#,0", French);
    public static string Decimal(double d) => d.ToString("0.#", French);
    private static string Percent(long part, long whole) => whole <= 0 ? "-" : $"{part * 100 / whole} %";

    public static string Date(GameFile file) =>
        DateTime.TryParseExact(file.Id.Replace("partie-", ""), "yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : file.WrittenUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    public static string Outcome(GameAnalysis a)
    {
        if (!a.Finished) return $"quittée à {Clock(a.FinalTick)}, avant la fin";
        if (a.WinningTeam < 0) return "fin sans vainqueur";
        var winners = a.Seats.Where(s => s.Team == a.WinningTeam).ToList();
        string who = string.Join(", ", winners.Select(s => s.Label));
        string how = HowWon(a) is { Length: > 0 } h ? " " + h : "";
        if (a.PlayerSeat < 0) return $"victoire de {who}{how}";
        if (winners.Any(s => s.IsPlayer)) return $"victoire ({who}){how}";
        int resigned = a.Totals[a.PlayerSeat].ResignedTick;
        return resigned >= 0 ? $"défaite par abandon à {Clock(resigned)}, victoire de {who}" : $"défaite, victoire de {who}{how}";
    }

    /// <summary>
    /// "par abandon de J1" when the players whose defeat ended the match all resigned, else the kind of victory. A resign
    /// goes through the same defeat as a lost last Centre (Simulation.Commands.cs): only the recorded command tells them apart.
    /// </summary>
    private static string HowWon(GameAnalysis a)
    {
        var last = a.Seats.Where(s => s.Team != a.WinningTeam && a.Totals[s.Seat].DefeatedTick == a.FinalTick).ToList();
        if (a.Victory == VictoryKind.Conquest && last.Count > 0 && last.All(s => a.Totals[s.Seat].ResignedTick >= 0))
            return $"par abandon de {string.Join(", ", last.Select(s => s.Short))}";
        return VictoryName(a.Victory);
    }

    public static string VictoryName(VictoryKind kind) => kind switch
    {
        VictoryKind.Conquest => "par conquête",
        VictoryKind.Planetary => "par le Projet planétaire",
        VictoryKind.Petal => "par le Premier Pétale",
        VictoryKind.GreatBeam => "par le Grand Faisceau",
        VictoryKind.TypeIII => "par les étoiles du bras galactique",
        VictoryKind.Transcendence => "par la transcendance",
        _ => "",
    };

    // Summary -----------------------------------------------------------------------------------

    public static string Summary(GameAnalysis a)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Partie du {Date(a.File)} ({a.File.Id})");
        sb.AppendLine();
        sb.AppendLine($"- Issue : {Outcome(a)}, durée {Clock(a.FinalTick)}.");
        sb.AppendLine($"- Carte : {a.Map} ; âge maximal {a.MaxAge}{(a.Scenario is "" or "debut" ? "" : $" ; départ « {a.Scenario} »")}.");
        sb.AppendLine($"- Joueurs : {string.Join(" ; ", a.Seats.Select(s => $"{s.Label}, équipe {s.Team}"))}.");
        sb.AppendLine($"- Climat en fin de partie : {a.ClimateEnd}.");
        if (a.GameVersion.Length > 0) sb.AppendLine($"- Version du jeu : {a.GameVersion}.");
        sb.AppendLine();
        sb.AppendLine("## Chaque joueur sur toute la partie");
        sb.AppendLine();
        var last = a.Minutes[^1];
        Table(sb, a, [
            ("Issue", (s, t, l) => t.ResignedTick >= 0 ? $"abandon à {Clock(t.ResignedTick)}" : t.DefeatedTick >= 0 ? $"vaincu à {Clock(t.DefeatedTick)}" : s.Team == a.WinningTeam ? "vainqueur" : a.Finished ? "vaincu" : "en jeu"),
            ("Âge atteint", (s, t, l) => $"{l.Age}{AgeTimes(t)}"),
            ("Récolté (total)", (s, t, l) => Number(l.Gathered)),
            ("Unités tuées / perdues", (s, t, l) => $"{l.Kills} / {l.Losses}"),
            ("Bâtiments perdus", (s, t, l) => Number(l.BuildingsLost)),
            ("Armée au plus fort", (s, t, l) => t.PeakArmyValue == 0 ? "aucune" : $"{t.PeakArmy} unités (valeur {Number(t.PeakArmyValue)}) à {Clock(t.PeakArmyTick)}"),
            ("Première unité militaire", (s, t, l) => When(t.FirstArmyTick)),
            ("Première tourelle", (s, t, l) => When(t.FirstTowerTick)),
            ("Premier coup porté / reçu", (s, t, l) => $"{When(t.FirstAttackTick)} / {When(t.FirstAttackedTick)}"),
            ("Stock moyen (N+M+C)", (s, t, l) => t.Seconds == 0 ? "-" : Number(t.BankSeconds / t.Seconds)),
            ($"Stock final N / M / C (à {Clock(last.Tick)})", (s, t, l) => $"{Number(l.Food)} / {Number(l.Materials)} / {Number(l.Credits)}"),
            ("Casernes et usines à l'arrêt", (s, t, l) => Percent(t.ArmyProducerIdleSeconds, t.ArmyProducerSeconds)),
            ("Centre sans ouvrier en production", (s, t, l) => Percent(t.WorkerProducerIdleSeconds, t.WorkerProducerSeconds)),
            ("Ouvriers inactifs (moyenne)", (s, t, l) => t.Seconds == 0 ? "-" : $"{Decimal((double)t.IdleWorkerSeconds / t.Seconds)} ({Percent(t.IdleWorkerSeconds, t.WorkerSeconds)})"),
            ("Population pleine (production bloquée)", (s, t, l) => Duration(t.PopCappedSeconds * Simulation.TicksPerSecond)),
            ("Émeutes", (s, t, l) => t.RiotSeconds == 0 ? "aucune" : Duration(t.RiotSeconds * Simulation.TicksPerSecond)),
            ("Produit (valeur)", (s, t, l) => Number(t.Spent)),
            ("dont ouvriers / armée / autres unités / bâtiments / recherche", (s, t, l) => $"{Percent(t.SpentWorkers, t.Spent)} / {Percent(t.SpentArmy, t.Spent)} / {Percent(t.SpentOtherUnits, t.Spent)} / {Percent(t.SpentBuildings, t.Spent)} / {Percent(t.SpentResearch, t.Spent)}"),
        ], last);
        var pair = DefaultPair(a);
        if (pair is { } p)
        {
            sb.AppendLine();
            sb.AppendLine($"## Ce qui a fait la différence ({a.Seats[p.A].Short} contre {a.Seats[p.B].Short})");
            sb.AppendLine();
            foreach (var f in Findings(a, p.A, p.B).Take(4)) sb.AppendLine($"- {f.Text}");
            sb.AppendLine();
            sb.AppendLine("Le détail : game_timeline (minute par minute), game_events (moments clés), compare_players (tous les écarts).");
        }
        return sb.ToString();
    }

    private static string When(int tick) => tick < 0 ? "jamais" : Clock(tick);

    private static string AgeTimes(PlayerTotals t)
    {
        var parts = new List<string>();
        if (t.Age2Tick >= 0) parts.Add($"âge 2 à {Clock(t.Age2Tick)}");
        if (t.Age3Tick >= 0) parts.Add($"âge 3 à {Clock(t.Age3Tick)}");
        if (t.Age4Tick >= 0) parts.Add($"âge 4 à {Clock(t.Age4Tick)}");
        return parts.Count == 0 ? "" : $" ({string.Join(", ", parts)})";
    }

    private static void Table(StringBuilder sb, GameAnalysis a, IReadOnlyList<(string Name, Func<SeatInfo, PlayerTotals, PlayerSample, string> Cell)> rows, MinuteSample last)
    {
        sb.AppendLine($"| | {string.Join(" | ", a.Seats.Select(s => s.Label))} |");
        sb.AppendLine($"|---|{string.Concat(a.Seats.Select(_ => "---|"))}");
        foreach (var (name, cell) in rows)
            sb.AppendLine($"| {name} | {string.Join(" | ", a.Seats.Select(s => cell(s, a.Totals[s.Seat], last.Players[s.Seat])))} |");
    }

    // Timeline ----------------------------------------------------------------------------------

    public static string Timeline(GameAnalysis a, int step, int from, int to, IReadOnlyList<int>? seats)
    {
        var who = seats is { Count: > 0 } ? a.Seats.Where(s => seats.Contains(s.Seat)).ToList() : a.Seats.ToList();
        if (who.Count == 0) throw new AnalysisException($"Aucun de ces joueurs dans la partie : les sièges vont de 0 à {a.Seats.Count - 1}.");
        int lastMinute = (a.Minutes.Count - 1);
        to = to < 0 ? int.MaxValue : to;
        var picked = new List<int>();
        if (step <= 0)
        {
            int span = System.Math.Min(to, lastMinute) - System.Math.Max(0, from) + 1;
            step = System.Math.Max(1, (span * who.Count + MaxTimelineRows - 1) / MaxTimelineRows);
        }
        for (int i = 0; i < a.Minutes.Count; i++)
        {
            int minute = a.Minutes[i].Tick / TicksPerMinute;
            bool lastRow = i == a.Minutes.Count - 1;
            if (minute < from || minute > to) continue;
            if (minute % step == 0 || lastRow) picked.Add(i);
        }
        var sb = new StringBuilder();
        sb.AppendLine($"# Minute par minute : {a.File.Id} ({Outcome(a)})");
        sb.AppendLine();
        if (picked.Count == 0) return sb.AppendLine($"Aucune minute dans cette fenêtre : la partie va de 0:00 à {Clock(a.FinalTick)}.").ToString();
        sb.AppendLine($"Joueurs : {string.Join(" ; ", who.Select(s => s.Label))}. Un relevé toutes les {(step == 1 ? "minutes" : $"{step} minutes")}, plus le dernier instant.");
        sb.AppendLine("Ouvriers (dont inactifs) ; armée = unités qui combattent ou soignent, avec leurs PV et leur valeur (coût total) ; bât. = bâtiments finis (+ chantiers) ;");
        sb.AppendLine("N, M, C = nourriture, matériaux, crédits en stock ; espace = stocks des âges 2 et plus ; récolte/min depuis le relevé précédent ; tués, perdus = unités, cumulés.");
        foreach (var s in who.Where(s => a.Totals[s.Seat].ResignedTick >= 0))
            sb.AppendLine($"{s.Short} abandonne à {Clock(a.Totals[s.Seat].ResignedTick)} (ABANDON) : tout ce qui lui restait disparaît d'un coup, sans compter dans ses pertes ni dans ses bâtiments perdus.");
        sb.AppendLine();
        sb.AppendLine("| temps | joueur | ouvriers | armée | PV armée | valeur armée | bât. | tourelles | N | M | C | espace | récolte/min | tués | perdus | bât. perdus | âge | techs | pop |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        int previous = -1;
        foreach (int i in picked)
        {
            var m = a.Minutes[i];
            // The rate since the row shown before, or since the minute before for the first row.
            if (previous < 0 && i > 0) previous = i - 1;
            foreach (var s in who)
            {
                var p = m.Players[s.Seat];
                string rate = previous < 0 ? "-" : Number((p.Gathered - a.Minutes[previous].Players[s.Seat].Gathered) * (long)TicksPerMinute / System.Math.Max(1, m.Tick - a.Minutes[previous].Tick));
                sb.AppendLine($"| {Clock(m.Tick)} | {s.Short} | {p.Workers} ({p.IdleWorkers}) | {p.Army} | {Number(p.ArmyHp)} | {Number(p.ArmyValue)} | {p.Buildings}{(p.Sites > 0 ? $" (+{p.Sites})" : "")} | {p.Towers} | " +
                              $"{Number(p.Food)} | {Number(p.Materials)} | {Number(p.Credits)} | {Number(p.SpaceStock)} | {rate} | {p.Kills} | {p.Losses} | {p.BuildingsLost} | {p.Age} | {p.Techs} | {p.PopUsed}/{p.PopCap}{(!p.Defeated ? "" : a.Totals[s.Seat].ResignedTick >= 0 ? " ABANDON" : " VAINCU")} |");
            }
            previous = i;
        }
        return sb.ToString();
    }

    // Events ------------------------------------------------------------------------------------

    public static readonly IReadOnlyList<string> EventKinds = ["age", "attaque", "bataille", "batiment_perdu", "catastrophe", "climat", "defaite", "emeutes", "fin", "genie", "projet", "recherche"];

    public static string Events(GameAnalysis a, IReadOnlyList<string>? kinds, int seat)
    {
        if (kinds != null && kinds.FirstOrDefault(k => !EventKinds.Contains(k)) is { } unknown)
            throw new AnalysisException($"Type de moment inconnu : « {unknown} ». Types possibles : {string.Join(", ", EventKinds)}.");
        if (seat >= a.Seats.Count) throw new AnalysisException($"Pas de joueur {seat} : les sièges vont de 0 à {a.Seats.Count - 1}.");
        var picked = a.Events.Where(e => (kinds == null || kinds.Count == 0 || kinds.Contains(e.Kind)) && (seat < 0 || e.Seats.Count == 0 || e.Seats.Contains(seat))).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"# Moments clés : {a.File.Id} ({Outcome(a)})");
        sb.AppendLine();
        sb.AppendLine($"Joueurs : {string.Join(" ; ", a.Seats.Select(s => s.Label))}.");
        sb.AppendLine("Une bataille regroupe les morts proches dans le temps (moins de 20 s d'écart) et dans l'espace ; elle n'est citée qu'à partir de 8 unités tuées, ou 4 ouvriers pour un raid.");
        sb.AppendLine("Lieu : une base est faite des bâtiments reliés de proche en proche à un Centre de gouvernement (ou à l'ancre de la carte) ; un bâtiment isolé en avant est un avant-poste. " +
                      "Hors des bases, le lieu est l'objectif neutre, l'avant-poste ou la base le plus proche ; directions comme sur la minicarte, nord en haut.");
        sb.AppendLine();
        foreach (var e in picked.Take(MaxEvents)) sb.AppendLine($"- {Clock(e.Tick)} [{e.Kind}] {e.Text}");
        if (picked.Count == 0) sb.AppendLine("- Aucun moment de ce type.");
        if (picked.Count > MaxEvents) sb.AppendLine($"- … {picked.Count - MaxEvents} de plus : filtrer par type ou par joueur.");
        return sb.ToString();
    }

    // Comparison --------------------------------------------------------------------------------

    /// <summary>The player against the enemy that did best (the winner, or else the one with the biggest army), or seats 0 and 1.</summary>
    public static (int A, int B)? DefaultPair(GameAnalysis a)
    {
        if (a.Seats.Count < 2) return null;
        int me = a.PlayerSeat >= 0 ? a.PlayerSeat : 0;
        return (me, Opponent(a, me));
    }

    /// <summary>The enemy of <paramref name="seat"/> that won, or else the one with the strongest army.</summary>
    private static int Opponent(GameAnalysis a, int seat)
    {
        var enemies = a.Seats.Where(s => s.Team != a.Seats[seat].Team).ToList();
        if (enemies.Count == 0) enemies = a.Seats.Where(s => s.Seat != seat).ToList();
        return enemies.OrderByDescending(s => s.Team == a.WinningTeam).ThenByDescending(s => a.Totals[s.Seat].PeakArmyValue).First().Seat;
    }

    public sealed record Finding(double Weight, string Text);

    public static string Compare(GameAnalysis a, int seatA, int seatB)
    {
        if (a.Seats.Count < 2) throw new AnalysisException("Il faut au moins deux joueurs pour comparer.");
        foreach (int s in new[] { seatA, seatB })
            if (s >= a.Seats.Count) throw new AnalysisException($"Pas de joueur {s} : les sièges vont de 0 à {a.Seats.Count - 1}.");
        if (seatA < 0) seatA = a.PlayerSeat >= 0 ? a.PlayerSeat : 0;
        if (seatB < 0) seatB = Opponent(a, seatA);
        if (seatA == seatB) throw new AnalysisException("Il faut deux joueurs différents.");
        var sa = a.Seats[seatA];
        var sb2 = a.Seats[seatB];
        var sb = new StringBuilder();
        sb.AppendLine($"# {sa.Label} contre {sb2.Label}");
        sb.AppendLine();
        sb.AppendLine($"Partie {a.File.Id}, {Outcome(a)}. Chaque case : {sa.Short} contre {sb2.Short}, en moyenne sur la période.");
        sb.AppendLine();
        sb.AppendLine("| période | ouvriers | armée (unités) | valeur armée | récolte/min | stock N+M+C | tourelles | pertes (unités) |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var (from, to) in Phases(a))
        {
            var rows = a.Minutes.Where(m => m.Tick >= from && m.Tick <= to).ToList();
            string Avg(Func<PlayerSample, int> f) => $"{Number((long)rows.Average(m => f(m.Players[seatA])))} contre {Number((long)rows.Average(m => f(m.Players[seatB])))}";
            var first = rows[0];
            var end = rows[^1];
            double minutes = System.Math.Max(1, end.Tick - first.Tick) / (double)TicksPerMinute;
            string rate = rows.Count < 2 ? "-" : $"{Number((long)((end.Players[seatA].Gathered - first.Players[seatA].Gathered) / minutes))} contre {Number((long)((end.Players[seatB].Gathered - first.Players[seatB].Gathered) / minutes))}";
            string losses = $"{end.Players[seatA].Losses - first.Players[seatA].Losses} contre {end.Players[seatB].Losses - first.Players[seatB].Losses}";
            sb.AppendLine($"| {Clock(from)} à {Clock(to)} | {Avg(p => p.Workers)} | {Avg(p => p.Army)} | {Avg(p => p.ArmyValue)} | {rate} | {Avg(p => p.Bank)} | {Avg(p => p.Towers)} | {losses} |");
        }
        sb.AppendLine();
        sb.AppendLine("## Les écarts, du plus lourd au plus léger");
        sb.AppendLine();
        int i = 1;
        foreach (var f in Findings(a, seatA, seatB)) sb.AppendLine($"{i++}. {f.Text}");
        return sb.ToString();
    }

    /// <summary>Ten-minute periods, the last one stretched to the end (a lone last minute would say nothing).</summary>
    private static IEnumerable<(int From, int To)> Phases(GameAnalysis a)
    {
        int end = a.FinalTick;
        int phase = 10 * TicksPerMinute;
        for (int from = 0; from < end; from += phase)
        {
            int to = from + phase;
            if (end - to < 3 * TicksPerMinute) { yield return (from, end); yield break; }
            yield return (from, to);
        }
    }

    /// <summary>
    /// The gaps between two players that can explain the outcome, the heaviest first. Each is a figure the player can act
    /// on; the weight only orders them (about 1 for a gap that matters, 5 and more for a decisive one) and is never shown.
    /// </summary>
    public static IReadOnlyList<Finding> Findings(GameAnalysis a, int seatA, int seatB)
    {
        var list = new List<Finding>();
        string A = a.Seats[seatA].Short, B = a.Seats[seatB].Short;
        var ta = a.Totals[seatA];
        var tb = a.Totals[seatB];
        // While both play, from minute 5 on: before, nobody has an army and every ratio is noise.
        var both = a.Minutes.Where(m => !m.Players[seatA].Defeated && !m.Players[seatB].Defeated).ToList();
        if (both.Count == 0) both = [a.Minutes[0]];
        var rows = both.Where(m => m.Tick >= 5 * TicksPerMinute).ToList();
        if (rows.Count == 0) rows = both;
        var end = both[^1];
        var ea = end.Players[seatA];
        var eb = end.Players[seatB];
        string span = $"de {Clock(rows[0].Tick)} à {Clock(rows[^1].Tick)}";
        double Avg(Func<PlayerSample, int> f, int seat) => rows.Average(m => f(m.Players[seat]));

        double armyA = Avg(p => p.ArmyValue, seatA), armyB = Avg(p => p.ArmyValue, seatB);
        if (armyA > 0 || armyB > 0)
        {
            double ratio = Ratio(armyA, armyB);
            string detail = $"{Decimal(Avg(p => p.Army, seatA))} unités pour une valeur de {Number((long)armyA)} chez {A}, {Decimal(Avg(p => p.Army, seatB))} unités pour {Number((long)armyB)} chez {B}";
            list.Add(ratio >= 1.3
                ? new(ratio * 3, $"Armée : celle de {Smaller(armyA, armyB, A, B)} était en moyenne {Times(ratio)} plus petite {span} ({detail}).")
                : new(0.5, $"Armée : de taille comparable {span} ({detail})."));
        }
        double workersA = Avg(p => p.Workers, seatA), workersB = Avg(p => p.Workers, seatB);
        double gatherA = ea.Gathered, gatherB = eb.Gathered;
        if (gatherA > 0 && gatherB > 0)
        {
            double ratio = System.Math.Max(Ratio(gatherA, gatherB), Ratio(workersA, workersB));
            string detail = $"{Decimal(workersA)} ouvriers en moyenne chez {A} contre {Decimal(workersB)} chez {B} ; récolte totale à {Clock(end.Tick)} : {Number((long)gatherA)} contre {Number((long)gatherB)}";
            list.Add(ratio >= 1.1
                ? new(ratio * 1.5, $"Économie : avantage à {((workersA - workersB) / System.Math.Max(1, System.Math.Max(workersA, workersB)) + (gatherA - gatherB) / System.Math.Max(gatherA, gatherB) > 0 ? A : B)} ({detail}).")
                : new(0.4, $"Économie : comparable ({detail})."));
        }
        long bankA = ta.Seconds == 0 ? 0 : ta.BankSeconds / ta.Seconds, bankB = tb.Seconds == 0 ? 0 : tb.BankSeconds / tb.Seconds;
        if (System.Math.Max(bankA, bankB) >= 800)
            list.Add(new((Ratio(bankA, bankB) - 1) * 3 * System.Math.Min(4, System.Math.Max(bankA, bankB) / 1500.0),
                $"Ressources qui dorment, surtout chez {(bankA >= bankB ? A : B)} : en moyenne {Number(bankA)} en stock chez {A} contre {Number(bankB)} chez {B} (nourriture, matériaux et crédits) ; à {Clock(end.Tick)}, {Stock(ea)} chez {A}, {Stock(eb)} chez {B}."));
        if (ta.ArmyProducerSeconds > 0 && tb.ArmyProducerSeconds > 0)
        {
            int idleA = (int)(ta.ArmyProducerIdleSeconds * 100 / ta.ArmyProducerSeconds), idleB = (int)(tb.ArmyProducerIdleSeconds * 100 / tb.ArmyProducerSeconds);
            if (System.Math.Abs(idleA - idleB) >= 10)
                list.Add(new(System.Math.Abs(idleA - idleB) / 10.0, $"Production militaire à l'arrêt : les casernes et usines de {A} n'avaient rien en production {idleA} % du temps, contre {idleB} % chez {B}."));
        }
        else if (ta.ArmyProducerSeconds == 0 != (tb.ArmyProducerSeconds == 0))
            list.Add(new(4, $"Production militaire : {(ta.ArmyProducerSeconds == 0 ? A : B)} n'a jamais eu de caserne ni d'usine."));
        if (ta.WorkerSeconds > 0 && tb.WorkerSeconds > 0)
        {
            int idleA = (int)(ta.IdleWorkerSeconds * 100 / ta.WorkerSeconds), idleB = (int)(tb.IdleWorkerSeconds * 100 / tb.WorkerSeconds);
            if (System.Math.Max(idleA, idleB) >= 8 && System.Math.Abs(idleA - idleB) >= 4)
                list.Add(new(System.Math.Abs(idleA - idleB) / 8.0, $"Ouvriers inactifs : {idleA} % du temps des ouvriers chez {A} ({Decimal((double)ta.IdleWorkerSeconds / System.Math.Max(1, ta.Seconds))} en moyenne), {idleB} % chez {B}."));
        }
        if (System.Math.Abs(ta.PopCappedSeconds - tb.PopCappedSeconds) >= 60)
            list.Add(new(System.Math.Abs(ta.PopCappedSeconds - tb.PopCappedSeconds) / 120.0,
                $"Population pleine : production bloquée faute de logements pendant {Duration(ta.PopCappedSeconds * Simulation.TicksPerSecond)} chez {A}, {Duration(tb.PopCappedSeconds * Simulation.TicksPerSecond)} chez {B}."));
        if (System.Math.Abs(ea.Techs - eb.Techs) >= 3)
            list.Add(new(System.Math.Abs(ea.Techs - eb.Techs) / 3.0, $"Recherche : {ea.Techs} technologies chez {A} contre {eb.Techs} chez {B} à {Clock(end.Tick)}."));
        if (ta.Spent > 0 && tb.Spent > 0)
        {
            int shareA = (int)(ta.SpentArmy * 100 / ta.Spent), shareB = (int)(tb.SpentArmy * 100 / tb.Spent);
            if (System.Math.Abs(shareA - shareB) >= 10)
                list.Add(new(System.Math.Abs(shareA - shareB) / 10.0, $"Dépenses : l'armée a pris {shareA} % de ce que {A} a produit, contre {shareB} % chez {B}. {Split(ta, A)} ; {Split(tb, B)}."));
        }
        if (ea.Kills + ea.Losses > 0)
        {
            double trade = (ea.Kills + 1.0) / (ea.Losses + 1.0);
            list.Add(new(System.Math.Abs(System.Math.Log(trade)) * 2,
                $"Échanges : à {Clock(end.Tick)}, {A} avait tué {ea.Kills} unités et en avait perdu {ea.Losses} ; {B} en avait tué {eb.Kills} et perdu {eb.Losses}."));
        }
        if (ta.FirstArmyTick >= 0 && tb.FirstArmyTick >= 0 && System.Math.Abs(ta.FirstArmyTick - tb.FirstArmyTick) >= TicksPerMinute)
            list.Add(new(System.Math.Abs(ta.FirstArmyTick - tb.FirstArmyTick) / (2.0 * TicksPerMinute),
                $"Première unité militaire : {Clock(ta.FirstArmyTick)} chez {A}, {Clock(tb.FirstArmyTick)} chez {B}."));
        double towersA = Avg(p => p.Towers, seatA), towersB = Avg(p => p.Towers, seatB);
        if (System.Math.Abs(towersA - towersB) >= 1)
            list.Add(new(0.4, $"Défenses : {Decimal(towersA)} tourelles en moyenne chez {A}, {Decimal(towersB)} chez {B} (première à {When(ta.FirstTowerTick)} contre {When(tb.FirstTowerTick)})."));
        return list.OrderByDescending(f => f.Weight).ToList();
    }

    private static string Split(PlayerTotals t, string who) =>
        $"{who} : ouvriers {Percent(t.SpentWorkers, t.Spent)}, armée {Percent(t.SpentArmy, t.Spent)}, autres unités {Percent(t.SpentOtherUnits, t.Spent)}, bâtiments {Percent(t.SpentBuildings, t.Spent)}, recherche {Percent(t.SpentResearch, t.Spent)}";
    private static string Stock(PlayerSample p) => $"N {Number(p.Food)}, M {Number(p.Materials)}, C {Number(p.Credits)}";
    private static double Ratio(double x, double y) => System.Math.Max(x, y) / System.Math.Max(1, System.Math.Min(x, y));
    private static string Times(double ratio) => ratio >= 10 ? "plus de 10 fois" : $"{Decimal(ratio)} fois";
    private static string Smaller(double x, double y, string a, string b) => x < y ? a : b;
}

