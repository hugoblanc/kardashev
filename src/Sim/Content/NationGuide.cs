using System;
using System.Linq;
using System.Text;

namespace Kardashev.Sim.Content;

/// <summary>A nation's hand-written part of its sheet: how hard it is to pick up, and how to make the most of it.</summary>
public sealed record NationGuideEntry(string Nation, NationDifficulty Difficulty, string[] Tips);

/// <summary>
/// "Comment en tirer parti", by nation (the choice-of-nation screen). Every unit, building and technology is named through
/// a placeholder resolved from the content, so a renamed unit is renamed here too and a removed one fails the tests:
/// {u:key} a unit, {b:key} a building, {t:key} a technology, {genie} the nation's genius. No figure is written here: the
/// figures of the sheet are read from the content (<see cref="NationSheet"/>). Sources: docs/design/civilisations/.
/// </summary>
public static class NationGuide
{
    public static readonly NationGuideEntry[] Entries =
    [
        new("usa", NationDifficulty.Easy,
        [
            "Accueillez tôt {genie} : un {b:spaceport} accélère sa venue, puis ses lancements bon marché ouvrent sa signature.",
            "Votre recherche plus rapide mène tôt au Projet planétaire : visez cette victoire si l'adversaire attaque peu.",
            "Chaque {u:marine} coûte cher : gardez-les groupés, soignés par des {u:medic}s, et ne les perdez pas en petits paquets.",
            "Le {u:marine} bat le {u:infantry} à effectif égal, mais un {u:tank}, un {u:sniper} ou une infanterie lourde le battent : ajoutez des véhicules.",
        ]),
        new("china", NationDifficulty.Easy,
        [
            "Ouvrez sur l'électricité : vos chantiers vont plus vite, et chaque {b:solar} achevé accélère la venue de {genie}.",
            "Placez des {u:exosoldier}s devant vos {u:infantry}s : ils percent les véhicules, mais chacun consomme de l'électricité.",
            "L'{u:exosoldier} est lent et craint le {u:sniper} : couvrez ses flancs avec des {u:infantry}s ou des véhicules.",
            "Votre génie rapporte aussi des Crédits dès l'âge 2 : préparez le Projet planétaire pour ouvrir l'orbite.",
        ]),
        new("nigeria", NationDifficulty.Demanding,
        [
            "Vos {u:worker}s coûtent moins cher : formez-en beaucoup dès le début pour prendre de l'avance.",
            "Des {b:mine}s achevées accélèrent {genie}, qui rend vos bâtiments moins chers ; vos {b:thermal}s produisent plus et, avec lui, brûlent moins.",
            "Le {u:moto_rifleman} rattrape les {u:worker}s et l'{u:artillery} adverses : frappez les arrières, puis repartez avant la riposte.",
            "Évitez le combat de face : un {u:tank} ou un {u:sniper} bien placé bat vos unités légères.",
            "Le Marché vous coûte moins cher : vendez votre surplus pour changer d'armée selon ce qu'aligne l'adversaire.",
        ]),
        new("russia", NationDifficulty.Easy,
        [
            "Misez sur la {b:thermal}, plus puissante chez vous, et sur les matériaux pour ouvrir tôt un {b:factory}.",
            "Tenez une ligne : des {u:grenadier}s derrière vos {u:infantry}s brisent l'infanterie qui avance en paquet.",
            "Le {u:grenadier} ne touche jamais un drone et rate ce qui bouge : gardez des {u:infantry}s ou une {u:antiair}.",
            "Chaque {b:business} rapporte moins chez vous : la {t:northern_sea_route} relance vos Crédits, au prix des émissions et de la Cohésion.",
        ]),
        new("france", NationDifficulty.Medium,
        [
            "Visez tôt la {b:nuclear_plant}, après un {b:factory} : chère mais propre, elle ouvre la voie Transition du Projet planétaire.",
            "Elle concentre votre électricité dans un seul bâtiment : défendez-la, c'est la cible des raids.",
            "Gardez la Cohésion haute : au-dessus du seuil, production, recherche et collecte montent, et la défense près du {b:hq} aussi.",
            "Le {u:alpine_chasseur} tire plus loin que le {u:infantry} et punit l'{u:artillery} qui approche ; contre les drones, gardez des {u:infantry}s.",
        ]),
        new("india", NationDifficulty.Medium,
        [
            "Formez beaucoup d'{u:worker}s : ils coûtent moins cher chez vous, et leur nombre accélère {genie}.",
            "La {u:territorial} coûte peu : noyez l'infanterie adverse sous le nombre, mais fuyez le {u:tank} et le {u:sniper}.",
            "Votre armée prend beaucoup de places : bâtissez un {b:housing} d'avance à chaque vague.",
            "Chaque {b:datacenter} produit plus de Calcul ; dans le système, le {u:repair_tender} répare vos gros vaisseaux derrière la ligne.",
        ]),
        new("japan", NationDifficulty.Medium,
        [
            "Votre {u:precision_android} se paie en matériaux, pas en nourriture : misez sur les {b:mine}s, vos {b:farm}s rendent moins.",
            "L'{u:precision_android} gagne la guerre des tireurs : il survit à un tir de {u:sniper} et tue le sien.",
            "Il ne vaut presque rien contre les véhicules : accompagnez-le d'un {u:tank} ou d'{u:artillery}.",
            "Un deuxième {b:factory} accélère {genie}, qui fait ensuite sortir toute votre armée plus vite.",
        ]),
        new("brazil", NationDifficulty.Demanding,
        [
            "Un {u:jungle_fighter} immobile près des arbres ne se voit que de tout près : tendez des embuscades en lisière.",
            "Gardez debout la forêt autour de votre {b:hq} : elle accélère la venue de {genie}.",
            "Ou, avant sa venue, ouvrez la forêt aux exploitants par le {t:pioneer_front} : plus de matériaux et de nourriture, mais {genie} ne viendra plus.",
            "Vos {b:farm}s rendent plus : nourrissez une grande infanterie et jouez le nombre, surtout sur une carte sans arbres.",
        ]),
        new("south_korea", NationDifficulty.Medium,
        [
            "Bâtissez tôt un deuxième {b:factory} : il accélère {genie}, qui rend ensuite usines et véhicules moins chers.",
            "L'{u:sp_howitzer} assiège une base défendue puis se replace aussi vite qu'un {u:tank} : tirez, bougez, recommencez.",
            "Votre moment fort est la deuxième et la troisième vague : attaquez quand vos usines tournent à plein.",
            "Vos {b:farm}s rendent moins : préférez les véhicules à une grande infanterie, ou achetez la nourriture au Marché.",
        ]),
        new("saudi_arabia", NationDifficulty.Medium,
        [
            "Ouvrez sur la {b:thermal}, l'énergie la moins chère chez vous : chaque {b:thermal} achevée accélère {genie}.",
            "Payez en Crédits : la {u:facility_guard} mange moins que le {u:infantry}, et {genie} rend le Marché moins cher.",
            "Vos {b:farm}s rendent moins : achetez la nourriture au Marché plutôt que de multiplier les {b:farm}s.",
            "Quand vient la canicule, le {t:saudi_diversification} échange votre rente contre le solaire : c'est sans retour, choisissez le moment.",
        ]),
    ];

