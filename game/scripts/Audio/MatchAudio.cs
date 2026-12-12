using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Audio;

/// <summary>
/// The sound of one match: turns simulation events, the local player's selections and orders, the workers'
/// labour and the map shown into sounds, and drives the music's combat intensity.
/// Hearing rule: a sound on the map plays only where the local player sees right now (own and allied
/// entities, or a visible tile) and only on screen, so the ear never learns what the eye may not, and a
/// fight elsewhere is told by the attack alert alone.
/// </summary>
public sealed partial class MatchAudio : Node
{
    /// <summary>Same quiet period as the HUD's attack announcement.</summary>
    private const double AttackAlertSeconds = 20;
    private const float LabourScanSeconds = 0.2f;
    /// <summary>Hits involving the local player in this window (game seconds) drive the music to full tension.</summary>
    private const int CombatWindowSeconds = 6, HitsForFullTension = 14;
    /// <summary>Screen margin (fraction of its size) inside which a map sound still plays: a unit half out of view is heard.</summary>
    private const float ScreenMargin = 0.08f;

    private Simulation _sim = null!;
    private MatchDriver _driver = null!;
    private TheatreViews _views = null!;
    /// <summary>Positional sounds only come from the map shown: its models and its fog.</summary>
    private WorldView _world => _views.View;
    private RtsCamera _camera = null!;
    private int _player;
    private AudioListener3D _listener = null!;
    private AmbiencePlayer _ambience = null!;
    private double _lastAttackAlert = -1000;
    private float _labourTimer;
    private readonly Dictionary<int, (Fix Amount, double Next)> _labour = new();
    private readonly Queue<int> _combatTicks = new();
    private readonly RandomNumberGenerator _rng = new();
    private readonly HashSet<int> _selected = new();
    private readonly EarthAmbience _earth = new();
    private int _selectionTheatre = -1;
    private int _age = -1;
    private bool _ended;

    private static AudioManager? Audio => AudioManager.Instance;

    public void Init(Simulation sim, MatchDriver driver, TheatreViews views, RtsCamera camera, int player)
    {
        _sim = sim;
        _driver = driver;
        _views = views;
        _camera = camera;
        _player = player;
        _driver.Submitted += OnCommand;
        Audio?.Music.PlayMatch(MusicAge());
    }

    public override void _Ready()
    {
        _listener = new AudioListener3D { Name = "Listener" };
        AddChild(_listener);
        _listener.MakeCurrent();
        _ambience = new AmbiencePlayer { Name = "Ambience" };
        AddChild(_ambience);
    }

    public override void _ExitTree()
    {
        if (_driver != null) _driver.Submitted -= OnCommand;
    }

    /// <summary>The ambience playing ("continent", "orbit"...), for the selftest.</summary>
    public string? AmbienceKey => _ambience.Key;

    private bool HasPlayer => _player >= 0 && _player < _sim.Players.Count;

    /// <summary>The local player's nation: its units and its announcer speak its language (AudioCatalog.Streams).</summary>
    public string? Nation => HasPlayer ? _sim.Players[_player].Nation : null;

