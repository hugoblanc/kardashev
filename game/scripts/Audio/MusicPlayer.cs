using System.Linq;
using Godot;

namespace Kardashev.Client.Audio;

/// <summary>
/// Music on the Music bus: the menu piece, then in a match two pieces per age on one theme (tools/gen-sfx.py), a calm
/// one and a tense one, and the end-of-match stingers.
/// The mood follows the combat the local player sees (<see cref="SetIntensity"/>) with hysteresis: a fight turns the
/// music tense at once, and it calms down only after <see cref="CalmAfterSeconds"/> of quiet, so a lull never flips it back
/// and forth. Every change of mood or age is a cross-fade.
/// A calm piece plays once, then leaves the map's ambience alone for a while: an hour of game is not an hour of music.
/// A fight during that silence brings the tense piece at once; a tense piece is played again while the fight lasts.
/// Time is counted by <see cref="Tick"/>, so the selftest can run minutes of it in a frame.
/// </summary>
public sealed partial class MusicPlayer : Node
{
    public const int Ages = 4;
    private const float CrossfadeSeconds = 3f;
    /// <summary>Silence between two match pieces (seconds), and between two plays of the menu piece.</summary>
    private const float PauseMin = 45f, PauseMax = 90f, MenuPauseMin = 6f, MenuPauseMax = 12f;
    /// <summary>Hysteresis of the mood: tense from <see cref="EnterTense"/>, calm again after this long under <see cref="LeaveTense"/>.</summary>
    public const float EnterTense = 0.4f, LeaveTense = 0.15f, CalmAfterSeconds = 12f;

    private enum Mode { None, Menu, Match }

    private sealed class Deck
    {
        public AudioStreamPlayer Player = null!;
        public float Fade, FadeTarget;
        public double Elapsed, Length;
        public string? Track;
        public bool Active => Track != null;
    }

    private readonly Deck[] _decks = [new(), new()];
    private int _current;
    private Mode _mode;
    private int _age = 1;
    private float _intensity, _intensityTarget, _quiet;
    private double _clock, _resumeAt = -1;
    private AudioStreamPlayer _stinger = null!;
    private readonly RandomNumberGenerator _rng = new();
    private readonly System.Collections.Generic.Dictionary<string, AudioStream> _loaded = new();

    /// <summary>The piece playing now (or fading in), null during a silence.</summary>
    public string? CurrentTrack => _decks[_current].FadeTarget > 0 ? _decks[_current].Track : null;
    /// <summary>True once a fight made the music tense, until the quiet lasted <see cref="CalmAfterSeconds"/>.</summary>
    public bool Tense { get; private set; }
    public float Intensity => _intensity;
    /// <summary>True during the silence between two pieces.</summary>
    public bool Resting => _resumeAt >= 0;
    /// <summary>The victory or defeat cue that played last ("victory", "defeat"), null before the end of a match.</summary>
    public string? LastStinger { get; private set; }

    /// <summary>The piece of an age (1 to 4) and mood: music/age&lt;N&gt;_calm.ogg or _tense.ogg.</summary>
    public static string Track(int age, bool tense) => $"age{Mathf.Clamp(age, 1, Ages)}_{(tense ? "tense" : "calm")}";

    public override void _Ready()
    {
        string bus = AudioSettings.BusName(AudioBus.Music);
        foreach (var d in _decks)
        {
            d.Player = new AudioStreamPlayer { Bus = bus, VolumeDb = -80 };
            AddChild(d.Player);
        }
        _stinger = new AudioStreamPlayer { Bus = bus };
        AddChild(_stinger);
    }

    public void PlayMenu()
    {
        Begin(Mode.Menu);
        Switch("menu");
    }

    /// <summary>Starts the match music on the calm piece of this age.</summary>
    public void PlayMatch(int age)
    {
        _age = age;
        Begin(Mode.Match);
        Preload();
        Switch(Next());
    }

    /// <summary>The local player's age: a piece playing cross-fades to the same mood of the new age.</summary>
    public void SetAge(int age)
    {
        if (age == _age) return;
        _age = age;
        if (_mode != Mode.Match) return;
        Preload();
        if (CurrentTrack != null) Switch(Next());
    }

    /// <summary>0 = calm, 1 = heavy fighting. Rises in about a second, falls back over several.</summary>
    public void SetIntensity(float value) => _intensityTarget = Mathf.Clamp(value, 0f, 1f);

    /// <summary>End of the match: the music fades out under a victory or defeat cue (null: just fade, e.g. a draw).</summary>
    public void PlayStinger(bool? victory)
    {
        Stop();
        if (victory is not { } won) return;
        if (AudioCatalog.Load($"{AudioCatalog.Root}/music/{(won ? "victory" : "defeat")}.ogg") is not { } stream) return;
        _stinger.Stream = stream;
        _stinger.VolumeDb = -3;
        _stinger.Play();
        LastStinger = won ? "victory" : "defeat";
    }

