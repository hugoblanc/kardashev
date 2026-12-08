using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Audio;

/// <summary>
/// Every sound of the game goes through here: interface and alert sounds (<see cref="Play"/>), sounds placed
/// on the map (<see cref="PlayAt"/>) and the music. Lives for the whole session under Main.
/// Keeps the mix readable: per-cue voice limit and minimum interval, light random pitch and volume.
/// Works the same without a sound card (headless, --audio-driver Dummy): players just mix into nothing.
/// </summary>
public sealed partial class AudioManager : Node
{
    public static AudioManager? Instance { get; private set; }

    private const int FlatVoices = 12, PositionalVoices = 32;

    private readonly List<AudioStreamPlayer> _flat = new();
    private readonly List<AudioStreamPlayer3D> _positional = new();
    private readonly Dictionary<string, double> _lastStart = new();
    private readonly Dictionary<Node, string> _cueOf = new();
    private readonly RandomNumberGenerator _rng = new();
    private MusicPlayer _music = null!;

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
        foreach (AudioBus bus in System.Enum.GetValues<AudioBus>())
        {
            int i = AudioServer.GetBusIndex(AudioSettings.BusName(bus));
            if (i < 0) continue;
            float peak = Mathf.Max(AudioServer.GetBusPeakVolumeLeftDb(i, 0), AudioServer.GetBusPeakVolumeRightDb(i, 0));
            PeakDb[(int)bus] = Mathf.Max(PeakDb[(int)bus], peak);
        }
    }

    /// <summary>Loudest output peak of each bus (dBFS) since the last <see cref="ResetPeaks"/>; about -200 when no sound card mixes.</summary>
    public float[] PeakDb { get; } = [-200f, -200f, -200f];

    public void ResetPeaks() => System.Array.Fill(PeakDb, -200f);

    private void OnNodeAdded(Node node)
    {
        if (node is BaseButton button) button.Pressed += () => Play("ui_click");
    }

    /// <summary>A sound heard wherever the camera is (interface, orders, alerts).</summary>
    public bool Play(string cueName)
    {
        if (!Admit(cueName, out var cue, out var stream)) return false;
        var p = Free(_flat);
        if (p == null) return false;
        Start(p, cue, stream);
        return true;
    }

    /// <summary>A sound at a point of the map, fading with distance from the listener. The caller decides it may be heard (fog of war).</summary>
    public bool PlayAt(string cueName, Vector3 position)
    {
        if (!Admit(cueName, out var cue, out var stream)) return false;
        var p = Free(_positional);
        if (p == null) return false;
        p.Position = position + new Vector3(0, 0.5f, 0);
        p.MaxDistance = cue.Range;
        Start(p, cue, stream);
        return true;
    }

    /// <summary>Applies the cue's voice limit and minimum interval, then picks a variant.</summary>
    private bool Admit(string cueName, out Cue cue, out AudioStream stream)
    {
        stream = null!;
        cue = AudioCatalog.Get(cueName)!;
        if (cue == null) { GD.PushWarning($"Son inconnu : {cueName}"); return false; }
        double now = Time.GetTicksMsec() / 1000.0;
        if (_lastStart.TryGetValue(cue.Name, out var last) && now - last < cue.MinInterval) return false;
        if (Voices(cue.Name) >= cue.MaxVoices) return false;
        var streams = AudioCatalog.Streams(cue);
        if (streams.Length == 0) return false;
        stream = streams[_rng.RandiRange(0, streams.Length - 1)];
        return true;
    }

    private void Start(Node player, Cue cue, AudioStream stream)
    {
        float pitch = 1f + _rng.RandfRange(-cue.PitchJitter, cue.PitchJitter);
        float db = cue.VolumeDb + _rng.RandfRange(-cue.VolumeJitterDb, cue.VolumeJitterDb);
        switch (player)
        {
            case AudioStreamPlayer p: p.Stream = stream; p.PitchScale = pitch; p.VolumeDb = db; p.Bus = AudioSettings.BusName(cue.Bus); p.Play(); break;
            case AudioStreamPlayer3D p: p.Stream = stream; p.PitchScale = pitch; p.VolumeDb = db; p.Bus = AudioSettings.BusName(cue.Bus); p.Play(); break;
        }
        _cueOf[player] = cue.Name;
        _lastStart[cue.Name] = Time.GetTicksMsec() / 1000.0;
        Started[cue.Name] = Started.GetValueOrDefault(cue.Name) + 1;
    }

    public int Voices(string cue)
    {
        int n = 0;
        foreach (var p in _flat) if (p.Playing && _cueOf.GetValueOrDefault(p) == cue) n++;
        foreach (var p in _positional) if (p.Playing && _cueOf.GetValueOrDefault(p) == cue) n++;
        return n;
    }

    private static T? Free<T>(List<T> pool) where T : Node
    {
        foreach (var p in pool)
            if (p is AudioStreamPlayer { Playing: false } or AudioStreamPlayer3D { Playing: false }) return p;
        return null;
    }
}