    public static NationGuideEntry? For(string nation) => Entries.FirstOrDefault(e => e.Nation == nation);

    /// <summary>A tip with its placeholders replaced by the content's names; an unknown key throws.</summary>
    public static string Render(GameContent c, string nation, string tip)
    {
        var sb = new StringBuilder();
        int i = 0;
        while (i < tip.Length)
        {
            int open = tip.IndexOf('{', i);
            if (open < 0) { sb.Append(tip, i, tip.Length - i); break; }
            int close = tip.IndexOf('}', open);
            if (close < 0) throw new FormatException($"Conseil de {nation} : accolade non fermée dans « {tip} »");
            sb.Append(tip, i, open - i);
            sb.Append(Name(c, nation, tip[(open + 1)..close]));
            i = close + 1;
        }
        return sb.ToString();
    }

    /// <summary>The keys a tip names, as "u:marine", "b:barracks", "t:...", "genie" (tests).</summary>
    public static string[] Placeholders(string tip) =>
        tip.Split('{').Skip(1).Select(part => part.Split('}')[0]).ToArray();

    private static string Name(GameContent c, string nation, string placeholder)
    {
        if (placeholder == "genie") return c.Geniuses[c.Nations[nation].Genius].Name;
        string key = placeholder.Length > 2 ? placeholder[2..] : "";
        return placeholder[..System.Math.Min(2, placeholder.Length)] switch
        {
            "u:" when c.Units.Contains(key) => c.Units[key].Name,
            "b:" when c.Buildings.Contains(key) => c.Buildings[key].Name,
            "t:" when c.Techs.Contains(key) => c.Techs[key].Name,
            _ => throw new FormatException($"Conseil de {nation} : nom inconnu {{{placeholder}}}"),
        };
    }
}
