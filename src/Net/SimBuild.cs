using System.Reflection;
using Kardashev.Sim;

namespace Kardashev.Net;

/// <summary>
/// Identifies the compiled simulation code: the informational version of the Sim assembly, set by
/// src/Sim/Version.props (the release tag, or the commit followed by "-dev"). Same content but different rules would desync, so the lobby compares it.
/// </summary>
public static class SimBuild
{
    public static string Current { get; } =
        typeof(Simulation).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
}
