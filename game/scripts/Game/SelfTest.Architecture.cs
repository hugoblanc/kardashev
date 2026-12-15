using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Render;
using Kardashev.Client.Render.Models;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Regional building styles (<see cref="ArchitectureStyles"/>): every nation builds in a style, the Centre de
/// gouvernement on screen is the model of its owner's style, and every variant file reads.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Architecture()
    {
        await Frames(1);
        var unstyled = GameContent.CreateDefault().Nations.All.Where(n => ArchitectureStyles.Of(n.Key) == null).Select(n => n.Key).ToList();
        Check(unstyled.Count == 0, $"Chaque nation bâtit dans un style régional{(unstyled.Count > 0 ? " ; sans style : " + string.Join(", ", unstyled) : "")}");
        Check(ModelFactory.ModelKey("hq", "china") == "hq_eastasia" && ModelFactory.ModelKey("housing", "usa") == "housing_northamerica"
              && ModelFactory.ModelKey("hq", "france") == "hq" && ModelFactory.ModelKey("farm", "brazil") == ModelFactory.ModelKey("farm"),
              "Style régional : variante pour le Centre et le logement, modèle commun pour l'Europe et les autres bâtiments");

        string? nation = ModelFactory.NationOf(Sim, MatchScene.LocalPlayer);
        var hq = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == "hq").FirstOrDefault();
        string? shown = hq != null && _match.World.Visuals.TryGetValue(hq.Id, out var v) ? v.ModelRoot.Name : null;
        Check(shown != null && shown == ModelFactory.ModelKey("hq", nation),
              $"Centre de gouvernement de {nation ?? "?"} dessiné en {shown ?? "?"} (style {ArchitectureStyles.Of(nation)?.Name ?? "commun"})");

        var variants = HqModel.Regional.Concat(HousingModel.Regional).ToList();
        var unreadable = variants.Where(s => { var m = s.Create(0, 1); m.Root.Free(); return GlbModel.Unreadable.Contains(s.Key); })
            .Select(s => s.Key).ToList();
        // Every regional style but the common one has its Centre and its housing: a missing .glb would silently fall back on the common model.
        int expected = 2 * ArchitectureStyles.All.Count(s => s.Key != ArchitectureStyles.Common);
        Check(unreadable.Count == 0 && variants.Count == expected,
              $"{variants.Count}/{expected} variantes régionales lues{(unreadable.Count > 0 ? " ; illisibles : " + string.Join(", ", unreadable) : "")}");
    }
}
