using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The galaxy of age 4 (plan-technique-age4.md, lot 7b; design-age4-galactique.md, section 10), on the model of
/// <see cref="SolarModule"/>: Replicators that mine the Exotic matter and raise everything, Stellar collectors on the home
/// stars then beyond (<c>GalaxyModule.Stars.cs</c>), a Raffinerie, Habitats, Condensers, the ruins and the Siphon, a fleet
/// that guards the stars and strikes (<c>GalaxyModule.Fleet.cs</c>), Portals, the two construction victories
/// (<see cref="GalaxyVictoryModule"/>) and the ways back: a Galactic seed from a Forge when the galaxy is lost, a Return
/// ship from a Citadel when the system is. It keeps its own lists of the galaxy, so every order it gives names galaxy units
/// only, and the Seed is trained at a Forge of the system. Like the system's module it reads the whole map (the choice
/// made since the MVP, design, section 10): its Probe tours the map so that a player sees it look before its fleet comes.
/// Inert in a match without the galaxy, and for a player whose Grand Faisceau has not opened it: ages 1 to 3 are unchanged.
/// </summary>
internal sealed partial class GalaxyModule
{
    private readonly List<Entity> _replicators = new();
    private readonly List<Entity> _citadels = new();
    private readonly List<Entity> _buildings = new();
    private readonly List<Entity> _fleet = new();
    private readonly List<Entity> _enemyFleet = new();
    private readonly List<Entity> _enemyReplicators = new();
    private readonly List<Entity> _enemyBuildings = new();
    private readonly List<Entity> _enemyCitadels = new();
    private readonly List<Entity> _nodes = new();
    private readonly Dictionary<int, int> _gatherers = new();
    private readonly GalaxyVictoryModule _victory = new();
    private readonly Scout _scout = new(GameContent.GalacticProbeKey);
    private int _galaxy = -1;
    /// <summary>The bot's Cerveau en couches and the first enemy one, rising or complete, read with the lists.</summary>
    private Entity? _brain, _enemyBrain;
    /// <summary>Tick of the last <see cref="Refresh"/>: <see cref="SaveForGalaxy"/> reads the lists before <see cref="Think"/> in the same think.</summary>
    private int _refreshedAt = -1;
    /// <summary>The Cerveau the bot goes for this think (<see cref="GalaxyVictoryModule.Wanted"/>), asked once, and whether its price is held back.</summary>
    private BuildingDef? _wantedBrain;
    private bool _brainSaved;
    /// <summary>One building saved for a think: two savings of the same Flux would hold back more than the stock.</summary>
    private bool _saving;

    /// <summary>Flux in stock from which a Condenseur turns the surplus into Exotic matter (design, section 3.1).</summary>
    private const int SpareFlux = 2500;
    /// <summary>Exotic matter under which the system sends a Ravitaillement galactique, when its Advanced materials and Helium-3 sleep.</summary>
    private const int SupplyExoticBelow = 300;
    private const int SupplyMaterialsAbove = 1500, SupplyHeliumAbove = 300;
    /// <summary>Tiles from a deposit to its nearest drop-off beyond which a new Raffinerie is worth its price.</summary>
    private const int RefineryReach = 20;

    /// <summary>Strikes launched in the galaxy, for match summaries.</summary>
    public int Attacks { get; private set; }

