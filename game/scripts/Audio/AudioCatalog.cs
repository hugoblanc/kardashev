using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Audio;

/// <summary>
/// One sound of the game. <see cref="Sources"/> are file prefixes under res://assets/audio: every file
/// named prefix_N.ogg is a variant, picked at random. Synthesized files come from art/audio/build.sh,
/// CC0 files from game/assets/audio/cc0 (CREDITS.md).
/// </summary>
/// <param name="VolumeDb">Level of this cue relative to the others (files are all normalized to the same peak).</param>
/// <param name="MaxVoices">Never more copies of this cue at once: twenty rifles sound like four, not like noise.</param>
/// <param name="MinInterval">Seconds between two starts of this cue, so identical hits never stack in phase.</param>
/// <param name="PitchJitter">Random pitch spread (0.06 = up to 6 % up or down) so repeats never sound copied.</param>
/// <param name="Range">For positional cues: distance (tiles) at which the sound is no longer heard.</param>
public sealed record Cue(string Name, string[] Sources, AudioBus Bus, float VolumeDb, int MaxVoices, float MinInterval,
    float PitchJitter = 0.05f, float VolumeJitterDb = 0.75f, float Range = 40f);

public static class AudioCatalog
{
    public const string Root = "res://assets/audio";

    private static Cue Fx(string name, string source, float db, int voices, float interval, float pitch = 0.05f, float range = 40f) =>
        new(name, [source], AudioBus.Effects, db, voices, interval, pitch, 0.75f, range);

    public static readonly Cue[] All =
    [
        // Interface and orders (heard wherever the camera is)
        Fx("ui_click", "cc0/click", -8, 2, 0.04f, 0.04f),
        Fx("ack_worker", "sfx/ack_worker", -9, 1, 0.18f, 0.03f),
        Fx("ack_infantry", "sfx/ack_infantry", -14, 1, 0.18f, 0.03f),
        Fx("ack_tank", "sfx/ack_tank", -8, 1, 0.18f, 0.03f),
        Fx("ack_drone", "sfx/ack_drone", -12, 1, 0.18f, 0.03f),
        Fx("ack_artillery", "sfx/ack_artillery", -8, 1, 0.18f, 0.03f),
        Fx("ack_sniper", "sfx/ack_sniper", -12, 1, 0.18f, 0.03f),
        Fx("ack_medic", "sfx/ack_medic", -14, 1, 0.18f, 0.03f),
        Fx("ack_recon", "sfx/ack_recon", -10, 1, 0.18f, 0.03f),
        Fx("ack_antiair", "sfx/ack_antiair", -10, 1, 0.18f, 0.03f),
        Fx("build_place", "sfx/build_place", -7, 1, 0.1f),
        Fx("build_done", "sfx/build_done", -9, 1, 0.4f, 0f),
        Fx("unit_ready", "sfx/unit_ready", -12, 1, 0.35f, 0.02f),
        Fx("research_done", "sfx/research_done", -9, 1, 0.5f, 0f),
        // Alerts
        Fx("alert_attack", "sfx/alert_attack", -8, 1, 1f, 0f),
        Fx("alert_resources", "sfx/alert_resources", -12, 1, 1.2f, 0f),
        Fx("alert_population", "sfx/alert_resources", -14, 1, 15f, 0f),
        Fx("alert_genius", "sfx/alert_genius", -7, 1, 2f, 0f),
        Fx("alert_planetary", "sfx/alert_planetary", -5, 1, 2f, 0f),
        Fx("planetary_own", "sfx/planetary_own", -7, 1, 2f, 0f),
        Fx("alert_warning", "sfx/alert_warning", -10, 1, 8f, 0f),
        // On the map (positional, heard only in sight)
        Fx("harvest_wood", "cc0/impactWood_light", -15, 3, 0.12f, 0.08f, 30),
        Fx("harvest_ore", "cc0/impactMining", -17, 3, 0.12f, 0.08f, 30),
        Fx("harvest_farm", "sfx/harvest_farm", -14, 3, 0.12f, 0.08f, 30),
        Fx("shot_worker", "cc0/impactPunch_medium", -14, 3, 0.08f, 0.08f),
        Fx("shot_infantry", "sfx/shot_infantry", -9, 4, 0.05f, 0.07f),
        Fx("shot_tank", "sfx/shot_tank", -6, 3, 0.12f, 0.05f, 55),
        Fx("shot_artillery", "sfx/shot_artillery", -5, 3, 0.2f, 0.05f, 70),
        Fx("shot_drone", "sfx/shot_drone", -11, 3, 0.07f, 0.06f),
        Fx("shot_turret", "cc0/laserSmall", -10, 3, 0.08f, 0.05f),
        Fx("shot_sniper", "sfx/shot_sniper", -7, 3, 0.1f, 0.05f, 60),
        Fx("shot_recon", "sfx/shot_recon", -10, 3, 0.08f, 0.06f),
        Fx("shot_antiair", "sfx/shot_antiair", -8, 3, 0.08f, 0.05f, 50),
        Fx("heal", "sfx/heal", -16, 2, 0.25f, 0.04f, 30),
        Fx("impact_bullet", "sfx/impact_bullet", -18, 3, 0.06f, 0.1f, 30),
        Fx("impact_shell", "sfx/impact_shell", -8, 3, 0.12f, 0.06f, 55),
        Fx("death_soft", "cc0/impactSoft_heavy", -12, 3, 0.1f, 0.08f, 30),
        Fx("explosion_vehicle", "cc0/explosionCrunch", -6, 3, 0.1f, 0.06f, 55),
        Fx("explosion_building", "sfx/explosion_building", -3, 2, 0.3f, 0.05f, 70),
    ];

