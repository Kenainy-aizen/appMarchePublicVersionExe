namespace SIGMPOffline.Domain.Entities;

/// <summary>
/// Acheteur / opérateur ayant acquis un cahier des charges (acheteur du DAO).
/// Les informations d'entreprise sont portées par le référentiel <see cref="Entreprise"/>.
/// Table : <c>AcheteurDAO</c>.
/// </summary>
public class AcheteurDao
{
    /// <summary>Identifiant (clé primaire).</summary>
    public int IdAcheteur { get; set; }

    /// <summary>Clé étrangère vers le dossier <see cref="DossierDao"/>.</summary>
    public string RefDossier { get; set; } = string.Empty;

    /// <summary>Clé étrangère vers l'entreprise acheteuse.</summary>
    public int IdEntreprise { get; set; }

    /// <summary>Date d'achat du cahier des charges.</summary>
    public DateTime DateAchat { get; set; }

    /// <summary>Dossier parent.</summary>
    public DossierDao? Dossier { get; set; }

    /// <summary>Entreprise acheteuse (référentiel partagé).</summary>
    public Entreprise? Entreprise { get; set; }
}