    public void Think(BotContext c, GalaxyProfile p)
    {
        _galaxy = c.Galaxy;
        if (_galaxy < 0 || !c.Me.GreatBeamDone) return;
        if (_refreshedAt != c.Sim.Tick) Refresh(c);
        _saving = false;
        if (!c.Me.InTheatre(_galaxy))
        {
            _attacking = false;
            ReturnToGalaxy(c);
            return;
        }
        ReturnToSystem(c);
        Supplies.Launch(c, GameContent.GalacticSupplyKey, c.Sim.TheatreIndex(GameContent.SolarTheatre), GameContent.GalaxyTheatre,
            Supplies.Short(c.Me.ExoticMatter, SupplyExoticBelow) && c.Me.AdvancedMaterials > Fix.FromInt(SupplyMaterialsAbove)
            && c.Me.Helium3 > Fix.FromInt(SupplyHeliumAbove));
        bool pursuit = EnemyOnlyInGalaxy(c);
        TrainReplicators(c, p);
        Gather(c, p);
        StaffSites(c);
        // Before the stars and the fleet: a Cerveau whose price is in hand goes first.
        _victory.Think(c, this, _brainSaved ? _wantedBrain : null);
        ClaimStars(c, p);
        Dispute(c, p);
        BuildRefinery(c, p);
        BuildHabitat(c, p);
        BuildYard(c, p);
        BuildFleet(c, p, pursuit);
        BuildCondenser(c, p);
        BuildPortals(c, p);
        BuildBastions(c, p);
        // The Siphon before the plunders and the upgrades, which spend the same Cohesion: it is the predator's move of the age.
        Siphon(c, p);
        WorkRuins(c, p);
        MapUpgrades.BuyOne(c, _buildings, 4, countQueued: true);
        Steer(c, p, pursuit);
        _scout.Think(c, _galaxy, Home(), _replicators.Count, PopFree(c));
    }

    private void Refresh(BotContext c)
    {
        _refreshedAt = c.Sim.Tick;
        _brain = _enemyBrain = null;
        _replicators.Clear(); _citadels.Clear(); _buildings.Clear(); _fleet.Clear(); _enemyFleet.Clear(); _enemyReplicators.Clear();
        _enemyBuildings.Clear(); _enemyCitadels.Clear(); _nodes.Clear(); _gatherers.Clear();
        foreach (var e in c.Sim.Entities)
        {
            if (!e.Alive || e.Theatre != _galaxy) continue;
            if (e.Kind == EntityKind.ResourceNode) { _nodes.Add(e); continue; }
            bool mine = e.Owner == c.Player;
            if (!mine && !c.Sim.AreEnemies(c.Player, e.Owner)) continue;
            if (e.Kind == EntityKind.Building)
            {
                (mine ? _buildings : _enemyBuildings).Add(e);
                var key = c.Sim.BuildingDef(e).Key;
                if (key == GameContent.CitadelKey) (mine ? _citadels : _enemyCitadels).Add(e);
                else if (key == GameContent.LayeredBrainKey) { if (mine) _brain = e; else _enemyBrain ??= e; }
                continue;
            }
            var def = c.Sim.UnitDef(e);
            if (def.CanGather)
            {
                if (!mine) { _enemyReplicators.Add(e); continue; }
                _replicators.Add(e);
                if (e.Order is OrderKind.Gather or OrderKind.ReturnCargo) _gatherers[e.GatherTargetId] = _gatherers.GetValueOrDefault(e.GatherTargetId) + 1;
            }
            else if (FleetMath.IsWarship(def)) (mine ? _fleet : _enemyFleet).Add(e);
        }
        RefreshStars(c);
    }

    /// <summary>The first complete Citadel (smallest id): where new buildings go and the fleet waits.</summary>
    internal Entity? Home()
    {
        foreach (var f in _citadels) if (f.IsComplete) return f;
        return null;
    }

    /// <summary>
    /// Minutes since the bot came into the galaxy, from its last arrival: a bot driven out and back by a Galactic seed starts
    /// its level's waits again, as a player who rebuilds.
    /// </summary>
    internal int MinutesIn(BotContext c)
    {
        int at = c.Me.ArrivedAt(_galaxy);
        return at < 0 ? 0 : (c.Sim.Tick - at) / (60 * Simulation.TicksPerSecond);
    }

    /// <summary>An enemy that holds nothing but the galaxy: the match ends only if its Citadels fall, so the fleet goes for them.</summary>
    private bool EnemyOnlyInGalaxy(BotContext c)
    {
        foreach (var p in c.Sim.Players)
        {
            if (p.Defeated || !c.Sim.AreEnemies(c.Player, p.Index) || !p.InTheatre(_galaxy)) continue;
            bool elsewhere = false;
            for (int t = 0; t < c.Sim.Theatres.Count; t++)
                if (t != _galaxy && p.InTheatre(t)) { elsewhere = true; break; }
            if (!elsewhere) return true;
        }
        return false;
    }

