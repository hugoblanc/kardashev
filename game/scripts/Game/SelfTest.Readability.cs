using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Readability of combat (manques-genre.md, element 7; Render/RangeRings.cs, Ui/UnitSheet.cs): the range ring comes with
/// a selection and goes without, several types show nothing until the show-all key, the unit sheet says what the content
/// says, the panel holds a mixed group, and a defence shows its range while it is placed. Runs after
/// <see cref="GroundUnits"/>, whose four new units it selects.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Readability(Entity hq)
    {
        var rings = Hud.Rings;
        Move(new Vector2(700, 300));
        // The local nation's version when it replaces the Tireur (Japan's Androïde).
        var sniper = Sim.Content.Units[Sim.UnitFor(MatchScene.LocalPlayer, GameContent.SniperKey)];
        var snipers = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e) == sniper).ToList();
        float reach = SimBridge.ToFloat(sniper.Radius) + UnitSheet.Range(sniper);
        In.Select(snipers.Select(e => e.Id));
        await Frames(4);
        Check(snipers.Count > 0 && rings.Drawn.Any(d => d.Kind == "attaque" && d.Key == sniper.Key && Mathf.IsEqualApprox(d.Radius, reach)),
              $"{sniper.Name} sélectionné : cercle de portée de {reach:0.#} cases");

        // The sheet, read from the content (the hit points from the unit, which may carry an upgrade).
        if (snipers.FirstOrDefault() is { } one)
        {
            In.Select([one.Id]);
            await Frames(4);
            string sheet = Hud.UnitSheetText;
            string[] expected =
            [
                $"PV {Sim.MaxHp(one)}", $"Dégâts {sniper.Damage}", $"Cadence {Texts.Number(UnitSheet.Cooldown(sniper), "0.##")} s",
                $"Portée {Texts.Number(UnitSheet.Range(sniper))}", $"Vision {sniper.SightTiles}", $"Vitesse {Texts.Number(UnitSheet.Speed(sniper))}",
                $"Armure {UnitSheet.ArmorName(sniper.Armor)}", $"Pop {sniper.Pop}",
            ];
            var missing = expected.Where(x => !sheet.Contains(x)).ToList();
            Check(missing.Count == 0, $"fiche du {sniper.Name} lue dans le contenu" + (missing.Count > 0 ? $" - manque {string.Join(", ", missing)} dans « {sheet} »" : ""));
            InfoFits("fiche d'unité");
        }

        // Several types: no ring until the key; then every type and its sight.
        var mixed = Own(e => e.Kind == EntityKind.Unit && !Sim.UnitDef(e).CanGather && (Sim.UnitDef(e).Damage > 0 || Sim.UnitDef(e).Heal > 0)).ToList();
        int types = mixed.Select(e => e.DefIndex).Distinct().Count();
        In.Select(mixed.Select(e => e.Id));
        await Frames(4);
        // The pointer may rest on one of the group: then that type's ring only, as a player would see it.
        var under = In.EntityAt(In.MousePos) is { Kind: EntityKind.Unit } u && In.Selection.Contains(u.Id) ? Sim.UnitDef(u).Key : null;
        var attack = rings.Drawn.Where(d => d.Kind == "attaque").Select(d => d.Key).ToList();
        Check(types >= 2 && (under == null ? attack.Count == 0 : attack.SequenceEqual([under])),
              $"groupe de {types} types : aucun cercle sans survol ni touche" + (under != null ? $" (pointeur sur un {Sim.Content.Units[under].Name} : son seul cercle)" : ""));
        Check(Hud.TypeChips.Count >= 2, $"groupe de {types} types : un résumé par type ({Hud.TypeChips.Count} pastilles)");
        InfoFits("groupe mixte");
        rings.ForceShowAll = true;
        await Frames(3);
        Check(rings.Drawn.Count(d => d.Kind == "attaque") == types && rings.Drawn.Count(d => d.Kind == "vision") == types,
              $"touche {Render.RangeRings.ShowAllKey} : portée et vision des {types} types");
        rings.ForceShowAll = null;
        if (Hud.TypeChips.FirstOrDefault() is { } chip)
        {
            var at = chip.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await Frames(4);
            Check(rings.Drawn.Count(d => d.Kind == "attaque") == 1, "survol d'une pastille de type : son seul cercle");
            Move(new Vector2(700, 300));
        }

        Key(Godot.Key.Escape);
        await Frames(3);
        Check(rings.Drawn.Count == 0, "sans sélection : aucun cercle de portée");

        // The headquarters defends itself: its ring when selected, around its footprint.
        Key(Godot.Key.H);
        await Frames(20);
        var hqDef = Sim.BuildingDef(hq);
        float hqReach = SimBridge.ToFloat(Sim.BuildingRange(MatchScene.LocalPlayer, hqDef)) + hqDef.Size / 2f;
        Check(rings.Drawn.Any(d => d.Kind == "bâtiment" && Mathf.IsEqualApprox(d.Radius, hqReach)), $"{hqDef.Name} sélectionné : sa portée de défense");

        // A defence being placed shows its range around the ghost.
        var worker = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).FirstOrDefault();
        if (worker != null)
        {
            In.Select([worker.Id]);
            await Frames(2);
            In.StartBuild(Sim.Content.Buildings.IndexOf(hqDef.Key));
            var spot = FreeSpot(hq, hqDef.Size);
            Move(Ground(spot.X + hqDef.Size / 2, spot.Y + hqDef.Size / 2));
            await Frames(4);
            Check(rings.Drawn.Any(d => d.Kind == "pose" && d.Key == hqDef.Key), $"pose d'un {hqDef.Name} : sa portée autour de l'emprise");
            In.CancelMode();
        }
        Key(Godot.Key.Escape);
        Move(new Vector2(700, 300));
        await Frames(2);
    }

    /// <summary>The selection panel holds its content (no overflow below the screen, in any resolution).</summary>
    private void InfoFits(string what)
    {
        var (content, panel) = Hud.InfoFit();
        Check(content <= panel + 0.5f, $"{what} : le panneau de sélection tient ({content:0} px pour {panel:0})");
    }
}
