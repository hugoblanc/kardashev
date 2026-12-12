using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The solar system (plan-technique-age3.md, lot 7b), on the model of <see cref="OrbitModule"/>: Essaims that mine the belt
/// and the planets, Segments in the capture disk around the Sun, Substrats de calcul and a Station d'écopage, more
/// Forges for population, a fleet that guards the ring and strikes enemy Forges (<c>SolarModule.Fleet.cs</c>), the Great
/// Beam (<see cref="GreatBeamModule"/>), and the ways back: a Swarm seed from a Dock when the system is lost, a Return
/// shuttle from a Forge when the orbit is. It keeps its own lists of the system, so every order it gives names
/// system units only, and orbit orders (the Seed) name orbit Docks only.
/// Inert in a match without the system, and for a player whose Petal has not opened it: an age 1 or 2 match is unchanged.
/// </summary>
internal sealed partial class SolarModule
{
    private readonly List<Entity> _swarms = new();
    private readonly List<Entity> _forges = new();
    private readonly List<Entity> _buildings = new();
    private readonly List<Entity> _fleet = new();
    private readonly RegenerationRetreat _regen = new();
    private readonly List<Entity> _enemyFleet = new();
    private readonly List<Entity> _enemySwarms = new();
    private readonly List<Entity> _enemyForges = new();
    private readonly List<Entity> _enemyBuildings = new();
    private readonly List<Entity> _nodes = new();
    private readonly Dictionary<int, int> _gatherers = new();
    private readonly GreatBeamModule _beam = new();
    private int _solar = -1;

    /// <summary>Helium-3 the bot keeps in stock once it has a Station: Frégates and the Return capsule burn it.</summary>
    private const int HeliumTarget = 400;
    /// <summary>Segments standing before the module spends on anything but Essaims and Segments.</summary>
    private const int EconomyFirst = 4;
    /// <summary>Advanced materials under which the orbit sends supplies to the system (lot E2).</summary>
    private const int SupplyMaterialsBelow = 600;
    /// <summary>Flux in stock from which a Fonderie solaire turns the surplus into Advanced materials (decision 75, lot E2).</summary>
    private const int SpareFlux = 1500;

    /// <summary>Segments of the bot standing and finished, for the Great Beam and match summaries.</summary>
    public int CompleteSegments { get; private set; }
    /// <summary>Strikes launched on an enemy Forge, for match summaries.</summary>
    public int Attacks { get; private set; }

    public static bool InPlay(Simulation sim) => sim.TheatreIndex(GameContent.SolarTheatre) >= 0;

    public void Think(BotContext c, SolarProfile p)
    {
        _solar = c.Sim.TheatreIndex(GameContent.SolarTheatre);
        if (_solar < 0 || !c.Me.PetalDone) return;
        Refresh(c);
        if (!c.Me.InTheatre(_solar))
        {
            _attacking = false;
            ReturnToSystem(c);
            return;
        }
        ReturnToOrbit(c);
        // Before the fleet's orders: its wounded that regenerate (the Nuée d'assemblage, japan.md) wait at the Forge.
        if (Home() is { } forge)
        {
            _regen.Think(c, _fleet, forge.Position);
            _fleet.RemoveAll(u => _regen.Resting(u.Id));
        }
        bool pursuit = EnemyOnlyInSystem(c);
        // The orbit's Orbital mass and the Earth's Food sent on as an Essaim and Advanced materials (lot E2), from an idle Dock.
        Supplies.Launch(c, GameContent.SolarSupplyKey, c.Sim.TheatreIndex(GameContent.OrbitTheatre), GameContent.SolarTheatre,
            Supplies.Short(c.Me.AdvancedMaterials, SupplyMaterialsBelow) || c.Me.Food > Fix.FromInt(OrbitModule.SpareFood));
        TrainSwarms(c, p);
        Gather(c, p);
        StaffSites(c);
        RaiseSegments(c, p);
        // Right after the 20th Segment, before the system spends on anything else.
        _beam.Think(c, this, Home());
        Expand(c, p);
        BuildFoundry(c, p);
        BuildSubstrate(c, p);
        BuildStation(c, p);
        BuildYard(c);
        BuildLances(c, p);
        BuildFleet(c, p, pursuit);
        Upgrade(c, p);
        Steer(c, p, pursuit);
        Tend(c);
        _scout.Think(c, _solar, Home(), _swarms.Count, PopFree(c));
    }

