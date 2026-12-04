using SIGMPOffline.Data.Repositories.Interfaces;
using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Services.Entreprises;

/// <inheritdoc />
public class EntrepriseService : IEntrepriseService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEntrepriseRepository _entreprises;

    public EntrepriseService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _entreprises = unitOfWork.Entreprises;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Entreprise>> ListerAsync(
        string? recherche = null,
        CancellationToken cancellationToken = default)
        => _entreprises.RechercherAsync(recherche, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<EntrepriseAvecUsages>> ListerAvecUsagesAsync(
        string? recherche = null,
        CancellationToken cancellationToken = default)
    {
        var entreprises = await _entreprises.RechercherAsync(recherche, cancellationToken);
        var resultat = new List<EntrepriseAvecUsages>(entreprises.Count);

        foreach (var entreprise in entreprises)
        {
            var usages = await _entreprises.CompterUsagesAsync(entreprise.IdEntreprise, cancellationToken);
            resultat.Add(new EntrepriseAvecUsages(entreprise, usages));
        }

        return resultat;
    }

    /// <inheritdoc />
    public async Task<Entreprise> ObtenirAsync(int idEntreprise, CancellationToken cancellationToken = default)
        => await _entreprises.GetByIdAsync(idEntreprise, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Entreprise), idEntreprise);

    /// <inheritdoc />
    public async Task<Entreprise> AjouterAsync(
        Entreprise entreprise,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entreprise);

        await NormaliserEtValiderAsync(entreprise, idEntrepriseExistante: null, cancellationToken);

        await _entreprises.AddAsync(entreprise, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return entreprise;
    }

    /// <inheritdoc />
    public async Task<Entreprise> ModifierAsync(
        Entreprise entreprise,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entreprise);

        var existante = await _entreprises.GetByIdAsync(entreprise.IdEntreprise, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Entreprise), entreprise.IdEntreprise);

        await NormaliserEtValiderAsync(entreprise, entreprise.IdEntreprise, cancellationToken);

        existante.NumStat = entreprise.NumStat;
        existante.NumNIF = entreprise.NumNIF;
        existante.RaisonSociale = entreprise.RaisonSociale;
        existante.Adresse = entreprise.Adresse;
        existante.Telephone = entreprise.Telephone;
        existante.Email = entreprise.Email;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return existante;
    }

    /// <inheritdoc />
    public async Task SupprimerAsync(int idEntreprise, CancellationToken cancellationToken = default)
    {
        var existante = await _entreprises.GetByIdAsync(idEntreprise, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Entreprise), idEntreprise);

        var usages = await _entreprises.CompterUsagesAsync(idEntreprise, cancellationToken);
        if (usages.EstUtilisee)
        {
            throw new DomainException(ConstruireMessageSuppression(existante, usages));
        }

        _entreprises.Remove(existante);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task<UsagesEntreprise> CompterUsagesAsync(
        int idEntreprise,
        CancellationToken cancellationToken = default)
        => _entreprises.CompterUsagesAsync(idEntreprise, cancellationToken);

    private async Task NormaliserEtValiderAsync(
        Entreprise entreprise,
        int? idEntrepriseExistante,
        CancellationToken cancellationToken)
    {
        entreprise.NumStat = ReglesEntreprise.NormaliserNumStat(entreprise.NumStat);
        entreprise.NumNIF = ReglesEntreprise.NormaliserNumNif(entreprise.NumNIF);
        entreprise.RaisonSociale = (entreprise.RaisonSociale ?? string.Empty).Trim();
        entreprise.Adresse = ReglesEntreprise.NormaliserTexteFacultatif(entreprise.Adresse);
        entreprise.Email = ReglesEntreprise.NormaliserEmail(entreprise.Email);
        var telephoneSaisi = entreprise.Telephone;
        entreprise.Telephone = ReglesEntreprise.NormaliserTelephone(entreprise.Telephone);

        if (string.IsNullOrWhiteSpace(entreprise.NumStat))
        {
            throw new DomainException("Le numéro de statistique (NumStat) est obligatoire.");
        }

        if (entreprise.NumStat.Length > 50)
        {
            throw new DomainException("Le numéro de statistique ne peut pas dépasser 50 caractères.");
        }

        if (string.IsNullOrWhiteSpace(entreprise.NumNIF))
        {
            throw new DomainException("Le numéro d'identification fiscale (NIF) est obligatoire.");
        }

        if (entreprise.NumNIF.Length > 50)
        {
            throw new DomainException("Le NIF ne peut pas dépasser 50 caractères.");
        }

        if (string.IsNullOrWhiteSpace(entreprise.RaisonSociale))
        {
            throw new DomainException("La raison sociale de l'entreprise est obligatoire.");
        }

        if (entreprise.RaisonSociale.Length > 200)
        {
            throw new DomainException("La raison sociale ne peut pas dépasser 200 caractères.");
        }

        if (entreprise.Adresse is { Length: > 300 })
        {
            throw new DomainException("L'adresse ne peut pas dépasser 300 caractères.");
        }

        if (await _entreprises.NumStatUtiliseAsync(
                entreprise.NumStat, idEntrepriseExistante, cancellationToken))
        {
            throw new DomainException(
                $"Une entreprise avec le numéro de statistique « {entreprise.NumStat} » existe déjà.");
        }

        if (await _entreprises.NumNifUtiliseAsync(
                entreprise.NumNIF, idEntrepriseExistante, cancellationToken))
        {
            throw new DomainException(
                $"Une entreprise avec le NIF « {entreprise.NumNIF} » existe déjà.");
        }

        if (!ReglesEntreprise.EstEmailValide(entreprise.Email))
        {
            throw new DomainException(
                $"L'adresse email « {entreprise.Email} » n'est pas valide.");
        }

        if (!ReglesEntreprise.EstTelephoneValide(telephoneSaisi))
        {
            throw new DomainException(
                "Le numéro de téléphone n'est pas un numéro malgache valide. "
                + "Exemples acceptés : 034 12 345 67, 0341234567, +261 34 12 345 67.");
        }
    }

    private static string ConstruireMessageSuppression(Entreprise entreprise, UsagesEntreprise usages)
    {
        var details = new List<string>();
        if (usages.Candidats > 0)
        {
            details.Add($"{usages.Candidats} candidature(s)");
        }

        if (usages.Acheteurs > 0)
        {
            details.Add($"{usages.Acheteurs} achat(s) de cahier des charges");
        }

        if (usages.Marches > 0)
        {
            details.Add($"{usages.Marches} marché(s) dont elle est titulaire");
        }

        return $"Impossible de supprimer l'entreprise « {entreprise.RaisonSociale} » : "
            + $"elle est utilisée dans {usages.Dossiers} dossier(s) "
            + $"({string.Join(", ", details)}). Retirez d'abord ces références.";
    }
}
