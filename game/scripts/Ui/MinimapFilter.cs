using System.Collections.Generic;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>What the minimap shows on top of the terrain.</summary>
public enum MinimapMode { All, Military, Economy, Terrain }

/// <summary>
/// Which entities each minimap mode keeps, and in which colours. Military: units that fight or heal and buildings
/// that shoot. Economy: resources, gatherers (workers, Cargos), and the buildings that take in or make resources
/// (drop-offs, farms, the headquarters, credit and Flux makers). Terrain: none. An entity can be both (a headquarters
/// that shoots).
/// </summary>
public sealed class MinimapFilter
{
    [System.Flags]
    public enum Role { None = 0, Military = 1, Economy = 2 }

    public static readonly Color Me = new(0.35f, 0.95f, 0.45f);
    public static readonly Color Ally = new(1f, 0.85f, 0.25f);
    public static readonly Color Enemy = new(1f, 0.28f, 0.22f);

    private readonly Simulation _sim;
    private readonly Dictionary<(EntityKind, string), Role> _roles = new();

    public MinimapFilter(Simulation sim) => _sim = sim;

    public MinimapMode Mode { get; set; } = MinimapMode.All;
    /// <summary>Me, allies and enemies in green, yellow and red instead of each player's colour.</summary>
    public bool Relations { get; set; }

    public bool Shows(EntityVisual v) => Shows(Mode, RoleOf(v.Kind, v.Key));

    public static bool Shows(MinimapMode mode, Role role) => mode switch
    {
        MinimapMode.All => true,
        MinimapMode.Military => (role & Role.Military) != 0,
        MinimapMode.Economy => (role & Role.Economy) != 0,
        _ => false,
    };

    public Role RoleOf(EntityKind kind, string key)
    {
        if (_roles.TryGetValue((kind, key), out var role)) return role;
        var content = _sim.Content;
        role = kind switch
        {
            EntityKind.ResourceNode => Role.Economy,
            EntityKind.Unit when content.Units.Contains(key) => UnitRole(content.Units[key]),
            EntityKind.Building when content.Buildings.Contains(key) => BuildingRole(content.Buildings[key]),
            _ => Role.None,
        };
        return _roles[(kind, key)] = role;
    }

    private static Role UnitRole(Kardashev.Sim.Content.UnitDef d) =>
        d.CanGather ? Role.Economy
        : d.Damage > 0 || d.Heal > 0 ? Role.Military : Role.None;

    private static Role BuildingRole(Kardashev.Sim.Content.BuildingDef d)
    {
        var role = d.Damage > 0 ? Role.Military : Role.None;
        if (d.DropOff.Length > 0 || d.IsFarm || d.IsHeadquarters || d.CreditsPerSecond > 0 || d.FluxPerMinute > 0) role |= Role.Economy;
        return role;
    }

    /// <summary>An owner's colour on the minimap: its seat colour, or its relation to <paramref name="viewer"/>.</summary>
    public Color ColorOf(int owner, int viewer) =>
        !Relations || owner < 0 ? Palette.TeamColor(owner)
        : owner == viewer ? Me
        : _sim.AreEnemies(viewer, owner) ? Enemy : Ally;
}