    private readonly Scout _scout = new(GameContent.SolarProbeKey);

    private void Refresh(BotContext c)
    {
        _swarms.Clear(); _forges.Clear(); _buildings.Clear(); _fleet.Clear(); _raiders.Clear(); _tenders.Clear(); _enemyFleet.Clear(); _enemySwarms.Clear(); _enemyForges.Clear();
        _enemyBuildings.Clear(); _nodes.Clear(); _gatherers.Clear();
        CompleteSegments = 0;
        foreach (var e in c.Sim.Entities)
        {
            if (!e.Alive || e.Theatre != _solar) continue;
            if (e.Kind == EntityKind.ResourceNode) { _nodes.Add(e); continue; }
            bool mine = e.Owner == c.Player;
            if (!mine && !c.Sim.AreEnemies(c.Player, e.Owner)) continue;
            if (e.Kind == EntityKind.Building)
            {
                (mine ? _buildings : _enemyBuildings).Add(e);
                string key = c.Sim.BuildingDef(e).Key;
                if (key == GameContent.StellarForgeKey) (mine ? _forges : _enemyForges).Add(e);
                else if (mine && key == GameContent.SwarmSegmentKey && e.IsComplete) CompleteSegments++;
                continue;
            }
            var def = c.Sim.UnitDef(e);
            if (mine && def.CanGather)
            {
                _swarms.Add(e);
                if (e.Order is OrderKind.Gather or OrderKind.ReturnCargo) _gatherers[e.GatherTargetId] = _gatherers.GetValueOrDefault(e.GatherTargetId) + 1;
            }
            else if (!mine && def.CanGather) _enemySwarms.Add(e);
            else if (mine && FleetMath.IsTender(def)) _tenders.Add(e);
            else if (FleetMath.IsWarship(def)) (mine ? (def.BaseUnit ?? def.Key) == GameContent.SolarSailKey ? _raiders : _fleet : _enemyFleet).Add(e);
        }
    }

    /// <summary>The first complete Forge (smallest id): where the fleet waits and new buildings go.</summary>
    private Entity? Home()
    {
        foreach (var f in _forges) if (f.IsComplete) return f;
        return null;
    }

    /// <summary>
    /// An enemy that holds nothing but the system (no Centre de gouvernement, no Dock): the match ends only if its Forges
    /// fall, so the fleet goes for them whatever the level's caution. Its galaxy is not looked at (lot 7a of
    /// plan-technique-age4.md): one that also holds it is hunted here all the same, and is then left with the galaxy, where
    /// no bot goes before lot 7b.
    /// </summary>
    private bool EnemyOnlyInSystem(BotContext c)
    {
        int orbit = c.Sim.TheatreIndex(GameContent.OrbitTheatre);
        foreach (var p in c.Sim.Players)
            if (!p.Defeated && c.Sim.AreEnemies(c.Player, p.Index) && p.InTheatre(_solar)
                && !p.InTheatre(Simulation.Ground) && (orbit < 0 || !p.InTheatre(orbit))) return true;
        return false;
    }

    // Ways back (design-age3-stellaire.md, section 2.2) ----------------------------------------------------

    /// <summary>
    /// The Swarm seed the bot saves for, or null: the system is lost, the orbit holds and the seed may be trained. Its
    /// price is set aside by <see cref="SaveForSolar"/> before the Earth and the orbit spend, which share its stocks.
    /// </summary>
    private static UnitDef? WantedSeed(BotContext c)
    {
        int solar = c.Sim.TheatreIndex(GameContent.SolarTheatre), orbit = c.Sim.TheatreIndex(GameContent.OrbitTheatre);
        if (solar < 0 || orbit < 0 || !c.Me.PetalDone || c.Me.InTheatre(solar) || !c.Me.InTheatre(orbit)) return null;
        var seed = Returns.Unit(c, Delivery.SwarmSeed);
        // A Vaisseau de retour from the galaxy brings the system back already (GalaxyModule): one way back is enough.
        if (seed == null || c.Sim.DeliveryBlocker(c.Player, seed) != null || c.Galaxy >= 0 && Returns.Underway(c, Delivery.GalacticReturn)) return null;
        return seed;
    }