    // Ways back (design-age4-galactique.md, section 2.3) ---------------------------------------------------------

    /// <summary>The Galactic seed the bot saves for, or null: the galaxy is lost, the system holds and the seed may be trained.</summary>
    private static UnitDef? WantedSeed(BotContext c)
    {
        int galaxy = c.Galaxy, solar = c.Sim.TheatreIndex(GameContent.SolarTheatre);
        if (galaxy < 0 || solar < 0 || !c.Me.GreatBeamDone || c.Me.InTheatre(galaxy) || !c.Me.InTheatre(solar)) return null;
        var seed = Returns.Unit(c, Delivery.GalacticSeed);
        return seed == null || c.Sim.DeliveryBlocker(c.Player, seed) != null ? null : seed;
    }

    /// <summary>
    /// Called right after <see cref="SolarModule.SaveForSolar"/>: the part already in stock of the Galactic seed's price, or of
    /// the Cerveau en couches' (<see cref="GalaxyVictoryModule.Saving"/>), is kept from the Earth, the orbit and the system.
    /// Not the Cerveau's while enemy ships strike the bot's stars: the fleet and the Collectors are rebuilt first.
    /// </summary>
    public void SaveForGalaxy(BotContext c)
    {
        _galaxy = c.Galaxy;
        _wantedBrain = null;
        _brainSaved = false;
        if (_galaxy < 0 || !c.Me.GreatBeamDone) return;
        if (WantedSeed(c) is { } seed) { c.Reserve(c.InStock(c.Price(seed))); return; }
        if (!c.Me.InTheatre(_galaxy)) return;
        Refresh(c);
        _wantedBrain = _victory.Wanted(c, this);
        if (_wantedBrain is not { } brain || _threats.Count > 0 || !GalaxyVictoryModule.Saving(c, brain)) return;
        c.Reserve(c.InStock(c.Sim.BuildingCost(c.Player, brain)));
        _brainSaved = true;
    }

    /// <summary>Holds back what is in stock of a price the bot cannot pay yet, for the first such building of the think only.</summary>
    private void SaveFor(BotContext c, Cost cost)
    {
        if (_saving) return;
        _saving = true;
        c.Reserve(c.InStock(cost));
    }

    /// <summary>The galaxy is lost while the system holds: a Galactic seed from an idle Forge.</summary>
    private static void ReturnToGalaxy(BotContext c)
    {
        if (WantedSeed(c) is not { } seed || Returns.Underway(c, Delivery.GalacticSeed)) return;
        int solar = c.Sim.TheatreIndex(GameContent.SolarTheatre);
        foreach (var e in c.Sim.Entities)
        {
            if (!e.Alive || e.Owner != c.Player || e.Theatre != solar || e.Kind != EntityKind.Building || !e.IsComplete) continue;
            if (c.Sim.BuildingDef(e).Key != GameContent.StellarForgeKey || e.ProductionQueue.Count > 0) continue;
            Returns.TrainOrSave(c, e, seed);
            return;
        }
    }

    /// <summary>The system is lost while the galaxy holds: a Vaisseau de retour from a Citadel, paid in Flux only, unless a Swarm seed is on its way.</summary>
    private void ReturnToSystem(BotContext c)
    {
        var ship = Returns.Unit(c, Delivery.GalacticReturn);
        if (ship == null || c.Sim.DeliveryBlocker(c.Player, ship) != null) return;
        if (Returns.Underway(c, Delivery.GalacticReturn) || Returns.Underway(c, Delivery.SwarmSeed)) return;
        foreach (var f in _citadels)
            if (f.IsComplete && f.ProductionQueue.Count == 0) { Returns.TrainOrSave(c, f, ship); return; }
        c.Reserve(c.Price(ship));
    }

