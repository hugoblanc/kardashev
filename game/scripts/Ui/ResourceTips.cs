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

    public void Sample(Simulation sim, int player)
    {
        if (_samples.Count > 0 && _samples.Last().Tick == sim.Tick) return;
        var p = sim.Players[player];
        _samples.Enqueue((sim.Tick, SimBridge.ToFloat(p.Food), SimBridge.ToFloat(p.Materials), SimBridge.ToFloat(p.Credits)));
        while (_samples.Count > 2 && sim.Tick - _samples.Peek().Tick > WindowTicks) _samples.Dequeue();
    }

    /// <summary>Per second, or null until two seconds of game have been seen.</summary>
    public (double Food, double Materials, double Credits)? PerSecond()
    {
        if (_samples.Count < 2) return null;
        var a = _samples.Peek();
        var b = _samples.Last();
        double secs = (b.Tick - a.Tick) / (double)Simulation.TicksPerSecond;
        if (secs < 2) return null;
        return ((b.Food - a.Food) / secs, (b.Materials - a.Materials) / secs, (b.Credits - a.Credits) / secs);
    }
}

/// <summary>
/// Hover texts of the top bar: where each resource comes from, what it buys, and how it moves right now.
/// Credit income is computed from the same rules as the simulation, so the breakdown adds up.
/// </summary>
public sealed class ResourceTips
{
    private readonly Simulation _sim;
    private readonly PlayerState _me;
    private readonly ResourceRates _rates;
    private readonly List<Entity> _own;

    public ResourceTips(Simulation sim, int player, ResourceRates rates)
    {
        _sim = sim;
        _me = sim.Players[player];
        _rates = rates;
        _own = sim.Entities.Where(e => e.Alive && e.Owner == player).ToList();
    }

    private int Complete(string key) => _own.Count(e => e.Kind == EntityKind.Building && e.IsComplete && _sim.BuildingDef(e).Key == key);
    private double EnergyRatio => SimBridge.ToFloat(_me.EnergyRatio);

    private int Gatherers(ResourceKind kind) => _own.Count(e => e.Kind == EntityKind.Unit && e.Order is OrderKind.Gather or OrderKind.ReturnCargo && e.CarryKind == kind);

    private string Net(System.Func<(double Food, double Materials, double Credits), double> pick) =>
        _rates.PerSecond() is { } r ? $"Variation nette sur 10 s : {Texts.Signed(pick(r))}/s (récolte moins dépenses)" : "Variation nette : mesure en cours";

    private string Deficit => EnergyRatio < 0.999 ? $"\nDéficit d'énergie : production et revenus à {Texts.Number(EnergyRatio * 100, "0")} %." : "";

    public string Food() =>
        "Nourriture\n" +
        "Vient des fermes (inépuisables, 3 ouvriers par ferme), rapportée au Centre de gouvernement.\n" +
        "Sert à former les ouvriers et les fantassins.\n" +
        $"Ouvriers sur la nourriture : {Gatherers(ResourceKind.Food)}\n" +
        Net(r => r.Food);

    public string Materials() =>
        "Matériaux\n" +
        "Viennent des forêts et des gisements de métaux, déposés au Centre de gouvernement ou à une mine proche.\n" +
        "Servent à construire les bâtiments et à former blindés, drones et artillerie.\n" +
        $"Ouvriers sur les matériaux : {Gatherers(ResourceKind.Materials)}\n" +
        Net(r => r.Materials);

    public string Credits()
    {
        var hq = _sim.Content.Buildings["hq"];
        var business = _sim.Content.Buildings["business"];
        var thermal = _sim.Content.Buildings["thermal"];
        int hqs = Complete("hq"), offices = Complete("business"), plants = Complete("thermal");
        double ratio = EnergyRatio;
        double tax = hqs * hq.CreditsPerSecond * ratio;
        double offices1 = business.CreditsPerSecond * ratio * (100 + _me.Modifier(Stat.BusinessIncome)) / 100.0;
        double officesTotal = offices * offices1;
        double decree = _me.Modifier(Stat.CreditsCentiPerSecond) / 100.0;
        double fuel1 = thermal.FuelCentiPerSecond / 100.0;
        double fuel = plants * fuel1;
        double total = tax + officesTotal + decree - fuel;

        var sb = new StringBuilder();
        sb.Append("Crédits\n");
        sb.Append("Ils ne se récoltent pas : ils tombent chaque seconde.\n");
        sb.Append($"  Impôt de base du Centre de gouvernement : {Texts.Signed(tax)}/s\n");
        sb.Append($"  Centres d'affaires ({offices} × {Texts.Number(offices1)}/s) : {Texts.Signed(officesTotal)}/s\n");
        sb.Append($"  Décret Fiscalité : {Texts.Signed(decree)}/s" + (decree == 0 ? " (statu quo)" : "") + "\n");
        sb.Append($"  Combustible des centrales thermiques ({plants} × {Texts.Number(fuel1)}/s) : {Texts.Signed(-fuel)}/s\n");
        sb.Append($"Revenu actuel : {Texts.Signed(total)}/s");
        sb.Append(Deficit).Append('\n');
        sb.Append("Pour en gagner plus : des Centres d'affaires, le décret Fiscalité,\net du solaire à la place du thermique (pas de combustible).\n");
        sb.Append("Servent aux unités avancées, au Centre spatial, aux technologies et aux lancements.");
        return sb.ToString();
    }

    public string Population() =>
        "Population\n" +
        "Habitants actuels / logements disponibles.\n" +
        $"Chaque Quartier résidentiel loge {_sim.Content.Buildings["housing"].PopProvided} habitants, le Centre de gouvernement {_sim.Content.Buildings["hq"].PopProvided}.\n" +
        $"Plafond absolu : {_sim.Content.PopulationHardCap}. Une unité ne sort pas si la population est pleine.";

    public string Energy() =>
        "Énergie (MW produits / consommés)\n" +
        "Produite par les centrales thermiques (polluantes, combustible payé en Crédits), les parcs solaires et la fusion.\n" +
        "Consommée par les bâtiments de production, les Centres d'affaires et les véhicules.\n" +
        "En déficit, production, recherche et revenus ralentissent au prorata." + Deficit;

    public string Climate() =>
        "Climat (réchauffement mondial, partagé par tous)\n" +
        "Monte avec les émissions de CO2, surtout les centrales thermiques.\n" +
        "Paliers pour tout le monde : +1,5 °C fermes -10 %, +2 °C inondations, +2,5 °C fermes -25 %.";
}
