using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The stocks in the top bar (lot E3, point 20 of Hugo's feedback): only those spent on the map shown at the player's
/// age, always first and in the same order (<see cref="MapStocks"/>); the others sit behind one "Autres stocks" box whose
/// tooltip lists them. A stock that holds something up (<see cref="StockShortages"/>) blinks in red with its reason in
/// its tooltip, and a hidden one takes the place of the "Autres stocks" box while it does.
/// Then the population and the state of the civilisation, in the same places on every map: three rows at most.
/// </summary>
public sealed partial class Hud
{
    /// <summary>The red of the Sun's disc: the Flux is now pale sunlight (lot 6a) and the two may sit side by side.</summary>
    private static readonly Color SunColor = new(1f, 0.42f, 0.30f);

    private static readonly ResourceKind[] LaterKinds = [ResourceKind.Compute, ResourceKind.AdvancedMaterials, ResourceKind.OrbitalMass, ResourceKind.Helium3, ResourceKind.Flux, ResourceKind.ExoticMatter];

    private readonly Dictionary<ResourceKind, (Label Value, Control Box)> _laterStocks = new();
    private Label _sun = null!;
    private Control _sunBox = null!;
    private GridContainer _stockGrid = null!;
    /// <summary>The layout applied last (map shown, age of the stocks in play), so the grid is reordered only on a change.</summary>
    private (string Map, int Age)? _stockLayout;
    /// <summary>Stocks in play but not spent on the map shown, behind the "Autres stocks" box, in the order of <see cref="Cost.Kinds"/>.</summary>
    private readonly List<ResourceKind> _otherStocks = new();
    private Label _othersName = null!, _othersValue = null!;
    private StyleBoxFlat _othersDot = null!;
    private Control _othersBox = null!;
    private StockShortages _shortages = null!;
    private IReadOnlyDictionary<ResourceKind, string> _blocking = new Dictionary<ResourceKind, string>();

    /// <summary>
    /// The stocks spent on a map at an age, in their order in the top bar. The Earth: what its buildings and its army
    /// cost, plus the Advanced materials of its age 2 buildings. The orbit, the system and the galaxy: what their ships
    /// and buildings cost (the galaxy's Flux and Exotic matter, design-age4-galactique.md, section 3.3). The Earth makes
    /// the Compute and the Orbital mass mostly for the orbit: they stay behind "Autres stocks" there, even if a few
    /// upgrades and the Station module spend them (in red when they block one).
    /// </summary>
    public static ResourceKind[] MapStocks(string map, int age) => map switch
    {
        GameContent.OrbitTheatre => [ResourceKind.AdvancedMaterials, ResourceKind.OrbitalMass, ResourceKind.Helium3, ResourceKind.Compute],
        GameContent.SolarTheatre => [ResourceKind.Flux, ResourceKind.AdvancedMaterials, ResourceKind.Helium3, ResourceKind.Compute],
        GameContent.GalaxyTheatre => [ResourceKind.Flux, ResourceKind.ExoticMatter],
        _ when age >= 2 => [ResourceKind.Food, ResourceKind.Materials, ResourceKind.Credits, ResourceKind.AdvancedMaterials],
        _ => [ResourceKind.Food, ResourceKind.Materials, ResourceKind.Credits],
    };

    /// <summary>
    /// The age of the stocks in play: the player's, or more on a map of a later age shown or held (a sandbox, a start that
    /// opens a map): never less than the map shown, so that its own stocks are always there.
    /// </summary>
    private int StockAge(PlayerState me, int shown)
    {
        int age = System.Math.Max(me.Age, _sim.Theatres[shown].Def.Age);
        foreach (var t in _sim.Theatres)
            if (me.InTheatre(t.Index)) age = System.Math.Max(age, t.Def.Age);
        return age;
    }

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
        (_stars, _starsBox) = Resource(grid, StarsTitle, StarColour, PopulationWidth);
        _starsBox.Visible = false;
        (_othersValue, _othersBox) = Resource(grid, "Autres stocks", UiTheme.TextDim, StockWidth);
        _othersName = (Label)_othersBox.GetChild(1);
        _othersDot = (StyleBoxFlat)((Panel)_othersBox.GetChild(0)).GetThemeStylebox("panel");
        // Room for the longest stock that can take its place ("Masse orbitale"), so that the bar keeps its width then.
        _othersBox.CustomMinimumSize = new Vector2(OthersWidth, 0);
        _othersBox.Visible = false;
        _shortages = new StockShortages(_sim, _player);
        _driver.Submitted += _shortages.Sent;
        TreeExiting += () => _driver.Submitted -= _shortages.Sent;
    }

    private const float OthersWidth = 170;

    /// <summary>The label and the box of every stock, the three of age 1 included.</summary>
    private (Label Value, Control Box) StockBox(ResourceKind k) => k switch
    {
        ResourceKind.Food => (_food, _foodBox),
        ResourceKind.Materials => (_materials, _materialsBox),
        ResourceKind.Credits => (_credits, _creditsBox),
        _ => _laterStocks[k],
    };

    /// <summary>A stock's tooltip, with what it holds up first when it does.</summary>
    private string ShortageTip(ResourceKind k, string tip) =>
        _blocking.TryGetValue(k, out var why) ? $"Bloque : {why}.\n{tip}" : tip;


    /// <summary>Where each stock comes from and what it pays: the age 3 sources only in a match that has the solar system.</summary>
    private string LaterTip(ResourceKind kind, bool solar)
    {
        var c = _sim.Content;
        int Flux(string key) => c.Buildings.Contains(key) ? c.Buildings[key].FluxPerMinute : 0;
        // Hugo looked for the Compute in space (retours-partie-hugo.md, point 6): the Earth sources come first, with their page.
        string page = $"page « Âge 2 » de leur grille, touche {CommandGrid.Label(BuildPageSlot)}";
        var dataCenter = c.Buildings[GameContent.DataCenterKey];
        return kind switch
        {
            ResourceKind.Compute => $"Calcul : il vient des Centres de données, bâtis sur Terre par vos ouvriers dès l'âge 1 (touche {CommandGrid.Label(BuildPageSlot)} de leur grille).\n"
                + $"Chacun en produit {dataCenter.ProducesPerMinute.Compute} par minute et consomme {-dataCenter.EnergyDelta} MW du réseau de la Terre : en déficit d'énergie, il ralentit.\n"
                + "Le Programme d'IA le dépense pour ses niveaux ; en orbite, il paie les Torpilleurs et le Premier Pétale."
                + (solar ? "\nDans le système solaire, le Substrat de calcul en tire aussi du Flux." : ""),
            ResourceKind.AdvancedMaterials => $"Matériaux avancés : les Nanofabriques, bâties sur Terre par vos ouvriers ({page}), les tirent des Crédits ;\nen orbite, les Cargos en rapportent des astéroïdes métalliques, rares, vers le globe. L'orbite en paie une part de chaque chose."
                + (solar ? "\nDans le système solaire, les Essaims en rapportent de la ceinture, des planètes rocheuses et des noyaux métalliques des trouées ;\nla Fonderie solaire en tire du Flux, et le Ravitaillement du système en livre à la Forge. Segments et Forges en coûtent." : ""),
            ResourceKind.OrbitalMass => $"Masse orbitale : les Cargos la récoltent sur les astéroïdes de l'orbite. Elle paie l'essentiel des vaisseaux et des bâtiments de l'orbite.\nDepuis la Terre : le Ravitaillement orbital du Centre spatial (Nourriture et Crédits) ou le Pas de tir ({page}), deux matériaux avancés pour un."
                + (solar ? "\nElle paie aussi le Ravitaillement du système et la Graine d'essaim, qui rend le système solaire perdu." : ""),
            ResourceKind.Helium3 => "Hélium-3 : les Cargos le rapportent de la Lune. Les Étoiles captives le brûlent ; sans lui, elles ne donnent que la moitié de leurs MW."
                + (solar ? "\nDans le système solaire, les Essaims de construction l'écopent autour des géantes gazeuses." : ""),
            ResourceKind.Flux => $"Flux : la lumière du Soleil captée dans le système solaire, {Flux(GameContent.SwarmSegmentKey)} par minute par Segment d'essaim, {Flux(GameContent.StellarForgeKey)} par la Forge stellaire."
                + (_sim.TheatreIndex(GameContent.GalaxyTheatre) >= 0
                    ? $"\nDans le bras galactique, les Collecteurs stellaires ({Flux(GameContent.StellarCollectorKey)} par minute) et la Citadelle en captent aussi ; il y paie Réplicateurs et Collecteurs."
                    : "\nRien hors du système n'en produit. Il paie presque tout dans le système, et la Navette de retour."),
            ResourceKind.ExoticMatter => "Matière exotique : la ressource rare du bras galactique (âge 4), disputée autour des étoiles mortes, du trou noir et des ruines.",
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

    /// <summary>The system and the galaxy have no power grid: there the energy box shows the Earth's, the one that can run short.</summary>
    private MapEconomy EnergyShown => NoGrid(_input.Theatre) ? _sim.Players[_player].EconomyIn(Kardashev.Sim.Simulation.Ground) : ShownEconomy;

    private bool NoGrid(int theatre) => _sim.Theatres[theatre].Def.Key is GameContent.SolarTheatre or GameContent.GalaxyTheatre;

    /// <summary>The Sun's share shown in the top bar, for the self-test.</summary>
    public string SunShareText => _sunBox.Visible ? _sun.Text : "";
    public string EnergyText => _energyBox.Visible ? _energy.Text : "";
    public string StockTip(ResourceKind kind) => StockBox(kind).Box.TooltipText;

    /// <summary>The top bar's boxes in their order on screen, visible ones only, by label: for the self-test.</summary>
    public IEnumerable<string> TopBarItems() =>
        _stockGrid.GetChildren().OfType<Control>().Where(c => c.Visible).Select(c => c.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault()?.Text ?? c.GetType().Name);

    /// <summary>The value shown for a stock, "" when hidden: for the self-test.</summary>
    public string StockText(ResourceKind kind) => StockBox(kind) is var (value, box) && box.Visible ? value.Text : "";

    /// <summary>The "Autres stocks" box: its name (or the hidden stock in shortage it shows), its value and its tooltip, for the self-test.</summary>
    public (string Name, string Value, string Tip) OthersBox => _othersBox.Visible ? (_othersName.Text, _othersValue.Text, OthersTip()) : ("", "", "");

    /// <summary>True when the value of this stock is drawn in red, wherever it shows: for the self-test.</summary>
    public bool StockInRed(ResourceKind kind)
    {
        var (value, box) = StockBox(kind);
        if (!box.Visible)
        {
            if (!_othersBox.Visible || _othersName.Text != StockStyle.Title(kind)) return false;
            value = _othersValue;
        }
        return value.GetThemeColor("font_color") == UiTheme.Warning;
    }

    private void UpdateLaterStocks(PlayerState me)
    {
        string map = _sim.Theatres[_input.Theatre].Def.Key;
        int age = StockAge(me, _input.Theatre);
        if (_stockLayout != (map, age)) ArrangeStocks(map, age);
        _blocking = _shortages.Blocking(_guideStep, _input.Mode == Kardashev.Client.Game.InputMode.Build ? _input.BuildDef : -1);
        // A slow blink: a stock in shortage catches the eye without flickering.
        float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.GetTicksMsec() / 1000f * 2.5f));
        foreach (var k in Cost.Kinds)
        {
            var (value, box) = StockBox(k);
            if (!box.Visible) continue;
            value.Text = me.Get(k).ToIntFloor().ToString();
            Shortage(value, _blocking.ContainsKey(k), UiTheme.Text, pulse);
        }
        UpdateOtherStocks(me, pulse);
        UpdateStarsBox();
        if (age >= 3)
        {
            string share = $"{OwnSegments() * SystemsInfo.SunPercentPerSegment} %";
            if (_sun.Text != share)
            {
                _sun.Text = share;
                _sunBox.TooltipText = $"Soleil capté : votre part de la lumière du Soleil, {SystemsInfo.SunPercentPerSegment} % par Segment d'essaim debout dans le disque de captage."
                    + "\nC'est elle qui fait monter l'indice Kardashev au-delà du type I. Seule votre part est montrée.";
            }
        }
        // The bar grows by a row in age 2: what hangs below it follows its real height.
        float below = System.Math.Max(TopBarHeight, _topBar.Size.Y) + 8;
        _topColumn.OffsetTop = below;
        _guide.OffsetTop = below;
        if (_help != null) _help.OffsetTop = below;
    }

    private static void Shortage(Label value, bool inShortage, Color normal, float pulse)
    {
        value.AddThemeColorOverride("font_color", inShortage ? UiTheme.Warning : normal);
        value.Modulate = new Color(1, 1, 1, inShortage ? pulse : 1);
    }

    /// <summary>
    /// The "Autres stocks" box: how many there are, and all of them with their amount in its tooltip. A hidden stock in
    /// shortage takes its place, in red, so that it never goes unseen.
    /// </summary>
    private void UpdateOtherStocks(PlayerState me, float pulse)
    {
        if (!_othersBox.Visible) return;
        ResourceKind? shown = _otherStocks.Where(_blocking.ContainsKey).Cast<ResourceKind?>().FirstOrDefault();
        _othersName.Text = shown is { } s ? StockStyle.Title(s) : $"Autres stocks ({_otherStocks.Count})";
        _othersValue.Text = shown is { } v ? me.Get(v).ToIntFloor().ToString() : "";
        _othersDot.BgColor = shown is { } c ? StockStyle.Color(c) : UiTheme.TextDim;
        Shortage(_othersValue, shown != null, UiTheme.TextDim, pulse);
    }

    /// <summary>The "Autres stocks" tooltip: each stock with its amount, where it is spent, and what it blocks.</summary>
    private string OthersTip()
    {
        var me = _sim.Players[_player];
        var lines = new List<string> { "Stocks surtout utiles sur une autre carte :" };
        foreach (var k in _otherStocks)
        {
            string where = string.Join(", ", SpentOn(k));
            lines.Add($"{StockStyle.Title(k)} : {Texts.Count(me.Get(k).ToIntFloor())}" + (where.Length > 0 ? $", sert {where}" : "")
                      + (_blocking.TryGetValue(k, out var why) ? $"\n   Bloque : {why}" : ""));
        }
        return string.Join("\n", lines);
    }

    /// <summary>Where a stock is spent (<see cref="TheatreDef.Where"/>: "sur Terre", "en orbite"...), among the maps of the match.</summary>
    private IEnumerable<string> SpentOn(ResourceKind k) =>
        _sim.Theatres.Where(t => MapStocks(t.Def.Key, Kardashev.Sim.MatchSetup.MaxSupportedAge).Contains(k) || t.Def.Key == GameContent.GroundTheatre && SpentOnEarthToo(k))
            .Select(t => t.Def.Where).Where(w => w.Length > 0);

    /// <summary>Made on the Earth for the orbit, but also spent there: upgrades of the age 2 buildings, the Station module.</summary>
    private static bool SpentOnEarthToo(ResourceKind k) => k is ResourceKind.Compute or ResourceKind.OrbitalMass;

    /// <summary>
    /// Puts the boxes in the order of the map shown, four to a row: its stocks first (<see cref="MapStocks"/>), then the
    /// population, the energy, the cohesion and the climate gauge (closing its row: it is the widest), then the index,
    /// the Sun's share from age 3 and the other stocks in play at this age (<see cref="StockStyle.AgeOf"/>). In age 1, the
    /// Earth's eight boxes on two rows, as before. The population is the map shown's (section 3.6 of
    /// plan-technique-age2.md); in the system, the energy box shows the Earth's grid (<see cref="EnergyShown"/>).
    /// </summary>
    private void ArrangeStocks(string map, int age)
    {
        _stockLayout = (map, age);
        _starsBoxTick = -1;
        var stocks = MapStocks(map, age);
        var order = stocks.Select(k => StockBox(k).Box).ToList();
        _otherStocks.Clear();
        _otherStocks.AddRange(Cost.Kinds.Where(k => !stocks.Contains(k) && StockStyle.AgeOf(k) <= age));
        // The galaxy (design-age4-galactique.md, section 3.3): its two stocks, the stars held in place of the index (which
        // moves by hundredths there: it waits in the tooltip), then the state of the civilisation on the second row.
        if (map == GameContent.GalaxyTheatre) order.AddRange([_starsBox, _popBox, _energyBox, _cohesionBox, _climate]);
        else if (age < 2) order.AddRange([_popBox, _energyBox, _cohesionBox, _kardashevBox, _climate]);
        else order.AddRange(age >= 3 ? [_popBox, _energyBox, _cohesionBox, _climate, _kardashevBox, _sunBox] : [_popBox, _energyBox, _cohesionBox, _climate, _kardashevBox]);
        if (_otherStocks.Count > 0) order.Insert(map == GameContent.GalaxyTheatre ? stocks.Length + 1 : order.Count, _othersBox);
        _othersBox.TooltipText = "";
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

    /// <summary>Each frame: the age 2 page opened when the age is reached (below, the second page holds the defences).</summary>
    private void SyncBuildPage()
    {
        int age = _sim.Players[_player].Age;
        if (age >= 2 && _pageAge == 1) _age2Page = true;
        _pageAge = age;
    }

    /// <summary>The defences of the Earth (the Tourelle) live on the second page from age 1: the first one is full.</summary>
    private static bool IsDefense(BuildingDef d) => d.Key == GameContent.TowerKey || d.Fort != FortKind.None;

    private bool IsEarthAge2(string key) => key == GameContent.DataCenterKey
        || _sim.Content.Buildings.Contains(key) && _sim.Content.Buildings[key] is { Age: > 1, Theatre: GameContent.GroundTheatre };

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
    /// The age 1 buildings fill the first page; the defences, the nation's own buildings and the age 2 ones share the second,
    /// the age 2 ones only once
    /// the player reached age 2, so that an age 1 grid (and its free slot, whose key selects the Centre de gouvernement)
    /// does not change.
    /// </summary>
    private bool OnBuildPage(BuildingDef d)
    {
        bool earth = _sim.Theatres[_input.Theatre].Def.Key == GameContent.GroundTheatre;
        if (!earth) return true;
        // The Centre de données is of age 1 since 12 December 2026, but the first page is full: on the second, like the Tourelle.
        if (IsDefense(d) || d.Nation != null || d.Key == GameContent.DataCenterKey) return _age2Page;
        if (IsClimateShelter(d.Key)) return _age2Page && !_sim.DisasterCounterUseless(d.Key);
        return d.Age > 1 == _age2Page && (d.Age < 2 || _sim.Players[_player].Age >= 2);
    }

    /// <summary>A building that shelters from a climate disaster (biomes v2): on the second page, which it opens from age 1.</summary>
    private bool IsClimateShelter(string key) => _sim.Content.Disasters.All.Any(x => x.CounterBuilding == key);

    /// <summary>This map has a climate shelter worth building: the second page exists from age 1, named "Climat" until age 2.</summary>
    private bool HasClimatePage =>
        _sim.Content.Buildings.All.Any(b => b.Theatre == GameContent.GroundTheatre && IsClimateShelter(b.Key) && !_sim.DisasterCounterUseless(b.Key));

    /// <summary>A warning names a disaster of ours whose shelter is on the second page, not open: its button calls.</summary>
    private bool ShelterCalls =>
        !_age2Page && _sim.Disaster is { CounterBuilding: { } shelter } def && _sim.DisasterZoneOf(_player) is { } zone
        && !_sim.ShieldedFrom(def, _player, zone.Centre) && !_sim.DisasterCounterUseless(shelter);

    /// <summary>
    /// The page button, named after the page it opens, with a "!" until the age 2 page has been seen: a bare "II" was
    /// missed in play (retours-partie-hugo.md, point 9).
    /// </summary>
    private void AddBuildPageButton(CommandButton?[] grid)
    {
        bool earth = _sim.Theatres[_input.Theatre].Def.Key == GameContent.GroundTheatre;
        bool age2 = _sim.Players[_player].Age >= 2;
        if (!earth || grid[BuildPageSlot] != null) return;
        if (_age2Page && age2) _age2PageSeen = true;
        string key = CommandGrid.Label(BuildPageSlot);
        var names = _sim.Content.Buildings.All.Where(b => IsEarthAge2(b.Key) && !IsClimateShelter(b.Key)).Select(b => b.Name);
        var shelters = _sim.Content.Buildings.All.Where(b => IsClimateShelter(b.Key) && !_sim.DisasterCounterUseless(b.Key)).Select(b => b.Name).ToList();
        string climate = shelters.Count == 0 ? "" : $"\nParades climatiques : {string.Join(", ", shelters)}.";
        string tower = _sim.Content.Buildings[GameContent.TowerKey].Name;
        string walls = $"{_sim.Content.Buildings[GameContent.WallKey].Name}, {_sim.Content.Buildings[GameContent.GateKey].Name}";
        var own = _sim.Content.Buildings.All.Where(b => b.Nation != null && Mine(b.Nation) && b.Theatre == GameContent.GroundTheatre).Select(b => b.Name).ToList();
        string nation = own.Count == 0 ? "" : $"\nPropre à votre nation : {string.Join(", ", own)}.";
        string tip = _age2Page
            ? $"Retour aux bâtiments de l'âge 1   (touche {key})"
            : age2 ? $"Bâtiments de l'âge 2   (touche {key})\n{string.Join(", ", names)}.\nIls se bâtissent sur Terre : la Nanofabrique donne les matériaux avancés, le Centre de données le Calcul, le Pas de tir la masse orbitale.{climate}\nDéfense : {tower}, {walls}.{nation}"
            : $"Défense et calcul   (touche {key})\n{tower} : tire sur les unités qui approchent et abrite vos ouvriers.\n{walls} : fermez la base, la porte s'ouvre pour vous et vos alliés.\n{_sim.Content.Buildings[GameContent.DataCenterKey].Name} : produit le Calcul du Programme d'IA.{climate}{nation}";
        // At age 1 the page holds the defences, and the climate's countermeasures on a map that has disasters.
        string caption = $"[color=#{UiTheme.Accent.ToHtml(false)}]{(_age2Page ? (age2 ? "Âge 1" : "Retour") : age2 ? "Âge 2" : shelters.Count > 0 ? "Défense, climat" : "Défense, IA")}[/color]";
        grid[BuildPageSlot] = new CommandButton(null, _age2Page ? "◂" : "▸", BuildPageSlot, caption, tip, _ => _age2Page = !_age2Page)
        {
            Badge = () => ShelterCalls || (age2 && !_age2Page && !_age2PageSeen) ? "!" : "",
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
    /// <summary>
    /// A Flux producer's yield as it stands: ours with its upgrades and, for a Segment, its place in the capture disk
    /// (lot E1); an opponent's at the base rate, which reveals none of its research.
    /// </summary>
    private string FluxLine(Entity e, BuildingDef d)
    {
        if (e.Owner != _player) return $"Flux +{d.FluxPerMinute}/min";
        int perMinute = Mathf.RoundToInt(SimBridge.ToFloat(_sim.FluxPerSecond(e)) * 60);
        if (d.Key == GameContent.StellarCollectorKey) return $"Flux +{perMinute}/min{SiphonState(e)}";
        if (d.Key != GameContent.SwarmSegmentKey) return $"Flux +{perMinute}/min";
        return $"Flux +{perMinute}/min ({_sim.SegmentYieldPercent(e.Theatre, d, e.TileX, e.TileY)} % à cette distance du Soleil)";
    }

    private string DrawingNow(BuildingDef d)
    {
        var me = _sim.Players[_player];
        var inputs = Kardashev.Sim.Simulation.Inputs(me, d);
        bool stocked = Cost.Kinds.Any(k => inputs[k] > 0 && me.Get(k) >= Kardashev.Sim.Math.Fix.One);
        return stocked ? $"En ce moment : {StockStyle.Flow(inputs)} donnent {StockStyle.Flow(d.ProducesPerMinute)} par minute à pleine puissance"
            : "À l'arrêt : plus de Nourriture ni de Crédits";
    }
}
