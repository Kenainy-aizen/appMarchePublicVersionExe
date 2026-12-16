using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;

namespace SIGMPOffline.Services.Tests.Infrastructure;

/// <summary>
/// Faux service d'authentification pour les tests : seules les propriétés de session
/// utilisées par les services métier sont renseignées.
/// </summary>
public sealed class FakeAuthService : IAuthService
{
    public bool EstAdministrateur { get; set; }
    public Utilisateur? UtilisateurActif { get; set; }
    public Province? ProvinceActive { get; set; }
    public ConfigurationApp? Configuration { get; set; }

    public bool EstAuthentifie => UtilisateurActif is not null;
    public bool PeutModifier => EstAdministrateur;

    public Task<bool> EstPremierLancementAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task InitialiserAsync(
        string nomProprietaire,
        string nomProvince,
        string motDePasse,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<IReadOnlyList<Province>> ListerProvincesAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<IReadOnlyList<Province>> ListerProvincesAutoriseesAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<IReadOnlyList<Utilisateur>> ListerUtilisateursAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<IReadOnlyList<HistoriqueEvenement>> ListerHistoriqueAsync(
        int limite = 500,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<string> ModifierNomProprietaireAsync(
        string nomProprietaire,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<Province> CreerProvinceAsync(string nomProvince, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<Province> ConnecterAsync(
        string nomUtilisateur,
        string motDePasse,
        int idProvince,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<Province> ChangerProvinceAsync(int idProvince, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<Utilisateur> CreerUtilisateurAsync(
        string nomUtilisateur,
        string motDePasse,
        IReadOnlyDictionary<int, bool> droitsParProvince,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task ModifierUtilisateurAsync(
        int idUtilisateur,
        string nomUtilisateur,
        string? nouveauMotDePasse,
        IReadOnlyDictionary<int, bool> droitsParProvince,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task SupprimerUtilisateurAsync(int idUtilisateur, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task ChangerMotDePasseAsync(
        string ancienMotDePasse,
        string nouveauMotDePasse,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task DeconnecterAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}
