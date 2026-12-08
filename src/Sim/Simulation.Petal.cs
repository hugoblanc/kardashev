using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// The First Petal (design-age2-planetaire.md, sections 3 and 8; plan-technique-age2.md, lot 6c), the wonder of
/// age 2. Cargos raise it on the player's own L1 slot, in the middle of the orbit, at reach of the opponent. Once
/// complete it counts down (<see cref="GameContent.PetalCountdownTicks"/>), as an Age of Empires wonder: every
/// player is warned at each step, and destroying it cancels everything. At the end of the countdown it wins a match
/// whose last age is 2, as the Planetary project wins a match whose last age is 1; in a match that has the solar
/// system it opens that map to the player instead, once (plan-technique-age3.md, section 3.2).
/// Nothing here runs in a match without orbit, so an age 1 match is unchanged.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>The L1 slot of this player, where its Petal must stand; null when the match has no orbit or no slot for it.</summary>
    public TheatreSite? PetalSite(int player)
    {
        int orbit = TheatreIndex(GameContent.OrbitTheatre);
        if (orbit < 0) return null;
        foreach (var s in _theatres[orbit].Sites)
            if (s.Kind == SiteKind.LagrangePetal && s.Seat == player) return s;
        return null;
    }

    /// <summary>Why the player cannot order its Petal now (French, for buttons and bots), or null when it can, costs aside.</summary>
    public string? PetalBlocker(int player)
    {
        var p = _players[player];
        int orbit = TheatreIndex(GameContent.OrbitTheatre);
        if (orbit < 0 || PetalSite(player) is not { } site) return "Pas d'orbite dans cette partie";
        if (!p.PlanetaryDone) return "Projet planétaire achevé requis";
        if (p.PetalDone) return "Premier Pétale déjà achevé";
        if (!p.InTheatre(orbit)) return "Il faut tenir l'orbite";
        if (FindPetal(player) != null) return p.PetalActive ? "Premier Pétale déjà achevé" : "Premier Pétale déjà en chantier";
        if (!_theatres[orbit].Map.CanPlace(site.TileX, site.TileY, site.Size)) return "Votre emplacement de L1 est occupé";
        return null;
    }

    /// <summary>The player's Petal, complete or not, or null.</summary>
    public Entity? FindPetal(int player)
    {
        if (!Content.Buildings.Contains(GameContent.PetalKey)) return null;
        int def = Content.Buildings.IndexOf(GameContent.PetalKey);
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.DefIndex == def) return e;
        return null;
    }

    public bool IsPetal(Entity e) => e.Kind == EntityKind.Building && BuildingDef(e).Key == GameContent.PetalKey;

    public int PetalTicksRemaining(int player) =>
        _players[player].PetalActive ? System.Math.Max(0, Content.PetalCountdownTicks - _players[player].PetalTicksDone) : 0;

    /// <summary>Progress of the countdown, 0 to 100.</summary>
    public int PetalProgressPercent(int player) => _players[player].PetalTicksDone * 100 / Content.PetalCountdownTicks;

    /// <summary>
    /// Marked slots kept for one seat and one building: the First Petal on L1, the Swarm segments and the Great Beam on
    /// the capture ring of the solar system (plan-technique-age3.md, section 3.3).
    /// </summary>
    private static readonly (SiteKind Kind, string Building)[] SeatedSites =
    [
        (SiteKind.LagrangePetal, GameContent.PetalKey),
        (SiteKind.SwarmSegment, GameContent.SwarmSegmentKey),
        (SiteKind.GreatBeam, GameContent.GreatBeamKey),
    ];

    /// <summary>
    /// The marked slots are kept for what the design puts there: a building with a seated slot goes only exactly on one
    /// of its player's slots, and no other building covers any slot but the geostationary ones (so nobody walls in the
    /// slot of another). The geostationary slots of the orbit are not reserved.
    /// </summary>
    private static bool SiteAllows(int player, Theatre t, BuildingDef def, int tileX, int tileY)
    {
        if (SeatedKind(def.Key) is { } kind)
        {
            foreach (var s in t.Sites)
                if (s.Kind == kind && s.Seat == player && s.TileX == tileX && s.TileY == tileY) return true;
            return false;
        }
        foreach (var s in t.Sites)
            if (s.Kind != SiteKind.Geostationary && new TileRect(s.TileX, s.TileY, s.Size, s.Size).Overlaps(tileX, tileY, def.Size)) return false;
        return true;
    }

    private static SiteKind? SeatedKind(string building)
    {
        foreach (var (kind, key) in SeatedSites)
            if (key == building) return kind;
        return null;
    }

    /// <summary>A Petal site went up: every player hears of it, as the design wants the passage to type II seen by all.</summary>
    private void AnnouncePetalSite(Entity site)
    {
        if (IsPetal(site)) Emit(SimEventType.PetalStarted, site, site.Owner);
    }

    private void UpdatePetals()
    {
        if (IsOver || TheatreIndex(GameContent.OrbitTheatre) < 0) return;
        foreach (var p in _players)
        {
            // A Petal that opened the system is done: its countdown never starts again, whatever becomes of it.
            if (p.Defeated || p.PetalDone) continue;
            if (!p.PetalActive) { StartPetalCountdown(p); continue; }
            var petal = Get(p.PetalId);
            if (petal == null) { CancelPetal(p); continue; }
            if (petal.IsOnStrike(Tick)) continue;
            p.PetalTicksDone++;
            if (p.PetalTicksDone < Content.PetalCountdownTicks) continue;
            CompletePetal(p, petal);
            if (IsOver) return;
        }
    }

    private void StartPetalCountdown(PlayerState p)
    {
        // A free slot holds no Petal: no need to scan every entity each tick.
        if (PetalSite(p.Index) is not { } site || _theatres[TheatreIndex(GameContent.OrbitTheatre)].Map.CanPlace(site.TileX, site.TileY, site.Size)) return;
        var petal = FindPetal(p.Index);
        if (petal == null || !petal.IsComplete) return;
        p.PetalId = petal.Id;
        p.PetalTicksDone = 0;
        Emit(SimEventType.PetalCountdownStarted, petal, p.Index);
    }

    private void CancelPetal(PlayerState p)
    {
        // Not TheatreOfId: a Petal lost with the whole orbit was cleaned up the tick before, and a Petal is always in orbit.
        _events.Add(new SimEvent(SimEventType.PetalCancelled, p.PetalId, p.Index, Tick, 0, TheatreIndex(GameContent.OrbitTheatre)));
        p.PetalId = 0;
        p.PetalTicksDone = 0;
    }

    /// <summary>
    /// The passage to type II. In a match that has the solar system (<see cref="MatchSetup.MaxAge"/> 3), it opens that
    /// map to the player: its Forge, two Construction swarms and a stock (<see cref="OpenTheatre"/>), and the Petal
    /// stays in orbit with no other effect, so destroying it later closes nothing. Otherwise it ends the match.
    /// </summary>
    private void CompletePetal(PlayerState p, Entity petal)
    {
        Emit(SimEventType.PetalCompleted, petal, p.Index);
        int solar = TheatreIndex(GameContent.SolarTheatre);
        if (solar >= 0)
        {
            p.PetalDone = true;
            p.PetalId = 0;
            p.PetalTicksDone = 0;
            // The sandbox may have put every player there already.
            if (!p.InTheatre(solar)) OpenTheatre(p, GameContent.SolarTheatre, _events);
            return;
        }
        IsOver = true;
        WinningTeam = p.Team;
        Victory = VictoryKind.Petal;
        _events.Add(new SimEvent(SimEventType.MatchOver, 0, p.Team, Tick));
    }
}
