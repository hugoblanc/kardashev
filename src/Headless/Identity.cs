using System.Text.Json;
using Kardashev.Net;
using Kardashev.Net.Update;
using Kardashev.Sim.Content;

namespace Kardashev.Headless;

/// <summary>
/// --identity: what the online list compares (protocol, content fingerprint, version) and the build number, as JSON.
/// The release workflow writes it into latest.json, so the manifest says which games can play together.
/// </summary>
public static class Identity
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("identity");

    public static int Run()
    {
        var info = new Dictionary<string, object>
        {
            ["protocol"] = Kardashev.Net.Protocol.MessageCodec.ProtocolVersion,
            ["content"] = ContentFingerprint.Compute(GameContent.CreateDefault()),
            ["simBuild"] = SimBuild.Current,
            ["build"] = BuildInfo.Current.Build,
        };
        Console.WriteLine(JsonSerializer.Serialize(info));
        return 0;
    }
}
