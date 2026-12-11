using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Audio;

/// <summary>
/// Every sound of the game goes through here: interface, voices and alerts (<see cref="Play"/>), sounds placed
/// on the map (<see cref="PlayAt"/>) and the music. Lives for the whole session under Main.
/// Keeps the mix readable: per-cue voice limit and minimum interval, a voice limit per bus (one unit speaks at
/// a time), light random pitch and volume, no variant twice in a row, and alerts first: an alert takes the
/// place of a lesser sound when every player is busy, cuts a unit's line, and ducks the map for a moment.
/// Works the same without a sound card (headless, --audio-driver Dummy): players just mix into nothing.
/// </summary>
public sealed partial class AudioManager : Node
{
    public static AudioManager? Instance { get; private set; }

    private const int FlatVoices = 12, PositionalVoices = 32;
    /// <summary>How far an alert lowers the map, the ambience and the music, and for how long (seconds) before they come back.</summary>
    private const float DuckDb = -7f, DuckHold = 1.2f, DuckRelease = 1.0f;

    /// <summary>Most sounds of one bus at once, whatever the cue.</summary>
    public static int BusLimit(AudioBus bus) => bus switch
    {
        AudioBus.Voices => 1,
        AudioBus.Interface => 4,
        _ => PositionalVoices,
    };

    private readonly List<AudioStreamPlayer> _flat = new();
    private readonly List<AudioStreamPlayer3D> _positional = new();
    private readonly Dictionary<string, double> _lastStart = new();
    private readonly Dictionary<string, int> _lastVariant = new();
    private readonly Dictionary<Node, Cue> _cueOf = new();
    private readonly RandomNumberGenerator _rng = new();
    private MusicPlayer _music = null!;
    private double _duckUntil = -1;
    private float _duck;

    public MusicPlayer Music => _music;
    /// <summary>Sounds started since launch, by cue: lets the selftest check that events are heard.</summary>
    public Dictionary<string, int> Started { get; } = new();

    public override void _EnterTree() => Instance = this;

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    public override void _Ready()
    {
        AudioSettings.EnsureReady();
        ProcessMode = ProcessModeEnum.Always;
        string fx = AudioSettings.BusName(AudioBus.Effects);
        for (int i = 0; i < FlatVoices; i++)
        {
            var p = new AudioStreamPlayer { Bus = fx };
            AddChild(p);
            _flat.Add(p);
        }
        for (int i = 0; i < PositionalVoices; i++)
        {
            var p = new AudioStreamPlayer3D
            {
                Bus = fx,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                UnitSize = 9f,
                PanningStrength = 0.7f,
                DopplerTracking = AudioStreamPlayer3D.DopplerTrackingEnum.Disabled,
            };
            AddChild(p);
            _positional.Add(p);
        }
        _music = new MusicPlayer { Name = "Music" };
        AddChild(_music);
        // Every button of every screen clicks, without each screen having to ask.
        GetTree().NodeAdded += OnNodeAdded;
    }

    public override void _Process(double delta)
    {
        foreach (AudioBus bus in AudioSettings.Buses)
        {
            int i = AudioServer.GetBusIndex(AudioSettings.BusName(bus));
            if (i < 0) continue;
            float peak = Mathf.Max(AudioServer.GetBusPeakVolumeLeftDb(i, 0), AudioServer.GetBusPeakVolumeRightDb(i, 0));
            PeakDb[(int)bus] = Mathf.Max(PeakDb[(int)bus], peak);
        }
        float target = Now < _duckUntil ? DuckDb : 0f;
        _duck = Mathf.MoveToward(_duck, target, (float)delta * (target < _duck ? 60f : -DuckDb / DuckRelease));
        foreach (var bus in new[] { AudioBus.Effects, AudioBus.Ambience }) AudioSettings.SetDuck(bus, _duck);
        AudioSettings.SetDuck(AudioBus.Music, _duck * 0.6f);
    }

    /// <summary>Loudest output peak of each bus (dBFS) since the last <see cref="ResetPeaks"/>; about -200 when no sound card mixes.</summary>
    public float[] PeakDb { get; } = AudioSettings.Buses.Select(_ => -200f).ToArray();

    public void ResetPeaks() => System.Array.Fill(PeakDb, -200f);

    /// <summary>True while an alert holds the map down.</summary>
    public bool Ducking => _duck < 0f;

    private static double Now => Time.GetTicksMsec() / 1000.0;

    private void OnNodeAdded(Node node)
    {
        if (node is BaseButton button) button.Pressed += () => Play("ui_click");
    }

    /// <summary>
    /// A sound heard wherever the camera is (interface, voices, alerts). A voice speaks with the nation's own lines if it has some.
    /// <paramref name="speaker"/> (a unit's Id) keeps a unit line to that unit's character (<see cref="SpeakerFor"/>).
    /// </summary>
    public bool Play(string cueName, string? nation = null, int? speaker = null)
    {
        if (!Admit(cueName, nation, speaker, out var cue, out var stream)) return false;
        var p = Free(_flat) ?? Steal(cue);
        if (p == null) return false;
        Start(p, cue, stream);
        if (cue.Bus == AudioBus.Voices) LastVoice = (cue.Name, nation, stream, AudioCatalog.SpeakerOf(stream));
        return true;
    }

