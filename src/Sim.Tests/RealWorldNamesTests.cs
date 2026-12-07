using System.Text.RegularExpressions;
using Kardashev.Sim.Content;
using Xunit;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Hugo's rule (2026-12-07): real people and companies appear only under a parody of their name,
/// two or three letters changed. The real names below live in tests only, never in player text.
/// Table and reasons: docs/design/rapport-noms-parodiques.md.
/// </summary>
public class RealWorldNamesTests
{
    private static readonly (string Real, string Parody)[] InGameParodies =
    [
        ("Elon Musk", RealWorldNames.UsaGeniusName),
        ("Wang Chuanfu", RealWorldNames.ChinaGeniusName),
    ];

    /// <summary>Real people and companies the design documents draw on (genies and the 30 scandal cases).</summary>
    private static readonly string[] RealNames =
    [
        "Elon Musk", "Wang Chuanfu", "Katalin Karik", "Zuckerberg", "Bernard Bigot", "Piketty", "Bocuse",
        "Ramanujan", "Nilekani", "Ritu Karidhal", "Marina Silva", "Kunle Afolayan", "Vandana Shiva",
        "Hassabis", "Wangari Maathai", "Yamanaka", "O'Neill", "Qian Xuesen", "Pan Jianwei", "Swaminathan",
        "Chico Mendes", "Abacha",
        "Volkswagen", "Deepwater Horizon", "BP", "Purdue", "OxyContin", "Boeing", "Exxon", "Facebook",
        "Cambridge Analytica", "Mossack Fonseca", "Apple", "Sanlu", "Ruihai", "Changsheng", "Evergrande",
        "Hengda", "Foxconn", "Servier", "Mediator", "Lafarge", "Monsanto", "Bayer", "Fujitsu", "Odebrecht",
        "Braskem", "Vale", "Satyam", "Shell", "TEPCO", "Deutsche Bank", "DWS", "NSO Group", "Pegasus",
        "WhatsApp", "SpaceX", "Starlink", "Tesla", "BYD",
    ];

    [Fact]
    public void Parodies_change_two_or_three_letters_of_the_real_name()
    {
        foreach (var (real, parody) in InGameParodies)
        {
            int distance = EditDistance(real.ToLowerInvariant(), parody.ToLowerInvariant());
            Assert.True(distance is >= 2 and <= 3, $"« {parody} » est à {distance} lettres de « {real} » (attendu 2 ou 3).");
        }
    }

    [Fact]
    public void No_real_name_appears_in_player_facing_text()
    {
        var root = DeterminismTests.FindRepoRoot();
        var literal = new Regex("\"(?:[^\"\\\\\\n]|\\\\.)*\"");
        var nameRegexes = RealNames.Select(n => (Name: n, Regex: new Regex($@"(?<![\p{{L}}]){Regex.Escape(n)}(?![\p{{L}}])"))).ToArray();
        var violations = new List<string>();
        foreach (var dir in new[] { Path.Combine(root, "src", "Sim"), Path.Combine(root, "game", "scripts") })
            foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                    foreach (Match m in literal.Matches(lines[i]))
                        foreach (var (name, regex) in nameRegexes)
                            if (regex.IsMatch(m.Value))
                                violations.Add($"{Path.GetFileName(file)}:{i + 1}: {name} dans {m.Value}");
            }
        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }

    private static int EditDistance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int diagonal = row[0];
            row[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int above = row[j];
                row[j] = System.Math.Min(System.Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }
        return row[b.Length];
    }
}
