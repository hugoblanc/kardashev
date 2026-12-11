using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>How the Cerveau en couches is paid, chosen when it is laid, like the two paths of the Grand Faisceau.</summary>
public enum LayeredBrainPath : byte { Choir, Swallower }

/// <summary>
/// The two construction victories of the galaxy (lot 6c of plan-technique-age4.md; design-age4-galactique.md, section 6),
/// each after a countdown seen by every player:
/// <list type="bullet">
/// <item>Type III: the team holds <see cref="TypeIIIThreshold"/> stars of the galaxy, each counted once, and keeps them for
/// <see cref="GameContent.TypeIIICountdownTicks"/>; under the threshold the countdown goes back to zero.</item>
/// <item>Transcendance: the Cerveau en couches, laid in the disk of a star the team holds (not a home star) once it holds
/// <see cref="GameContent.LayeredBrainStars"/>, holds its star like a Collector and counts down once complete; it waits
/// while its star is disputed, and destroying it cancels everything. The stars are a prerequisite of the site only: once
/// laid, it counts down whatever the team holds elsewhere.</item>
/// </list>
/// Both follow the three rules of the Grand Faisceau (design, section 6.3): the countdown waits for the grace of the last
/// living enemy in the galaxy or for the safety valve (<see cref="RivalsGraceLeft"/>, lot 0), it is suspended while the
/// player (the team, for the Type III) does not hold every map its age opened, and every step is announced to all.
/// The state moves once a second, by a whole second: the stars held are read from the entities only then (plan, section 3.2),
/// and no cache of them is ever state. Two countdowns that end in the same second: the lowest seat wins, its Type III before
/// its Cerveau, as the First Petal and the Grand Faisceau always did (decision 63, settled once for the three).
/// Nothing here runs in a match without the galaxy, so ages 1 to 3 are unchanged.
/// </summary>
public sealed partial class Simulation
{
    private int GalaxyIndex => TheatreIndex(GameContent.GalaxyTheatre);

    private void UpdateGalaxyVictories()
    {
        int galaxy = GalaxyIndex;
        if (IsOver || galaxy < 0 || Tick % TicksPerSecond != 0) return;
        var holders = StarHolders(galaxy);
        int threshold = TypeIIIThreshold;
        foreach (var p in _players)
        {
            if (p.Defeated) continue;
            if (AdvanceTypeIII(p, galaxy, holders, threshold)) { WinGalaxy(p, VictoryKind.TypeIII, SimEventType.TypeIIICompleted, 0); return; }
            if (AdvanceLayeredBrain(p, galaxy, holders)) { WinGalaxy(p, VictoryKind.Transcendence, SimEventType.LayeredBrainCompleted, p.LayeredBrainId); return; }
        }
    }

    private void WinGalaxy(PlayerState p, VictoryKind kind, SimEventType completed, int entity)
    {
        _events.Add(new SimEvent(completed, entity, p.Index, Tick, 0, GalaxyIndex));
        IsOver = true;
        WinningTeam = p.Team;
        Victory = kind;
        _events.Add(new SimEvent(SimEventType.MatchOver, 0, p.Team, Tick));
    }

    // Type III ----------------------------------------------------------------------------------------

    /// <summary>One second of the team's Type III for this member; true when its countdown is over.</summary>
    private bool AdvanceTypeIII(PlayerState p, int galaxy, int[] holders, int threshold)
    {
        int held = 0;
        foreach (int h in holders)
            if (h == p.Team) held++;
        bool lead = IsTeamLead(p);
        if (held < threshold)
        {
            if (p.TypeIIIActive && lead) _events.Add(new SimEvent(SimEventType.TypeIIICancelled, 0, p.Index, Tick, held, galaxy));
            p.TypeIIIActive = false;
            p.TypeIIITicksDone = 0;
            return false;
        }
        if (!p.TypeIIIActive)
        {
            p.TypeIIIActive = true;
            p.TypeIIITicksDone = 0;
            if (lead) _events.Add(new SimEvent(SimEventType.TypeIIIStarted, 0, p.Index, Tick, held, galaxy));
            return false;
        }
        if (TypeIIIWaitLeft(p.Index) > 0) { p.TypeIIIWaitTicks += TicksPerSecond; return false; }
        if (!TeamHoldsEveryOpenedMap(p.Team)) return false;
        p.TypeIIITicksDone += TicksPerSecond;
        return p.TypeIIITicksDone >= Content.TypeIIICountdownTicks;
    }