    /// <summary>The last line spoken: its cue, the nation it was asked for, the variant played and its character (for the selftest).</summary>
    public (string Cue, string? Nation, AudioStream Stream, string? Speaker)? LastVoice { get; private set; }

    /// <summary>
    /// The character a unit speaks with: its Id picks one of the cast heard for the cue (French, or the nation's with that
    /// setting). Always the same one, since the cues of a family share their cast in the same order. Null without a cast.
    /// </summary>
    public static string? SpeakerFor(Cue cue, string? nation, int unitId)
    {
        var cast = AudioCatalog.Streams(cue, nation).Select(AudioCatalog.SpeakerOf).OfType<string>().Distinct().ToList();
        return cast.Count == 0 ? null : cast[(int)((uint)unitId % (uint)cast.Count)];
    }

    /// <summary>A sound at a point of the map, fading with distance from the listener. The caller decides it may be heard (fog of war, screen).</summary>
    public bool PlayAt(string cueName, Vector3 position)
    {
        if (!Admit(cueName, null, null, out var cue, out var stream)) return false;
        var p = Free(_positional);
        if (p == null) return false;
        p.Position = position + new Vector3(0, 0.5f, 0);
        p.MaxDistance = cue.Range;
        Start(p, cue, stream);
        return true;
    }

    /// <summary>
    /// Applies the cue's interval and voice limit and its bus limit, then picks a variant other than the last one,
    /// among the takes of the speaker's character when a unit speaks.
    /// </summary>
    private bool Admit(string cueName, string? nation, int? speaker, out Cue cue, out AudioStream stream)
    {
        stream = null!;
        cue = AudioCatalog.Get(cueName)!;
        if (cue == null) { GD.PushWarning($"Son inconnu : {cueName}"); return false; }
        if (_lastStart.TryGetValue(cue.Name, out var last) && Now - last < cue.MinInterval) return false;
        if (Voices(cue.Name) >= cue.MaxVoices) return false;
        var streams = AudioCatalog.Streams(cue, nation);
        if (streams.Length == 0) return false;
        string key = cue.Name;
        if (speaker is { } id && SpeakerFor(cue, nation, id) is { } who)
        {
            streams = streams.Where(s => AudioCatalog.SpeakerOf(s) == who).ToArray();
            key = $"{cue.Name}/{who}";
        }
        if (BusVoices(cue.Bus) >= BusLimit(cue.Bus) && !MakeRoom(cue)) return false;
        int k = _rng.RandiRange(0, streams.Length - 1);
        if (streams.Length > 1 && k == _lastVariant.GetValueOrDefault(key, -1)) k = (k + 1 + _rng.RandiRange(0, streams.Length - 2)) % streams.Length;
        _lastVariant[key] = k;
        stream = streams[k];
        return true;
    }

    /// <summary>A full bus lets an alert in by stopping its least important sound; the latest unit line replaces the one speaking.</summary>
    private bool MakeRoom(Cue cue)
    {
        var victim = _flat.Where(p => p.Playing && _cueOf.TryGetValue(p, out var c) && c.Bus == cue.Bus
                && (c.Priority < cue.Priority || c.Priority == CuePriority.Voice && cue.Priority == CuePriority.Voice))
            .OrderBy(p => _cueOf[p].Priority).FirstOrDefault();
        victim?.Stop();
        return victim != null;
    }

    /// <summary>Every flat player busy: an alert or a voice takes the one playing the least important sound.</summary>
    private AudioStreamPlayer? Steal(Cue cue)
    {
        if (cue.Priority == CuePriority.Normal) return null;
        var p = _flat.Where(p => _cueOf.TryGetValue(p, out var c) && c.Priority < cue.Priority).OrderBy(p => _cueOf[p].Priority).FirstOrDefault();
        p?.Stop();
        return p;
    }

    private void Start(Node player, Cue cue, AudioStream stream)
    {
        float pitch = 1f + _rng.RandfRange(-cue.PitchJitter, cue.PitchJitter);
        float db = cue.VolumeDb + _rng.RandfRange(-cue.VolumeJitterDb, cue.VolumeJitterDb);
        string bus = AudioSettings.BusName(cue.Bus);
        switch (player)
        {
            case AudioStreamPlayer p: p.Stream = stream; p.PitchScale = pitch; p.VolumeDb = db; p.Bus = bus; p.Play(); break;
            case AudioStreamPlayer3D p: p.Stream = stream; p.PitchScale = pitch; p.VolumeDb = db; p.Bus = bus; p.Play(); break;
        }
        _cueOf[player] = cue;
        _lastStart[cue.Name] = Now;
        Started[cue.Name] = Started.GetValueOrDefault(cue.Name) + 1;
        if (cue.Priority == CuePriority.Alert) _duckUntil = Now + DuckHold;
    }

    public int Voices(string cue) => Playing().Count(c => c.Name == cue);

    public int BusVoices(AudioBus bus) => Playing().Count(c => c.Bus == bus);

    private IEnumerable<Cue> Playing()
    {
        foreach (var p in _flat) if (p.Playing && _cueOf.TryGetValue(p, out var c)) yield return c;
        foreach (var p in _positional) if (p.Playing && _cueOf.TryGetValue(p, out var c)) yield return c;
    }

    private static T? Free<T>(List<T> pool) where T : Node
    {
        foreach (var p in pool)
            if (p is AudioStreamPlayer { Playing: false } or AudioStreamPlayer3D { Playing: false }) return p;
        return null;
    }
}
