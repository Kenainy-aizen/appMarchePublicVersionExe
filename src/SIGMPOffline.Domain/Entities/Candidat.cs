namespace SIGMPOffline.Domain.Entities;

/// <summary>
/// Candidat / soumissionnaire ayant déposé une offre pour un dossier.
/// Les informations d'entreprise sont portées par le référentiel <see cref="Entreprise"/>.
/// Table : <c>Candidat</c>.
/// </summary>
public class Candidat
{
    /// <summary>Identifiant (clé primaire).</summary>
    public int IdCandidat { get; set; }

    /// <summary>Clé étrangère vers le dossier <see cref="DossierDao"/>.</summary>
    public string RefDossier { get; set; } = string.Empty;

    /// <summary>Clé étrangère vers l'entreprise candidate.</summary>
    public int IdEntreprise { get; set; }

    /// <summary>Montant de l'offre soumise.</summary>
    public decimal MontantOffre { get; set; }

    /// <summary>Indique si le candidat a été retenu (attributaire).</summary>
    public bool EstRetenu { get; set; }

    /// <summary>Dossier parent.</summary>
    public DossierDao? Dossier { get; set; }

    /// <summary>Entreprise candidate (référentiel partagé).</summary>
    public Entreprise? Entreprise { get; set; }
}
