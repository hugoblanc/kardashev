using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The galaxy's steps (lot 5b of plan-technique-age4.md, section 6), the skeleton that each content lot completes with its
/// own buildings (6a the Refinery and the Habitat, 6c the victories, 6d the Portals): a Replicator when none is left, a
/// scout while no star disk is explored, a first Collector, the idle Replicators put to work, a Galactic supply when the
/// Exotic matter runs out while Advanced materials sleep, another star, then the elimination reminder. Shown on every map
/// once the galaxy is held, as the system's chain was at age 3; the ways back between the system and the galaxy (lot 4).
/// </summary>
public static partial class ProgressionGuide
{
    /// <summary>Below this much Exotic matter, sleeping Advanced materials are worth a Galactic supply.</summary>
    private const int ExoticShort = 50;

    private static GuideStep InGalaxy(Simulation sim, int player, int galaxy, int shown, MapStep step)
    {
        MapStep there = (text, detail, action, key, _) =>
            step(text, detail, action == GuideAction.None && shown != galaxy ? GuideAction.ShowMap : action, key, galaxy);
        var own = sim.Entities.Where(e => e.Alive && e.Owner == player && e.Theatre == galaxy).ToList();
        var replicators = own.Where(e => e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == GameContent.ReplicatorKey).ToList();
        if (replicators.Count == 0) return ReplicatorStep(sim, player, there);
        // The economy's steps (lot 6a: Habitat, ruins, Refinery, Condenseur) come first when one applies.
        if (GalaxyEconomyStep(sim, player, galaxy, there) is { } economy) return economy;
        int collector = sim.Content.Buildings.IndexOf(GameContent.StellarCollectorKey);
        if (!own.Any(e => e.Kind == EntityKind.Building && e.DefIndex == collector))
            return GalaxyExploreStep(sim, player, galaxy, own, there) ?? CollectorStep(sim, player, first: true, there);

        int idle = replicators.Count(e => e.Order == OrderKind.Idle && e.OrderQueue.Count == 0);
        if (idle > 0 && ExoticDepositSeen(sim, galaxy))
            return there($"Mettez vos Réplicateurs au travail ({idle} inactif{(idle > 1 ? "s" : "")})",
                "Les étoiles mortes et le disque d'accrétion du trou noir donnent la Matière exotique : sélectionnez-les, puis clic droit dessus. Ils la rapportent à la Citadelle.");

        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        if (GalacticSupplyStep(sim, player, solar, step) is { } supply) return supply;
        // The Cerveau en couches once it may be laid (lot 6c).
        if (GalaxyVictoryStep(sim, player, galaxy, there) is { } wonder) return wonder;
        // The Chantier galactique and a first fleet (lot 6b).
        if (GalaxyFleetStep(sim, player, own, there) is { } fleet) return fleet;
        // Two Portals far apart once the territory is wide (lot 6d).
        if (GalaxyPortalStep(sim, player, galaxy, there) is { } portals) return portals;
        // Every star seen and none left to take: nothing more to explore, the reminder of what wins.
        if (sim.StarsHeld(player) < sim.TypeIIIThreshold && (FreeStarSeen(sim, player, galaxy) || !EveryStarSeen(sim, galaxy)))
            return GalaxyExploreStep(sim, player, galaxy, own, there) ?? CollectorStep(sim, player, first: false, there);
        return EliminationStep(sim, player, there, galaxy);
    }