    public void Stop()
    {
        _mode = Mode.None;
        _resumeAt = -1;
        foreach (var d in _decks) d.FadeTarget = 0;
    }

    private void Begin(Mode mode)
    {
        _mode = mode;
        _resumeAt = -1;
        _intensity = _intensityTarget = _quiet = 0;
        Tense = false;
        _stinger.Stop();
    }

    private string Next() => _mode == Mode.Menu ? "menu" : Track(_age, Tense);

    /// <summary>A piece, read from disk once: the switch to the tense piece comes as a fight starts, never a stall then.</summary>
    private AudioStream? Load(string track)
    {
        if (_loaded.TryGetValue(track, out var s)) return s;
        s = AudioCatalog.Load($"{AudioCatalog.Root}/music/{track}.ogg");
        if (s != null) _loaded[track] = s;
        return s;
    }

    /// <summary>The age's two pieces, loaded while the music is quiet or calm.</summary>
    private void Preload()
    {
        Load(Track(_age, false));
        Load(Track(_age, true));
    }

    /// <summary>Cross-fades to a piece from its start; <paramref name="again"/> restarts the piece playing.</summary>
    private void Switch(string track, bool again = false)
    {
        _resumeAt = -1;
        if (!again && CurrentTrack == track) return;
        if (Load(track) is not { } stream) return;
        _decks[_current].FadeTarget = 0;
        _current = 1 - _current;
        var d = _decks[_current];
        d.Track = track;
        d.Elapsed = 0;
        d.Length = stream.GetLength();
        d.Fade = 0;
        d.FadeTarget = 1;
        d.Player.Stream = stream;
        d.Player.VolumeDb = -80;
        d.Player.Play();
    }

    public override void _Process(double delta) => Tick(delta);

    /// <summary>Advances the music by <paramref name="delta"/> seconds: mood, fades, end of a piece and silences.</summary>
    public void Tick(double delta)
    {
        float dt = (float)delta;
        _clock += delta;
        _intensity = Mathf.MoveToward(_intensity, _intensityTarget, dt * (_intensityTarget > _intensity ? 1.2f : 0.12f));
        if (_mode == Mode.Match) UpdateMood(dt);
        foreach (var d in _decks)
        {
            if (!d.Active) continue;
            d.Fade = Mathf.MoveToward(d.Fade, d.FadeTarget, dt / CrossfadeSeconds);
            d.Elapsed += delta;
            if (d.Fade <= 0 && d.FadeTarget <= 0)
            {
                d.Player.Stop();
                d.Track = null;
                continue;
            }
            // Equal-power curve: the two pieces of a cross-fade sum to an even level, without a dip in the middle.
            d.Player.VolumeDb = Mathf.LinearToDb(Mathf.Max(Mathf.Sin(d.Fade * Mathf.Pi / 2), 1e-4f));
        }
        if (_mode == Mode.None) return;
        var cur = _decks[_current];
        if (cur.Active && cur.FadeTarget > 0 && cur.Elapsed >= cur.Length - CrossfadeSeconds) EndOfPiece(cur);
        if (_resumeAt >= 0 && _clock >= _resumeAt) Switch(Next());
    }

    private void UpdateMood(float dt)
    {
        bool was = Tense;
        if (!Tense && _intensity >= EnterTense) Tense = true;
        _quiet = Tense && _intensity <= LeaveTense ? _quiet + dt : 0;
        if (_quiet >= CalmAfterSeconds) Tense = false;
        if (Tense == was) return;
        _quiet = 0;
        // A fight brings the tense piece even during a silence; calm returns only over a piece playing.
        if (CurrentTrack != null || Tense) Switch(Next());
    }

    /// <summary>A tense piece starts again while the fight lasts; otherwise a silence, shorter in the menu.</summary>
    private void EndOfPiece(Deck cur)
    {
        if (_mode == Mode.Match && Tense)
        {
            Switch(Next(), again: true);
            return;
        }
        cur.FadeTarget = 0;
        bool menu = _mode == Mode.Menu;
        _resumeAt = _clock + CrossfadeSeconds + _rng.RandfRange(menu ? MenuPauseMin : PauseMin, menu ? MenuPauseMax : PauseMax);
    }

    /// <summary>For the selftest: every music file the player may ask for.</summary>
    public static string[] AllFiles() =>
        Enumerable.Range(1, Ages).SelectMany(a => new[] { Track(a, false), Track(a, true) }).Append("menu").Append("victory").Append("defeat").ToArray();
}