    /// <summary>
    /// Called right after the Earth's construction (which sets the reserve anew): the systems, the economy and the orbit
    /// that think next leave alone the part already in stock of the Swarm seed's price, or of the Grand Faisceau's, so
    /// that tight stocks still pay it. Only that part: a missing stock (Compute before a Centre de données or a Substrat) must not
    /// freeze the purchases paid in the others, among them the Substrats that make it.
    /// </summary>
    public static void SaveForSolar(BotContext c)
    {
        if (WantedSeed(c) is { } seed) c.Reserve(c.InStock(c.Price(seed)));
        else if (GreatBeamModule.Wanted(c) is { } beam) c.Reserve(c.InStock(c.Sim.BuildingCost(c.Player, beam)));
    }

    /// <summary>The system is lost while the orbit holds: a Swarm seed from an idle Dock, with the stock kept aside since <see cref="SaveForSolar"/>.</summary>
    private void ReturnToSystem(BotContext c)
    {
        if (WantedSeed(c) is not { } seed || !c.Me.CanAfford(c.Price(seed))) return;
        int orbit = c.Sim.TheatreIndex(GameContent.OrbitTheatre);
        string dock = c.Sim.Theatres[orbit].Def.AnchorBuilding;
        foreach (var e in c.Sim.Entities)
        {
            if (!e.Alive || e.Owner != c.Player || e.Theatre != orbit || e.Kind != EntityKind.Building || !e.IsComplete) continue;
            if (c.Sim.BuildingDef(e).Key != dock || e.ProductionQueue.Count > 0) continue;
            c.Issue(Command.Train(c.Player, e.Id, seed.Index));
            return;
        }
    }

    /// <summary>The orbit is lost while the system holds: a Return shuttle from a Forge, paid in Flux only.</summary>
    private void ReturnToOrbit(BotContext c)
    {
        var shuttle = Returns.Unit(c, Delivery.ReturnShuttle);
        if (shuttle == null || c.Sim.DeliveryBlocker(c.Player, shuttle) != null || Returns.Underway(c, Delivery.StationModule)) return;
        foreach (var f in _forges)
            if (f.IsComplete && f.ProductionQueue.Count == 0) { Returns.TrainOrSave(c, f, shuttle); return; }
        c.Reserve(c.Price(shuttle));
    }

    /// <summary>
    /// What the system needs on the Earth: a Centre de données for Compute, which the system makes only with Substrats. Wanted for
    /// a Swarm seed once the system is lost, and for the Grand Faisceau once 15 Segments stand. Null otherwise, and
    /// always in a match without the system.
    /// </summary>
    public static string? EarthWish(Simulation sim, int player)
    {
        var me = sim.Players[player];
        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        if (solar < 0 || !me.PetalDone || !me.InTheatre(Simulation.Ground)) return null;
        if (ComputeWanted(sim, player, solar) is not { } wanted || me.Compute >= Fix.FromInt(wanted)) return null;
        int dataCenter = sim.Content.Buildings.IndexOf(GameContent.DataCenterKey);
        foreach (var e in sim.Entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.Theatre == Simulation.Ground && e.DefIndex == dataCenter) return null;
        return GameContent.DataCenterKey;
    }

    /// <summary>Segments standing from which the Earth prepares the Compute of the Grand Faisceau (it asks 20).</summary>
    private const int BeamComputeSegments = 15;

    private static int? ComputeWanted(Simulation sim, int player, int solar)
    {
        if (!sim.Players[player].InTheatre(solar)) return sim.UnitCost(player, sim.Content.Units[GameContent.SwarmSeedKey]).Compute;
        // A Grand Faisceau that opened the galaxy is never raised again (GreatBeamModule.Wanted): no Compute saved for it.
        if (!sim.Content.Buildings.Contains(GameContent.GreatBeamKey) || sim.Players[player].GreatBeamDone || sim.FindGreatBeam(player) != null) return null;
        if (sim.StandingSegments(player) < BeamComputeSegments) return null;
        return sim.BuildingCost(player, sim.Content.Buildings[GameContent.GreatBeamKey]).Compute;
    }

    // Economy ------------------------------------------------------------------------------------------------

    private int PopFree(BotContext c)
    {
        var grid = c.Me.EconomyIn(_solar);
        int queued = 0;
        foreach (var b in _buildings) foreach (int q in b.ProductionQueue) queued += c.Sim.Content.Units[q].Pop;
        return grid.PopCap - grid.PopUsed - queued;
    }

