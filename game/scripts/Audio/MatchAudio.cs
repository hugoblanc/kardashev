using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Audio;

/// <summary>
/// The sound of one match: turns simulation events, the local player's orders and the workers' labour
/// into sounds, and drives the music's combat intensity.
/// Fog of war rule: a sound on the map plays only where the local player sees right now (own and allied
/// entities, or a visible tile). A remembered enemy building or a shooter hidden in the fog stays silent,
/// so the ear never learns what the eye may not.
/// </summary>
public sealed partial class MatchAudio : Node
{
    /// <summary>Same quiet period as the HUD's attack announcement.</summary>
    private const double AttackAlertSeconds = 20;
    private const float HarvestScanSeconds = 0.2f;
    /// <summary>Hits involving the local player in this window (game seconds) drive the music to full tension.</summary>
    private const int CombatWindowSeconds = 6, HitsForFullTension = 14;

    private Simulation _sim = null!;
    private MatchDriver _driver = null!;
    private TheatreViews _views = null!;
    /// <summary>Positional sounds only come from the map shown: its models and its fog.</summary>
    private WorldView _world => _views.View;
    private RtsCamera _camera = null!;
    private int _player;
    private AudioListener3D _listener = null!;
    private double _lastAttackAlert = -1000;
    private float _harvestTimer;
    private readonly Dictionary<int, (Fix Carry, double Next)> _gatherers = new();
    private readonly Queue<int> _combatTicks = new();
    private readonly RandomNumberGenerator _rng = new();
    private bool _ended;

    private static AudioManager? Audio => AudioManager.Instance;

    public void Init(Simulation sim, MatchDriver driver, TheatreViews views, RtsCamera camera, int player, ulong seed)
    {
        _sim = sim;
        _driver = driver;
        _views = views;
        _camera = camera;
        _player = player;
        _driver.Submitted += OnCommand;
        Audio?.Music.PlayMatch(seed);
    }

    public override void _Ready()
    {
        _listener = new AudioListener3D { Name = "Listener" };
        AddChild(_listener);
        _listener.MakeCurrent();
    }

