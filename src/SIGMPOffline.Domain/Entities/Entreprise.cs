namespace SIGMPOffline.Domain.Entities;

/// <summary>
/// Référentiel unique des entreprises intervenant dans les marchés publics.
/// Une entreprise est saisie une seule fois puis sélectionnée comme candidat,
/// acheteur de DAO ou titulaire d'un marché.
/// Table : <c>Entreprise</c>.
/// </summary>
/// <remarks>
/// Ce référentiel est volontairement partagé entre les provinces : une même
/// entreprise peut soumissionner dans plusieurs provinces. Il ne porte donc pas
/// d'<see cref="Common.IProvinceScoped"/> et n'est pas soumis au filtre de province.
/// </remarks>
public class Entreprise
{
    /// <summary>Identifiant (clé primaire).</summary>
    public int IdEntreprise { get; set; }

    /// <summary>Numéro de statistique, obligatoire et unique (normalisé en majuscules).</summary>
    public string NumStat { get; set; } = string.Empty;

    /// <summary>Numéro d'identification fiscale (NIF), obligatoire.</summary>
    public string NumNIF { get; set; } = string.Empty;

    /// <summary>Raison sociale de l'entreprise.</summary>
    public string RaisonSociale { get; set; } = string.Empty;

    /// <summary>Adresse postale / géographique (facultative).</summary>
    public string? Adresse { get; set; }

    /// <summary>Numéro de téléphone normalisé (facultatif).</summary>
    public string? Telephone { get; set; }

    /// <summary>Adresse électronique normalisée en minuscules (facultative).</summary>
    public string? Email { get; set; }

    /// <summary>Dossiers pour lesquels l'entreprise est candidate.</summary>
    public ICollection<Candidat> Candidats { get; set; } = new List<Candidat>();

    /// <summary>Dossiers pour lesquels l'entreprise a acheté le cahier des charges.</summary>
    public ICollection<AcheteurDao> Acheteurs { get; set; } = new List<AcheteurDao>();

    /// <summary>Marchés dont l'entreprise est titulaire.</summary>
    public ICollection<Marche> MarchesTitulaire { get; set; } = new List<Marche>();

    /// <summary>Libellé complet utilisé dans les listes de sélection.</summary>
    public string LibelleSelection => $"{RaisonSociale} ({NumStat})";

    /// <inheritdoc />
    public override string ToString() => LibelleSelection;
}