    /// <summary>The living member of the team with the lowest seat: the one whose Type III steps are announced, once per team.</summary>
    private bool IsTeamLead(PlayerState p)
    {
        foreach (var o in _players)
            if (!o.Defeated && o.Team == p.Team) return o.Index == p.Index;
        return false;
    }

    /// <summary>Every living member of the team holds every map its age opened: a Type III stops when any of them loses one.</summary>
    private bool TeamHoldsEveryOpenedMap(int team)
    {
        foreach (var o in _players)
            if (!o.Defeated && o.Team == team && !HoldsEveryOpenedMap(o)) return false;
        return true;
    }

    public int TypeIIITicksRemaining(int player) =>
        _players[player].TypeIIIActive ? System.Math.Max(0, Content.TypeIIICountdownTicks - _players[player].TypeIIITicksDone) : 0;

    public int TypeIIIProgressPercent(int player) => _players[player].TypeIIITicksDone * 100 / Content.TypeIIICountdownTicks;

    /// <summary>Ticks before the team's Type III may count down: the grace of the last enemy or the valve, whichever is shorter.</summary>
    public int TypeIIIWaitLeft(int player)
    {
        var p = _players[player];
        if (!p.TypeIIIActive) return 0;
        int valve = System.Math.Max(0, Content.GreatBeamRivalWaitTicks - p.TypeIIIWaitTicks);
        return System.Math.Min(valve, RivalsGraceLeft(player, GalaxyIndex));
    }

    public bool TypeIIIWaiting(int player) => TypeIIIWaitLeft(player) > 0;

    /// <summary>The team's Type III does not count down: a member lost a map its age had opened.</summary>
    public bool TypeIIISuspended(int player) => _players[player].TypeIIIActive && !TeamHoldsEveryOpenedMap(_players[player].Team);

    // Transcendance -----------------------------------------------------------------------------------

    /// <summary>Choir when the player's Cohesion is at least 50 and it plundered no ruin, Swallower otherwise (50 % dearer).</summary>
    public LayeredBrainPath LayeredBrainPathFor(int player)
    {
        var p = _players[player];
        // Lot 6e adds "no star siphoned" here.
        foreach (var r in _ruins)
            if (r.PillagedBy == player) return LayeredBrainPath.Swallower;
        return p.Cohesion >= Fix.FromInt(Content.LayeredBrainChoirCohesion) ? LayeredBrainPath.Choir : LayeredBrainPath.Swallower;
    }

    /// <summary>The rule a site must meet (checked by <see cref="MeetsRequirements"/>): enough stars held by the team.</summary>
    public string? LayeredBrainRequirement(int player)
    {
        int held = StarsHeld(player), needed = Content.LayeredBrainStars;
        return held < needed ? $"{needed} étoiles tenues requises ({held}/{needed})" : null;
    }

    /// <summary>Why the player cannot lay its Cerveau en couches now (French, for buttons, the guide and bots), or null when it can, costs aside.</summary>
    public string? LayeredBrainBlocker(int player)
    {
        int galaxy = GalaxyIndex;
        if (galaxy < 0) return "Pas de bras galactique dans cette partie";
        if (_players[player].Age < 4) return "Grand Faisceau achevé requis";
        if (!_players[player].InTheatre(galaxy)) return "Il faut tenir le bras galactique";
        if (FindLayeredBrain(player) is { } brain) return brain.IsComplete ? "Cerveau en couches déjà achevé" : "Cerveau en couches déjà en chantier";
        return LayeredBrainRequirement(player);
    }

