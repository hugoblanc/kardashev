using Godot;

namespace Kardashev.Client.Audio;

/// <summary>
/// The bed of sound under a match, on the Ambience bus: birds and wind on Earth (one ambience per map type),
/// a station's hum in orbit, deep space in the system and the galaxy. Every ambience has several seamless
/// loops; a new one fades in a few seconds before the current one ends, so an hour never repeats the same 22 s.
/// Changing map crossfades to that map's ambience.
/// </summary>
public sealed partial class AmbiencePlayer : Node
{
    private const float FadeSeconds = 3f, LevelDb = -6f;

    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[2];
    private readonly float[] _fade = new float[2], _target = new float[2];
    private readonly RandomNumberGenerator _rng = new();
    private int _current;
    private int _variant = -1;

    /// <summary>The ambience key playing ("continent", "orbit"...), null before the first.</summary>
    public string? Key { get; private set; }

    public override void _Ready()
    {
        for (int i = 0; i < 2; i++)
        {
            _players[i] = new AudioStreamPlayer { Bus = AudioSettings.BusName(AudioBus.Ambience), VolumeDb = -80 };
            AddChild(_players[i]);
        }
    }

    /// <summary>Plays the ambience of this key (no-op if it already plays); an unknown key fades to silence.</summary>
    public void Play(string key)
    {
        if (key == Key) return;
        Key = key;
        _variant = -1;
        Next();
    }

    private void Next()
    {
        var streams = AudioCatalog.Ambience(Key!);
        _target[_current] = 0;
        if (streams.Length == 0) return;
        _variant = streams.Length == 1 ? 0 : (_variant + 1 + _rng.RandiRange(0, streams.Length - 2)) % streams.Length;
        _current = 1 - _current;
        var p = _players[_current];
        p.Stream = streams[_variant];
        _fade[_current] = 0;
        _target[_current] = 1;
        p.Play();
    }

    public override void _Process(double delta)
    {
        for (int i = 0; i < 2; i++)
        {
            var p = _players[i];
            if (!p.Playing) continue;
            _fade[i] = Mathf.MoveToward(_fade[i], _target[i], (float)delta / FadeSeconds);
            p.VolumeDb = LevelDb + Mathf.LinearToDb(Mathf.Max(_fade[i], 1e-4f));
            if (_fade[i] <= 0 && _target[i] <= 0) p.Stop();
        }
        var cur = _players[_current];
        if (cur.Playing && cur.Stream != null && cur.GetPlaybackPosition() >= cur.Stream.GetLength() - FadeSeconds) Next();
    }
}
