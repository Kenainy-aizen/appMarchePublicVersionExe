namespace SIGMPOffline.Services.Models;

/// <summary>Tableau tabulaire prêt à être exporté en Excel ou PDF.</summary>
public sealed record TableauRapport(
    string Titre,
    IReadOnlyList<string> Colonnes,
    IReadOnlyList<IReadOnlyList<string>> Lignes);

/// <summary>Indicateurs annuels PPM, DAO et marchés d'une province.</summary>
public sealed record SyntheseAnnuelle(
    int Exercice,
    int NombrePpm,
    int NombreOperationsPpm,
    decimal MontantPrevu,
    int NombreDao,
    int NombreMarches,
    decimal MontantMarches,
    int MarchesClotures)
{
    public decimal TauxCloture => NombreMarches == 0 ? 0 : (decimal)MarchesClotures / NombreMarches * 100;
}

