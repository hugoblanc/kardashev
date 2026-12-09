using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The stocks of the ages after the first, in the top bar: Compute, Advanced materials, Orbital mass and Helium-3 from
/// age 2 on, then Flux and the player's share of the Sun once the solar system is open (age 3). On the Earth and in
/// orbit, every stock in the order of age 2. In the solar system, only what is spent or watched there: Flux, Advanced
/// materials, Helium-3 and Compute (nothing of the system costs Food, Materials, Credits or Orbital mass), then the
/// population, the Sun's share, the index, the climate, the cohesion (it picks the Grand Faisceau's path) and the
/// Earth's grid, which runs the Datacités; three rows instead of four (lot 10).
/// </summary>
public sealed partial class Hud
{
    /// <summary>The red of the Sun's disc: the Flux is now pale sunlight (lot 6a) and the two may sit side by side.</summary>
    private static readonly Color SunColor = new(1f, 0.42f, 0.30f);

    private static readonly ResourceKind[] LaterKinds = [ResourceKind.Compute, ResourceKind.AdvancedMaterials, ResourceKind.OrbitalMass, ResourceKind.Helium3, ResourceKind.Flux];

    private readonly Dictionary<ResourceKind, (Label Value, Control Box)> _laterStocks = new();
    private Label _sun = null!;
    private Control _sunBox = null!;
    private GridContainer _stockGrid = null!;
    /// <summary>The layout applied last (map shown, stocks of age 2, of age 3), so the grid is reordered only on a change.</summary>
    private (bool System, bool Age2, bool Age3)? _stockLayout;

    private void BuildLaterStocks(GridContainer grid)
    {
        _stockGrid = grid;
        bool solar = SystemsInfo.HasSolarSystem(_sim);
        foreach (var kind in LaterKinds)
        {
            var (value, box) = Resource(grid, StockStyle.Title(kind), StockStyle.Color(kind), StockWidth);
            box.TooltipText = LaterTip(kind, solar);
            box.Visible = false;
            _laterStocks[kind] = (value, box);
        }
        (_sun, _sunBox) = Resource(grid, "Soleil capté", SunColor, StockWidth);
        _sunBox.Visible = false;
    }

    /// <summary>Where each stock comes from and what it pays: the age 3 sources only in a match that has the solar system.</summary>
    private string LaterTip(ResourceKind kind, bool solar)
    {
        var c = _sim.Content;
        int Flux(string key) => c.Buildings.Contains(key) ? c.Buildings[key].FluxPerMinute : 0;
        // Hugo looked for the Compute in space (retours-partie-hugo.md, point 6): the Earth sources come first, with their page.
        string page = $"page « Âge 2 » de leur grille, touche {CommandGrid.Label(BuildPageSlot)}";
        var datacity = c.Buildings[GameContent.DatacityKey];
        return kind switch
        {
            ResourceKind.Compute => $"Calcul : il vient des Datacités, bâties sur Terre par vos ouvriers ({page}).\n"
                + $"Chacune en produit {datacity.ProducesPerMinute.Compute} par minute et consomme {-datacity.EnergyDelta} MW du réseau de la Terre : en déficit d'énergie, elle ralentit."
                + (solar ? "\nDans le système solaire, le Substrat de calcul en tire aussi du Flux." : ""),
            ResourceKind.AdvancedMaterials => $"Matériaux avancés : les Nanofabriques, bâties sur Terre par vos ouvriers ({page}), les tirent des Crédits ;\nen orbite, les Cargos en rapportent des astéroïdes. Tout ce qui se bâtit en orbite en coûte."
                + (solar ? "\nDans le système solaire, les Essaims de construction en rapportent de la ceinture et des planètes rocheuses ; Segments et Forges en coûtent." : ""),
            ResourceKind.OrbitalMass => $"Masse orbitale : le Pas de tir, bâti sur Terre par vos ouvriers ({page}), la lance à partir de matériaux avancés.\nElle paie les vaisseaux et les bâtiments de l'orbite."
                + (solar ? "\nElle paie aussi la Graine d'essaim, qui rend le système solaire perdu." : ""),
            ResourceKind.Helium3 => "Hélium-3 : les Cargos le rapportent de la Lune. Les Étoiles captives le brûlent ; sans lui, elles ne donnent que la moitié de leurs MW."
                + (solar ? "\nDans le système solaire, les Essaims de construction l'écopent autour des géantes gazeuses." : ""),
            ResourceKind.Flux => $"Flux : la lumière du Soleil captée dans le système solaire, {Flux(GameContent.SwarmSegmentKey)} par minute par Segment d'essaim, {Flux(GameContent.StellarForgeKey)} par la Forge stellaire."
                + "\nRien hors du système n'en produit. Il paie presque tout dans le système, et la Navette de retour.",
            _ => throw Cost.UnknownKind(kind),
        };
    }

