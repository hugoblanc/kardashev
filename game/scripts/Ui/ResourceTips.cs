using System.Collections.Generic;
using System.Linq;
using System.Text;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>Net change of each stock over the last ten seconds of game time (income minus spending).</summary>
public sealed class ResourceRates
{
    private const int WindowTicks = 10 * Simulation.TicksPerSecond;
    private readonly Queue<(int Tick, double Food, double Materials, double Credits)> _samples = new();
    private (int Tick, double Food, double Materials, double Credits) _last = (-1, 0, 0, 0);

    public void Sample(Simulation sim, int player)
    {
        if (_last.Tick == sim.Tick) return;
        var p = sim.Players[player];
        _last = (sim.Tick, SimBridge.ToFloat(p.Food), SimBridge.ToFloat(p.Materials), SimBridge.ToFloat(p.Credits));
        _samples.Enqueue(_last);
        while (_samples.Count > 2 && sim.Tick - _samples.Peek().Tick > WindowTicks) _samples.Dequeue();
    }

    /// <summary>Per second, or null until two seconds of game have been seen.</summary>
    public (double Food, double Materials, double Credits)? PerSecond()
    {
        if (_samples.Count < 2) return null;
        var a = _samples.Peek();
        var b = _last;
        double secs = (b.Tick - a.Tick) / (double)Simulation.TicksPerSecond;
        if (secs < 2) return null;
        return ((b.Food - a.Food) / secs, (b.Materials - a.Materials) / secs, (b.Credits - a.Credits) / secs);
    }
}

/// <summary>
/// Hover texts of the top bar: where each resource comes from, what it buys, and how it moves right now.
/// The credit breakdown walks the buildings the way the simulation's building update does
/// (complete, not on strike, energy ratio, business bonus except for the headquarters), so it adds up.
/// </summary>
public sealed class ResourceTips
{
    private readonly Simulation _sim;
    private readonly PlayerState _me;
    private readonly ResourceRates _rates;
    private readonly List<Entity> _own;
    private readonly int _player;

    public ResourceTips(Simulation sim, int player, ResourceRates rates)
    {
        _sim = sim;
        _me = sim.Players[player];
        _player = player;
        _rates = rates;
        _own = sim.Entities.Where(e => e.Alive && e.Owner == player).ToList();
    }

    private double EnergyRatio => SimBridge.ToFloat(_me.EnergyRatio);

    private int Gatherers(ResourceKind kind) => _own.Count(e => e.Kind == EntityKind.Unit && e.Order is OrderKind.Gather or OrderKind.ReturnCargo && e.CarryKind == kind);

    private string Net(System.Func<(double Food, double Materials, double Credits), double> pick) =>
        _rates.PerSecond() is { } r ? $"Variation nette sur 10 s : {Texts.Signed(pick(r))}/s (récolte moins dépenses)" : "Variation nette : mesure en cours";

    private string Deficit => EnergyRatio < 0.999 ? $"\nDéficit d'énergie : production et revenus à {Texts.Number(EnergyRatio * 100, "0")} %." : "";

    public string Food() =>
        "Nourriture\n" +
        $"Vient des fermes (inépuisables, {_sim.Content.Buildings["farm"].FarmWorkerSlots} ouvriers par ferme), rapportée au Centre de gouvernement.\n" +
        "Sert à former les ouvriers et les fantassins. En surplus : le Centre de recyclage la change en Matériaux.\n" +
        $"Ouvriers sur la nourriture : {Gatherers(ResourceKind.Food)}\n" +
        Net(r => r.Food);

    public string Materials() =>
        "Matériaux\n" +
        "Viennent des forêts et des gisements de métaux, déposés au Centre de gouvernement ou à une mine proche.\n" +
        "Gisements épuisés ? Le Centre de recyclage change Nourriture ou Crédits en Matériaux, sans ouvrier.\n" +
        "Servent à construire les bâtiments et à former blindés, drones et artillerie.\n" +
        $"Ouvriers sur les matériaux : {Gatherers(ResourceKind.Materials)}\n" +
        Net(r => r.Materials);

