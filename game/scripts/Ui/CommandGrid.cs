using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// The command panel, keyed by physical position like the keyboard under the left hand:
/// row 1 = Q W E R T Y, row 2 = A S D F G H, row 3 = Z X C V B N on QWERTY
/// (A Z E R T Y / Q S D F G H / W X C V B N on AZERTY).
/// Rows 1 and 2 hold constructions and production, row 3 the unit orders, drawn apart; its last two keys (B N)
/// hold what rows 1 and 2 have no room for: the Centre de recyclage and the age 2 build page.
/// Every button sits at the slot of its key, and the label shows the key of the player's own layout.
/// </summary>
public static class CommandGrid
{
    public const int Columns = 6;
    public const int Slots = 18;
    /// <summary>First slot of the unit orders row.</summary>
    public const int OrdersRow = 12;
    public static readonly Vector2 ButtonSize = new(66, 54);
    public const int Gap = 5;

    public static readonly Key[] PhysicalKeys =
    [
        Key.Q, Key.W, Key.E, Key.R, Key.T, Key.Y,
        Key.A, Key.S, Key.D, Key.F, Key.G, Key.H,
        Key.Z, Key.X, Key.C, Key.V, Key.B, Key.N,
    ];

    // Unit orders live on the bottom row: it holds no camera pan key, so an army never steals the pan keys.
    public const int AttackMoveSlot = 12;
    public const int StopSlot = 13;
    public const int PatrolSlot = 14;
    public const int RepairSlot = 15;
    /// <summary>A Replicator at a ruin of the galaxy (lot 6a): study it on B, plunder it on N, the two keys the orders leave.</summary>
    public const int RuinStudySlot = 16;
    public const int RuinPillageSlot = 17;
    /// <summary>A Collector's « Siphonner cette étoile » (lot 6e): row 2's first key, free on a Collector, whose upgrades take R T Y.</summary>
    public const int SiphonSlot = 6;
    /// <summary>
    /// The stances of a selection of fighters (Hud.Stances.cs) on E R T Y: the one exception to orders on row 3, which has
    /// no room for four more; row 1 is free without workers, and holds no camera pan key (W, or Z on AZERTY).
    /// </summary>
    public const int AggressiveSlot = 2;
    public const int DefensiveSlot = 3;
    public const int StandGroundSlot = 4;
    public const int PassiveSlot = 5;
    public const int CancelTrainSlot = 10;
    public const int CancelResearchSlot = 9;
    /// <summary>A construction site's cancel button (M14): the key that cancels a unit on a working building, free on a site.</summary>
    public const int CancelSiteSlot = CancelTrainSlot;
    /// <summary>The production loop (M14): the bottom row, beside the shelter button, since rows 1 and 2 hold production and research.</summary>
    public const int LoopSlot = OrdersRow + 1;
    /// <summary>The Planetary project button of the spaceport, after its two research slots.</summary>
    public const int PlanetarySlot = 2;
    /// <summary>
    /// Building upgrades take the end of row 1 (R T Y), in the order of the content: never a camera pan key,
    /// and free on every building that has upgrades (units train from the first slot).
    /// </summary>
    public const int FirstUpgradeSlot = 3;

