using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Render.Models;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The skinned characters (docs/design/personnages-kit.md): a unit of a role that has its nation's character is drawn
/// with it, a role without one falls back on the shared model, and a character plays its death clip.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Characters()
    {
        await Frames(1);
        string? nation = ModelFactory.NationOf(Sim, MatchScene.LocalPlayer);
        var worker = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == "worker").FirstOrDefault();
        bool hasOwn = ModelRegistry.Find($"worker_{nation}") != null;
        var visual = worker != null && _match.World.Visuals.TryGetValue(worker.Id, out var v) ? v : null;
        bool rigged = visual != null && Clips(visual.ModelRoot).Contains("death_once");
        Check(visual != null && rigged == hasOwn,
              $"Ouvrier de la nation {nation ?? "?"} : {(hasOwn ? "personnage squeletté worker_" + nation : "modèle commun")} à l'écran");
        Check(ModelFactory.ModelKey("worker", "nation_sans_personnage") == "worker" && ModelFactory.ModelKey("sniper", "usa") == ModelFactory.ModelKey("sniper"),
              "Sans personnage pour la nation ou le rôle, le modèle commun prend la place");

        var spec = RigCatalog.Specs.FirstOrDefault();
        Check(spec != null, "Au moins un personnage <rôle>_<nation> découvert dans game/assets/models");
        if (spec == null) return;
        var model = spec.Create(0, 1);
        AddChild(model.Root);
        bool died = model.Die(0f);
        for (int i = 0; i < 30; i++) model.Die(1f / 30f);
        var player = model.Root.FindChildren("*", nameof(AnimationPlayer), true, false).OfType<AnimationPlayer>().FirstOrDefault();
        Check(died && player?.CurrentAnimation == "death_once" && player.CurrentAnimationPosition > 0.5,
              $"{spec.Key} : la mort joue son clip (death_once) et avance");
        model.Root.QueueFree();
    }

    private static string[] Clips(Node root) =>
        root.FindChildren("*", nameof(AnimationPlayer), true, false).OfType<AnimationPlayer>().SelectMany(p => p.GetAnimationList()).ToArray();
}
