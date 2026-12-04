using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Services.Models;

/// <summary>Entreprise du référentiel accompagnée du décompte de ses utilisations.</summary>
/// <param name="Entreprise">Entreprise concernée.</param>
/// <param name="Usages">Utilisations dans les candidatures, achats et marchés.</param>
public sealed record EntrepriseAvecUsages(Entreprise Entreprise, UsagesEntreprise Usages)
{
    /// <summary>Nombre de dossiers distincts dans lesquels l'entreprise intervient.</summary>
    public int NombreDossiers => Usages.Dossiers;
}