    // Economy ------------------------------------------------------------------------------------------------

    private int PopFree(BotContext c)
    {
        var grid = c.Me.EconomyIn(_galaxy);
        int queued = 0;
        foreach (var b in _buildings) foreach (int q in b.ProductionQueue) queued += c.Sim.Content.Units[q].Pop;
        return grid.PopCap - grid.PopUsed - queued;
    }

    private void TrainReplicators(BotContext c, GalaxyProfile p)
    {
        var unit = c.Sim.Content.Units[c.Sim.UnitFor(c.Player, GameContent.ReplicatorKey)];
        int queued = Queued(c, unit.Key);
        if (_replicators.Count + queued >= p.Replicators || PopFree(c) < unit.Pop) return;
        foreach (var f in _citadels)
            if (f.IsComplete && f.ProductionQueue.Count == 0 && c.CanPay(c.Price(unit)))
            {
                c.Issue(Command.Train(c.Player, f.Id, unit.Index));
                c.Reserve(c.Price(unit));
                return;
            }
    }

    /// <summary>Units of this key in the production queues of the bot's buildings of the galaxy.</summary>
    private int Queued(BotContext c, string key)
    {
        int unit = c.Sim.Content.Units.IndexOf(key), n = 0;
        foreach (var b in _buildings) foreach (int q in b.ProductionQueue) if (q == unit) n++;
        return n;
    }

    /// <summary>
    /// Idle Replicators go to the Exotic matter with the shortest round trip to a drop-off; near enemy ships they run back
    /// to a Citadel (Normal and above).
    /// </summary>
    private void Gather(BotContext c, GalaxyProfile p)
    {
        foreach (var u in _replicators)
        {
            if (c.Busy.Contains(u.Id) || u.Order is OrderKind.Build or OrderKind.Ruin) continue;
            if (p.ReplicatorsFlee && u.Order != OrderKind.Move && NearEnemyShip(u.Position, 8) && c.Nearest(_citadels, u.Position) is { } refuge
                && !BotContext.Within(u.Position, refuge.Position, 7))
            {
                c.Issue(Command.Move(c.Player, [u.Id], refuge.Position));
                continue;
            }
            if (u.Order != OrderKind.Idle || PickNode(c, u.Position) is not { } node) continue;
            c.Issue(Command.Interact(c.Player, [u.Id], node.Id));
            _gatherers[node.Id] = _gatherers.GetValueOrDefault(node.Id) + 1;
        }
    }

    /// <summary>The deposit with the shortest round trip to a drop-off, not full, out of danger.</summary>
    private Entity? PickNode(BotContext c, FixVec2 from)
    {
        Entity? best = null;
        long bestScore = long.MaxValue;
        foreach (var n in _nodes)
        {
            var def = c.Sim.NodeDef(n);
            if (n.Amount <= 0 || _gatherers.GetValueOrDefault(n.Id) >= def.MaxGatherers || Dangerous(c, n.Position)) continue;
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

    /// <summary>Within reach of an enemy ship, or of an enemy building that shoots (a Citadel, a Bastion).</summary>
    private bool Dangerous(BotContext c, FixVec2 p)
    {
        foreach (var b in _enemyBuildings)
            if (b.IsComplete && c.Sim.BuildingDef(b).Damage > 0 && BotContext.Within(p, b.Position, 16)) return true;
        return NearEnemyShip(p, 10);
    }

    private static long Tiles(FixVec2 a, FixVec2 b) => FixVec2.Distance(a, b).ToIntFloor();

    /// <summary>A site of the galaxy whose builder died or went back to mining gets the nearest free Replicator.</summary>
    private void StaffSites(BotContext c)
    {
        foreach (var b in _buildings)
        {
            if (b.IsComplete || Staffed(b)) continue;
            if (FreeReplicator(c, b.Position) is { } builder) c.Issue(Command.Interact(c.Player, [builder.Id], b.Id));
        }
    }

    private bool Staffed(Entity site)
    {
        foreach (var u in _replicators) if (u.Order == OrderKind.Build && u.TargetId == site.Id) return true;
        return false;
    }

    /// <summary>Nearest Replicator neither building, at a ruin nor ordered this think, the ones carrying little first.</summary>
    internal Entity? FreeReplicator(BotContext c, FixVec2 near)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var u in _replicators)
        {
            if (c.Busy.Contains(u.Id) || u.Order is OrderKind.Build or OrderKind.Ruin) continue;
            long d = BotContext.Dist2(u.Position, near) + (u.CarryAmount > Fix.FromInt(5) ? BotContext.Tiles2(40) : 0);
            if (d < bestD) { bestD = d; best = u; }
        }
        return best;
    }