    private void TrainSwarms(BotContext c, SolarProfile p)
    {
        var swarm = c.Sim.Content.Units[GameContent.ConstructionSwarmKey];
        int queued = 0;
        foreach (var f in _forges) foreach (int q in f.ProductionQueue) if (q == swarm.Index) queued++;
        if (_swarms.Count + queued >= p.Swarms || PopFree(c) < swarm.Pop) return;
        foreach (var f in _forges)
            if (f.IsComplete && f.ProductionQueue.Count == 0 && Affordable(c, c.Price(swarm)))
            {
                c.Issue(Command.Train(c.Player, f.Id, swarm.Index));
                c.Reserve(c.Price(swarm));
                return;
            }
    }

    /// <summary>
    /// Idle Essaims go to the deposit with the shortest round trip to a drop-off; one goes for Helium-3 while the stock
    /// is short and a Station stands. Essaims near enemy ships run back to a Forge (Normal and Hard).
    /// </summary>
    private void Gather(BotContext c, SolarProfile p)
    {
        bool wantHelium = WantsHelium(c);
        foreach (var u in _swarms)
        {
            if (c.Busy.Contains(u.Id) || u.Order == OrderKind.Build) continue;
            if (p.SwarmsFlee && u.Order != OrderKind.Move && NearEnemyShip(u.Position, 8) && c.Nearest(_forges, u.Position) is { } refuge
                && !BotContext.Within(u.Position, refuge.Position, 6))
            {
                c.Issue(Command.Move(c.Player, [u.Id], refuge.Position));
                continue;
            }
            if (u.Order != OrderKind.Idle) continue;
            var kind = wantHelium ? ResourceKind.Helium3 : ResourceKind.AdvancedMaterials;
            var node = PickNode(c, u.Position, kind) ?? PickNode(c, u.Position, null);
            if (node == null) continue;
            if (c.Sim.NodeDef(node).Gives == ResourceKind.Helium3) wantHelium = false;
            c.Issue(Command.Interact(c.Player, [u.Id], node.Id));
            _gatherers[node.Id] = _gatherers.GetValueOrDefault(node.Id) + 1;
        }
    }

    private bool WantsHelium(BotContext c)
    {
        if (c.Me.Helium3 >= Fix.FromInt(HeliumTarget) || !HasComplete(c, GameContent.ScoopStationKey)) return false;
        foreach (var n in _nodes)
            if (c.Sim.NodeDef(n).Gives == ResourceKind.Helium3 && _gatherers.GetValueOrDefault(n.Id) > 0) return false;
        return true;
    }

    /// <summary>Deposit of that kind (any when null) with the shortest round trip to a drop-off that takes it, not full, away from enemies.</summary>
    private Entity? PickNode(BotContext c, FixVec2 from, ResourceKind? kind)
    {
        Entity? best = null;
        long bestScore = long.MaxValue;
        foreach (var n in _nodes)
        {
            var def = c.Sim.NodeDef(n);
            if (n.Amount <= 0 || kind != null && def.Gives != kind || _gatherers.GetValueOrDefault(n.Id) >= def.MaxGatherers || Dangerous(n.Position)) continue;
            var drop = NearestDropOff(c, n.Position, def.Gives);
            if (drop == null) continue;
            long score = 2 * Tiles(n.Position, drop.Position) + Tiles(n.Position, from) / 2;
            if (score < bestScore) { bestScore = score; best = n; }
        }
        return best;
    }

