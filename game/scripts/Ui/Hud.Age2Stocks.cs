using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The age 2 stocks (lot 6a): a third row of the top bar, Compute, Advanced materials, Orbital mass and Helium-3,
/// shown once the player's Planetary project is done. An age 1 match never shows it.
/// </summary>
public sealed partial class Hud
{
    private static readonly ResourceKind[] Age2Kinds = [ResourceKind.Compute, ResourceKind.AdvancedMaterials, ResourceKind.OrbitalMass, ResourceKind.Helium3];

    private static readonly Dictionary<ResourceKind, string> Age2Tips = new()
    {
        [ResourceKind.Compute] = "Calcul : produit par les Datacités, au rythme de leur réseau électrique.",
        [ResourceKind.AdvancedMaterials] = "Matériaux avancés : les Nanofabriques les tirent des Crédits ; les Cargos en rapportent des astéroïdes. Tout ce qui se bâtit en orbite en coûte.",
        [ResourceKind.OrbitalMass] = "Masse orbitale : le Pas de tir la lance depuis la Terre à partir de Matériaux avancés. Elle paie les vaisseaux et les bâtiments de l'orbite.",
        [ResourceKind.Helium3] = "Hélium-3 : les Cargos le rapportent de la Lune. Les Étoiles captives le brûlent ; sans lui, elles ne donnent que la moitié de leurs MW.",
    };

    private readonly List<(ResourceKind Kind, Label Value, Control Box)> _age2Stocks = new();

    private void BuildAge2Stocks(GridContainer grid)
    {
        foreach (var kind in Age2Kinds)
        {
            var (value, box) = Resource(grid, StockStyle.Title(kind), StockStyle.Color(kind), StockWidth);
            box.TooltipText = Age2Tips[kind];
            box.Visible = false;
            _age2Stocks.Add((kind, value, box));
        }
    }

    // Second build page ----------------------------------------------------------------------------------

    /// <summary>The last slot (N), free on every grid: it opens the age 2 page and brings back the first one. Not H, which jumps to the headquarters.</summary>
    private const int BuildPageSlot = 17;
    private bool _age2Page;

    /// <summary>
    /// The age 1 buildings fill the first page; the age 2 ones have their own, only once the player reached age 2,
    /// so that an age 1 grid (and its free slot, whose key selects the Centre de gouvernement) does not change.
    /// </summary>
    private bool OnBuildPage(BuildingDef d)
    {
        if (_sim.Players[_player].Age < 2) _age2Page = false;
        bool earth = _sim.Theatres[_input.Theatre].Def.Key == GameContent.GroundTheatre;
        return !earth || d.Age > 1 == _age2Page;
    }

    private void AddBuildPageButton(CommandButton?[] grid)
    {
        bool earth = _sim.Theatres[_input.Theatre].Def.Key == GameContent.GroundTheatre;
        if (_sim.Players[_player].Age < 2 || !earth || grid[BuildPageSlot] != null) return;
        string tip = _age2Page ? "Retour aux bâtiments de l'âge 1" : "Bâtiments de l'âge 2 : Pas de tir, Nanofabrique, Datacité, Étoile captive";
        grid[BuildPageSlot] = new CommandButton(null, _age2Page ? "◂" : "II", BuildPageSlot, "", tip, _ =>
        {
            _age2Page = !_age2Page;
            RebuildCommands();
        });
    }

    /// <summary>What a converter or a fuelled plant uses and makes, for its build tooltip.</summary>
    private static string Age2FlowText(BuildingDef d)
    {
        string uses = StockStyle.Flow(d.ConsumesPerMinute, d.DrawsLargestStock ? " ou " : " et "), makes = StockStyle.Flow(d.ProducesPerMinute);
        if (makes.Length == 0) return $"Brûle {uses} par minute ; sans, {d.UnfueledEnergyPercent} % de ses MW";
        if (d.DrawsLargestStock) return $"Transforme {uses} en {makes} par minute,\nen puisant dans le plus gros des deux stocks";
        return uses.Length == 0 ? $"Produit {makes} par minute" : $"Transforme {uses} en {makes} par minute";
    }

    /// <summary>Which stock a Centre de recyclage draws right now, for the selection panel.</summary>
    private string DrawingNow(BuildingDef d)
    {
        var me = _sim.Players[_player];
        var inputs = Kardashev.Sim.Simulation.Inputs(me, d);
        bool stocked = Cost.Kinds.Any(k => inputs[k] > 0 && me.Get(k) >= Kardashev.Sim.Math.Fix.One);
        return stocked ? $"En ce moment : {StockStyle.Flow(inputs)} donnent {StockStyle.Flow(d.ProducesPerMinute)} par minute à pleine puissance"
            : "À l'arrêt : plus de Nourriture ni de Crédits";
    }

    private void UpdateAge2Stocks(PlayerState me)
    {
        bool shown = me.Age >= 2;
        foreach (var (kind, value, box) in _age2Stocks)
        {
            box.Visible = shown;
            if (shown) value.Text = me.Get(kind).ToIntFloor().ToString();
        }
        // The bar grows by a row in age 2: what hangs below it follows its real height.
        float below = System.Math.Max(TopBarHeight, _topBar.Size.Y) + 8;
        _topColumn.OffsetTop = below;
        _guide.OffsetTop = below;
        if (_help != null) _help.OffsetTop = below;
    }
}
