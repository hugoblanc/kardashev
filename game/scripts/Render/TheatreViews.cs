using System;
using System.Collections.Generic;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Render;

/// <summary>
/// The views of a match, one <see cref="WorldView"/> per theatre (map), all built at the start, one shown at a time
/// (docs/design/plan-technique-age2.md, section 7). Everything the player sees, picks or orders goes through
/// <see cref="View"/>: the map shown. A match of age 1 has a single view and never switches.
/// </summary>
public sealed partial class TheatreViews : Node3D
{
    private readonly List<WorldView> _views = new();

    public IReadOnlyList<WorldView> Views => _views;
    /// <summary>Index of the theatre shown.</summary>
    public int Current { get; private set; }
    /// <summary>The view of the theatre shown.</summary>
    public WorldView View => _views[Current];
    /// <summary>More than one map in the match: only then can the player switch.</summary>
    public bool Several => _views.Count > 1;

    /// <summary>
    /// Why this client cannot show a match of this setup, worded for the player, or null when it can: a map of the match has
    /// no board (none since the galaxy's, lot 5a of plan-technique-age4.md; the guard stays for a map added to the content
    /// before its board). --max-age, a save or a remote host may bring such a match: it is refused before anything is built.
    /// </summary>
    public static string? Unshowable(Kardashev.Sim.Content.GameContent content, MatchSetup setup)
    {
        foreach (var def in content.Theatres.All)
            if (def.Age <= setup.MaxAge && !WorldView.HasBoard(def.Generator))
                return $"cette partie va jusqu'à l'âge {def.Age}, et cette version du jeu ne sait pas encore afficher la carte « {def.Name} »";
        return null;
    }

    /// <param name="isSpace">Theatres drawn as a space board rather than terrain.</param>
    public void Init(Simulation sim, MatchDriver driver, int player, bool revealAll, Func<int, bool> isSpace, int shown = Simulation.Ground)
    {
        for (int t = 0; t < sim.Theatres.Count; t++)
        {
            var view = new WorldView { Name = $"World{t}", Visible = t == shown };
            AddChild(view);
            view.Init(sim, driver, player, revealAll, t, isSpace(t));
            _views.Add(view);
        }
        Current = shown;
        ShowGround();
        if (Game.BiomeShots.Requested is { } shots) AddChild(new Game.BiomeShots(shots));
        if (Game.SiteShots.Requested is { } site) AddChild(new Game.SiteShots(site));
        if (Game.MapShots.Requested is { } mapShots) AddChild(new Game.MapShots(mapShots));
    }

    /// <summary>Clicks land on the relief of the map shown.</summary>
    private void ShowGround() => GroundHeight.Shown = View.Space ? null : View.Map;

    /// <summary>Back at the menu, clicks no longer meet the ground of the match that ended.</summary>
    public override void _ExitTree() => GroundHeight.Shown = null;

    /// <summary>Shows another theatre; the one left stops updating its models and keeps its fog at 2 Hz.</summary>
    public void Show(int theatre)
    {
        if (theatre == Current || theatre < 0 || theatre >= _views.Count) return;
        View.Visible = false;
        Current = theatre;
        View.Visible = true;
        ShowGround();
        View.Resync();
    }

    /// <summary>Whether the entity stands on the map shown.</summary>
    public bool Shows(Entity e) => e.Theatre == Current;

    /// <summary>The end screen lifts the fog of every map.</summary>
    public void RevealAll()
    {
        foreach (var v in _views) v.Fog.Disabled = true;
    }

    /// <summary>Shots and other per-tick events; only the view shown draws them.</summary>
    public void HandleEvents(List<SimEvent> events)
    {
        foreach (var v in _views) v.HandleEvents(events);
    }
}