    /// <summary>A Raffinerie exotique a few tiles from the deposit the Replicators would mine next, when it lies far from every drop-off.</summary>
    private void BuildRefinery(BotContext c, GalaxyProfile p)
    {
        if (Count(c, GameContent.ExoticRefineryKey) >= p.Refineries || Rising(c, GameContent.ExoticRefineryKey) || Home() is not { } home) return;
        Entity? node = null;
        long best = long.MaxValue;
        foreach (var n in _nodes)
        {
            if (n.Amount <= 0 || Dangerous(c, n.Position)) continue;
            long d = BotContext.Dist2(n.Position, home.Position);
            if (d < best) { best = d; node = n; }
        }
        if (node == null || NearestDropOff(c, node.Position, ResourceKind.ExoticMatter) is { } drop && BotContext.Within(drop.Position, node.Position, RefineryReach)) return;
        PlaceNear(c, GameContent.ExoticRefineryKey, BotContext.Toward(node.Position, home.Position, 5), 0);
    }

    /// <summary>A Habitat galactique beside the home Citadel when the population runs short.</summary>
    private void BuildHabitat(BotContext c, GalaxyProfile p)
    {
        if (PopFree(c) > 3 || Count(c, GameContent.GalacticHabitatKey) >= p.Habitats || Rising(c, GameContent.GalacticHabitatKey) || Home() is not { } home) return;
        PlaceNear(c, GameContent.GalacticHabitatKey, home.Position, 5);
    }

    /// <summary>A Condenseur beside the home Citadel while Flux piles up unused (two at most in the content).</summary>
    private void BuildCondenser(BotContext c, GalaxyProfile p)
    {
        if (c.Me.Flux < Fix.FromInt(SpareFlux) || Count(c, GameContent.CondenserKey) >= p.Condensers || Rising(c, GameContent.CondenserKey)
            || Home() is not { } home) return;
        PlaceNear(c, GameContent.CondenserKey, home.Position, 5);
    }

    /// <summary>Raises the building at the nearest free spot to <paramref name="at"/> with the nearest free Replicator, when affordable (saved for otherwise).</summary>
    internal void PlaceNear(BotContext c, string key, FixVec2 at, int fromRing)
    {
        var def = c.Sim.Content.Buildings[key];
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!c.Sim.MeetsRequirements(c.Player, def)) return;
        if (!c.CanPay(cost)) { SaveFor(c, cost); return; }
        var spot = c.Sim.FindSite(c.Player, _galaxy, def.Index, at.X.ToIntFloor(), at.Y.ToIntFloor(), fromRing);
        if (spot == null || FreeReplicator(c, at) is not { } builder) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.Value.X, spot.Value.Y));
        c.Reserve(cost);
    }

    /// <summary>The bot's buildings of the galaxy with this key, finished or not.</summary>
    internal int Count(BotContext c, string key)
    {
        int n = 0;
        foreach (var b in _buildings) if (c.Sim.BuildingDef(b).Key == key) n++;
        return n;
    }

    private bool Rising(BotContext c, string key)
    {
        foreach (var b in _buildings) if (!b.IsComplete && c.Sim.BuildingDef(b).Key == key) return true;
        return false;
    }
}