    /// <summary>No Replicator left in the galaxy: the Citadel trains one, paid in Flux alone (design, section 2.3).</summary>
    private static GuideStep ReplicatorStep(Simulation sim, int player, MapStep step)
    {
        var replicator = sim.Content.Units[GameContent.ReplicatorKey];
        if (Training(sim, player, replicator.Index) is { } running)
            return step($"Réplicateur en formation : {running.Percent} %", "Il bâtit les Collecteurs et récolte la Matière exotique.", GuideAction.SelectBuilding, GameContent.CitadelKey);
        var cost = sim.UnitCost(player, replicator);
        string missing = SystemsInfo.Missing(sim.Players[player], cost);
        return step("Formez un Réplicateur à la Citadelle",
            $"Il bâtit les Collecteurs stellaires et récolte la Matière exotique. Coût : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})." : "."), GuideAction.SelectBuilding, GameContent.CitadelKey);
    }

    /// <summary>
    /// A Collector stands only on an explored tile of a star's disk (the client builds nowhere in the black): while no such
    /// spot is seen around a star the team does not hold, a scout first.
    /// </summary>
    private static GuideStep? GalaxyExploreStep(Simulation sim, int player, int galaxy, List<Entity> own, MapStep step)
    {
        if (FreeStarSeen(sim, player, galaxy)) return null;
        var probe = sim.Content.Units.Contains(GameContent.GalacticProbeKey) ? sim.Content.Units[GameContent.GalacticProbeKey] : null;
        bool scouting = probe != null && own.Any(e => e.Kind == EntityKind.Unit && e.DefIndex == probe.Index);
        const string why = "Aucun disque d'étoile libre n'est encore exploré : on ne bâtit que là où l'on a vu.";
        return scouting || probe == null
            ? step("Explorez le bras galactique", $"{why} Sélectionnez votre Sonde galactique ou un Réplicateur, puis clic droit vers une étoile.", GuideAction.None)
            : step("Explorez le bras galactique : formez une Sonde galactique", $"{why} La Citadelle forme la Sonde (touche {CommandGrid.Label(CommandGrid.SlotOf[GameContent.GalacticProbeKey])}), rapide et presque gratuite.",
                GuideAction.SelectBuilding, GameContent.CitadelKey);
    }

    /// <summary>
    /// A spot where this player may raise a Collector, both corners of the footprint explored, in the disk of a star its team
    /// does not hold yet.
    /// </summary>
    private static bool FreeStarSeen(Simulation sim, int player, int galaxy)
    {
        // The guide runs every tick and this walks every explored tile of every disk: once a second of game is enough.
        int second = sim.Tick / Simulation.TicksPerSecond;
        if (_freeStar is { } c && c.Sim == sim && c.Player == player && c.Second == second) return c.Seen;
        bool seen = ScanFreeStars(sim, player, galaxy);
        _freeStar = (sim, player, second, seen);
        return seen;
    }

    private static (Simulation Sim, int Player, int Second, bool Seen)? _freeStar;

    /// <summary>The centre of every star of the galaxy explored.</summary>
    private static bool EveryStarSeen(Simulation sim, int galaxy) =>
        sim.Theatres[galaxy].Stars.All(s => _explored(galaxy, s.Centre.TileX, s.Centre.TileY));

    private static bool ScanFreeStars(Simulation sim, int player, int galaxy)
    {
        var t = sim.Theatres[galaxy];
        int def = sim.Content.Buildings.IndexOf(GameContent.StellarCollectorKey), size = sim.Content.Buildings[def].Size;
        int team = sim.Players[player].Team;
        var holders = sim.StarHolders(galaxy);
        for (int i = 0; i < t.Stars.Count; i++)
        {
            if (holders[i] == team) continue;
            var s = t.Stars[i];
            int cx = s.Centre.TileX, cy = s.Centre.TileY, r = s.Outer;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if (_explored(galaxy, x, y) && _explored(galaxy, x + size - 1, y + size - 1) && sim.CanBuildAt(player, galaxy, def, x, y)) return true;
        }
        return false;
    }

    private static GuideStep CollectorStep(Simulation sim, int player, bool first, MapStep step)
    {
        var def = sim.Content.Buildings[GameContent.StellarCollectorKey];
        var cost = sim.BuildingCost(player, def);
        string missing = SystemsInfo.Missing(sim.Players[player], cost);
        int held = sim.StarsHeld(player), threshold = sim.TypeIIIThreshold;
        string text = first ? "Posez un Collecteur stellaire près de votre étoile" : $"Tenez une autre étoile : {held} / {threshold}";
        string why = first
            ? $"Un Réplicateur le bâtit dans le disque d'une étoile : jusqu'à {def.FluxPerMinute} Flux par minute, plus près de l'étoile et autour d'une plus grosse, et l'étoile est tenue."
            : $"Un Collecteur stellaire dans le disque d'une autre étoile ; posé là où un ennemi en a un, il la rend disputée, sans la tenir. {threshold} étoiles tenues font le type III.";
        return step(text, $"{why} Coût : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})." : "."), GuideAction.Build, GameContent.StellarCollectorKey);
    }

    /// <summary>A deposit of Exotic matter seen: before, idle Replicators have nothing to gather.</summary>
    private static bool ExoticDepositSeen(Simulation sim, int galaxy) =>
        sim.Entities.Any(e => e.Alive && e.Theatre == galaxy && e.Kind == EntityKind.ResourceNode && _explored(galaxy, e.Position.TileX, e.Position.TileY));

    /// <summary>
    /// The Exotic matter runs out while Advanced materials sleep (design, section 2.4): the Forge's Galactic supply turns
    /// them into two Replicators and some Exotic matter at the Citadel.
    /// </summary>
    private static GuideStep? GalacticSupplyStep(Simulation sim, int player, int solar, MapStep step)
    {
        if (solar < 0 || !sim.Content.Units.Contains(GameContent.GalacticSupplyKey)) return null;
        var supply = sim.Content.Units[GameContent.GalacticSupplyKey];
        var price = sim.UnitCost(player, supply);
        var me = sim.Players[player];
        if (me.ExoticMatter >= Kardashev.Sim.Math.Fix.FromInt(ExoticShort) || me.AdvancedMaterials < Kardashev.Sim.Math.Fix.FromInt(2 * price.AdvancedMaterials)
            || !me.CanAfford(price) || sim.DeliveryBlocker(player, supply) != null || Training(sim, player, supply.Index) != null
            || SystemsInfo.OwnBuilding(sim, player, GameContent.StellarForgeKey, complete: true) == null) return null;
        return step($"Envoyez un {supply.Name}", $"{Texts.BlurbOf(sim.Content, supply.Key)} Coût : {Texts.CostText(price)}. Vos matériaux avancés en trop servent enfin.",
            GuideAction.SelectBuilding, GameContent.StellarForgeKey, solar);
    }

    /// <summary>The system lost, the galaxy held: the Citadel's Vaisseau de retour, in Flux alone (lot 4).</summary>
    private static GuideStep ReturnShipStep(Simulation sim, int player, int galaxy, MapStep step)
    {
        var ship = sim.Content.Units[GameContent.GalacticReturnKey];
        if (Training(sim, player, ship.Index) is { } running)
            return step($"Vaisseau de retour en route : {running.Percent} %", "Il rend une Forge stellaire et un Essaim de construction dans votre secteur du système.", GuideAction.SelectBuilding, GameContent.CitadelKey, galaxy);
        var cost = sim.UnitCost(player, ship);
        string missing = SystemsInfo.Missing(sim.Players[player], cost);
        return step("Système perdu : produisez un Vaisseau de retour à la Citadelle",
            $"Coût : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})" : "") + ". Il rend une Forge stellaire et un Essaim de construction dans votre secteur.", GuideAction.SelectBuilding, GameContent.CitadelKey, galaxy);
    }

    /// <summary>The galaxy lost, the system held: the Forge's Graine galactique (lot 4).</summary>
    private static GuideStep GalacticSeedStep(Simulation sim, int player, int solar, MapStep step)
    {
        var seed = sim.Content.Units[GameContent.GalacticSeedKey];
        if (Training(sim, player, seed.Index) is { } running)
            return step($"Graine galactique en route : {running.Percent} %", "Elle rend une Citadelle, deux Réplicateurs et un stock à votre foyer du bras galactique.", GuideAction.SelectBuilding, GameContent.StellarForgeKey, solar);
        var cost = sim.UnitCost(player, seed);
        string missing = SystemsInfo.Missing(sim.Players[player], cost);
        return step("Bras galactique perdu : produisez une Graine galactique à la Forge stellaire",
            $"Coût : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})" : "") + ". Elle rend une Citadelle et deux Réplicateurs à votre foyer.", GuideAction.SelectBuilding, GameContent.StellarForgeKey, solar);
    }
}
