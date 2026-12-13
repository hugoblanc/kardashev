using System.Linq;
using System.Text.RegularExpressions;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The sheets of the choice-of-nation screen (NationSheet, NationGuide): every nation has a complete one, its advantages
/// and drawbacks say what its modifiers do with their sign and figure, and the hand-written advice names only units,
/// buildings and technologies of the content that this nation can use, always through a placeholder.
/// </summary>
public class NationSheetTests
{
    private static readonly GameContent Content = GameContent.CreateDefault();

    [Fact]
    public void Every_nation_has_a_complete_sheet()
    {
        foreach (var n in Content.Nations.All)
        {
            var s = NationSheet.Build(Content, n.Key);
            Assert.True(NationGuide.For(n.Key) != null, $"{n.Key} : pas de conseils dans NationGuide");
            Assert.False(string.IsNullOrWhiteSpace(n.Identity), $"{n.Key} : pas de phrase de style de jeu");
            Assert.InRange(s.Tips.Count, 3, 5);
            Assert.NotEmpty(s.Advantages);
            // A nation without any malus (China) shows its weaknesses through its units, against their family.
            Assert.True(s.Drawbacks.Count > 0 || s.Units.Any(u => u.Worse.Count > 0), $"{n.Key} : aucun inconvénient à montrer");
            Assert.Equal(n.UniqueUnits.Length, s.Units.Count);
            Assert.All(s.Units, u => Assert.True(u.Better.Count + u.Worse.Count > 0, $"{u.Unit.Key} : rien ne la distingue de sa famille"));
        }
        Assert.Equal(Content.Nations.Count, NationGuide.Entries.Length);
        Assert.Equal(NationGuide.Entries.Length, NationGuide.Entries.Select(e => e.Nation).Distinct().Count());
    }

    /// <summary>Every stat a nation or its genius uses has its wording, so no line reads as a raw stat name.</summary>
    [Fact]
    public void Every_modifier_of_a_nation_or_its_genius_has_a_line_with_its_sign()
    {
        foreach (var n in Content.Nations.All)
        {
            var g = Content.Geniuses[n.Genius];
            var mods = n.Modifiers.Concat(g.Modifiers).Concat(g.SignatureModifiers).Concat(g.Age3Modifiers).Concat(g.Age4Modifiers).ToList();
            foreach (var m in mods) Assert.True(NationSheet.Info(m.Stat) != null, $"{n.Key} : {m.Stat} sans libellé dans NationSheet.Info");
            var s = NationSheet.Build(Content, n.Key);
            // One line per modifier, except modifiers of one stat and value on several subjects, which share one.
            int lines = NationSheet.Lines(Content, n.Key, n.Modifiers).Count() + NationSheet.Lines(Content, n.Key, g.Modifiers).Count()
                        + NationSheet.Lines(Content, n.Key, g.SignatureModifiers).Count() + NationSheet.Lines(Content, n.Key, g.Age3Modifiers).Count()
                        + NationSheet.Lines(Content, n.Key, g.Age4Modifiers).Count();
            Assert.Equal(lines + (n.ExtraStartingWorkers != 0 ? 1 : 0), s.Advantages.Count + s.Drawbacks.Count);
            var raw = System.Enum.GetNames<Stat>().Select(name => name + " ").ToList();
            Assert.All(s.Advantages.Concat(s.Drawbacks), l => Assert.DoesNotContain(raw, r => l.Text.StartsWith(r)));
        }
    }

