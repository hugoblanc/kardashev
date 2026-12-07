using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Gisement de métaux: rocks with orange crystals, shrinking as the deposit runs out.</summary>
public sealed class OreModel : Model
{
    public static readonly ModelSpec Spec = new("ore", ModelKind.Node, 0.8f, 1, (owner, seed) => new OreModel(owner, seed),
        [new("Plein", ModelState.Default), new("À moitié", ModelState.Default with { Progress = 0.5f }), new("Presque vide", ModelState.Default with { Progress = 0.1f })]);

    private OreModel(int owner, int seed) : base("ore", owner, seed)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)(seed * 7919 + 13) };
        var rocks = Pivot(Root, "Rocks");
        var rock = Palette.Mat(new Color(0.5f, 0.47f, 0.45f), 0.95f);
        for (int i = 0; i < 3; i++)
        {
            var m = Sphere(rocks, rng.RandfRange(0.2f, 0.32f), new Vector3(rng.RandfRange(-0.22f, 0.22f), 0.1f, rng.RandfRange(-0.22f, 0.22f)), rock, 6, 4);
            m.Scale = new Vector3(1f, rng.RandfRange(0.6f, 0.9f), 1f);
        }
        var ore = Palette.Mat(Palette.Ore, 0.35f, 0.4f, 0.35f);
        for (int i = 0; i < 3; i++)
        {
            var c = Cyl(rocks, 0.0f, 0.08f, rng.RandfRange(0.35f, 0.55f), new Vector3(rng.RandfRange(-0.2f, 0.2f), 0.25f, rng.RandfRange(-0.2f, 0.2f)), ore, 5);
            c.RotationDegrees = new Vector3(rng.RandfRange(-20, 20), 0, rng.RandfRange(-20, 20));
        }
        rocks.RotationDegrees = new Vector3(0, rng.RandfRange(0, 360), 0);
    }

    public override void Animate(in ModelState s) => Root.Scale = Vector3.One * (0.55f + 0.45f * s.Progress);
}