    public override void _ExitTree()
    {
        if (_driver != null) _driver.Submitted -= OnCommand;
    }

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        PlaceListener();
        _harvestTimer -= (float)delta;
        if (_harvestTimer <= 0)
        {
            _harvestTimer = HarvestScanSeconds;
            ScanHarvest();
        }
        while (_combatTicks.Count > 0 && _sim.Tick - _combatTicks.Peek() > CombatWindowSeconds * Simulation.TicksPerSecond) _combatTicks.Dequeue();
        Audio?.Music.SetIntensity(_combatTicks.Count / (float)HitsForFullTension);
        if (_sim.IsOver && !_ended) EndOfMatch();
    }

    /// <summary>The ear sits above the point the camera looks at, turned like the camera, higher when zoomed out.</summary>
    private void PlaceListener()
    {
        var cam = _camera.Camera;
        float height = 0.35f * cam.GlobalPosition.DistanceTo(_camera.Focus);
        var basis = Basis.FromEuler(new Vector3(0, cam.GlobalRotation.Y, 0));
        _listener.GlobalTransform = new Transform3D(basis, _camera.Focus + new Vector3(0, height, 0));
    }

    private void EndOfMatch()
    {
        _ended = true;
        Audio?.Music.SetIntensity(0);
        bool? won = _sim.WinningTeam < 0 ? null : _sim.WinningTeam == _sim.Players[_player].Team;
        Audio?.Music.PlayStinger(won);
    }

    // Simulation events ------------------------------------------------------------------------------

    /// <summary>Call with the events of the frame, before the world view drops the visuals of the dead.</summary>
    public void HandleEvents(List<SimEvent> events)
    {
        if (Audio is not { } audio) return;
        foreach (var ev in events)
        {
            bool mine = ev.B == _player;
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
                case SimEventType.PlanetaryProjectStarted:
                    if (mine) audio.Play("planetary_own");
                    else if (_sim.AreEnemies(_player, ev.B)) audio.Play("alert_planetary");
                    break;
                // The First Petal (lot 6c), the wonder of age 2: the same calls as the Planetary project.
                case SimEventType.PetalStarted or SimEventType.PetalCountdownStarted:
                    if (mine) audio.Play("planetary_own");
                    else if (_sim.AreEnemies(_player, ev.B)) audio.Play("alert_planetary");
                    break;
                case SimEventType.TheatreOpened when mine:
                    audio.Play("planetary_own"); break;
                // At tick 0 (start "orbite") everyone enters at once: not a threat.
                case SimEventType.TheatreOpened when _sim.AreEnemies(_player, ev.B) && _sim.Tick > 1:
                case SimEventType.TheatreLost when mine:
                case SimEventType.DeliveryFailed when mine:
                    audio.Play("alert_warning"); break;
                case SimEventType.RiotsStarted when mine:
                case SimEventType.Strike when mine:
                case SimEventType.Flood when mine:
                case SimEventType.ClimateTierCrossed:
                    audio.Play("alert_warning"); break;
                case SimEventType.PlayerDefeated when mine && !_sim.IsOver:
                    _ended = true;
                    audio.Music.PlayStinger(false);
                    break;
            }
        }
    }

    private void OnAttack(AudioManager audio, SimEvent ev)
    {
        // The alert reads the simulation, not the view: an attack on a hidden map sounds too (lot 5b).
        if (_sim.Get(ev.B) is { } target && target.Owner == _player && _sim.Get(ev.A) is { } attacker && attacker.Owner != _player)
        {
            double now = Time.GetTicksMsec() / 1000.0;
            if (now - _lastAttackAlert > AttackAlertSeconds && audio.Play("alert_attack")) _lastAttackAlert = now;
        }
        if (!_world.Visuals.TryGetValue(ev.A, out var from) || !_world.Visuals.TryGetValue(ev.B, out var to)) return;
        if (from.Owner == _player || to.Owner == _player) _combatTicks.Enqueue(_sim.Tick);
        if (CanHear(from)) audio.PlayAt(ShotCue(from), from.WorldPosition);
        if (CanHear(to) && ImpactCue(from) is { } impact) audio.PlayAt(impact, to.WorldPosition);
    }

    private void OnHeal(AudioManager audio, SimEvent ev)
    {
        if (_world.Visuals.TryGetValue(ev.A, out var medic) && CanHear(medic)) audio.PlayAt("heal", medic.WorldPosition);
    }

    private void OnDeath(AudioManager audio, int id)
    {
        if (!_world.Visuals.TryGetValue(id, out var v) || v.Kind == EntityKind.ResourceNode || !CanHear(v)) return;
        string cue = v.Kind == EntityKind.Building ? "explosion_building" : v.Key is "worker" or "infantry" or "sniper" or "medic" ? "death_soft" : "explosion_vehicle";
        audio.PlayAt(cue, v.WorldPosition);
    }

    private static string ShotCue(EntityVisual shooter) => shooter.Key switch
    {
        "worker" => "shot_worker",
        "infantry" => "shot_infantry",
        "tank" => "shot_tank",
        "drone" => "shot_drone",
        "artillery" => "shot_artillery",
        "sniper" => "shot_sniper",
        "recon" => "shot_recon",
        "antiair" => "shot_antiair",
        _ => "shot_turret",
    };

    private static string? ImpactCue(EntityVisual shooter) => shooter.Key switch
    {
        "worker" => null,
        "tank" or "artillery" or "antiair" => "impact_shell",
        _ => "impact_bullet",
    };

    /// <summary>
    /// The same rule as the picture's live state: own and allied entities always, an enemy only if its real
    /// position is in sight now. The visual's position is no guide: a unit that left our sight stays drawn where it was last seen.
    /// A unit that just died is judged by its visibility on the last frame (it is no longer in the simulation);
    /// a building does not move, so its tile tells.
    /// </summary>
    public bool CanHear(EntityVisual v)
    {
        if (_sim.Get(v.Id) is { } alive) return _world.Fog.InSight(alive);
        if (v.Owner == _player || (v.Owner >= 0 && !_sim.AreEnemies(_player, v.Owner))) return true;
        if (v.Kind == EntityKind.Unit) return v.Root.Visible;
        var p = v.WorldPosition;
        return _world.Fog.IsVisible(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Z));
    }

    // Orders --------------------------------------------------------------------------------------------

    private void OnCommand(Command cmd)
    {
        if (cmd.Player != _player || Audio is not { } audio) return;
        switch (cmd.Type)
        {
            case CommandType.Build:
                audio.Play("build_place");
                break;
            case CommandType.Move or CommandType.AttackMove or CommandType.Patrol or CommandType.Interact:
                if (AckCue(cmd.Units) is { } cue) audio.Play(cue);
                break;
        }
    }

    /// <summary>The voice of the heaviest unit type in the group: a tank column answers like a tank.</summary>
    private string? AckCue(int[] ids)
    {
        string[] rank = ["artillery", "tank", "antiair", "recon", "drone", "sniper", "infantry", "medic", "worker"];
        var keys = ids.Select(_sim.Get).Where(e => e is { Kind: EntityKind.Unit }).Select(e => _sim.UnitDef(e!).Key).ToHashSet();
        return rank.FirstOrDefault(keys.Contains) is { } key ? "ack_" + key : null;
    }

    // Harvest --------------------------------------------------------------------------------------------

    /// <summary>
    /// A worker whose cargo grew since the last scan is working its source: an axe on wood, a pick on ore,
    /// a hoe on a farm, every second or so with a random lag so a crew never strikes in unison.
    /// </summary>
    private void ScanHarvest()
    {
        if (Audio is not { } audio) return;
        double now = Time.GetTicksMsec() / 1000.0;
        var listener = _camera.Focus;
        foreach (var e in _sim.Entities)
        {
            if (e.Kind != EntityKind.Unit || e.Order != OrderKind.Gather) continue;
            var prev = _gatherers.GetValueOrDefault(e.Id, (e.CarryAmount, 0));
            _gatherers[e.Id] = (e.CarryAmount, prev.Next);
            if (e.CarryAmount <= prev.Carry || now < prev.Next) continue;
            var pos = SimBridge.ToWorld(e.Position);
            if (pos.DistanceTo(listener) > 30f || !_world.Fog.InSight(e)) continue;
            if (HarvestCue(e) is { } cue && audio.PlayAt(cue, pos))
                _gatherers[e.Id] = (e.CarryAmount, now + _rng.RandfRange(0.9f, 1.5f));
        }
        if (_gatherers.Count > 200) foreach (var id in _gatherers.Keys.Where(id => _sim.Get(id) == null).ToList()) _gatherers.Remove(id);
    }

    private string? HarvestCue(Entity worker)
    {
        if (_sim.Get(worker.GatherTargetId) is not { } source) return null;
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