    [Theory]
    [InlineData("usa", true, "Vitesse de recherche +10 %", "Nation")]
    [InlineData("usa", false, "Cohésion -5", "Génie")]
    [InlineData("usa", true, "Revenu +3 Crédits/s", "Génie, après 3 lancements")]
    [InlineData("france", false, "Collecte -5 %", "Nation")]
    [InlineData("france", false, "Vitesse de recherche -10 %", "Génie")]
    [InlineData("france", true, "Centrale nucléaire, Centrale à fusion : coût -25 %", "Génie")]
    [InlineData("nigeria", true, "Ouvrier : coût -20 %", "Nation")]
    [InlineData("nigeria", true, "Commission du Marché 24 % au lieu de 30 %", "Nation")]
    [InlineData("brazil", false, "Centre d'affaires : revenus -10 %", "Nation")]
    [InlineData("brazil", true, "Revenu +1 Crédit/s", "Génie")]
    [InlineData("brazil", true, "Pertes agricoles dues au climat -50 %", "Génie")]
    [InlineData("japan", true, "Complexe industriel : électricité consommée -5 MW", "Génie")]
    [InlineData("japan", true, "Dégâts des catastrophes -20 %", "Nation")]
    [InlineData("japan", true, "+150 Crédits à chaque catastrophe sur la Terre", "Génie, après 2 lancements")]
    [InlineData("nigeria", true, "Coût des bâtiments -10 %", "Génie")]
    [InlineData("japan", false, "Ferme : rendement -10 %", "Nation")]
    [InlineData("russia", true, "Centrale thermique : MW produits +10 %", "Nation")]
    [InlineData("india", false, "Quartier résidentiel : coût +10 %", "Génie")]
    [InlineData("india", true, "Revenu +1,5 Crédit/s", "Génie, à 30 ouvriers")]
    [InlineData("saudi_arabia", true, "Centrale thermique : combustible -20 %", "Nation")]
    [InlineData("south_korea", true, "Revenu +2,5 Crédits/s", "Génie, dès l'âge 2")]
    public void A_modifier_reads_with_its_figure_on_the_right_side(string nation, bool advantage, string text, string source)
    {
        var s = NationSheet.Build(Content, nation);
        var side = advantage ? s.Advantages : s.Drawbacks;
        Assert.Contains(new SheetLine(text, source), side);
    }

    [Fact]
    public void Same_change_on_several_units_shares_a_line()
    {
        var s = NationSheet.Build(Content, "south_korea");
        var line = Assert.Single(s.Advantages, l => l.Text.Contains("Blindé") && l.Text.EndsWith("coût -15 %"));
        Assert.Contains("Obusier automoteur", line.Text);
        Assert.DoesNotContain("Artillerie", line.Text);
        Assert.Equal("Génie", line.Source);
    }

    /// <summary>The unit comparisons follow the content: the Marine against the Fantassin, the Recrue, the Vaisseau-atelier.</summary>
    [Fact]
    public void Unique_units_are_compared_with_their_family()
    {
        var usa = NationSheet.Build(Content, "usa").Units.Single();
        Assert.Equal("infantry", usa.Family.Key);
        Assert.True(usa.Replaces);
        int hp = (usa.Unit.Hp - usa.Family.Hp) * 100 / usa.Family.Hp;
        Assert.Contains(usa.Better, l => l.StartsWith("PV +") && l.Contains(hp.ToString()));
        Assert.Contains(usa.Worse, l => l.StartsWith("Coût :"));
        Assert.DoesNotContain(usa.Worse, l => l.StartsWith("Formation"));

        var india = NationSheet.Build(Content, "india").Units;
        Assert.Contains(india.Single(u => u.Unit.Key == GameContent.TerritorialKey).Worse, l => l.StartsWith("PV -"));
        var tender = india.Single(u => u.Unit.Key == GameContent.RepairTenderKey);
        Assert.False(tender.Replaces);
        Assert.Contains("Sans arme", tender.Worse);
        Assert.Contains(tender.Better, l => l.StartsWith("Répare "));
        Assert.Contains("Camouflé immobile près des arbres", NationSheet.Build(Content, "brazil").Units.Single(u => u.Unit.Key == GameContent.JungleFighterKey).Better);
    }