    private (int Tick, int Count) _segments = (-1, 0);

    /// <summary>Our standing Swarm segments, counted once per tick: the top bar and the Kardashev tooltip read them every frame.</summary>
    private int OwnSegments()
    {
        if (_segments.Tick != _sim.Tick) _segments = (_sim.Tick, SystemsInfo.Segments(_sim, _player));
        return _segments.Count;
    }

    /// <summary>The system has no power grid: there the energy box shows the Earth's, the one that can run short.</summary>
    private MapEconomy EnergyShown => _sim.Theatres[_input.Theatre].Def.Key == GameContent.SolarTheatre
        ? _sim.Players[_player].EconomyIn(Kardashev.Sim.Simulation.Ground) : ShownEconomy;

    /// <summary>The Sun's share shown in the top bar, for the self-test.</summary>
    public string SunShareText => _sunBox.Visible ? _sun.Text : "";
    public string EnergyText => _energyBox.Visible ? _energy.Text : "";
    public string StockTip(ResourceKind kind) => _laterStocks[kind].Box.TooltipText;

    /// <summary>The top bar's boxes in their order on screen, visible ones only, by label: for the self-test.</summary>
    public IEnumerable<string> TopBarItems() =>
        _stockGrid.GetChildren().OfType<Control>().Where(c => c.Visible).Select(c => c.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault()?.Text ?? c.GetType().Name);

    /// <summary>The value shown for a stock, "" when hidden: for the self-test.</summary>
    public string StockText(ResourceKind kind) => _laterStocks.TryGetValue(kind, out var s) && s.Box.Visible ? s.Value.Text : "";

    private void UpdateLaterStocks(PlayerState me)
    {
        bool system = _sim.Theatres[_input.Theatre].Def.Key == GameContent.SolarTheatre;
        bool age3 = system || me.Age >= 3, age2 = age3 || me.Age >= 2;
        if (_stockLayout != (system, age2, age3)) ArrangeStocks(system, age2, age3);
        foreach (var (kind, (value, box)) in _laterStocks)
            if (box.Visible) value.Text = me.Get(kind).ToIntFloor().ToString();
        if (age3)
        {
            string share = $"{OwnSegments() * SystemsInfo.SunPercentPerSegment} %";
            if (_sun.Text != share)
            {
                _sun.Text = share;
                _sunBox.TooltipText = $"Soleil capté : votre part de la lumière du Soleil, {SystemsInfo.SunPercentPerSegment} % par Segment d'essaim debout sur l'anneau de captage."
                    + "\nC'est elle qui fait monter l'indice Kardashev au-delà du type I. Seule votre part est montrée.";
            }
        }
        // The bar grows by a row in age 2 and another in age 3: what hangs below it follows its real height.
        float below = System.Math.Max(TopBarHeight, _topBar.Size.Y) + 8;
        _topColumn.OffsetTop = below;
        _guide.OffsetTop = below;
        if (_help != null) _help.OffsetTop = below;
    }

    /// <summary>
    /// Puts the boxes in the order of the map shown, four to a row, the climate gauge always closing its row (it is
    /// the widest). The population is the map shown's (section 3.6 of plan-technique-age2.md); in the system, the
    /// energy box shows the Earth's grid (<see cref="EnergyShown"/>).
    /// </summary>
    private void ArrangeStocks(bool system, bool age2, bool age3)
    {
        _stockLayout = (system, age2, age3);
        Control Box(ResourceKind k) => _laterStocks[k].Box;
        var age2Boxes = new[] { Box(ResourceKind.Compute), Box(ResourceKind.AdvancedMaterials), Box(ResourceKind.OrbitalMass), Box(ResourceKind.Helium3) };
        List<Control> order = system
            ?
            [
                Box(ResourceKind.Flux), Box(ResourceKind.AdvancedMaterials), Box(ResourceKind.Helium3), Box(ResourceKind.Compute),
                _popBox, _sunBox, _kardashevBox, _climate,
                _cohesionBox, _energyBox,
            ]
            : [_foodBox, _materialsBox, _creditsBox, _popBox, _energyBox, _cohesionBox, _kardashevBox, _climate];
        if (!system && age2) order.AddRange(age2Boxes);
        if (!system && age3) order.AddRange([Box(ResourceKind.Flux), _sunBox]);
        var shown = new HashSet<Control>(order);
        for (int i = 0; i < order.Count; i++) _stockGrid.MoveChild(order[i], i);
        foreach (var c in _stockGrid.GetChildren().OfType<Control>()) c.Visible = shown.Contains(c);
    }

