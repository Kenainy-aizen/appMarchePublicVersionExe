using Microsoft.EntityFrameworkCore;
using SIGMPOffline.Data.Repositories.Interfaces;
using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;

namespace SIGMPOffline.Services.Dao;

/// <inheritdoc />
public class DossierDaoService : IDossierDaoService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDossierDaoRepository _dossiers;

    public DossierDaoService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _dossiers = unitOfWork.Dossiers;
    }

    /// <inheritdoc />
    public async Task<DossierDao> CreerAsync(DossierDao dossier, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dossier);

        if (string.IsNullOrWhiteSpace(dossier.RefDossier))
        {
            throw new DomainException("La référence du dossier (RefDossier) est obligatoire.");
        }

        if (string.IsNullOrWhiteSpace(dossier.NumPPMDetail))
        {
            throw new DomainException("Le dossier doit être rattaché à une ligne de PPM (NumPPMDetail).");
        }

        if (await _dossiers.GetByIdAsync(dossier.RefDossier, cancellationToken) is not null)
        {
            throw new DomainException($"Un dossier avec la référence « {dossier.RefDossier} » existe déjà.");
        }

        // Vérifie l'existence de la ligne PPM parente.
        var ppmDetailExists = await _unitOfWork.Ppm.Query()
            .AnyAsync(x => x.Details.Any(d => d.NumPPMDetail == dossier.NumPPMDetail), cancellationToken);

        if (!ppmDetailExists)
        {
            throw new EntityNotFoundException(nameof(PpmDetail), dossier.NumPPMDetail);
        }

        dossier.DateCreation = dossier.DateCreation == default ? DateTime.Now : dossier.DateCreation;

        await _dossiers.AddAsync(dossier, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return dossier;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DossierDao>> ListerAsync(CancellationToken cancellationToken = default)
        => await _dossiers.GetAllAsync(cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<DossierDao>> ListerAvecDetailsAsync(CancellationToken cancellationToken = default)
        => _dossiers.ListerAvecDetailsAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<DossierDao> ObtenirAsync(string refDossier, CancellationToken cancellationToken = default)
    {
        var dossier = await _dossiers.GetFullAsync(refDossier, cancellationToken);
        return dossier ?? throw new EntityNotFoundException(nameof(DossierDao), refDossier);
    }

    /// <inheritdoc />
    public async Task<AcheteurDao> AjouterAcheteurAsync(
        string refDossier,
        int idEntreprise,
        DateTime dateAchat,
        CancellationToken cancellationToken = default)
    {
        var dossier = await _dossiers.GetFullAsync(refDossier, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DossierDao), refDossier);

        await VerifierEntrepriseAsync(idEntreprise, cancellationToken);

        if (dossier.Acheteurs.Any(acheteur => acheteur.IdEntreprise == idEntreprise))
        {
            throw new DomainException(
                "Cette entreprise est déjà enregistrée comme acheteuse pour ce dossier.");
        }

        var acheteur = new AcheteurDao
        {
            RefDossier = refDossier,
            IdEntreprise = idEntreprise,
            DateAchat = dateAchat == default ? DateTime.Now : dateAchat
        };

        dossier.Acheteurs.Add(acheteur);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return acheteur;
    }

    /// <inheritdoc />
    public async Task<Candidat> AjouterCandidatAsync(
        string refDossier,
        int idEntreprise,
        decimal montantOffre,
        bool estRetenu = false,
        CancellationToken cancellationToken = default)
    {
        var dossier = await _dossiers.GetFullAsync(refDossier, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DossierDao), refDossier);

        await VerifierEntrepriseAsync(idEntreprise, cancellationToken);
        VerifierEntrepriseAcheteuse(dossier, idEntreprise);

        if (dossier.Candidats.Any(candidat => candidat.IdEntreprise == idEntreprise))
        {
            throw new DomainException(
                "Cette entreprise est déjà enregistrée comme candidate pour ce dossier.");
        }

        if (montantOffre < 0)
        {
            throw new DomainException("Le montant de l'offre ne peut pas être négatif.");
        }

        if (estRetenu)
        {
            foreach (var existant in dossier.Candidats)
            {
                existant.EstRetenu = false;
            }
        }

        var candidat = new Candidat
        {
            RefDossier = refDossier,
            IdEntreprise = idEntreprise,
            MontantOffre = montantOffre,
            EstRetenu = estRetenu
        };

        dossier.Candidats.Add(candidat);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return candidat;
    }

    /// <inheritdoc />
    public async Task<Candidat> DesignerRetenuAsync(
        string refDossier,
        int idCandidat,
        CancellationToken cancellationToken = default)
    {
        var dossier = await _dossiers.GetWithCandidatsAsync(refDossier, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DossierDao), refDossier);

        var retenu = dossier.Candidats.FirstOrDefault(c => c.IdCandidat == idCandidat)
            ?? throw new EntityNotFoundException(nameof(Candidat), idCandidat);

        // Un seul candidat retenu par dossier.
        foreach (var candidat in dossier.Candidats)
        {
            candidat.EstRetenu = candidat.IdCandidat == idCandidat;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return retenu;
    }

    /// <inheritdoc />
    public async Task ModifierAsync(DossierDao dossier, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dossier);

        if (string.IsNullOrWhiteSpace(dossier.NumPPMDetail))
        {
            throw new DomainException("Le dossier doit être rattaché à une ligne de PPM (NumPPMDetail).");
        }

        if (string.IsNullOrWhiteSpace(dossier.ObjetDossier))
        {
            throw new DomainException("L'objet du dossier est obligatoire.");
        }

        var existant = await _dossiers.GetByIdAsync(dossier.RefDossier, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DossierDao), dossier.RefDossier);

        // Copie sur l'instance suivie par EF (l'entité de l'IHM provient d'une liste non suivie).
        existant.NumPPMDetail = dossier.NumPPMDetail;
        existant.DateCreation = dossier.DateCreation == default ? existant.DateCreation : dossier.DateCreation.Date;
        existant.ObjetDossier = dossier.ObjetDossier;
        existant.CoutCahierCharges = dossier.CoutCahierCharges;
        existant.MontantCaution = dossier.MontantCaution;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task SupprimerAsync(string refDossier, CancellationToken cancellationToken = default)
    {
        var existant = await _dossiers.GetByIdAsync(refDossier, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DossierDao), refDossier);

        _dossiers.Remove(existant);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task ModifierCandidatAsync(
        string refDossier,
        Candidat candidat,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidat);

        var dossier = await _dossiers.GetFullAsync(refDossier, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DossierDao), refDossier);

        var existant = dossier.Candidats.FirstOrDefault(c => c.IdCandidat == candidat.IdCandidat)
            ?? throw new EntityNotFoundException(nameof(Candidat), candidat.IdCandidat);

        await VerifierEntrepriseAsync(candidat.IdEntreprise, cancellationToken);
        VerifierEntrepriseAcheteuse(dossier, candidat.IdEntreprise);

        if (dossier.Candidats.Any(c => c.IdCandidat != candidat.IdCandidat
            && c.IdEntreprise == candidat.IdEntreprise))
        {
            throw new DomainException(
                "Cette entreprise est déjà enregistrée comme candidate pour ce dossier.");
        }

        if (candidat.MontantOffre < 0)
        {
            throw new DomainException("Le montant de l'offre ne peut pas être négatif.");
        }

        if (candidat.EstRetenu && !existant.EstRetenu)
        {
            foreach (var autre in dossier.Candidats)
            {
                autre.EstRetenu = false;
            }
        }

        existant.IdEntreprise = candidat.IdEntreprise;
        existant.MontantOffre = candidat.MontantOffre;
        existant.EstRetenu = candidat.EstRetenu;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task SupprimerCandidatAsync(
        string refDossier,
        int idCandidat,
        CancellationToken cancellationToken = default)
    {
        var dossier = await _dossiers.GetWithCandidatsAsync(refDossier, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DossierDao), refDossier);

        var existant = dossier.Candidats.FirstOrDefault(c => c.IdCandidat == idCandidat)
            ?? throw new EntityNotFoundException(nameof(Candidat), idCandidat);

        dossier.Candidats.Remove(existant);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task ModifierAcheteurAsync(
        string refDossier,
        AcheteurDao acheteur,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(acheteur);

        var dossier = await _dossiers.GetFullAsync(refDossier, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DossierDao), refDossier);

        var existant = dossier.Acheteurs.FirstOrDefault(a => a.IdAcheteur == acheteur.IdAcheteur)
            ?? throw new EntityNotFoundException(nameof(AcheteurDao), acheteur.IdAcheteur);

        await VerifierEntrepriseAsync(acheteur.IdEntreprise, cancellationToken);

        if (dossier.Acheteurs.Any(a => a.IdAcheteur != acheteur.IdAcheteur
            && a.IdEntreprise == acheteur.IdEntreprise))
        {
            throw new DomainException(
                "Cette entreprise est déjà enregistrée comme acheteuse pour ce dossier.");
        }

        if (existant.IdEntreprise != acheteur.IdEntreprise
            && dossier.Marche?.IdEntrepriseTitulaire == existant.IdEntreprise)
        {
            throw new DomainException(
                "Impossible de changer l'entreprise de cet acheteur : elle est titulaire "
                + "du marché de ce dossier. Modifiez d'abord le titulaire du marché.");
        }

        existant.IdEntreprise = acheteur.IdEntreprise;
        existant.DateAchat = acheteur.DateAchat == default ? existant.DateAchat : acheteur.DateAchat;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task SupprimerAcheteurAsync(
        string refDossier,
        int idAcheteur,
        CancellationToken cancellationToken = default)
    {
        var dossier = await _dossiers.GetFullAsync(refDossier, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DossierDao), refDossier);

        var existant = dossier.Acheteurs.FirstOrDefault(a => a.IdAcheteur == idAcheteur)
            ?? throw new EntityNotFoundException(nameof(AcheteurDao), idAcheteur);

        if (dossier.Marche?.IdEntrepriseTitulaire == existant.IdEntreprise)
        {
            throw new DomainException(
                "Impossible de supprimer cet acheteur : son entreprise est titulaire "
                + "du marché de ce dossier. Modifiez d'abord le titulaire du marché.");
        }

        dossier.Acheteurs.Remove(existant);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Vérifie que l'entreprise référencée existe bien.</summary>
    private async Task VerifierEntrepriseAsync(int idEntreprise, CancellationToken cancellationToken)
    {
        if (await _unitOfWork.Entreprises.GetByIdAsync(idEntreprise, cancellationToken) is null)
        {
            throw new EntityNotFoundException(nameof(Entreprise), idEntreprise);
        }
    }

    /// <summary>
    /// Un candidat doit être l'une des entreprises ayant acheté le cahier des charges
    /// du dossier (les acheteurs du DAO).
    /// </summary>
    private static void VerifierEntrepriseAcheteuse(DossierDao dossier, int idEntreprise)
    {
        if (!dossier.Acheteurs.Any(acheteur => acheteur.IdEntreprise == idEntreprise))
        {
            throw new DomainException(
                "Le candidat doit être l'une des entreprises ayant acheté le cahier des charges "
                + $"du dossier « {dossier.RefDossier} ».");
        }
    }
}
