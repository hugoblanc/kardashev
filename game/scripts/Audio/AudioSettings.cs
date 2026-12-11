using System;
using System.Linq;
using Godot;

namespace Kardashev.Client.Audio;

/// <summary>
/// The volume controls of the game, one bus each, all feeding Master: music, sounds of the map (fights, harvest,
/// building sites), unit voices and announcements, interface and alerts, ambience of the map.
/// </summary>
public enum AudioBus { Master, Music, Effects, Voices, Interface, Ambience }

/// <summary>
/// Volume settings: creates the buses, applies and remembers the player's volumes
/// (user://audio.cfg). This is the whole API a settings screen needs:
/// <c>AudioSettings.GetVolume(AudioBus.Music)</c> to place a slider, <c>AudioSettings.SetVolume(AudioBus.Music, 0.5f)</c>
/// when it moves (linear 0..1, 0 mutes, saved at once).
/// </summary>
public static class AudioSettings
{
    private const string FilePath = "user://audio.cfg";
    private const string Section = "volume";

    public static readonly AudioBus[] Buses = Enum.GetValues<AudioBus>();

    /// <summary>Linear volumes on a fresh install: music and ambience a step under the rest, so orders and alerts stay clear.</summary>
    public static float DefaultVolume(AudioBus bus) => bus switch
    {
        AudioBus.Master => 0.8f,
        AudioBus.Music => 0.5f,
        AudioBus.Ambience => 0.7f,
        _ => 0.85f,
    };

    /// <summary>Raised after a volume changes (bus, new linear value), for a screen that shows it elsewhere.</summary>
    public static event Action<AudioBus, float>? VolumeChanged;

    private static readonly float[] Volumes = Buses.Select(DefaultVolume).ToArray();
    /// <summary>Temporary attenuation of a bus (dB, 0 or below) on top of the player's volume: the map ducks under an alert.</summary>
    private static readonly float[] Ducks = new float[Buses.Length];
    private static bool _ready;

    /// <summary>False in automated runs (set by Main before any sound): default volumes, user://audio.cfg neither read nor written.</summary>
    public static bool Persist { get; set; } = true;

    public static string BusName(AudioBus bus) => bus.ToString();

    /// <summary>
    /// Units and announcer speak the player's nation's language (English for the United States, Mandarin for China)
    /// instead of French. Off by default, Hugo's decision of 11/12: only French players for now. Saved in audio.cfg.
    /// </summary>
    public static bool NationVoices
    {
        get { EnsureReady(); return _nationVoices; }
        set { EnsureReady(); _nationVoices = value; AudioCatalog.ClearNationVoices(); Save(); }
    }
    private static bool _nationVoices;

    /// <summary>How often units answer selections and orders (<see cref="UnitVoiceGate"/>); the announcements are not concerned. Saved in audio.cfg.</summary>
    public static UnitVoiceMode UnitVoices
    {
        get { EnsureReady(); return _unitVoices; }
        set { EnsureReady(); _unitVoices = value; Save(); }
    }
    private static UnitVoiceMode _unitVoices = UnitVoiceMode.Reduced;

    /// <summary>Idempotent: creates the buses if needed, then loads and applies the saved volumes.</summary>
    public static void EnsureReady()
    {
        if (_ready) return;
        _ready = true;
        foreach (var bus in Buses.Skip(1))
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
        foreach (AudioBus bus in Buses)
        {
            float v = loaded ? (float)cfg.GetValue(Section, BusName(bus), DefaultVolume(bus)).AsDouble() : DefaultVolume(bus);
            Volumes[(int)bus] = Mathf.Clamp(v, 0f, 1f);
            Apply(bus);
        }
        _nationVoices = loaded && cfg.GetValue("voices", "nation", false).AsBool();
        string units = loaded ? cfg.GetValue("voices", "units", "").AsString() : "";
        _unitVoices = Enum.TryParse<UnitVoiceMode>(units, out var mode) && Enum.IsDefined(mode) ? mode : UnitVoiceMode.Reduced;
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

    /// <summary>Lowers a bus by <paramref name="db"/> (0 restores it) without touching the player's setting.</summary>
    public static void SetDuck(AudioBus bus, float db)
    {
        db = Mathf.Min(db, 0f);
        if (Mathf.IsEqualApprox(Ducks[(int)bus], db)) return;
        Ducks[(int)bus] = db;
        Apply(bus);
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
        AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Mathf.Max(v * v, 1e-4f)) + Ducks[(int)bus]);
    }

    private static void Save()
    {
        if (!Persist) return;
        var cfg = new ConfigFile();
        foreach (AudioBus bus in Buses) cfg.SetValue(Section, BusName(bus), Volumes[(int)bus]);
        cfg.SetValue("voices", "nation", _nationVoices);
        cfg.SetValue("voices", "units", _unitVoices.ToString());
        var err = cfg.Save(FilePath);
        if (err != Error.Ok) GD.PushWarning($"Réglages audio non enregistrés : {err}");
    }
}