    // Second build page ----------------------------------------------------------------------------------

    /// <summary>The last slot (N), free on every grid: it opens the age 2 page and brings back the first one. Not H, which jumps to the headquarters.</summary>
    private const int BuildPageSlot = 17;
    private bool _age2Page;
    /// <summary>The age 2 page was shown on a grid: its button stops calling for attention.</summary>
    private bool _age2PageSeen;
    /// <summary>The player's age at the last frame, -1 before the first: the passage to age 2 seen live opens the page.</summary>
    private int _pageAge = -1;
    /// <summary>The building the guide last asked to build: an age 2 one opens the page once, the player may go back.</summary>
    private string? _guidePageKey;

    /// <summary>The age 2 page is shown, for the self-test.</summary>
    public bool Age2PageShown => _age2Page;

    /// <summary>Each frame: back to the first page below age 2, the age 2 page opened when the age is reached.</summary>
    private void SyncBuildPage()
    {
        int age = _sim.Players[_player].Age;
        if (age < 2) _age2Page = false;
        else if (_pageAge == 1) _age2Page = true;
        _pageAge = age;
    }

    private bool IsEarthAge2(string key) =>
        _sim.Content.Buildings.Contains(key) && _sim.Content.Buildings[key] is { Age: > 1, Theatre: GameContent.GroundTheatre };

    /// <summary>The guide names an age 2 building of the Earth: its page opens, once per step.</summary>
    private void FollowGuideToPage(GuideStep? step)
    {
        // A step without a building (another map shown, a wait) keeps the last key: coming back to the same step does not
        // reopen the page the player may have left.
        if (step is not { Action: GuideAction.Build, Key: { } key } || key == _guidePageKey) return;
        _guidePageKey = key;
        if (IsEarthAge2(key) && _sim.Players[_player].Age >= 2) _age2Page = true;
    }

    /// <summary>
    /// The age 1 buildings fill the first page; the age 2 ones have their own, only once the player reached age 2,
    /// so that an age 1 grid (and its free slot, whose key selects the Centre de gouvernement) does not change.
    /// </summary>
    private bool OnBuildPage(BuildingDef d)
    {
        bool earth = _sim.Theatres[_input.Theatre].Def.Key == GameContent.GroundTheatre;
        return !earth || d.Age > 1 == _age2Page;
    }

    /// <summary>
    /// The page button, named after the page it opens, with a "!" until the age 2 page has been seen: a bare "II" was
    /// missed in play (retours-partie-hugo.md, point 9).
    /// </summary>
    private void AddBuildPageButton(CommandButton?[] grid)
    {
        bool earth = _sim.Theatres[_input.Theatre].Def.Key == GameContent.GroundTheatre;
        if (_sim.Players[_player].Age < 2 || !earth || grid[BuildPageSlot] != null) return;
        if (_age2Page) _age2PageSeen = true;
        string key = CommandGrid.Label(BuildPageSlot);
        var names = _sim.Content.Buildings.All.Where(b => IsEarthAge2(b.Key)).Select(b => b.Name);
        string tip = _age2Page
            ? $"Retour aux bâtiments de l'âge 1   (touche {key})"
            : $"Bâtiments de l'âge 2   (touche {key})\n{string.Join(", ", names)}.\nIls se bâtissent sur Terre : la Nanofabrique donne les matériaux avancés, la Datacité le Calcul, le Pas de tir la masse orbitale.";
        string caption = $"[color=#{UiTheme.Accent.ToHtml(false)}]{(_age2Page ? "Âge 1" : "Âge 2")}[/color]";
        grid[BuildPageSlot] = new CommandButton(null, _age2Page ? "◂" : "▸", BuildPageSlot, caption, tip, _ => _age2Page = !_age2Page)
        {
            Badge = () => _age2Page || _age2PageSeen ? "" : "!",
        };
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
}
