using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>How the Grand Faisceau is paid, chosen when it is laid, like the two paths of the Planetary project.</summary>
public enum GreatBeamPath : byte { Arche, Conquest }

/// <summary>
/// The Grand Faisceau (design-age3-stellaire.md, section 6.2; plan-technique-age3.md, lot 6c), the wonder of age 3, on
/// the model of the First Petal (Simulation.Petal.cs). Construction swarms raise it anywhere in the capture disk around
/// the Sun (Simulation.Capture.cs, lot E1), once 20 of its Segments stand. Its site warns every player; once complete it counts down for 5 minutes,
/// seen by all, and wins the match at the end. Destroying it cancels everything.
/// The countdown only runs while the player holds every map its age opened (the Earth, the orbit and the system): an
/// opponent stops it from the Earth or the orbit without entering the system, and it resumes where it was when the
/// player holds them all again (the design's proposed rule, to be confirmed by Hugo).
/// It also waits for the enemies (lot 0 of plan-technique-age4.md): it only runs once every living enemy has been in the
/// system for <see cref="GameContent.GreatBeamGraceTicks"/>, or once it has waited <see cref="GameContent.GreatBeamRivalWaitTicks"/>
/// in all, whichever comes first.
/// The wait is counted from completion, even while the countdown would be suspended (a map lost), and never goes back to zero.
/// Nothing here runs in a match without the solar system, so ages 1 and 2 are unchanged. In a match that has the
/// galaxy, the Grand Faisceau opens it instead of winning (<see cref="CompleteGreatBeam"/>).
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Complete Swarm segments of the player: 1 % of the Sun captured each.</summary>
    public int StandingSegments(int player)
    {
        if (!Content.Buildings.Contains(GameContent.SwarmSegmentKey)) return 0;
        int def = Content.Buildings.IndexOf(GameContent.SwarmSegmentKey), n = 0;
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.IsComplete && e.DefIndex == def) n++;
        return n;
    }

    /// <summary>Arche when the player's Cohesion is at least 50 and it has no Light curtain, Conquest otherwise (50 % dearer).</summary>
    public GreatBeamPath GreatBeamPathFor(int player)
    {
        var p = _players[player];
        bool curtain = Content.Techs.Contains(GameContent.LightCurtainKey) && p.HasTech(Content.Techs.IndexOf(GameContent.LightCurtainKey));
        return !curtain && p.Cohesion >= Fix.FromInt(Content.GreatBeamArcheCohesion) ? GreatBeamPath.Arche : GreatBeamPath.Conquest;
    }

    /// <summary>The rule a construction site must meet (checked by <see cref="MeetsRequirements"/>): enough Segments standing.</summary>
    public string? GreatBeamRequirement(int player)
    {
        int standing = StandingSegments(player), needed = Content.GreatBeamSegments;
        return standing < needed ? $"{needed} Segments d'essaim debout requis ({standing}/{needed})" : null;
    }

    /// <summary>Why the player cannot lay its Grand Faisceau now (French, for buttons, the guide and bots), or null when it can, costs aside.</summary>
    public string? GreatBeamBlocker(int player)
    {
        var p = _players[player];
        int solar = TheatreIndex(GameContent.SolarTheatre);
        if (solar < 0) return "Pas de système solaire dans cette partie";
        if (p.Age < 3) return "Premier Pétale achevé requis";
        // Done once: a felled one raised anew would never count down again (UpdateGreatBeams).
        if (p.GreatBeamDone) return "Le Grand Faisceau a déjà ouvert la galaxie";
        if (!p.InTheatre(solar)) return "Il faut tenir le système solaire";
        if (FindGreatBeam(player) is { } beam) return beam.IsComplete ? "Grand Faisceau déjà achevé" : "Grand Faisceau déjà en chantier";
        return GreatBeamRequirement(player);
    }

    /// <summary>The player's Grand Faisceau, complete or not, or null.</summary>
    public Entity? FindGreatBeam(int player)
    {
        if (!Content.Buildings.Contains(GameContent.GreatBeamKey)) return null;
        int def = Content.Buildings.IndexOf(GameContent.GreatBeamKey);
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.DefIndex == def) return e;
        return null;
    }

    /// <summary>Whether the Grand Faisceau opens the galaxy in this match (<see cref="MatchSetup.MaxAge"/> 4) rather than winning it.</summary>
    public bool GreatBeamOpensGalaxy => TheatreIndex(GameContent.GalaxyTheatre) >= 0;

    public bool IsGreatBeam(Entity e) => e.Kind == EntityKind.Building && BuildingDef(e).Key == GameContent.GreatBeamKey;

    public int GreatBeamTicksRemaining(int player) =>
        _players[player].GreatBeamActive ? System.Math.Max(0, Content.GreatBeamCountdownTicks - _players[player].GreatBeamTicksDone) : 0;

    /// <summary>Progress of the countdown, 0 to 100.</summary>
    public int GreatBeamProgressPercent(int player) => _players[player].GreatBeamTicksDone * 100 / Content.GreatBeamCountdownTicks;

    /// <summary>The countdown waits: the player lost a map its age had opened, or the Grand Faisceau is on strike.</summary>
    public bool GreatBeamSuspended(int player)
    {
        var p = _players[player];
        if (!p.GreatBeamActive) return false;
        return !HoldsEveryOpenedMap(p) || Get(p.GreatBeamId) is { } beam && beam.IsOnStrike(Tick);
    }

    /// <summary>
    /// Ticks until every living enemy of the player has been on this map for the grace of
    /// <see cref="GameContent.GreatBeamGraceTicks"/> (0: they all have); <see cref="int.MaxValue"/> while one has never
    /// come. An enemy driven out after its arrival counts as arrived; an ally or a beaten enemy does not count.
    /// </summary>
    public int RivalsGraceLeft(int player, int theatre)
    {
        int left = 0;
        foreach (var o in _players)
        {
            if (o.Defeated || !AreEnemies(player, o.Index)) continue;
            int at = o.ArrivedAt(theatre);
            if (at < 0) return int.MaxValue;
            left = System.Math.Max(left, at + Content.GreatBeamGraceTicks - Tick);
        }
        return left;
    }

    /// <summary>Every living enemy has had its grace on this map: a victory countdown there may run.</summary>
    public bool RivalsSettled(int player, int theatre) => RivalsGraceLeft(player, theatre) == 0;

    /// <summary>
    /// Ticks before the complete Grand Faisceau of the player may count down: the grace of the last enemy, or what remains
    /// of the safety valve, whichever is shorter; 0 when it runs (or there is none).
    /// </summary>
    public int GreatBeamWaitLeft(int player)
    {
        var p = _players[player];
        if (!p.GreatBeamActive) return 0;
        int valve = System.Math.Max(0, Content.GreatBeamRivalWaitTicks - p.GreatBeamWaitTicks);
        return System.Math.Min(valve, RivalsGraceLeft(player, TheatreIndex(GameContent.SolarTheatre)));
    }

    /// <summary>The complete Grand Faisceau waits for the enemies before counting down (lot 0).</summary>
    public bool GreatBeamWaiting(int player) => GreatBeamWaitLeft(player) > 0;

    /// <summary>The enemies the player's Grand Faisceau waits for: alive, and not in the system for the whole grace yet.</summary>
    public IEnumerable<PlayerState> GreatBeamAwaitedRivals(int player)
    {
        int solar = TheatreIndex(GameContent.SolarTheatre);
        foreach (var o in _players)
        {
            if (o.Defeated || !AreEnemies(player, o.Index)) continue;
            int at = o.ArrivedAt(solar);
            if (at < 0 || at + Content.GreatBeamGraceTicks > Tick) yield return o;
        }
    }

    /// <summary>Every map whose age the player reached is held: the Earth, then the orbit at age 2, then the system at age 3.</summary>
    private bool HoldsEveryOpenedMap(PlayerState p)
    {
        foreach (var t in _theatres)
            if (t.Def.Age <= p.Age && !p.InTheatre(t.Index)) return false;
        return true;
    }

    private void AnnounceGreatBeamSite(Entity site)
    {
        if (IsGreatBeam(site)) Emit(SimEventType.GreatBeamStarted, site, site.Owner);
    }

    private void UpdateGreatBeams()
    {
        if (IsOver || TheatreIndex(GameContent.SolarTheatre) < 0) return;
        foreach (var p in _players)
        {
            // A Grand Faisceau that opened the galaxy is done: its countdown never starts again, whatever becomes of it.
            if (p.Defeated || p.GreatBeamDone) continue;
            if (!p.GreatBeamActive) { StartGreatBeamCountdown(p); continue; }
            var beam = Get(p.GreatBeamId);
            if (beam == null) { CancelGreatBeam(p); continue; }
            if (GreatBeamWaiting(p.Index)) { p.GreatBeamWaitTicks++; continue; }
            if (beam.IsOnStrike(Tick) || !HoldsEveryOpenedMap(p)) continue;
            p.GreatBeamTicksDone++;
            if (p.GreatBeamTicksDone < Content.GreatBeamCountdownTicks) continue;
            CompleteGreatBeam(p, beam);
            if (IsOver) return;
        }
    }

    private void StartGreatBeamCountdown(PlayerState p)
    {
        // Once a second is enough to notice a Grand Faisceau completed: no need to scan every entity each tick.
        if (Tick % TicksPerSecond != 0) return;
        var beam = FindGreatBeam(p.Index);
        if (beam == null || !beam.IsComplete) return;
        p.GreatBeamId = beam.Id;
        p.GreatBeamTicksDone = 0;
        Emit(SimEventType.GreatBeamCountdownStarted, beam, p.Index);
    }

    private void CancelGreatBeam(PlayerState p)
    {
        _events.Add(new SimEvent(SimEventType.GreatBeamCancelled, p.GreatBeamId, p.Index, Tick, 0, TheatreIndex(GameContent.SolarTheatre)));
        p.GreatBeamId = 0;
        p.GreatBeamTicksDone = 0;
    }

    /// <summary>
    /// The probe leaves for another star. In a match that has the galaxy (<see cref="MatchSetup.MaxAge"/> 4, once its map
    /// exists: lot 3 of plan-technique-age4.md), it opens that map to the player and stays done, like the First Petal
    /// opens the system: its Citadel, two Replicators, the arrival stock and the late arrival's catch-up (lot 4). Otherwise
    /// it wins the match, as it always has.
    /// </summary>
    private void CompleteGreatBeam(PlayerState p, Entity beam)
    {
        Emit(SimEventType.GreatBeamCompleted, beam, p.Index);
        int galaxy = TheatreIndex(GameContent.GalaxyTheatre);
        if (GreatBeamOpensGalaxy)
        {
            p.GreatBeamDone = true;
            p.GreatBeamId = 0;
            p.GreatBeamTicksDone = 0;
            if (!p.InTheatre(galaxy)) OpenTheatre(p, GameContent.GalaxyTheatre, _events);
            return;
        }
        IsOver = true;
        WinningTeam = p.Team;
        Victory = VictoryKind.GreatBeam;
        _events.Add(new SimEvent(SimEventType.MatchOver, 0, p.Team, Tick));
    }
}