    /// <summary>Building or unit key -> slot. Economy and energy on row 1, the rest on row 2; trained units from the first slot.</summary>
    public static readonly Dictionary<string, int> SlotOf = new()
    {
        ["housing"] = 0, ["farm"] = 1, ["mine"] = 2, ["thermal"] = 3, ["solar"] = 4, ["fusion"] = 5,
        ["business"] = 6, ["barracks"] = 7, ["factory"] = 8, ["spaceport"] = 9, ["hq"] = 10,
        // Rows 1 and 2 are full: the Centre de recyclage takes B, beside the build page button (N), never H (the
        // Centre de gouvernement key) nor an order key.
        ["recycling"] = 16,
        ["worker"] = 0, ["infantry"] = 0, ["tank"] = 0, ["drone"] = 1, ["artillery"] = 2,
        // Ground units of 8 December 2026: the Base militaire's W and E; the Complexe industriel's row 1 is full
        // (its upgrades take R T Y), so its two new units open row 2 like the Dock's Torpilleur, never H nor F G (cancel keys).
        ["sniper"] = 1, ["medic"] = 2, ["recon"] = 6, ["antiair"] = 7,
        // The AI's units (12 December 2026): the Essaim on the Complexe industriel's last free key of row 2 (D), the Robot
        // on row 3's C, the first one the orders, the production loop and the army tiers leave on a building.
        ["autonomous_swarm"] = 8, ["combat_robot"] = 14,
        // Orbit (lot 3): the build menu shows only the buildings of the map shown, so the Dock takes the first slot of
        // the Cargo's menu, where the eye starts. Returns to a lost map (lot 4): the Module is the Pas de tir's only
        // production (slot 6) and the Capsule the Dock's (slot 8, after the Torpilleur of lot 6b); row 1 ends with the age 2 upgrades (lot 6c).
        ["orbital_dock"] = 0, ["cargo"] = 0, ["fighter"] = 1, ["frigate"] = 2, ["station_module"] = 6, ["return_capsule"] = 8,
        // War in orbit (lot 6b): the Torpilleur on row 2, since the Dock's upgrades take R T Y; the platform at the barracks slot.
        ["torpedo"] = 6, ["defense_platform"] = 7,
        // Age 2 on the Earth (lot 6a): a second build page, opened from the last slot (Hud.Stocks.cs).
        ["launch_pad"] = 0, ["nanofactory"] = 1, ["datacenter"] = 2, ["captive_star"] = 3,
        // The First Petal (lot 6c), on the Cargo's grid: E, never H (select the Centre de gouvernement) nor a camera pan key.
        ["first_petal"] = 2,
        // The solar system (age 3, lot 3): the Forge first in the Essaim's build menu, the Segment beside it; the Forge
        // trains the Essaim first.
        ["stellar_forge"] = 0, ["swarm_segment"] = 1, ["construction_swarm"] = 0,
        // Returns between the orbit and the system (age 3, lot 4): the Graine at the Dock's free S, beside the Capsule (D);
        // the Navette at the Forge's D, the key of the Capsule, the other way back from a map.
        ["swarm_seed"] = 7, ["return_shuttle"] = 8,
        // The scouts (lot E1): on B at the Dock and the Forge, the one key left free by their production, research and
        // cancel buttons (H selects the Centre de gouvernement).
        ["orbital_probe"] = 16, ["solar_probe"] = 16,
        // The system's economy (age 3, lot 6a): on the Essaim's row 1 after the Segment, the Station where the Earth has its mine (E).
        ["scoop_station"] = 2, ["compute_substrate"] = 3,
        // The Grand Faisceau (age 3, lot 6c): T, after the Substrat, on the Essaim's row 1.
        ["great_beam"] = 4,
        // The system's fleet (age 3, lot 6b): the Chantier on the Essaim's row 2 where the Earth has its barracks (S),
        // the Lance-faisceau beside it on D. The Chantier trains the triangle on Q W E, and, since its upgrades take
        // R T Y (lot 6c), the Voile and the Remorqueur on row 2, like the Dock's Torpilleur.
        ["stellar_yard"] = 7, ["beam_lance"] = 8,
        ["corvette"] = 0, ["drone_swarm"] = 1, ["stellar_frigate"] = 2, ["solar_sail"] = 6, ["tug"] = 7,
        // Lot E2. The supplies: the Centre spatial's A, its row 2 being free; the Dock's N, beside its Sonde on B, the only
        // keys its production, research and cancel buttons leave. Space housing where the Earth has its housing's
        // neighbour (W on the Cargo, Y on the Essaim, after the Grand Faisceau), the Fonderie opening the Essaim's row 2.
        ["orbit_supply"] = 6, ["solar_supply"] = 17,
        ["orbital_habitat"] = 1, ["solar_habitat"] = 5, ["solar_foundry"] = 6,
        // The galaxy (lot 3 of plan-technique-age4.md), as the system: the Citadel first in the Replicator's build menu, the
        // Collector beside it; the Citadel trains the Replicator first and its Sonde on B, like the Dock and the Forge.
        ["citadel"] = 0, ["stellar_collector"] = 1, ["replicator"] = 0, ["galactic_probe"] = 16,
        // Ways to and from the galaxy (lot 4): the Graine galactique at the Forge's S, where the Dock has its Graine d'essaim,
        // the supply at its N like the Dock's; the Vaisseau de retour at the Citadel's D, the key of the Navette.
        ["galactic_seed"] = 7, ["galactic_supply"] = 17, ["galactic_return"] = 8,
        // The galaxy's economy (lot 6a), on the Replicator's row 1 as the system's on the Essaim's: the Raffinerie where the
        // Earth has its mine and the system its Station (E), the Condenseur where the system has its Substrat (R), the
        // Habitat where the system has its Anneau (Y).
        ["exotic_refinery"] = 2, ["condenser"] = 3, ["galactic_habitat"] = 5,
        // The Cerveau en couches (lot 6c): T, where the system has its Grand Faisceau.
        ["layered_brain"] = 4,
        // Climate shelters (biomes v2): the Earth's second page, after the age 2 buildings (Hud.Stocks.cs); only the useful one shows.
        ["dike"] = 4, ["cooling"] = 5,
        // The galaxy's fleet (lot 6b), as the system's: the Chantier on the Replicator's row 2 where the Essaim has its
        // Chantier (S), the Bastion beside it where the Essaim has its Lance-faisceau (D). The Chantier trains the triangle
        // on Q W E and the Lanceur on S, like the Remorqueur, clear of the upgrades (R T Y, lot 6e).
        ["galactic_yard"] = 7, ["bastion"] = 8,
        // The Portal (lot 6d), beside the Bastion on the Replicator's row 2 (F).
        ["portal"] = 9,
        ["sentinel"] = 0, ["hull_breaker"] = 1, ["world_ship"] = 2, ["relativistic_launcher"] = 7,
        // The Tourelle de défense: the first page of a worker is full from age 1, so it opens the second one (N) at age 1
        // already, under the age 2 buildings (Q W E R) and the climate's countermeasures (T Y).
        ["tower"] = 6,
        // A nation's own building of the Earth (Hud.Stocks.OnBuildPage): the second page too, beside the Tourelle (S).
        ["nuclear_plant"] = 7,
        // Murs et portes (M2): the same page, after them (D F).
        ["wall"] = 8, ["gate"] = 9,
    };

