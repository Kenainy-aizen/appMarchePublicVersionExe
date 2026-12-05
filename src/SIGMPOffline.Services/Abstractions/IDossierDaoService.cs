using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Services.Abstractions;

/// <summary>Module DAO &amp; Attribution : dossiers, acheteurs et candidats.</summary>
public interface IDossierDaoService
{
    /// <summary>Crée un dossier d'appel d'offres rattaché à une ligne PPM.</summary>
    Task<DossierDao> CreerAsync(DossierDao dossier, CancellationToken cancellationToken = default);

    /// <summary>Liste tous les dossiers.</summary>
    Task<IReadOnlyList<DossierDao>> ListerAsync(CancellationToken cancellationToken = default);

    /// <summary>Liste les dossiers avec leur ligne PPM, leurs candidats et leurs acheteurs.</summary>
    Task<IReadOnlyList<DossierDao>> ListerAvecDetailsAsync(CancellationToken cancellationToken = default);

    /// <summary>Récupère un dossier complet (lève si absent).</summary>
    Task<DossierDao> ObtenirAsync(string refDossier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Enregistre un acheteur de DAO à partir d'une entreprise du référentiel.
    /// Refuse si l'entreprise est déjà acheteuse de ce dossier.
    /// </summary>
    Task<AcheteurDao> AjouterAcheteurAsync(
        string refDossier,
        int idEntreprise,
        DateTime dateAchat,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Enregistre un candidat / soumissionnaire à partir d'une entreprise du référentiel.
    /// Refuse si l'entreprise n'est pas déjà acheteuse du dossier ou si elle est déjà candidate.
    /// </summary>
    Task<Candidat> AjouterCandidatAsync(
        string refDossier,
        int idEntreprise,
        decimal montantOffre,
        bool estRetenu = false,
        CancellationToken cancellationToken = default);

    /// <summary>Met à jour un dossier existant.</summary>
    Task ModifierAsync(DossierDao dossier, CancellationToken cancellationToken = default);

    /// <summary>Supprime un dossier (et, en cascade, ses candidats / acheteurs).</summary>
    Task SupprimerAsync(string refDossier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Met à jour un candidat existant. L'entreprise choisie doit être acheteuse du dossier.
    /// </summary>
    Task ModifierCandidatAsync(string refDossier, Candidat candidat, CancellationToken cancellationToken = default);

    /// <summary>Supprime un candidat.</summary>
    Task SupprimerCandidatAsync(string refDossier, int idCandidat, CancellationToken cancellationToken = default);

    /// <summary>Met à jour un acheteur existant.</summary>
    Task ModifierAcheteurAsync(string refDossier, AcheteurDao acheteur, CancellationToken cancellationToken = default);

    /// <summary>Supprime un acheteur.</summary>
    Task SupprimerAcheteurAsync(string refDossier, int idAcheteur, CancellationToken cancellationToken = default);

    /// <summary>Désigne le candidat retenu (et démarque les autres).</summary>
    Task<Candidat> DesignerRetenuAsync(string refDossier, int idCandidat, CancellationToken cancellationToken = default);
}