    /// <summary>The player's Cerveau en couches, complete or not, or null.</summary>
    public Entity? FindLayeredBrain(int player)
    {
        if (!Content.Buildings.Contains(GameContent.LayeredBrainKey)) return null;
        int def = Content.Buildings.IndexOf(GameContent.LayeredBrainKey);
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.DefIndex == def) return e;
        return null;
    }

    public bool IsLayeredBrain(Entity e) => e.Kind == EntityKind.Building && BuildingDef(e).Key == GameContent.LayeredBrainKey;

    /// <summary>
    /// The Cerveau stands only in the disk of a star its owner's team holds (design, section 6.2), and never at a seat's home
    /// star: the start zone reserves those to their seat for the whole match, so a Cerveau there could never be disputed,
    /// and the parade of the design (an enemy Collector in its disk, decision 70) would not exist.
    /// </summary>
    private bool LayeredBrainSiteAllows(int player, Theatre t, BuildingDef def, int disk)
    {
        if (def.Key != GameContent.LayeredBrainKey) return true;
        return disk >= 0 && t.Stars[disk].Seat < 0 && StarHolders(t.Index)[disk] == _players[player].Team;
    }

    public int LayeredBrainTicksRemaining(int player) =>
        _players[player].LayeredBrainActive ? System.Math.Max(0, Content.LayeredBrainCountdownTicks - _players[player].LayeredBrainTicksDone) : 0;

    public int LayeredBrainProgressPercent(int player) => _players[player].LayeredBrainTicksDone * 100 / Content.LayeredBrainCountdownTicks;

    public int LayeredBrainWaitLeft(int player)
    {
        var p = _players[player];
        if (!p.LayeredBrainActive) return 0;
        int valve = System.Math.Max(0, Content.GreatBeamRivalWaitTicks - p.LayeredBrainWaitTicks);
        return System.Math.Min(valve, RivalsGraceLeft(player, GalaxyIndex));
    }

    public bool LayeredBrainWaiting(int player) => LayeredBrainWaitLeft(player) > 0;

    /// <summary>The star of the player's complete Cerveau is disputed: an enemy Collector stands complete in its disk.</summary>
    public bool LayeredBrainStarDisputed(int player) =>
        Get(_players[player].LayeredBrainId) is { } brain && !HoldsBrainStar(brain, StarHolders(brain.Theatre));

    /// <summary>The countdown waits: a map lost, a strike, or its star disputed.</summary>
    public bool LayeredBrainSuspended(int player) =>
        Get(_players[player].LayeredBrainId) is { } brain && BrainSuspended(_players[player], brain, StarHolders(brain.Theatre));

    private bool BrainSuspended(PlayerState p, Entity brain, int[] holders) =>
        !HoldsEveryOpenedMap(p) || brain.IsOnStrike(Tick) || !HoldsBrainStar(brain, holders);

    private bool HoldsBrainStar(Entity brain, int[] holders)
    {
        int disk = DiskAt(_theatres[brain.Theatre], brain.TileX, brain.TileY, BuildingDef(brain).Size);
        return disk >= 0 && holders[disk] == _players[brain.Owner].Team;
    }

    private void AnnounceLayeredBrainSite(Entity site)
    {
        if (IsLayeredBrain(site)) Emit(SimEventType.LayeredBrainStarted, site, site.Owner);
    }

    /// <summary>One second of the player's Cerveau en couches; true when its countdown is over.</summary>
    private bool AdvanceLayeredBrain(PlayerState p, int galaxy, int[] holders)
    {
        if (!p.LayeredBrainActive)
        {
            if (FindLayeredBrain(p.Index) is { IsComplete: true } complete)
            {
                p.LayeredBrainId = complete.Id;
                p.LayeredBrainTicksDone = 0;
                Emit(SimEventType.LayeredBrainCountdownStarted, complete, p.Index);
            }
            return false;
        }
        var brain = Get(p.LayeredBrainId);
        if (brain == null)
        {
            _events.Add(new SimEvent(SimEventType.LayeredBrainCancelled, p.LayeredBrainId, p.Index, Tick, 0, galaxy));
            p.LayeredBrainId = 0;
            p.LayeredBrainTicksDone = 0;
            return false;
        }
        if (LayeredBrainWaitLeft(p.Index) > 0) { p.LayeredBrainWaitTicks += TicksPerSecond; return false; }
        if (BrainSuspended(p, brain, holders)) return false;
        p.LayeredBrainTicksDone += TicksPerSecond;
        return p.LayeredBrainTicksDone >= Content.LayeredBrainCountdownTicks;
    }

    /// <summary>The enemies a countdown on this map waits for: alive, and not there for the whole grace yet.</summary>
    public IEnumerable<PlayerState> AwaitedRivals(int player, int theatre)
    {
        foreach (var o in _players)
        {
            if (o.Defeated || !AreEnemies(player, o.Index)) continue;
            int at = o.ArrivedAt(theatre);
            if (at < 0 || at + Content.GreatBeamGraceTicks > Tick) yield return o;
        }
    }
}
