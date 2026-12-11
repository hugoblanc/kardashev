using System;
using System.IO;
using Kardashev.Analysis;
using Kardashev.Analysis.Mcp;
using Kardashev.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

// kardashev-analyse: the local MCP server (stdio) that analyses the archived matches of Kardashev for Claude.
// stdout carries the protocol only: everything else goes to stderr.
string? folder = null;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--replays" when i + 1 < args.Length:
            folder = args[++i];
            break;
        case "--version":
            Console.WriteLine(SimBuild.Current);
            return 0;
        case "--help" or "-h":
            Console.WriteLine("""
                kardashev-analyse : serveur MCP local (stdio) qui analyse les parties archivées de Kardashev.
                Il se lance depuis Claude Code ou Claude Desktop, pas à la main (voir docs/analyser-ses-parties.md).
                  --replays DOSSIER   dossier des parties, à la place de celui du jeu
                  --version           version du jeu que ce serveur sait rejouer
                """);
            return 0;
        default:
            Console.Error.WriteLine($"argument inconnu : {args[i]} (--help pour l'aide)");
            return 2;
    }
}

var library = new GameLibrary(folder ?? GameLibrary.DefaultFolder());
Console.Error.WriteLine($"kardashev-analyse {SimBuild.Current} : parties lues dans {library.Folder}{(Directory.Exists(library.Folder) ? "" : " (dossier absent pour l'instant)")}");

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
// The SDK logs every refused call (an McpException) as an unhandled exception with its stack: a refusal is not a fault.
builder.Logging.AddFilter("ModelContextProtocol", LogLevel.Critical);
builder.Services.AddSingleton(new AnalysisCache(library));
builder.Services
    .AddMcpServer(o =>
    {
        o.ServerInfo = new Implementation { Name = "kardashev-analyse", Version = SimBuild.Current };
        o.ServerInstructions = AnalysisTools.Instructions;
    })
    .WithStdioServerTransport()
    .WithTools<AnalysisTools>();
await builder.Build().RunAsync();
return 0;
