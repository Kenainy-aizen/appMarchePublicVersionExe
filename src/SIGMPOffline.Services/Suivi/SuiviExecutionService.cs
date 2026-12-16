using System.Globalization;
using SIGMPOffline.Data.Repositories.Interfaces;
using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Services.Suivi;

/// <inheritdoc />
public class SuiviExecutionService : ISuiviExecutionService
{
    /// <summary>Longueur maximale admise pour le motif d'une déclôture.</summary>
    public const int LongueurMaxMotifDecloture = 500;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IMarcheRepository _marches;
    private readonly IAuthService? _auth;

    public SuiviExecutionService(IUnitOfWork unitOfWork, IAuthService? auth = null)
    {
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _marches = unitOfWork.Marches;
        _auth = auth;
    }

    /// <inheritdoc />
    public async Task<SituationMarche> ObtenirSituationAsync(
        string refMarche,
        CancellationToken cancellationToken = default)
    {
        var marche = await ChargerMarcheAsync(refMarche, cancellationToken);
        return ConstruireSituation(marche, DateOnly.FromDateTime(DateTime.Today));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SituationMarche>> ListerSituationsAsync(
        CancellationToken cancellationToken = default)
    {
        var marches = await _marches.ListWithExecutionAsync(cancellationToken);
        var aujourdhui = DateOnly.FromDateTime(DateTime.Today);

        return marches
            .Select(marche => ConstruireSituation(marche, aujourdhui))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<SuiviExecution> ObtenirOuCreerSuiviAsync(
        string refMarche,
        CancellationToken cancellationToken = default)
    {
        var marche = await ChargerMarcheAsync(refMarche, cancellationToken);

        if (marche.Suivi is null)
        {
            marche.Suivi = new SuiviExecution { RefMarche = refMarche };
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return marche.Suivi;
    }

    /// <inheritdoc />
    public async Task EnregistrerTefAsync(
        string refMarche,
        string refTef,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refTef))
        {
            throw new DomainException("La référence du TEF est obligatoire.");
        }

        var suivi = await ObtenirOuCreerSuiviAsync(refMarche, cancellationToken);
        suivi.RefTEF = refTef;
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task EmettreOrdreServiceAsync(
        string refMarche,
        DateOnly dateOs,
        CancellationToken cancellationToken = default)
    {
        var marche = await ChargerMarcheAsync(refMarche, cancellationToken);

        if (marche.Suivi?.EstCloture == true)
        {
            throw new DomainException("Impossible d'émettre un OS sur un marché clôturé.");
        }

        marche.Suivi ??= new SuiviExecution { RefMarche = refMarche };
        marche.Suivi.DateOS = dateOs;

        if (marche.StatutExecution is StatutExecution.NonDemarre)
        {
            marche.StatutExecution = StatutExecution.EnCours;
        }

        _marches.Update(marche);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Avenant> AjouterAvenantAsync(
        string refMarche,
        Avenant avenant,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(avenant);

        if (string.IsNullOrWhiteSpace(avenant.NumAvenant))
        {
            throw new DomainException("Le numéro de l'avenant (NumAvenant) est obligatoire.");
        }

        var marche = await ChargerMarcheAsync(refMarche, cancellationToken);

        if (marche.Suivi?.EstCloture == true)
        {
            throw new DomainException("Impossible d'ajouter un avenant à un marché clôturé.");
        }

        avenant.RefMarche = refMarche;
        avenant.DateAvenant = avenant.DateAvenant == default
            ? DateOnly.FromDateTime(DateTime.Today)
            : avenant.DateAvenant;

        marche.Avenants.Add(avenant);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return avenant;
    }

    /// <inheritdoc />
    public async Task ModifierAvenantAsync(
        string refMarche,
        Avenant avenant,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(avenant);

        if (string.IsNullOrWhiteSpace(avenant.NumAvenant))
        {
            throw new DomainException("Le numéro de l'avenant (NumAvenant) est obligatoire.");
        }

        var marche = await ChargerMarcheAsync(refMarche, cancellationToken);

        if (marche.Suivi?.EstCloture == true)
        {
            throw new DomainException("Impossible de modifier un avenant d'un marché clôturé.");
        }

        var existant = marche.Avenants.FirstOrDefault(a => a.IdAvenant == avenant.IdAvenant)
            ?? throw new EntityNotFoundException(nameof(Avenant), avenant.IdAvenant);

        existant.NumAvenant = avenant.NumAvenant;
        existant.Motif = avenant.Motif;
        existant.VariationMontant = avenant.VariationMontant;
        existant.ProlongationDelaiJours = avenant.ProlongationDelaiJours;
        existant.DateAvenant = avenant.DateAvenant;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task SupprimerAvenantAsync(
        string refMarche,
        int idAvenant,
        CancellationToken cancellationToken = default)
    {
        var marche = await ChargerMarcheAsync(refMarche, cancellationToken);

        if (marche.Suivi?.EstCloture == true)
        {
            throw new DomainException("Impossible de supprimer un avenant d'un marché clôturé.");
        }

        var existant = marche.Avenants.FirstOrDefault(a => a.IdAvenant == idAvenant)
            ?? throw new EntityNotFoundException(nameof(Avenant), idAvenant);

        marche.Avenants.Remove(existant);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task EnregistrerReceptionProvisoireAsync(
        string refMarche,
        DateOnly date,
        CancellationToken cancellationToken = default)
        => MettreAJourReceptionAsync(refMarche, date, definitive: false, cancellationToken);

    /// <inheritdoc />
    public Task EnregistrerReceptionDefinitiveAsync(
        string refMarche,
        DateOnly date,
        CancellationToken cancellationToken = default)
        => MettreAJourReceptionAsync(refMarche, date, definitive: true, cancellationToken);

    /// <inheritdoc />
    public async Task CloturerAsync(
        string refMarche,
        DateOnly dateCloture,
        CancellationToken cancellationToken = default)
    {
        var marche = await ChargerMarcheAsync(refMarche, cancellationToken);

        if (marche.Suivi?.EstCloture == true)
        {
            throw new DomainException("Ce marché est déjà clôturé.");
        }

        marche.Suivi ??= new SuiviExecution { RefMarche = refMarche };
        marche.Suivi.EstCloture = true;
        marche.Suivi.DateCloture = dateCloture;
        marche.StatutExecution = StatutExecution.Cloture;

        _marches.Update(marche);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task DecloturerAsync(
        string refMarche,
        string motif,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(motif))
        {
            throw new DomainException("Le motif de la déclôture est obligatoire.");
        }

        var motifNettoye = motif.Trim();
        if (motifNettoye.Length > LongueurMaxMotifDecloture)
        {
            throw new DomainException(
                $"Le motif de la déclôture ne peut pas dépasser {LongueurMaxMotifDecloture} caractères.");
        }

        if (_auth?.EstAdministrateur != true)
        {
            throw new DomainException("La déclôture d'un marché est réservée à l'administrateur PRMP.");
        }

        var marche = await ChargerMarcheAsync(refMarche, cancellationToken);

        if (marche.StatutExecution == StatutExecution.Resilie)
        {
            throw new DomainException("Un marché résilié ne peut pas être déclôturé.");
        }

        if (marche.StatutExecution == StatutExecution.Annule)
        {
            throw new DomainException("Un marché annulé ne peut pas être déclôturé.");
        }

        if (marche.StatutExecution != StatutExecution.Cloture || marche.Suivi?.EstCloture != true)
        {
            throw new DomainException("Ce marché n'est pas clôturé et ne peut pas être rouvert.");
        }

        var suivi = marche.Suivi!;
        var ancienneDateCloture = suivi.DateCloture;

        suivi.EstCloture = false;
        suivi.DateCloture = null;
        marche.StatutExecution = CalculerStatutApresReouverture(suivi);

        var utilisateur = _auth?.UtilisateurActif;
        var province = _auth?.ProvinceActive;
        var detail = $"Motif : {motifNettoye} — Ancienne date de clôture : "
            + (ancienneDateCloture is DateOnly date
                ? date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : "inconnue");

        _unitOfWork.AjouterHistorique(new HistoriqueEvenement
        {
            DateEvenement = DateTime.Now,
            IdUtilisateur = utilisateur?.IdUtilisateur,
            NomUtilisateur = utilisateur?.NomUtilisateur ?? "Utilisateur inconnu",
            IdProvince = province?.IdProvince ?? marche.IdProvince,
            NomProvince = province?.NomProvince,
            Action = "Déclôture du marché",
            TypeEntite = nameof(Marche),
            ReferenceEntite = refMarche,
            Detail = detail
        });

        _marches.Update(marche);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Recalcule le statut d'exécution à partir des dates de suivi conservées.</summary>
    private static StatutExecution CalculerStatutApresReouverture(SuiviExecution suivi)
    {
        if (suivi.DateReceptionDefinitive is not null)
        {
            return StatutExecution.ReceptionDefinitive;
        }

        if (suivi.DateReceptionProvisoire is not null)
        {
            return StatutExecution.ReceptionProvisoire;
        }

        return suivi.DateOS is not null
            ? StatutExecution.EnCours
            : StatutExecution.NonDemarre;
    }

    private async Task MettreAJourReceptionAsync(
        string refMarche,
        DateOnly date,
        bool definitive,
        CancellationToken cancellationToken)
    {
        var marche = await ChargerMarcheAsync(refMarche, cancellationToken);

        if (marche.Suivi?.EstCloture == true)
        {
            throw new DomainException("Impossible d'enregistrer une réception sur un marché clôturé.");
        }

        var suiviActuel = marche.Suivi;

        // Chronologie : OS -> réception provisoire -> réception définitive.
        if (suiviActuel?.DateOS is not { } dateOs)
        {
            throw new DomainException("Impossible d'enregistrer une réception : l'ordre de service n'a pas encore été émis.");
        }

        if (date < dateOs)
        {
            throw new DomainException(
                $"La date de réception ({date:dd/MM/yyyy}) ne peut pas précéder l'ordre de service ({dateOs:dd/MM/yyyy}).");
        }

        if (definitive)
        {
            if (suiviActuel.DateReceptionProvisoire is not { } dateProvisoire)
            {
                throw new DomainException("La réception définitive nécessite d'abord une réception provisoire.");
            }

            if (date < dateProvisoire)
            {
                throw new DomainException(
                    $"La réception définitive ({date:dd/MM/yyyy}) ne peut pas précéder la réception provisoire ({dateProvisoire:dd/MM/yyyy}).");
            }

            suiviActuel.DateReceptionDefinitive = date;
            marche.StatutExecution = StatutExecution.ReceptionDefinitive;
        }
        else
        {
            if (suiviActuel.DateReceptionDefinitive is { } dateDefinitive && date > dateDefinitive)
            {
                throw new DomainException(
                    $"La réception provisoire ({date:dd/MM/yyyy}) ne peut pas suivre la réception définitive ({dateDefinitive:dd/MM/yyyy}).");
            }

            suiviActuel.DateReceptionProvisoire = date;

            // Ne jamais faire reculer le statut si la réception définitive existe déjà.
            if (suiviActuel.DateReceptionDefinitive is null)
            {
                marche.StatutExecution = StatutExecution.ReceptionProvisoire;
            }
        }

        _marches.Update(marche);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Calcule la situation d'un marché déjà chargé (suivi + avenants).</summary>
    private static SituationMarche ConstruireSituation(Marche marche, DateOnly aujourdhui)
    {
        var dateLimite = MarcheDelais.CalculerDateLimiteExecution(
            marche.Suivi?.DateOS,
            marche.DelaiExecutionJours,
            marche.Avenants);

        var estCloture = marche.Suivi?.EstCloture ?? false;

        return new SituationMarche
        {
            RefMarche = marche.RefMarche,
            ObjetMarche = marche.ObjetMarche,
            DateOS = marche.Suivi?.DateOS,
            DateReceptionProvisoire = marche.Suivi?.DateReceptionProvisoire,
            DateReceptionDefinitive = marche.Suivi?.DateReceptionDefinitive,
            DateCloture = marche.Suivi?.DateCloture,
            RefTef = marche.Suivi?.RefTEF,
            DateLimiteExecution = dateLimite,
            JoursRestants = MarcheDelais.JoursRestants(dateLimite, aujourdhui),
            EstEnRetard = MarcheDelais.EstEnRetard(dateLimite, estCloture, aujourdhui),
            Statut = marche.StatutExecution,
            EstCloture = estCloture,
            DelaiContractuelJours = marche.DelaiExecutionJours,
            ProlongationAvenantsJours = marche.Avenants.Sum(avenant => avenant.ProlongationDelaiJours),
            MontantInitialHt = marche.MontantHT,
            VariationAvenants = marche.Avenants.Sum(avenant => avenant.VariationMontant)
        };
    }

    private async Task<Marche> ChargerMarcheAsync(string refMarche, CancellationToken cancellationToken)
        => await _marches.GetWithExecutionAsync(refMarche, cancellationToken)
           ?? throw new EntityNotFoundException(nameof(Marche), refMarche);
}