    /// <summary>The music follows the local player's age; a spectator hears the most advanced player's.</summary>
    private int MusicAge() => HasPlayer ? _sim.Players[_player].Age : _sim.Players.Max(p => p.Age);

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        PlaceListener();
        _ambience.Play(AmbienceFor(_world.Theatre, (float)delta));
        _labourTimer -= (float)delta;
        if (_labourTimer <= 0)
        {
            _labourTimer = LabourScanSeconds;
            ScanLabour();
        }
        if (HasPlayer)
        {
            CheckAge();
            CheckSelection();
        }
        Audio?.Music.SetAge(MusicAge());
        while (_combatTicks.Count > 0 && _sim.Tick - _combatTicks.Peek() > CombatWindowSeconds * Simulation.TicksPerSecond) _combatTicks.Dequeue();
        Audio?.Music.SetIntensity(_combatTicks.Count / (float)HitsForFullTension);
        if (_sim.IsOver && !_ended) EndOfMatch();
    }

    /// <summary>Earth: the biome under the camera (<see cref="EarthAmbience"/>), or the disaster striking there; the other maps: one each.</summary>
    private string AmbienceFor(int theatre, float delta) => _sim.Theatres[theatre].Def.Generator switch
    {
        TheatreGenerator.Orbit => "orbit",
        TheatreGenerator.Solar => "solar",
        TheatreGenerator.Galaxy => "galaxy",
        _ => DisasterAmbience() is { } storm ? storm
            : _earth.Update(BiomeAt(theatre), Mathf.FloorToInt(_camera.Focus.X), Mathf.FloorToInt(_camera.Focus.Z), _sim.Setup.MapType.ToString(), delta),
    };

    /// <summary>A disaster has no sound of its own (no new generation): the biome ambience closest to it, heard inside a zone it strikes.</summary>
    private string? DisasterAmbience()
    {
        if (!_sim.DisasterStriking || _world.Disasters is not { } view) return null;
        string? key = _sim.Disaster!.Kind switch
        {
            DisasterKind.Flood => "beach",
            DisasterKind.Heatwave => "desert",
            DisasterKind.Thaw => "tundra",
            DisasterKind.Storm => "highlands",
            _ => null,
        };
        if (key == null) return null;
        foreach (var zone in _sim.DisasterZones)
        {
            var c = SimBridge.ToWorld(zone.Centre);
            if (view.Shown(zone) && new Vector2(c.X - _camera.Focus.X, c.Z - _camera.Focus.Z).Length() < zone.Radius) return key;
        }
        return null;
    }

    /// <summary>The warning is for players with a zone, and for a spectator.</summary>
    private bool DisasterConcernsUs() => !HasPlayer || _sim.DisasterZoneOf(_player) != null;

    /// <summary>The biome of a tile of this map, by name ("Desert"); a map without biomes answers Temperate everywhere.</summary>
    private System.Func<int, int, string?> BiomeAt(int theatre)
    {
        var map = _sim.Theatres[theatre].Map;
        return (x, y) => map.BiomeAt(x, y).ToString();
    }

    private bool InSpace(int theatre) => _sim.Theatres[theatre].Def.Generator != TheatreGenerator.Ground;

    /// <summary>The ear sits above the point the camera looks at, turned like the camera, higher when zoomed out.</summary>
    private void PlaceListener()
    {
        var cam = _camera.Camera;
        float height = 0.35f * cam.GlobalPosition.DistanceTo(_camera.Focus);
        var basis = Basis.FromEuler(new Vector3(0, cam.GlobalRotation.Y, 0));
        _listener.GlobalTransform = new Transform3D(basis, _camera.Focus + new Vector3(0, height, 0));
    }

    /// <summary>True if the point is on screen (with a small margin): what the player does not look at stays quiet.</summary>
    public bool OnScreen(Vector3 point)
    {
        var cam = _camera.Camera;
        if (cam.IsPositionBehind(point)) return false;
        var rect = cam.GetViewport().GetVisibleRect();
        return rect.Grow(ScreenMargin * Mathf.Max(rect.Size.X, rect.Size.Y)).HasPoint(cam.UnprojectPosition(point));
    }

    private void EndOfMatch()
    {
        _ended = true;
        Audio?.Music.SetIntensity(0);
        bool? won = _sim.WinningTeam < 0 || !HasPlayer ? null : _sim.WinningTeam == _sim.Players[_player].Team;
        Audio?.Music.PlayStinger(won);
    }

    private void CheckAge()
    {
        int age = _sim.Players[_player].Age;
        if (_age >= 0 && age > _age && Audio is { } audio)
        {
            audio.Play("age_up");
            audio.Play("announce_age", Nation);
        }
        _age = age;
    }

    // Simulation events ------------------------------------------------------------------------------

    /// <summary>Call with the events of the frame, before the world view drops the visuals of the dead.</summary>
    public void HandleEvents(List<SimEvent> events)
    {
        if (Audio is not { } audio) return;
        foreach (var ev in events)
        {
            bool mine = HasPlayer && ev.B == _player;
            switch (ev.Type)
            {
                case SimEventType.Attack: OnAttack(audio, ev); break;
                case SimEventType.Healed: OnHeal(audio, ev); break;
                case SimEventType.EntityDied: OnDeath(audio, ev.A); break;
                case SimEventType.BuildingCompleted when mine: audio.Play("build_done"); break;
                case SimEventType.UnitTrained when mine: audio.Play("unit_ready"); break;
                case SimEventType.ResearchCompleted when mine:
                case SimEventType.SatelliteLaunched when mine:
                    audio.Play("research_done"); break;
                case SimEventType.NotEnoughResources when mine: audio.Play("alert_resources"); break;
                case SimEventType.PopulationCapped when mine: audio.Play("alert_population"); break;
                case SimEventType.GeniusReady when mine:
                case SimEventType.GeniusArrived when mine:
                    audio.Play("alert_genius"); break;
                // The Planetary project, the First Petal (age 2) and the Great Beam (age 4): the wonders of the race.
                case SimEventType.PlanetaryProjectStarted or SimEventType.PetalStarted or SimEventType.PetalCountdownStarted
                    or SimEventType.GreatBeamStarted or SimEventType.GreatBeamCountdownStarted
                    or SimEventType.TypeIIIStarted or SimEventType.LayeredBrainStarted or SimEventType.LayeredBrainCountdownStarted:
                    OnWonder(audio, ev.B); break;
                case SimEventType.TheatreOpened when mine:
                    audio.Play("planetary_own"); break;
                // At tick 0 (start "orbite") everyone enters at once: not a threat.
                case SimEventType.TheatreOpened when HasPlayer && _sim.AreEnemies(_player, ev.B) && _sim.Tick > 1:
                case SimEventType.TheatreLost when mine:
                case SimEventType.DeliveryFailed when mine:
                case SimEventType.RiotsStarted when mine:
                case SimEventType.Strike when mine:
                case SimEventType.ClimateTierCrossed:
                    audio.Play("alert_warning"); break;
                case SimEventType.DisasterWarning when DisasterConcernsUs():
                    if (audio.Play("alert_warning")) audio.Play("announce_disaster");
                    break;
                case SimEventType.DisasterStarted when DisasterConcernsUs():
                    audio.Play("alert_warning"); break;
                case SimEventType.PlayerDefeated when mine && !_sim.IsOver:
                    _ended = true;
                    audio.Music.PlayStinger(false);
                    break;
            }
        }
    }

    private void OnWonder(AudioManager audio, int owner)
    {
        if (HasPlayer && owner == _player) audio.Play("planetary_own");
        else if (HasPlayer && _sim.AreEnemies(_player, owner) && audio.Play("alert_planetary")) audio.Play("announce_planetary", Nation);
    }

    private void OnAttack(AudioManager audio, SimEvent ev)
    {
        // The alert reads the simulation, not the view: an attack on a hidden map or off screen sounds too (lot 5b).
        if (HasPlayer && _sim.Get(ev.B) is { } target && target.Owner == _player && _sim.Get(ev.A) is { } attacker && attacker.Owner != _player)
        {
            double now = Time.GetTicksMsec() / 1000.0;
            if (now - _lastAttackAlert > AttackAlertSeconds && audio.Play("alert_attack"))
            {
                _lastAttackAlert = now;
                audio.Play("announce_attack", Nation);
            }
        }
        if (!_world.Visuals.TryGetValue(ev.A, out var from) || !_world.Visuals.TryGetValue(ev.B, out var to)) return;
        // The music hears the fights the player sees: on the map shown, in sight, ours (any, for a spectator).
        if ((!HasPlayer || from.Owner == _player || to.Owner == _player) && (CanHear(from) || CanHear(to))) _combatTicks.Enqueue(_sim.Tick);
        if (Hears(from)) audio.PlayAt(ShotCue(from), from.WorldPosition);
        if (Hears(to) && ImpactCue(from) is { } impact) audio.PlayAt(impact, to.WorldPosition);
    }

    private void OnHeal(AudioManager audio, SimEvent ev)
    {
        if (_world.Visuals.TryGetValue(ev.A, out var medic) && Hears(medic)) audio.PlayAt("heal", medic.WorldPosition);
    }

    private void OnDeath(AudioManager audio, int id)
    {
        if (!_world.Visuals.TryGetValue(id, out var v) || v.Kind == EntityKind.ResourceNode || !Hears(v)) return;
        string cue = InSpace(_world.Theatre) ? "explosion_space"
            : v.Kind == EntityKind.Building ? "explosion_building"
            : Render.ModelFactory.Family(v.Key) is "worker" or "infantry" or "sniper" or "medic" ? "death_soft" : "explosion_vehicle";
        audio.PlayAt(cue, v.WorldPosition);
    }

    /// <summary>The weapon heard: by unit on Earth (its armour class for units without their own sound), muffled and by size in space.</summary>
    public string ShotCue(EntityVisual shooter)
    {
        var def = shooter.Kind == EntityKind.Unit && _sim.Get(shooter.Id) is { } e ? _sim.UnitDef(e) : null;
        if (InSpace(_world.Theatre))
            return def?.Armor is ArmorClass.Fighter or ArmorClass.Drone or ArmorClass.Torpedo or ArmorClass.Air ? "shot_space_light" : "shot_space_heavy";
        string family = Render.ModelFactory.Family(shooter.Key);
        return family switch
        {
            "worker" => "shot_worker",
            "infantry" or "tank" or "drone" or "artillery" or "sniper" or "recon" or "antiair" => "shot_" + family,
            _ => def?.Armor switch
            {
                ArmorClass.Infantry => "shot_infantry",
                ArmorClass.Vehicle => "shot_tank",
                ArmorClass.Air or ArmorClass.Drone => "shot_drone",
                ArmorClass.Siege => "shot_artillery",
                _ => "shot_turret",
            },
        };
    }

    private string? ImpactCue(EntityVisual shooter)
    {
        if (InSpace(_world.Theatre)) return null;
        return shooter.Key switch
        {
            "worker" => null,
            "tank" or "artillery" or "antiair" => "impact_shell",
            _ => "impact_bullet",
        };
    }

    /// <summary>In sight (see <see cref="CanHear"/>) and on screen.</summary>
    private bool Hears(EntityVisual v) => CanHear(v) && OnScreen(v.WorldPosition);

    /// <summary>
    /// The same rule as the picture's live state: own and allied entities always, an enemy only if its real
    /// position is in sight now. The visual's position is no guide: a unit that left our sight stays drawn where it was last seen.
    /// A unit that just died is judged by its visibility on the last frame (it is no longer in the simulation);
    /// a building does not move, so its tile tells.
    /// </summary>
    public bool CanHear(EntityVisual v)
    {
        if (_sim.Get(v.Id) is { } alive) return _world.Fog.InSight(alive);
        if (v.Owner == _player || (v.Owner >= 0 && HasPlayer && !_sim.AreEnemies(_player, v.Owner))) return true;
        if (v.Kind == EntityKind.Unit) return v.Root.Visible;
        var p = v.WorldPosition;
        return _world.Fog.IsVisible(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Z));
    }

    // Selection and orders: the units answer ------------------------------------------------------------

    private void OnCommand(Command cmd)
    {
        if (cmd.Player != _player || Audio is not { } audio) return;
        switch (cmd.Type)
        {
            case CommandType.Build:
                audio.Play("build_place");
                Speak(cmd.Units, "work");
                break;
            case CommandType.Move or CommandType.Patrol:
                Speak(cmd.Units, "move");
                break;
            case CommandType.AttackMove:
                Speak(cmd.Units, "attack");
                break;
            case CommandType.Interact:
                Speak(cmd.Units, InteractKind(cmd.TargetId));
                break;
        }
    }

    /// <summary>Attack an enemy, work a resource, a farm or a site, or just go there.</summary>
    private string InteractKind(int target)
    {
        if (_sim.Get(target) is not { } t) return "move";
        if (t.Owner >= 0 && t.Owner != _player && _sim.AreEnemies(_player, t.Owner)) return "attack";
        return t.Kind == EntityKind.ResourceNode || t.Owner == _player ? "work" : "move";
    }

    /// <summary>
    /// New own units in the selection (a click, a box, a group recalled), on the same map: the heaviest of them answers.
    /// Units leaving it (deaths, fog) and a change of map say nothing.
    /// </summary>
    private void CheckSelection()
    {
        if (GetParent() is not MatchScene { PlayerInput: { } input }) return;
        var now = input.Selection.Where(id => _sim.Get(id) is { Kind: EntityKind.Unit } e && e.Owner == _player).ToHashSet();
        bool added = now.Any(id => !_selected.Contains(id));
        bool sameMap = _selectionTheatre == _views.Current;
        _selected.Clear();
        _selected.UnionWith(now);
        _selectionTheatre = _views.Current;
        if (added && sameMap) Speak(now.ToArray(), "select");
    }

    /// <summary>
    /// One line from the group's heaviest unit (a tank column answers like a tank crew), the lowest Id of its family, in
    /// that unit's own character; <see cref="VoiceGate"/> and the "Voix des unités" setting decide whether it speaks at all.
    /// </summary>
    private void Speak(int[] ids, string kind)
    {
        if (Audio is not { } audio) return;
        var speaker = ids.Select(_sim.Get).Where(e => e is { Kind: EntityKind.Unit } && e.Owner == _player)
            .Select(e => (Unit: e!, Family: VoiceFamily(_sim.UnitDef(e!), e!.Theatre)))
            .OrderBy(u => System.Array.IndexOf(FamilyRank, u.Family)).ThenBy(u => u.Unit.Id).FirstOrDefault();
        if (speaker.Unit == null) return;
        bool select = kind == "select";
        int id = speaker.Unit.Id;
        double now = VoiceClock;
        var mode = AudioSettings.UnitVoices;
        if (!(select ? VoiceGate.MaySelect(mode, id, now) : VoiceGate.MayOrder(mode, now))) return;
        if (kind == "work" && speaker.Family != "civil") kind = "move";
        if (audio.Play($"{kind}_{speaker.Family}", Nation, id)) VoiceGate.Heard(select ? id : null, now);
    }

    /// <summary>When the local player's units may speak (<see cref="UnitVoiceGate"/>).</summary>
    private UnitVoiceGate VoiceGate { get; } = new();

    /// <summary>Real time for the voice gate; the selftest moves it forward with <see cref="SkipVoiceTime"/> instead of waiting.</summary>
    private double VoiceClock => Time.GetTicksMsec() / 1000.0 + _voiceSkew;
    private double _voiceSkew;

    public void SkipVoiceTime(double seconds) => _voiceSkew += seconds;

    /// <summary>The character this unit speaks with in its current family (null if not ours or without a cast), for the selftest.</summary>
    public string? CharacterOf(int unitId) =>
        _sim.Get(unitId) is { Kind: EntityKind.Unit } e && AudioCatalog.Get($"select_{VoiceFamily(_sim.UnitDef(e), e.Theatre)}") is { } cue
            ? AudioManager.SpeakerFor(cue, Nation, unitId) : null;

    private static readonly string[] FamilyRank = ["space", "crew", "soldier", "civil"];

    /// <summary>Who answers: a ship's operator in space, a crew in a vehicle, a soldier, or a civilian (workers, builders).</summary>
    public string VoiceFamily(UnitDef def, int theatre)
    {
        if (InSpace(theatre)) return "space";
        if (def.CanGather || def.CanBuild || def.Armor == ArmorClass.Civilian) return "civil";
        return def.Armor == ArmorClass.Infantry ? "soldier" : "crew";
    }

    // Labour: harvest and building sites ------------------------------------------------------------------

    /// <summary>
    /// A worker whose cargo grew since the last scan is working its source (an axe on wood, a pick on ore, a hoe
    /// on a farm), and a site whose progress grew is being built (hammer, saw, trowel): every second or so with a
    /// random lag, so a crew never strikes in unison. Only on the map shown, in sight and on screen.
    /// </summary>
    private void ScanLabour()
    {
        if (Audio is not { } audio) return;
        double now = Time.GetTicksMsec() / 1000.0;
        int theatre = _views.Current;
        foreach (var e in _sim.Entities)
        {
            if (e.Theatre != theatre) continue;
            string? cue;
            Fix amount;
            if (e.Kind == EntityKind.Unit && e.Order == OrderKind.Gather) (cue, amount) = (HarvestCue(e), e.CarryAmount);
            else if (e.Kind == EntityKind.Building && !e.IsComplete && !InSpace(theatre)) (cue, amount) = ("build_work", e.BuildProgress);
            else continue;
            var prev = _labour.GetValueOrDefault(e.Id, (amount, 0));
            _labour[e.Id] = (amount, prev.Next);
            if (amount <= prev.Amount || now < prev.Next || cue == null) continue;
            var pos = SimBridge.ToWorld(e.Position);
            if (!_world.Fog.InSight(e) || !OnScreen(pos)) continue;
            if (audio.PlayAt(cue, pos)) _labour[e.Id] = (amount, now + _rng.RandfRange(0.9f, 1.6f));
        }
        if (_labour.Count > 300) foreach (var id in _labour.Keys.Where(id => _sim.Get(id) == null).ToList()) _labour.Remove(id);
    }

    private string? HarvestCue(Entity worker)
    {
        if (_sim.Get(worker.GatherTargetId) is not { } source) return null;
        if (InSpace(worker.Theatre)) return "harvest_space";
        if (source.Kind == EntityKind.Building) return _sim.BuildingDef(source).IsFarm ? "harvest_farm" : null;
        if (source.Kind != EntityKind.ResourceNode) return null;
        return _sim.NodeDef(source).Kind switch
        {
            NodeKind.Forest => "harvest_wood",
            NodeKind.Ore => "harvest_ore",
            _ => null,
        };
    }
}