    private Entity? NearestDropOff(BotContext c, FixVec2 from, ResourceKind kind)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var b in _buildings)
        {
            if (!b.IsComplete || System.Array.IndexOf(c.Sim.BuildingDef(b).DropOff, kind) < 0) continue;
            long d = BotContext.Dist2(b.Position, from);
            if (d < bestD) { bestD = d; best = b; }
        }
        return best;
    }

    private bool NearEnemyShip(FixVec2 p, int tiles)
    {
        foreach (var e in _enemyFleet) if (BotContext.Within(p, e.Position, tiles)) return true;
        return false;
    }

    /// <summary>Within reach of an enemy ship or under an enemy Forge, which its fleet guards.</summary>
    private bool Dangerous(FixVec2 p)
    {
        foreach (var f in _enemyForges) if (BotContext.Within(p, f.Position, 16)) return true;
        return NearEnemyShip(p, 10);
    }

    private static long Tiles(FixVec2 a, FixVec2 b) => FixVec2.Distance(a, b).ToIntFloor();

    /// <summary>A site of the system whose builder died or went back to mining gets the nearest free Essaim.</summary>
    private void StaffSites(BotContext c)
    {
        foreach (var b in _buildings)
        {
            if (b.IsComplete || Staffed(b)) continue;
            if (FreeSwarm(c, b.Position) is { } builder) c.Issue(Command.Interact(c.Player, [builder.Id], b.Id));
        }
    }

    private bool Staffed(Entity site)
    {
        foreach (var u in _swarms) if (u.Order == OrderKind.Build && u.TargetId == site.Id) return true;
        return false;
    }

    /// <summary>Nearest Essaim not building nor ordered this think, the ones carrying little first (their load would wait).</summary>
    public Entity? FreeSwarm(BotContext c, FixVec2 near)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var u in _swarms)
        {
            if (c.Busy.Contains(u.Id) || u.Order == OrderKind.Build) continue;
            long d = BotContext.Dist2(u.Position, near) + (u.CarryAmount > Fix.FromInt(5) ? BotContext.Tiles2(40) : 0);
            if (d < bestD) { bestD = d; best = u; }
        }
        return best;
    }

    /// <summary>
    /// Segments in the capture disk (lot E1), on the best free spot of the bot's side of the Sun (<see cref="CaptureSpot"/>),
    /// a few sites at a time, up to the level's count.
    /// </summary>
    private void RaiseSegments(BotContext c, SolarProfile p)
    {
        var def = c.Sim.Content.Buildings[GameContent.SwarmSegmentKey];
        int segments = Count(c, GameContent.SwarmSegmentKey), rising = Count(c, GameContent.SwarmSegmentKey) - CompleteSegments;
        if (segments >= p.Segments || rising >= p.SegmentSites || Home() is not { } home) return;
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!Affordable(c, cost)) { c.Reserve(cost); return; }
        if (CaptureSpot(c, def, home.Position) is not { } spot || FreeSwarm(c, FixVec2.TileCenter(spot.X, spot.Y)) is not { } builder) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.X, spot.Y));
        c.Reserve(cost);
    }

    /// <summary>
    /// The free spot of the capture disk for this building that yields the most, the nearest the Sun, on the bot's side of
    /// it (within a quarter turn of the direction of <paramref name="home"/>), the nearest that direction first, out of
    /// danger; null when none. It reads the disk from the map like any spot, not from a list of slots.
    /// </summary>
    public (int X, int Y)? CaptureSpot(BotContext c, BuildingDef def, FixVec2 home)
    {
        var t = c.Sim.Theatres[_solar];
        if (t.Solar is not { } disk) return null;
        double hx = t.Hub.X, hy = t.Hub.Y, half = def.Size / 2.0;
        double facing = System.Math.Atan2(home.Y.ToDoubleForDisplay() - hy, home.X.ToDoubleForDisplay() - hx);
        for (int r = disk.CaptureInner + 1; r < disk.CaptureOuter; r++)
        {
            (int X, int Y)? best = null;
            double bestTurn = double.MaxValue;
            int steps = (int)(System.Math.PI * r);
            for (int i = -steps / 2; i <= steps / 2; i++)
            {
                double turn = System.Math.PI * i / steps, a = facing + turn;
                int x = (int)System.Math.Round(hx + r * System.Math.Cos(a) - half), y = (int)System.Math.Round(hy + r * System.Math.Sin(a) - half);
                if (System.Math.Abs(turn) >= bestTurn || !c.Sim.CanBuildAt(c.Player, _solar, def.Index, x, y)) continue;
                if (Dangerous(FixVec2.TileCenter(x, y))) continue;
                best = (x, y);
                bestTurn = System.Math.Abs(turn);
            }
            if (best != null) return best;
        }
        return null;
    }

    /// <summary>The Sun's centre, the middle of the capture disk.</summary>
    private FixVec2 Sun(BotContext c)
    {
        var hub = c.Sim.Theatres[_solar].Hub;
        return FixVec2.FromInts(hub.X, hub.Y);
    }

    /// <summary>
    /// When the population runs short: an Anneau d'habitat beside the home Forge up to the level's count (twice a Forge's
    /// room for a fraction of its price, lot E2), then one more Forge between the home Forge and the nearest deposit, a
    /// closer drop-off too.
    /// </summary>
    private void Expand(BotContext c, SolarProfile p)
    {
        if (CompleteSegments < EconomyFirst || PopFree(c) > 2 || Rising(GameContent.StellarForgeKey, c) || Home() is not { } home) return;
        if (c.Sim.Content.Buildings.Contains(GameContent.SolarHabitatKey) && Count(c, GameContent.SolarHabitatKey) < p.Habitats)
        {
            if (!Rising(GameContent.SolarHabitatKey, c)) PlaceNear(c, GameContent.SolarHabitatKey, home.Position, 4);
            return;
        }
        if (_forges.Count >= p.MaxForges) return;
        var ore = NearestNode(c, home.Position, ResourceKind.AdvancedMaterials);
        var toward = ore == null ? home.Position : BotContext.Toward(home.Position, ore.Position, (int)System.Math.Max(10, Tiles(home.Position, ore.Position) - 8));
        PlaceNear(c, GameContent.StellarForgeKey, toward, 0);
    }

    /// <summary>A Fonderie solaire beside the home Forge while Flux piles up unused, up to the level's count.</summary>
    private void BuildFoundry(BotContext c, SolarProfile p)
    {
        if (!c.Sim.Content.Buildings.Contains(GameContent.SolarFoundryKey) || Count(c, GameContent.SolarFoundryKey) >= p.Foundries
            || c.Me.Flux < Fix.FromInt(SpareFlux) || Rising(GameContent.SolarFoundryKey, c) || Home() is not { } home) return;
        PlaceNear(c, GameContent.SolarFoundryKey, home.Position, 4);
    }

    /// <summary>Substrats beside the home Forge, each once enough Segments stand to keep it burning.</summary>
    private void BuildSubstrate(BotContext c, SolarProfile p)
    {
        int substrates = Count(c, GameContent.ComputeSubstrateKey);
        if (substrates >= p.Substrates || CompleteSegments < EconomyFirst + 2 * substrates || Home() is not { } home) return;
        PlaceNear(c, GameContent.ComputeSubstrateKey, home.Position, 4);
    }

    /// <summary>A Station d'écopage by the Helium-3 nearest to the home Forge, a few tiles toward it.</summary>
    private void BuildStation(BotContext c, SolarProfile p)
    {
        if (Count(c, GameContent.ScoopStationKey) >= p.Stations || CompleteSegments < EconomyFirst || Home() is not { } home) return;
        var helium = NearestNode(c, home.Position, ResourceKind.Helium3);
        if (helium == null) return;
        PlaceNear(c, GameContent.ScoopStationKey, BotContext.Toward(helium.Position, home.Position, 5), 0);
    }

    private Entity? NearestNode(BotContext c, FixVec2 from, ResourceKind kind)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var n in _nodes)
        {
            if (n.Amount <= 0 || c.Sim.NodeDef(n).Gives != kind || Dangerous(n.Position)) continue;
            long d = BotContext.Dist2(n.Position, from);
            if (d < bestD) { bestD = d; best = n; }
        }
        return best;
    }

    /// <summary>Raises the building at the nearest free spot to <paramref name="at"/> with the nearest free Essaim, when affordable (saved for otherwise).</summary>
    private void PlaceNear(BotContext c, string key, FixVec2 at, int fromRing)
    {
        var def = c.Sim.Content.Buildings[key];
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!c.Sim.MeetsRequirements(c.Player, def)) return;
        if (!Affordable(c, cost)) { c.Reserve(cost); return; }
        var spot = c.Sim.FindSite(c.Player, _solar, def.Index, at.X.ToIntFloor(), at.Y.ToIntFloor(), fromRing);
        if (spot == null || FreeSwarm(c, at) is not { } builder) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.Value.X, spot.Value.Y));
        c.Reserve(cost);
    }

    /// <summary>The bot's buildings of the system with this key, finished or not.</summary>
    public int Count(BotContext c, string key)
    {
        int n = 0;
        foreach (var b in _buildings) if (c.Sim.BuildingDef(b).Key == key) n++;
        return n;
    }

    private bool Rising(string key, BotContext c)
    {
        foreach (var b in _buildings) if (!b.IsComplete && c.Sim.BuildingDef(b).Key == key) return true;
        return false;
    }

    private bool HasComplete(BotContext c, string key)
    {
        foreach (var b in _buildings) if (b.IsComplete && c.Sim.BuildingDef(b).Key == key) return true;
        return false;
    }

    /// <summary>Every stock the price needs, on top of what other modules reserved.</summary>
    private static bool Affordable(BotContext c, Cost cost) => c.Me.CanAfford(cost) && c.CanAfford(cost);
}
