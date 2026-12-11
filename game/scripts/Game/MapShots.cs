using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Client.Game;

/// <summary>
/// KARDASHEV_MAPSHOTS=DOSSIER with --autostart --map TYPE --reveal: the pictures of the map type menu
/// (game/tools/mapshots.sh, which crops them into game/assets/ui/maps). Scores views of the Earth by what they show at
/// once (water, relief, forests, metal, fords, several climates, a base) and captures the best ones, without the HUD.
/// An environment variable like BiomeShots, so that Main.cs stays as it is. Quits once done.
/// </summary>
public sealed partial class MapShots : Node
{
    /// <summary>A test tool: armed only for a match started from the command line (--autostart), never from the menu.</summary>
    public static string? Requested =>
        System.Environment.GetEnvironmentVariable("KARDASHEV_MAPSHOTS") is { Length: > 0 } d && OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).Contains("--autostart") ? d : null;

    /// <summary>Views kept per map, best first: the script picks one, and a dull best can be swapped without new code.</summary>
    private const int Kept = 3;
    /// <summary>Camera distances of each view: close enough to read trees and buildings, then far enough for the land's shape.</summary>
    private static readonly float[] Distances = [30f, 44f];
    /// <summary>Half the tiles seen at the first distance across and in depth, measured on a 1600 x 900 capture.</summary>
    private const int HalfWide = 20, HalfDeep = 12;
    /// <summary>Tiles kept clear of the edge (the far side most, which the tilted camera sees further): no border wall in view.</summary>
    private const int Margin = 10;

    private readonly string _dir;

    public MapShots(string dir) => _dir = System.IO.Path.GetFullPath(dir);

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(_dir);
        _ = Guarded();
    }

    private async Task Guarded()
    {
        try { await Run(); }
        catch (System.Exception e)
        {
            GD.PrintErr($"MAPSHOTS ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(30);
        Node n = GetParent();
        while (n is not MatchScene) n = n.GetParent();
        var match = (MatchScene)n;
        var sim = match.Sim;
        var map = sim.Theatres[Simulation.Ground].Map;
        if (match.GetNodeOrNull<CanvasLayer>("Ui") is { } ui) ui.Visible = false;
        var cam = match.Camera;
        cam.EdgeScroll = false;
        cam.HudCompensation = 0;
        string type = sim.Setup.MapType.ToString().ToLowerInvariant();
        int shot = 0, saved = 0;
        foreach (var (x, y, score) in Best(sim, map))
        {
            shot++;
            foreach (float distance in Distances)
            {
                cam.LookAtPoint(new Vector3(x + 0.5f, 0, y + 0.5f));
                cam.SetZoom(distance);
                await Frames(15);
                string path = System.IO.Path.Combine(_dir, $"{type}-{shot}-{distance:0}.png");
                if (NoWindow.Capture(GetViewport(), path) is not { } img) continue;
                var err = img.SavePng(path);
                if (err == Error.Ok) saved++;
                GD.Print(err == Error.Ok ? $"capture : {path} (case {x},{y}, note {score:0.00})" : $"MAPSHOTS ÉCHEC : capture {path} : {err}");
            }
        }
        // Without a window nothing is captured: that must not pass for a success.
        GD.Print(saved > 0 ? "MAPSHOTS OK" : "MAPSHOTS ÉCHEC : aucune capture (lancer avec une fenêtre)");
        GetTree().Quit(saved > 0 ? 0 : 1);
    }

    /// <summary>The best scored views, at least a third of the map apart so that they differ.</summary>
    private static List<(int X, int Y, float Score)> Best(Simulation sim, Map map)
    {
        var nodes = sim.Entities.Where(e => e.Alive && e.Theatre == Simulation.Ground && e.Kind is EntityKind.ResourceNode or EntityKind.Building).ToList();
        var scored = new List<(int X, int Y, float Score)>();
        for (int y = HalfDeep + Margin; y < map.Height - HalfDeep - Margin / 2; y += 4)
            for (int x = HalfWide + Margin / 2; x < map.Width - HalfWide - Margin / 2; x += 4)
                scored.Add((x, y, Score(sim, map, nodes, x, y)));
        var kept = new List<(int X, int Y, float Score)>();
        float apart = map.Width / 3f;
        foreach (var c in scored.OrderByDescending(c => c.Score))
        {
            if (kept.Any(k => (k.X - c.X) * (k.X - c.X) + (k.Y - c.Y) * (k.Y - c.Y) < apart * apart)) continue;
            kept.Add(c);
            if (kept.Count == Kept) break;
        }
        return kept;
    }

    /// <summary>How much of what makes this map type the view shows: each ingredient counts up to a ceiling.</summary>
    private static float Score(Simulation sim, Map map, List<Entity> nodes, int cx, int cy)
    {
        int water = 0, tiles = 0, fords = 0, frozen = 0, low = int.MaxValue, high = int.MinValue;
        var biomes = new HashSet<Biome>();
        for (int y = cy - HalfDeep; y <= cy + HalfDeep; y++)
            for (int x = cx - HalfWide; x <= cx + HalfWide; x++)
            {
                if (!map.InBounds(x, y)) continue;
                tiles++;
                if (map.GetTerrain(x, y) == Terrain.Water) water++;
                if (map.Has(x, y, TileFeature.Ford)) fords++;
                if (map.Has(x, y, TileFeature.Freezes)) frozen++;
                int h = map.Elevation(x, y);
                low = System.Math.Min(low, h);
                high = System.Math.Max(high, h);
                biomes.Add(map.BiomeAt(x, y));
            }
        int forests = 0, ores = 0;
        bool base_ = false;
        foreach (var e in nodes)
        {
            var at = SimBridge.ToWorld(e.Position);
            if (System.Math.Abs(at.X - cx) > HalfWide || System.Math.Abs(at.Z - cy) > HalfDeep) continue;
            if (e.Kind == EntityKind.Building) { base_ |= e.Owner == MatchScene.LocalPlayer; continue; }
            if (sim.NodeDef(e).Kind == Kardashev.Sim.Content.NodeKind.Forest) forests++;
            else ores++;
        }
        float w = tiles == 0 ? 0 : (float)water / tiles;
        // Some water lights a view up; a view mostly of water says little about the land.
        float score = w > 0 ? 1.2f - 3f * System.Math.Abs(w - 0.22f) : 0;
        score += System.Math.Min((high - low) / 16f, 1.6f);
        score += System.Math.Min(forests / 8f, 1f);
        score += System.Math.Min(ores / 3f, 0.6f);
        score += fords > 0 ? 0.6f : 0;
        score += frozen > 0 ? 0.3f : 0;
        score += 0.35f * (biomes.Count - 1);
        score += base_ ? 0.8f : 0;
        return score;
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