    /// <summary>What a unit is for (its bonus by armour class), what it cannot do (shells) and what it costs, beside its family.</summary>
    [Fact]
    public void Unique_units_show_their_bonuses_shells_and_price()
    {
        var exo = NationSheet.Build(Content, "china").Units.Single();
        Assert.Contains("Contre les véhicules +250 % au lieu de -40 %", exo.Better);
        Assert.Contains("Coûte aussi 30 matériaux", exo.Worse);
        var guard = NationSheet.Build(Content, "saudi_arabia").Units.Single(u => u.Family.Key == "infantry");
        Assert.Contains("Coût : 40 nourriture au lieu de 50", guard.Better);
        Assert.Contains("Coût : 30 Crédits au lieu de 20", guard.Worse);
        var grenadier = NationSheet.Build(Content, "russia").Units.Single(u => u.Unit.Age <= 1);
        Assert.True(grenadier.Unit.ShellSpeed > Fix.Zero);
        Assert.Contains("Tire des obus : ne touche pas les unités volantes", grenadier.Worse);
    }

    [Fact]
    public void Nation_techs_and_buildings_are_on_their_sheet()
    {
        foreach (var t in Content.Techs.All.Where(t => t.Nation != null))
            Assert.Contains(t, NationSheet.Build(Content, t.Nation!).Techs);
        foreach (var b in Content.Buildings.All.Where(b => b.Nation != null))
            Assert.Contains(b, NationSheet.Build(Content, b.Nation!).Buildings);
    }

    /// <summary>
    /// Advice names a unit, building or technology only through a placeholder (so a rename follows), only one the nation can
    /// use (common or its own), and writes no figure (the figures of the sheet come from the content).
    /// </summary>
    [Fact]
    public void Advice_names_only_what_the_nation_has_and_writes_no_figure()
    {
        var names = Content.Units.All.Select(u => u.Name).Concat(Content.Buildings.All.Select(b => b.Name)).Concat(Content.Techs.All.Select(t => t.Name))
            .Distinct().Select(n => (Name: n, Regex: new Regex($@"(?<!\p{{L}}){Regex.Escape(n)}", RegexOptions.IgnoreCase))).ToList();
        foreach (var entry in NationGuide.Entries)
        {
            Assert.True(Content.Nations.Contains(entry.Nation), $"conseils pour une nation inconnue {entry.Nation}");
            foreach (var tip in entry.Tips)
            {
                string rendered = NationGuide.Render(Content, entry.Nation, tip);
                Assert.DoesNotContain("{", rendered);
                foreach (var p in NationGuide.Placeholders(tip))
                {
                    string? owner = p[..2] switch
                    {
                        "u:" => Content.Units[p[2..]].Nation,
                        "b:" => Content.Buildings[p[2..]].Nation,
                        "t:" => Content.Techs[p[2..]].Nation,
                        _ => null,
                    };
                    Assert.True(GameContent.ForNation(owner, entry.Nation), $"{entry.Nation} : « {p} » appartient à {owner}");
                }
                string raw = Regex.Replace(tip, @"\{[^}]*\}", "");
                foreach (var (name, regex) in names)
                    Assert.False(regex.IsMatch(raw), $"{entry.Nation} : « {name} » écrit en clair dans « {tip} » : passer par un {{u:}}, {{b:}} ou {{t:}}");
                Assert.DoesNotMatch(@"[0-9%]", rendered.Replace("âge 2", "").Replace("âge 3", ""));
                Assert.DoesNotContain("—", rendered);
                Assert.True(rendered.Length <= 150, $"{entry.Nation} : conseil trop long pour la fiche ({rendered.Length}) : {rendered}");
            }
        }
    }

    [Fact]
    public void An_unknown_name_in_advice_throws()
    {
        Assert.Throws<System.FormatException>(() => NationGuide.Render(Content, "usa", "Formez des {u:licorne}s."));
        Assert.Throws<System.FormatException>(() => NationGuide.Render(Content, "usa", "Formez des {u:marine."));
    }
}
