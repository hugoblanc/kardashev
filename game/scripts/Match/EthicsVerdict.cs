using System.Linq;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Match;

public enum EthicsLean : byte { Pragmatic, Virtuous, Predatory }

/// <summary>
/// Short end-of-match judgement of a civilisation: its tagged choices (technologies, decrees),
/// its share of clean energy at the end and its share of the warming. No score is hidden from the player:
/// <see cref="Reason"/> lists every term.
/// </summary>
public sealed record EthicsVerdict(EthicsLean Lean, int Virtuous, int Predatory, int CleanPercent, int Responsibility, double EmittedDeg)
{
    /// <summary>Warming below this is too small to blame anyone for, whatever the share.</summary>
    private const double NegligibleDeg = 0.02;

    public static EthicsVerdict For(MatchStats stats, int player)
    {
        int virtuous = stats.Choices.Count(c => c.Player == player && c.Tag == EthicsTag.Virtuous);
        int predatory = stats.Choices.Count(c => c.Player == player && c.Tag == EthicsTag.Predatory);
        var samples = stats.Of(player);
        // The last sample of a defeated player is empty: judge the civilisation as it stood before its fall.
        var last = samples.LastOrDefault(s => s.EnergyProduced > 0);
        int clean = last.CleanPercent;
        int blame = samples.Count > 0 ? samples[^1].Responsibility : 0;
        double emitted = samples.Count > 0 ? samples[^1].EmittedDeg : 0;

        int score = virtuous - predatory;
        if (clean >= 50) score++;
        if (emitted >= NegligibleDeg && blame >= 60) score--;
        var lean = score >= 1 ? EthicsLean.Virtuous : score <= -1 ? EthicsLean.Predatory : EthicsLean.Pragmatic;
        return new EthicsVerdict(lean, virtuous, predatory, clean, blame, emitted);
    }

    public string Title => Lean switch
    {
        EthicsLean.Virtuous => "Civilisation vertueuse",
        EthicsLean.Predatory => "Civilisation prédatrice",
        _ => "Civilisation pragmatique",
    };

    public string Reason =>
        $"{Plural(Virtuous, "choix vertueux", "choix vertueux")}, {Plural(Predatory, "choix prédateur", "choix prédateurs")}\n" +
        $"{CleanPercent} % d'énergie propre en fin de partie\n" +
        (EmittedDeg < NegligibleDeg
            ? "Réchauffement causé : négligeable"
            : $"{Responsibility} % du réchauffement (+{Ui.Texts.Number(EmittedDeg, "0.00")} °C)");

    private static string Plural(int n, string one, string many) => $"{n} {(n > 1 ? many : one)}";
}