    /// <summary>
    /// The slot of a trained unit: its own, else (a nation's version) its common unit's when free, as the Marine takes the
    /// Fantassin's Q, else the first free of row 2 short of the cancel keys (A S D). -1 when none is left.
    /// </summary>
    public static int TrainSlot(Kardashev.Sim.Content.UnitDef u, CommandButton?[] grid)
    {
        if (SlotOf.TryGetValue(u.Key, out int own)) return grid[own] == null ? own : -1;
        if (u.BaseUnit != null && SlotOf.TryGetValue(u.BaseUnit, out int common) && grid[common] == null) return common;
        for (int s = 6; s < CancelResearchSlot; s++)
            if (grid[s] == null) return s;
        return -1;
    }

    /// <summary>Technology key -> slot: on the top row after the trained unit (headquarters), from the first slot at the spaceport.</summary>
    public static readonly Dictionary<string, int> TechSlotOf = new()
    {
        ["solar_learning"] = 1, ["fracking"] = 2, ["agroecology"] = 3, ["fertilizers"] = 4, ["fusion"] = 5,
        ["reusable_launchers"] = 0, ["launch"] = 1,
        // Climate countermeasures (biomes v2): the headquarters' row 2, free before the cancel buttons (F G); hidden where useless.
        ["firebreaks"] = 6, ["foundations"] = 7,
        // Russia's unique technology (russia.md, section 4): the headquarters' D, after the climate countermeasures.
        ["northern_sea_route"] = 8,
        // Brazil's unique technology (brazil.md, section 4): the same D, a player researches one nation's technologies only.
        ["pioneer_front"] = 8,
        // South Korea's (south_korea.md, section 4): the same D, never shown beside Russia's (one nation per player).
        ["regulatory_easing"] = 8,
        // Saudi Arabia's Plan de diversification (saudi_arabia.md, section 4): the same D, one nation technology per player.
        ["saudi_diversification"] = 8,
        // The AI's choice, at the Centre de données: Q and W, its upgrades taking R T Y and its panel A (Hud.Ai.cs).
        ["ai_aligned"] = 0, ["ai_unbridled"] = 1,
    };

    /// <summary>The key printed on the slot, in the player's keyboard layout.</summary>
    public static string Label(int slot)
    {
        if (slot < 0 || slot >= Slots) return "";
        var logical = NoWindow.Logical(PhysicalKeys[slot]);
        return OS.GetKeycodeString(logical == Key.None ? PhysicalKeys[slot] : logical);
    }

    /// <summary>Slot of a key press, or -1.</summary>
    public static int SlotOfEvent(InputEventKey key)
    {
        var phys = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        return System.Array.IndexOf(PhysicalKeys, phys);
    }

    public static bool IsSlotKey(Key physical) => System.Array.IndexOf(PhysicalKeys, physical) >= 0;
}