    public string Credits()
    {
        double ratio = EnergyRatio;
        double business = (100 + _me.Modifier(Stat.BusinessIncome)) / 100.0;
        int hqs = 0, offices = 0, plants = 0, striking = 0;
        double tax = 0, officesTotal = 0, fuel = 0;
        foreach (var e in _own)
        {
            if (e.Kind != EntityKind.Building || !e.IsComplete) continue;
            var d = _sim.BuildingDef(e);
            if (d.CreditsPerSecond <= 0 && d.FuelCentiPerSecond <= 0) continue;
            if (e.IsOnStrike(_sim.Tick)) { striking++; continue; }
            fuel += d.FuelCentiPerSecond / 100.0 * System.Math.Max(0, 100 + _me.Modifier(Stat.FossilFuel)) / 100.0;
            if (d.FuelCentiPerSecond > 0) plants++;
            if (d.CreditsPerSecond <= 0) continue;
            if (d.IsHeadquarters) { hqs++; tax += d.CreditsPerSecond * ratio; }
            else { offices++; officesTotal += d.CreditsPerSecond * ratio * business; }
        }
        double flat = _me.Modifier(Stat.CreditsCentiPerSecond) / 100.0;
        double total = tax + officesTotal + flat - fuel;

        var sb = new StringBuilder();
        sb.Append("Crédits\n");
        sb.Append("Ils ne se récoltent pas : ils tombent chaque seconde.\n");
        sb.Append($"  Impôt de base du Centre de gouvernement ({hqs}) : {Texts.Signed(tax)}/s\n");
        sb.Append($"  Centres d'affaires ({offices}) : {Texts.Signed(officesTotal)}/s\n");
        sb.Append($"  Revenu fixe (décret Fiscalité, génie) : {Texts.Signed(flat)}/s\n");
        sb.Append($"  Combustible des centrales thermiques ({plants}) : {Texts.Signed(-fuel)}/s\n");
        sb.Append($"Revenu actuel : {Texts.Signed(total)}/s");
        if (striking > 0) sb.Append($"\n{striking} bâtiment(s) en grève : ni revenu ni combustible.");
        if (total < 0 && _me.Credits <= Kardashev.Sim.Math.Fix.Zero) sb.Append("\nTrésor vide : le combustible n'est plus payé, le solde reste à 0.");
        sb.Append(Deficit).Append('\n');
        sb.Append("Pour en gagner plus : des Centres d'affaires, le décret Fiscalité,\net du solaire à la place du thermique (pas de combustible).\n");
        sb.Append("Servent aux fantassins, aux unités avancées, à plusieurs bâtiments, aux technologies et aux lancements.\n");
        sb.Append("En surplus : le Centre de recyclage les change en Matériaux.");
        return sb.ToString();
    }

    /// <summary>
    /// Hover text of a stock of age 2 or later: where it comes from on each map and what it pays for ("regrouper sans
    /// rien cacher": every source is named, the Earth's, the orbit's and the system's). The Flux has its live breakdown.
    /// </summary>
    public string LateStock(ResourceKind kind) => kind switch
    {
        ResourceKind.Compute =>
            "Calcul\n" +
            "Produit par les Datacités de la Terre, au rythme de leur réseau électrique,\n" +
            "et dans le système solaire par les Substrats de calcul, qui brûlent du Flux.\n" +
            "Sert au Premier Pétale, aux Torpilleurs, à la Graine d'essaim et à des améliorations.",
        ResourceKind.AdvancedMaterials =>
            "Matériaux avancés\n" +
            "Les Nanofabriques les tirent des Crédits ; les Cargos en rapportent des astéroïdes de l'orbite ;\n" +
            "dans le système solaire, les Essaims de construction les tirent de la ceinture et des planètes rocheuses, et les déposent à une Forge stellaire.\n" +
            "Tout ce qui se bâtit en orbite et dans le système en coûte.",
        ResourceKind.OrbitalMass =>
            "Masse orbitale\n" +
            "Le Pas de tir la lance depuis la Terre à partir de Matériaux avancés.\n" +
            "Elle paie les vaisseaux et les bâtiments de l'orbite, et la Graine d'essaim.",
        ResourceKind.Helium3 =>
            "Hélium-3\n" +
            "Les Cargos le rapportent de la Lune ; dans le système solaire, les Essaims de construction l'écopent autour des géantes gazeuses\n" +
            "et le déposent à une Station d'écopage, bâtie près d'une géante, ou à une Forge stellaire.\n" +
            "Les Étoiles captives le brûlent ; sans lui, elles ne donnent que la moitié de leurs MW.",
        ResourceKind.Flux => Flux(),
        _ => throw Cost.UnknownKind(kind),
    };

