using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Gisement de métaux, built by art/models/ore.py, or ore_&lt;climate&gt;.py on a map of that climate (<see cref="BiomeModels"/>): veined rocks with glowing crystals, one of three layouts picked by
/// the seed. As the deposit runs out the crystals sink into the rock first, then the rocks settle; chips remain.
/// </summary>
public sealed class OreModel : GlbModel
{
    public static readonly ModelSpec Spec = SpecOf("ore");
    public static readonly ModelSpec Desert = SpecOf("ore_desert");
    public static readonly ModelSpec Snow = SpecOf("ore_snow");
    public static readonly ModelSpec Jungle = SpecOf("ore_jungle");

    private static ModelSpec SpecOf(string key) => new(key, ModelKind.Node, 0.8f, 1, (owner, seed) => new OreModel(key, owner, seed),
        [new("Plein", ModelState.Default), new("À moitié", ModelState.Default with { Progress = 0.5f }), new("Presque vide", ModelState.Default with { Progress = 0.1f })]);

    private const int Layouts = 3;
    private readonly Node3D? _rocks, _crystals;
    /// <summary>The rock of a climate's deposit is drawn larger, so the sandstone, granite or basalt shows around the crystals.</summary>
    private readonly float _rockSize;

    private OreModel(string key, int owner, int seed) : base(key, owner, seed)
    {
        uint h = ForestModel.Hash((uint)seed);
        int layout = (int)((h >> 16) % Layouts);
        for (int i = 0; i < Layouts; i++)
            if (i != layout)
            {
                Scene.FindChild($"rocks_{i}", true, false)?.Free();
                Scene.FindChild($"crystals_{i}", true, false)?.Free();
            }
        _rocks = Part($"rocks_{layout}");
        _rockSize = key == "ore" ? 1f : 1.45f;
        _crystals = Part($"crystals_{layout}");
        Scene.Rotation = new Vector3(0, (h >> 8) % 360 * Mathf.Pi / 180f, 0);
    }

    public override void Animate(in ModelState s)
    {
        float p = Mathf.Clamp(s.Progress, 0f, 1f);
        if (_crystals != null)
        {
            float c = Mathf.Clamp(p * 1.4f, 0f, 1f);
            _crystals.Visible = c > 0.05f;
            _crystals.Scale = new Vector3(0.5f + 0.5f * c, c, 0.5f + 0.5f * c);
        }
        if (_rocks != null) _rocks.Scale = new Vector3(0.75f + 0.25f * p, 0.45f + 0.55f * p, 0.75f + 0.25f * p) * _rockSize;
    }
}
