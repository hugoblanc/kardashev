using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Kardashev.Analysis.Mcp;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Kardashev.Analysis.Tests;

/// <summary>
/// The server only reads: no tool writes a file, the code has no call that writes or reaches the network, and the real
/// server, started over stdio as Claude starts it, says so in the annotations of its tools.
/// </summary>
[Collection(RecordedMatch.Collection)]
public sealed class ReadOnlyTests(RecordedMatch match)
{
    /// <summary>Every file under the folder with its size, date and content: any write would change it.</summary>
    private static string State(string folder) => string.Join("\n",
        Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(path =>
        {
            var info = new FileInfo(path);
            return info.Exists
                ? $"{path} {info.Length} {info.LastWriteTimeUtc.Ticks} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))}"
                : $"{path} (dossier) {Directory.GetLastWriteTimeUtc(path).Ticks}";
        }));

    [Fact]
    public void No_tool_writes_in_the_replays_folder()
    {
        string folder = Directory.CreateTempSubdirectory("kardashev-analyse-").FullName;
        try
        {
            File.Copy(match.Path, Path.Combine(folder, RecordedMatch.Id + GameLibrary.Extension));
            File.Copy(match.Path, Path.Combine(folder, GameLibrary.LatestId + GameLibrary.Extension));
            string before = State(folder);
            var tools = new AnalysisTools(new AnalysisCache(new GameLibrary(folder)));
            tools.ListGames();
            tools.GameSummary();
            tools.GameTimeline(RecordedMatch.Id, step_minutes: 2, players: [1]);
            tools.GameEvents(RecordedMatch.Id, ["bataille"], 0);
            tools.ComparePlayers(RecordedMatch.Id);
            tools.ListGames();
            Assert.Equal(before, State(folder));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    /// <summary>The project's own code (the game's libraries it calls are read-only here: it never saves).</summary>
    private static IEnumerable<(string File, string Text)> Sources()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "Kardashev.slnx"))) dir = Path.GetDirectoryName(dir)!;
        foreach (var file in Directory.EnumerateFiles(Path.Combine(dir, "src", "Analysis.Mcp"), "*.cs", SearchOption.AllDirectories))
            if (!file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                yield return (Path.GetFileName(file), File.ReadAllText(file));
    }

    /// <summary>
    /// A guard on the server's own code (src/Analysis.Mcp), not a proof: it catches a write, a process or a connection
    /// added there by mistake. The libraries it links (src/Net holds a WebSocket client and the update download) are
    /// safe because no tool reaches them, which the state test above and the stdio test below check from outside.
    /// </summary>
    [Fact]
    public void The_code_has_no_call_that_writes_runs_or_connects()
    {
        var forbidden = new Regex(
            @"File\.(Write|Append|Create|Delete|Move|Copy|Replace|Open\b|OpenWrite|OpenHandle|SetAttributes|SetLastWriteTime)|Directory\.(Create|Delete|Move)|FileMode\.(Create|CreateNew|Append|Truncate|OpenOrCreate)" +
            @"|\.(Delete|Create)\(\)|\.(MoveTo|CopyTo)\(|Path\.GetTemp|RandomAccess\.Write" +
            @"|FileAccess\.(Write|ReadWrite)|StreamWriter|\.Save\(|\.Write\(\s*(stream|file)|Process\.Start|ProcessStartInfo|HttpClient|WebClient|Socket|TcpClient|UdpClient|Dns\.|WebSocket|Assembly\.Load",
            RegexOptions.CultureInvariant);
        var found = Sources().SelectMany(s => s.Text.Split('\n').Select((line, i) => (s.File, Line: i + 1, Text: line.Trim())))
            .Where(l => !l.Text.StartsWith("//") && !l.Text.StartsWith("///") && forbidden.IsMatch(l.Text))
            .Select(l => $"{l.File}:{l.Line} {l.Text}").ToList();
        Assert.True(found.Count == 0, "Écriture, exécution ou réseau dans src/Analysis.Mcp :\n" + string.Join("\n", found));
        // The file is opened for reading and shared, so the game can still write or delete it meanwhile.
        Assert.Contains(Sources(), s => Regex.IsMatch(s.Text, @"FileAccess\.Read,\s*FileShare\.ReadWrite\s*\|\s*FileShare\.Delete"));
    }

    [Fact]
    public async Task The_real_server_answers_over_stdio_with_read_only_tools()
    {
        string server = Path.Combine(AppContext.BaseDirectory, "kardashev-analyse.dll");
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "kardashev-analyse",
            // dotnet test names its own host: the test needs no dotnet on the PATH.
            Command = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            Arguments = [server, "--replays", match.Folder],
        });
        await using var client = await McpClient.CreateAsync(transport);
        Assert.Equal("kardashev-analyse", client.ServerInfo?.Name);
        Assert.Contains("ne modifie aucun fichier", client.ServerInstructions);
        var tools = await client.ListToolsAsync();
        Assert.Equal(["compare_players", "game_events", "game_summary", "game_timeline", "list_games"], tools.Select(t => t.Name).Order(StringComparer.Ordinal));
        foreach (var tool in tools)
        {
            var hints = tool.ProtocolTool.Annotations!;
            Assert.Equal((true, false, false), (hints.ReadOnlyHint, hints.DestructiveHint, hints.OpenWorldHint));
        }
        var list = await client.CallToolAsync("list_games", new Dictionary<string, object?>());
        Assert.Contains(RecordedMatch.Id, list.Content.OfType<TextContentBlock>().Single().Text);
        var refused = await client.CallToolAsync("game_summary", new Dictionary<string, object?> { ["game"] = "../../etc/passwd" });
        Assert.True(refused.IsError);
        Assert.Contains("n'est pas un identifiant de partie", refused.Content.OfType<TextContentBlock>().Single().Text);
        var summary = await client.CallToolAsync("game_summary", new Dictionary<string, object?> { ["game"] = RecordedMatch.Id });
        Assert.NotEqual(true, summary.IsError);
        Assert.Contains("Ce qui a fait la différence", summary.Content.OfType<TextContentBlock>().Single().Text);
    }
}
