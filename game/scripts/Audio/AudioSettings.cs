using System;
using Godot;

namespace Kardashev.Client.Audio;

/// <summary>The three volume controls of the game. Music and Effects both feed Master.</summary>
public enum AudioBus { Master, Music, Effects }

/// <summary>
/// Volume settings: creates the Music and Effects buses, applies and remembers the player's volumes
/// (user://audio.cfg). This is the whole API a settings screen needs:
/// <c>AudioSettings.GetVolume(AudioBus.Music)</c> to place a slider, <c>AudioSettings.SetVolume(AudioBus.Music, 0.5f)</c>
/// when it moves (linear 0..1, 0 mutes, saved at once).
/// </summary>
public static class AudioSettings
{
    private const string FilePath = "user://audio.cfg";
    private const string Section = "volume";

    /// <summary>Linear volumes on a fresh install: music a step under the effects, so orders and alerts stay clear.</summary>
    public static float DefaultVolume(AudioBus bus) => bus switch
    {
        AudioBus.Master => 0.8f,
        AudioBus.Music => 0.55f,
        _ => 0.85f,
    };

    /// <summary>Raised after a volume changes (bus, new linear value), for a screen that shows it elsewhere.</summary>
    public static event Action<AudioBus, float>? VolumeChanged;

    private static readonly float[] Volumes = [DefaultVolume(AudioBus.Master), DefaultVolume(AudioBus.Music), DefaultVolume(AudioBus.Effects)];
    private static bool _ready;

    /// <summary>False in automated runs (set by Main before any sound): default volumes, user://audio.cfg neither read nor written.</summary>
    public static bool Persist { get; set; } = true;

    public static string BusName(AudioBus bus) => bus switch
    {
        AudioBus.Master => "Master",
        AudioBus.Music => "Music",
        _ => "Effects",
    };

    /// <summary>Idempotent: creates the buses if needed, then loads and applies the saved volumes.</summary>
    public static void EnsureReady()
    {
        if (_ready) return;
        _ready = true;
        foreach (var bus in new[] { AudioBus.Music, AudioBus.Effects })
        {
            if (AudioServer.GetBusIndex(BusName(bus)) >= 0) continue;
            int i = AudioServer.BusCount;
            AudioServer.AddBus(i);
            AudioServer.SetBusName(i, BusName(bus));
            AudioServer.SetBusSend(i, BusName(AudioBus.Master));
        }
        // Safety net for the worst pile-up (two buildings blowing up under an artillery barrage): never clip the output.
        int master = AudioServer.GetBusIndex(BusName(AudioBus.Master));
        bool hasLimiter = false;
        for (int e = 0; e < AudioServer.GetBusEffectCount(master); e++) hasLimiter |= AudioServer.GetBusEffect(master, e) is AudioEffectHardLimiter;
        if (!hasLimiter) AudioServer.AddBusEffect(master, new AudioEffectHardLimiter { CeilingDb = -0.5f });
        var cfg = new ConfigFile();
        bool loaded = Persist && cfg.Load(FilePath) == Error.Ok;
        foreach (AudioBus bus in Enum.GetValues<AudioBus>())
        {
            float v = loaded ? (float)cfg.GetValue(Section, BusName(bus), DefaultVolume(bus)).AsDouble() : DefaultVolume(bus);
            Volumes[(int)bus] = Mathf.Clamp(v, 0f, 1f);
            Apply(bus);
        }
    }

    public static float GetVolume(AudioBus bus)
    {
        EnsureReady();
        return Volumes[(int)bus];
    }

    /// <summary>Sets a bus volume (linear 0..1, clamped; 0 mutes the bus) and saves it.</summary>
    public static void SetVolume(AudioBus bus, float linear)
    {
        EnsureReady();
        linear = Mathf.Clamp(linear, 0f, 1f);
        if (Mathf.IsEqualApprox(Volumes[(int)bus], linear)) return;
        Volumes[(int)bus] = linear;
        Apply(bus);
        Save();
        VolumeChanged?.Invoke(bus, linear);
    }

    /// <summary>Automated runs (agents' tests) play their sounds into a muted Master, so they stay silent.</summary>
    public static bool Silent
    {
        get => _silent;
        set { _silent = value; Apply(AudioBus.Master); }
    }
    private static bool _silent;

    private static void Apply(AudioBus bus)
    {
        int i = AudioServer.GetBusIndex(BusName(bus));
        if (i < 0) return;
        float v = Volumes[(int)bus];
        AudioServer.SetBusMute(i, v <= 0.001f || (_silent && bus == AudioBus.Master));
        // Squared: a slider feels even with a squared gain, a raw linear one does everything in its first quarter.
        AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Mathf.Max(v * v, 1e-4f)));
    }

    private static void Save()
    {
        if (!Persist) return;
        var cfg = new ConfigFile();
        foreach (AudioBus bus in Enum.GetValues<AudioBus>()) cfg.SetValue(Section, BusName(bus), Volumes[(int)bus]);
        var err = cfg.Save(FilePath);
        if (err != Error.Ok) GD.PushWarning($"Réglages audio non enregistrés : {err}");
    }
}
