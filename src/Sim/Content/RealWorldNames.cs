namespace Kardashev.Sim.Content;

/// <summary>
/// Every name that points at a real person or a real country, in one place. Hugo's rule (2026-12-12): a "realistic" game
/// between friends, so geniuses carry the real name of the public figure who inspires them and nations their real name.
/// The parody names of 2026-12-07 (two or three letters changed, docs/design/rapport-noms-parodiques.md) stay beside
/// them in <see cref="Parody"/>: <see cref="UseParodyNames"/> brings them all back at once. The tone does not change:
/// satire of public figures on their public role, never a crime nor an invented fact, nothing about a people or a faith.
/// Real brands (SpaceX, Starlink, BYD) stay out: the constellation keeps its own name either way.
/// </summary>
public static class RealWorldNames
{
    /// <summary>The single switch back to the parody names. Part of the content: both clients of a match run the same build.</summary>
    public static readonly bool UseParodyNames = false;

    public static string UsaName => "États-Unis";
    public static string ChinaName => "Chine";
    public static string NigeriaName => "Nigeria";
    public static string RussiaName => "Russie";
    public static string FranceName => "France";
    public static string IndiaName => "Inde";
    public static string JapanName => "Japon";
    public static string BrazilName => "Brésil";
    public static string SouthKoreaName => "Corée du Sud";
    public static string SaudiName => "Arabie saoudite";

    public static string UsaGeniusName => UseParodyNames ? Parody.UsaGeniusName : "Elon Musk";
    public static string UsaGeniusTitle => "le Magnat des fusées";
    public static string UsaGeniusInspiration => "Fondateur d'entreprises privées de fusées et de voitures électriques.";

    public static string ChinaGeniusName => UseParodyNames ? Parody.ChinaGeniusName : "Wang Chuanfu";
    public static string ChinaGeniusTitle => "le Roi des batteries";
    public static string ChinaGeniusInspiration => "Fondateur d'un géant chinois des batteries et des véhicules électriques.";

    public static string NigeriaGeniusName => UseParodyNames ? Parody.NigeriaGeniusName : "Aliko Dangote";
    public static string NigeriaGeniusTitle => "le Baron du ciment";
    public static string NigeriaGeniusInspiration => "Industriel nigérian du ciment, du sucre et du raffinage.";
    // The chief designer of the first rockets, whose name stayed a state secret until his death: the satire aims at the
    // secrecy of the institution, never at the engineer.
    public static string RussiaGeniusName => UseParodyNames ? Parody.RussiaGeniusName : "Sergueï Korolev";
    public static string RussiaGeniusTitle => "le Constructeur en chef";
    public static string RussiaGeniusInspiration => "Ingénieur en chef du premier programme spatial, dont le nom était un secret d'État.";

    public static string FranceGeniusName => UseParodyNames ? Parody.FranceGeniusName : "Bernard Bigot";
    public static string FranceGeniusTitle => "le Grand Commis de l'atome";
    public static string FranceGeniusInspiration => "Haut fonctionnaire de l'énergie atomique, puis directeur du chantier international de fusion ITER.";

    // The conglomerate that runs from the refinery to the mobile plan: the satire aims at the tycoon's public role (cheap data
    // to win a whole market, real estate that follows his ambitions), never at his private life.
    public static string IndiaGeniusName => UseParodyNames ? Parody.IndiaGeniusName : "Mukesh Ambani";
    public static string IndiaGeniusTitle => "le Baron du forfait illimité";
    public static string IndiaGeniusInspiration => "Patron d'un conglomérat indien qui va de la raffinerie au forfait mobile.";
    // The roboticist who built an android in his own image: the satire aims at the star scientist's ego and at the
    // institutional communication of a look-alike that answers for him, never at the research.
    public static string JapanGeniusName => UseParodyNames ? Parody.JapanGeniusName : "Hiroshi Ishiguro";
    public static string JapanGeniusTitle => "le Roboticien et son sosie";
    public static string JapanGeniusInspiration => "Roboticien qui a construit un androïde à sa propre image et l'envoie parfois parler à sa place.";
    // The founder of a conglomerate of building sites, shipyards and cars: the satire aims at the magnate's bluff and ego,
    // never at a people (south_korea.md).
    public static string SouthKoreaGeniusName => UseParodyNames ? Parody.SouthKoreaGeniusName : "Chung Ju-yung";
    public static string SouthKoreaGeniusTitle => "le Roi des chantiers";
    public static string SouthKoreaGeniusInspiration => "Fondateur d'un grand conglomérat de construction, de chantiers navals et d'automobiles.";

    // A minister of the environment, twice: the satire aims at the summits and their non-binding declarations, never at her.
    public static string BrazilGeniusName => UseParodyNames ? Parody.BrazilGeniusName : "Marina Silva";
    public static string BrazilGeniusTitle => "l'Écologue des forêts";
    public static string BrazilGeniusInspiration => "Ministre brésilienne de l'Environnement à deux reprises, défenseure de la forêt amazonienne.";

    // The governor of the sovereign wealth fund rather than a head of state (docs/design/civilisations/saudi_arabia.md):
    // the satire aims at the oil rent placed everywhere, never at a people nor a faith.
    public static string SaudiGeniusName => UseParodyNames ? Parody.SaudiGeniusName : "Yasir Al-Rumayyan";
    public static string SaudiGeniusTitle => "le Gérant du Fonds souverain";
    public static string SaudiGeniusInspiration => "Gouverneur du fonds souverain saoudien, qui place la rente pétrolière dans le football, le golf et des villes sur plan, et président de la compagnie pétrolière nationale.";

    public static string ConstellationName => "Constellation Halo";
    /// <summary>The national oil company, a brand: parodic either way, like the constellation.</summary>
    public static string SaudiOilCompanyName => "Aranko";

    /// <summary>The parody names (two or three letters changed), used when <see cref="UseParodyNames"/> is on.</summary>
    public static class Parody
    {
        public const string UsaGeniusName = "Etton Musk";
        public const string ChinaGeniusName = "Wang Chouanfou";
        public const string NigeriaGeniusName = "Alikou Dangotte";
        public const string RussiaGeniusName = "Sergueï Karolov";
        public const string FranceGeniusName = "Bernhard Bigaut";
        public const string IndiaGeniusName = "Moukesh Ambanni";
        public const string JapanGeniusName = "Hiroshy Ishigouro";
        public const string BrazilGeniusName = "Marina Selvah";
        public const string SouthKoreaGeniusName = "Choung Ju-young";
        public const string SaudiGeniusName = "Yassir Al-Roumayan";
    }
}