    /// <summary>
    /// The Flux, walked the way the simulation's building update pays it: complete, not on strike, once a second for the
    /// Forges and the Segments (their yield included), every tick for a Substrat that has Flux to burn.
    /// </summary>
    public string Flux()
    {
        int forges = 0, segments = 0, substrates = 0, idle = 0, striking = 0;
        double made = 0, burnt = 0;
        foreach (var e in _own)
        {
            if (e.Kind != EntityKind.Building || !e.IsComplete) continue;
            var d = _sim.BuildingDef(e);
            int uses = d.ConsumesPerMinute.Flux;
            if (d.FluxPerMinute <= 0 && uses <= 0) continue;
            if (e.IsOnStrike(_sim.Tick)) { striking++; continue; }
            if (d.FluxPerMinute > 0)
            {
                if (d.Key == GameContent.StellarForgeKey) forges++; else segments++;
                made += SimBridge.ToFloat(Simulation.FluxPerSecond(_me, d)) * 60;
            }
            if (uses <= 0) continue;
            substrates++;
            if (_sim.ConverterFed(_player, d)) burnt += uses * System.Math.Max(0, 100 + _me.BuildingModifier(d.Index, Stat.BuildingInput)) / 100.0;
            else idle++;
        }

        var sb = new StringBuilder();
        sb.Append("Flux\n");
        sb.Append("La lumière du Soleil captée dans le système solaire ; rien d'autre n'en produit, mais il se dépense sur toutes les cartes.\n");
        sb.Append($"  Forges stellaires ({forges}) et Segments d'essaim ({segments}) : {Texts.Signed(made)}/min\n");
        sb.Append($"  Substrats de calcul ({substrates}) : {Texts.Signed(-burnt)}/min\n");
        sb.Append($"Bilan : {Texts.Signed(made - burnt)}/min");
        if (idle > 0) sb.Append($"\n{idle} Substrat(s) à l'arrêt, faute de Flux.");
        if (striking > 0) sb.Append($"\n{striking} bâtiment(s) en grève : ni Flux ni calcul.");
        sb.Append("\nPour en gagner plus : des Segments d'essaim sur vos emplacements de l'anneau de captage.\n");
        sb.Append("Sert à presque tout dans le système, sauf l'Essaim de construction, et paie la Navette de retour.");
        return sb.ToString();
    }

    public string Population() =>
        "Population\n" +
        "Habitants actuels / logements disponibles.\n" +
        $"Chaque Quartier résidentiel loge {_sim.BuildingPop(_me.Index, _sim.Content.Buildings["housing"])} habitants, le Centre de gouvernement {_sim.Content.Buildings["hq"].PopProvided}.\n" +
        $"Plafond absolu : {_sim.Content.PopulationHardCap}. Une unité ne sort pas si la population est pleine.";

    public string Energy() =>
        "Énergie (MW produits / consommés)\n" +
        "Produite par le Centre de gouvernement, les centrales thermiques (polluantes, combustible payé en Crédits), les parcs solaires et la fusion.\n" +
        "Consommée par presque tous les autres bâtiments, les véhicules et les drones.\n" +
        $"Production : {_me.EnergyProduced} MW, dont fossile {_me.EnergyFossil}, renouvelable {_me.EnergyRenewable}, fusion {_me.EnergyFusion}. Consommation : {_me.EnergyConsumed} MW.\n" +
        "En déficit, production, recherche et revenus ralentissent au prorata." + Deficit;
}