    private static readonly Dictionary<string, Cue> ByName = All.ToDictionary(c => c.Name);
    private static readonly Dictionary<string, AudioStream[]> Variants = new();
    private static Dictionary<string, List<string>>? _files;

    public static Cue? Get(string name) => ByName.GetValueOrDefault(name);

    /// <summary>The loaded variants of a cue; empty if its files are missing (the game stays silent, never crashes).</summary>
    public static AudioStream[] Streams(Cue cue)
    {
        if (Variants.TryGetValue(cue.Name, out var cached)) return cached;
        var streams = cue.Sources.SelectMany(VariantPaths).Select(Load).OfType<AudioStream>().ToArray();
        if (streams.Length == 0) GD.PushWarning($"Son {cue.Name} : aucun fichier sous {Root}/{string.Join(", ", cue.Sources)} (lancer art/audio/build.sh)");
        return Variants[cue.Name] = streams;
    }

    /// <summary>Loads an Ogg Vorbis file at runtime, like the .glb models: no Godot import step to keep in sync.</summary>
    public static AudioStream? Load(string path)
    {
        if (!FileAccess.FileExists(path)) return null;
        return AudioStreamOggVorbis.LoadFromFile(path);
    }

    /// <summary>Files named &lt;prefix&gt;_&lt;digits&gt;.ogg, sorted, for a prefix like "sfx/shot_tank".</summary>
    private static IEnumerable<string> VariantPaths(string prefix)
    {
        _files ??= ListFiles();
        string dir = prefix.Contains('/') ? prefix[..prefix.LastIndexOf('/')] : "";
        string stem = prefix[(prefix.LastIndexOf('/') + 1)..];
        if (!_files.TryGetValue(dir, out var names)) return [];
        return names.Where(n => n.StartsWith(stem + "_") && n.EndsWith(".ogg") && n[(stem.Length + 1)..^4].All(char.IsAsciiDigit))
            .Order().Select(n => $"{Root}/{dir}/{n}");
    }

    private static Dictionary<string, List<string>> ListFiles()
    {
        var files = new Dictionary<string, List<string>>();
        foreach (var dir in new[] { "sfx", "cc0", "music" })
            files[dir] = DirAccess.GetFilesAt($"{Root}/{dir}").ToList();
        return files;
    }
}
