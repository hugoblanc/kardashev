using System.Linq;
using Godot;

namespace Kardashev.Client.Audio;

/// <summary>
/// Music on the Music bus: the menu loop, then the match tracks in rotation, each with a "tension" stem faded in
/// by <see cref="Intensity"/> (combat), and the end-of-match stingers. In a match a track plays once, then
/// leaves the map's ambience alone for a while: an hour of game is not an hour of the same three loops.
/// A fight during that silence brings the next track back at once.
/// A track is two players started on the same frame: equal lengths keep them sample-locked while looping.
/// </summary>
public sealed partial class MusicPlayer : Node
{
    public static readonly string[] MatchTracks = ["match_aube", "match_reseau", "match_horizon"];
    private const float CrossfadeSeconds = 4f;
    /// <summary>Silence between two match tracks (seconds), drawn in this range.</summary>
    private const float PauseMin = 45f, PauseMax = 90f;
    /// <summary>Combat intensity that ends a silence early.</summary>
    private const float ResumeIntensity = 0.5f;

    private sealed class Deck
    {
        public AudioStreamPlayer Calm = null!, Tension = null!;
        public float Fade, FadeTarget;
        public double Elapsed, Length;
        public string? Track;
        public bool Active => Track != null;
    }

    private readonly Deck[] _decks = [new(), new()];
    private int _current;
    private int _trackIndex = -1;
    private bool _inMatch;
    private AudioStreamPlayer _stinger = null!;
    private float _intensity, _intensityTarget;
    private double _resumeAt = -1;
    private readonly RandomNumberGenerator _rng = new();

    /// <summary>The track playing now (or fading in), null if none.</summary>
    public string? CurrentTrack => _decks[_current].Track;
    public float Intensity => _intensity;
    /// <summary>The victory or defeat cue that played last ("victory", "defeat"), null before the end of a match.</summary>
    public string? LastStinger { get; private set; }

    public override void _Ready()
    {
        string bus = AudioSettings.BusName(AudioBus.Music);
        foreach (var d in _decks)
        {
            d.Calm = new AudioStreamPlayer { Bus = bus, VolumeDb = -80 };
            d.Tension = new AudioStreamPlayer { Bus = bus, VolumeDb = -80 };
            AddChild(d.Calm);
            AddChild(d.Tension);
        }
        _stinger = new AudioStreamPlayer { Bus = bus };
        AddChild(_stinger);
    }

    public void PlayMenu()
    {
        _inMatch = false;
        _intensityTarget = 0;
        _resumeAt = -1;
        _stinger.Stop();
        Switch("menu");
    }

    /// <summary>Starts the match playlist on a track chosen by the seed, so two matches do not always open alike.</summary>
    public void PlayMatch(ulong seed)
    {
        _inMatch = true;
        _resumeAt = -1;
        _stinger.Stop();
        _trackIndex = (int)(seed % (ulong)MatchTracks.Length);
        Switch(MatchTracks[_trackIndex]);
    }

    /// <summary>0 = calm, 1 = heavy fighting. Rises in about a second, falls back over several.</summary>
    public void SetIntensity(float value) => _intensityTarget = Mathf.Clamp(value, 0f, 1f);

    /// <summary>End of the match: the music fades out under a victory or defeat cue (null: just fade, e.g. a draw).</summary>
    public void PlayStinger(bool? victory)
    {
        _inMatch = false;
        foreach (var d in _decks) d.FadeTarget = 0;
        if (victory is not { } won) return;
        if (AudioCatalog.Load($"{AudioCatalog.Root}/music/{(won ? "victory" : "defeat")}.ogg") is not { } stream) return;
        _stinger.Stream = stream;
        _stinger.VolumeDb = -3;
        _stinger.Play();
        LastStinger = won ? "victory" : "defeat";
    }

    public void Stop()
    {
        _inMatch = false;
        foreach (var d in _decks) d.FadeTarget = 0;
    }

    private void Switch(string track)
    {
        if (_decks[_current].Track == track && _decks[_current].FadeTarget > 0) return;
        var calm = LoadLoop(track + (track == "menu" ? "" : "_calm"));
        if (calm == null) return;
        var tension = track == "menu" ? null : LoadLoop(track + "_tension");
        _decks[_current].FadeTarget = 0;
        _current = 1 - _current;
        var d = _decks[_current];
        d.Track = track;
        d.Elapsed = 0;
        d.Length = calm.GetLength();
        d.Fade = 0;
        d.FadeTarget = 1;
        d.Calm.Stream = calm;
        d.Tension.Stream = tension;
        d.Calm.VolumeDb = d.Tension.VolumeDb = -80;
        d.Calm.Play();
        if (tension != null) d.Tension.Play();
        else d.Tension.Stop();
    }

    private static AudioStreamOggVorbis? LoadLoop(string name)
    {
        if (AudioCatalog.Load($"{AudioCatalog.Root}/music/{name}.ogg") is not AudioStreamOggVorbis s) return null;
        s.Loop = true;
        return s;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _intensity = Mathf.MoveToward(_intensity, _intensityTarget, dt * (_intensityTarget > _intensity ? 1.2f : 0.12f));
        foreach (var d in _decks)
        {
            if (!d.Active) continue;
            d.Fade = Mathf.MoveToward(d.Fade, d.FadeTarget, dt / CrossfadeSeconds);
            d.Elapsed += delta;
            if (d.Fade <= 0 && d.FadeTarget <= 0)
            {
                d.Calm.Stop();
                d.Tension.Stop();
                d.Track = null;
                continue;
            }
            d.Calm.VolumeDb = Mathf.LinearToDb(Mathf.Max(d.Fade, 1e-4f));
            // Squared like the volume sliders: the tension stem creeps in, then takes over.
            d.Tension.VolumeDb = Mathf.LinearToDb(Mathf.Max(d.Fade * _intensity * _intensity, 1e-4f));
        }
        if (!_inMatch) return;
        var cur = _decks[_current];
        double now = Time.GetTicksMsec() / 1000.0;
        if (cur.Active && cur.FadeTarget > 0 && cur.Elapsed >= cur.Length - CrossfadeSeconds)
        {
            cur.FadeTarget = 0;
            _resumeAt = now + CrossfadeSeconds + _rng.RandfRange(PauseMin, PauseMax);
        }
        if (_resumeAt >= 0 && (now >= _resumeAt || _intensityTarget >= ResumeIntensity))
        {
            _resumeAt = -1;
            _trackIndex = (_trackIndex + 1) % MatchTracks.Length;
            Switch(MatchTracks[_trackIndex]);
        }
    }

    /// <summary>For the selftest: every music file the player may ask for.</summary>
    public static string[] AllFiles() =>
        MatchTracks.SelectMany(t => new[] { t + "_calm", t + "_tension" }).Append("menu").Append("victory").Append("defeat").ToArray();
}
