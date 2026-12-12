using System.Text.RegularExpressions;
using Kardashev.Sim.Content;
using Xunit;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Hugo's rules: real names of people and countries live only in RealWorldNames.cs (2026-12-12: the real names, with
/// the parody table of 2026-12-07 kept beside them behind one switch); everywhere else in player text, none appears.
/// Parodies change two or three letters. Table and reasons: docs/design/rapport-noms-parodiques.md.
/// </summary>
public class RealWorldNamesTests
{
    private static readonly (string Real, string Parody)[] InGameParodies =
    [
        ("Elon Musk", RealWorldNames.Parody.UsaGeniusName),
        ("Wang Chuanfu", RealWorldNames.Parody.ChinaGeniusName),
        ("Aliko Dangote", RealWorldNames.Parody.NigeriaGeniusName),
        ("Sergueï Korolev", RealWorldNames.Parody.RussiaGeniusName),
        ("Bernard Bigot", RealWorldNames.Parody.FranceGeniusName),
        ("Mukesh Ambani", RealWorldNames.Parody.IndiaGeniusName),
        ("Hiroshi Ishiguro", RealWorldNames.Parody.JapanGeniusName),
        ("Marina Silva", RealWorldNames.Parody.BrazilGeniusName),
        ("Chung Ju-yung", RealWorldNames.Parody.SouthKoreaGeniusName),
        ("Yasir Al-Rumayyan", RealWorldNames.Parody.SaudiGeniusName),
    ];

    /// <summary>Real people and companies the design documents draw on (genies and the 30 scandal cases).</summary>
    private static readonly string[] RealNames =
    [
        "Elon Musk", "Elon", "Wang Chuanfu", "Karikó", "Pelé", "Zuckerberg", "Bernard Bigot", "Piketty", "Bocuse",
        "Ramanujan", "Nilekani", "Ritu Karidhal", "Marina Silva", "Kunle Afolayan", "Vandana Shiva",
        "Hassabis", "Wangari Maathai", "Yamanaka", "O'Neill", "Qian Xuesen", "Pan Jianwei", "Swaminathan",
        "Chico Mendes", "Abacha", "Aliko Dangote", "Dangote", "Korolev", "Mukesh Ambani", "Ambani", "Jio", "Ishiguro",
        "Chico Mendes", "Abacha", "Aliko Dangote", "Dangote", "Korolev", "Chung Ju-yung", "Hyundai",
        "Volkswagen", "Deepwater Horizon", "BP", "Purdue", "OxyContin", "Boeing", "Exxon", "ExxonMobil", "Facebook",
        "Cambridge Analytica", "Mossack Fonseca", "Apple", "Sanlu", "Ruihai", "Changsheng", "Evergrande",
        "Hengda", "Foxconn", "Servier", "Mediator", "Lafarge", "Monsanto", "Bayer", "Fujitsu", "Odebrecht",
        "Braskem", "Vale", "Satyam", "Shell", "TEPCO", "Deutsche Bank", "DWS", "NSO Group", "Pegasus",
        "WhatsApp", "SpaceX", "Starlink", "Tesla", "BYD", "Rumayyan", "Aramco",
    ];

    [Fact]
    public void Geniuses_carry_the_real_name_unless_the_parody_switch_is_on()
    {
        Assert.False(RealWorldNames.UseParodyNames);
        var c = GameContent.CreateDefault();
        Assert.Equal("Elon Musk", c.Geniuses["usa_genius"].Name);
        Assert.Equal("Wang Chuanfu", c.Geniuses["china_genius"].Name);
        Assert.Equal("Aliko Dangote", c.Geniuses["nigeria_genius"].Name);
        Assert.Equal("Sergueï Korolev", c.Geniuses["russia_genius"].Name);
        Assert.Equal("Bernard Bigot", c.Geniuses["france_genius"].Name);
        Assert.Equal("Mukesh Ambani", c.Geniuses["india_genius"].Name);
        Assert.Equal("Hiroshi Ishiguro", c.Geniuses["japan_genius"].Name);
        Assert.Equal("Marina Silva", c.Geniuses["brazil_genius"].Name);
        Assert.Equal("Chung Ju-yung", c.Geniuses["south_korea_genius"].Name);
        Assert.Equal("Yasir Al-Rumayyan", c.Geniuses["saudi_genius"].Name);
    }

    [Fact]
    public void Parodies_change_two_or_three_letters_of_the_real_name()
    {
        foreach (var (real, parody) in InGameParodies)
        {
            int distance = EditDistance(real.ToLowerInvariant(), parody.ToLowerInvariant());
            Assert.True(distance is >= 2 and <= 3, $"« {parody} » est à {distance} lettres de « {real} » (attendu 2 ou 3).");
        }
    }

    /// <summary>
    /// Reads whole files, minus comment lines, so multi-line strings, Godot scenes and export
    /// settings are covered too. Comments are not shown to the player.
    /// </summary>
    [Fact]
    public void No_real_name_appears_in_player_facing_text()
    {
        var root = DeterminismTests.FindRepoRoot();
        var comment = new Regex(@"^\s*(//|\*|/\*|;)");
        var nameRegexes = RealNames.Select(n => (Name: n, Regex: new Regex($@"(?<!\p{{L}}){Regex.Escape(n)}(?!\p{{L}})"))).ToArray();
        var violations = new List<string>();
        foreach (var file in PlayerFacingFiles(root))
        {
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                if (comment.IsMatch(lines[i])) continue;
                foreach (var (name, regex) in nameRegexes)
                    if (regex.IsMatch(lines[i]))
                        violations.Add($"{Path.GetRelativePath(root, file)}:{i + 1}: {name}");
            }
        }
        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }

    private static IEnumerable<string> PlayerFacingFiles(string root)
    {
        var sep = Path.DirectorySeparatorChar;
        bool Generated(string f) => f.Contains($"{sep}obj{sep}") || f.Contains($"{sep}bin{sep}") || f.Contains($"{sep}.godot{sep}");
        var code = new[] { Path.Combine(root, "src", "Sim"), Path.Combine(root, "game", "scripts") }
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories));
        var godot = new[] { "*.tscn", "*.tres", "*.godot", "*.cfg" }
            .SelectMany(p => Directory.EnumerateFiles(Path.Combine(root, "game"), p, SearchOption.AllDirectories));
        // RealWorldNames.cs is where the real names live, by design.
        return code.Concat(godot).Where(f => !Generated(f) && Path.GetFileName(f) != "RealWorldNames.cs");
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
