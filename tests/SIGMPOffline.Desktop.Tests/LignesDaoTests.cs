using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests de la numérotation des candidats et acheteurs du module DAO.</summary>
public class LignesDaoTests
{
    private static Entreprise Entreprise(string nom, string stat, string? telephone = null, string? email = null)
        => new()
        {
            RaisonSociale = nom,
            NumStat = stat,
            NumNIF = $"NIF-{stat}",
            Telephone = telephone,
            Email = email
        };

    [Fact]
    public void Numeroter_candidats_attribue_1_2_3_dans_l_ordre_de_creation()
    {
        var candidats = new[]
        {
            new Candidat { IdCandidat = 10, Entreprise = Entreprise("Troisième", "STAT-3"), MontantOffre = 3000m },
            new Candidat { IdCandidat = 2, Entreprise = Entreprise("Premier", "STAT-1"), MontantOffre = 1000m },
            new Candidat { IdCandidat = 7, Entreprise = Entreprise("Deuxième", "STAT-2"), MontantOffre = 2000m, EstRetenu = true }
        };

        var lignes = LignesDao.Numeroter(candidats);

        Assert.Equal([1, 2, 3], lignes.Select(ligne => ligne.Numero));
        Assert.Equal(["Premier", "Deuxième", "Troisième"], lignes.Select(ligne => ligne.NomEntreprise));
        Assert.Equal([1000m, 2000m, 3000m], lignes.Select(ligne => ligne.MontantOffre));
        Assert.True(lignes[1].EstRetenu);
    }

    [Fact]
    public void Numeroter_acheteurs_attribue_1_2_3_dans_l_ordre_de_creation()
    {
        var acheteurs = new[]
        {
            new AcheteurDao { IdAcheteur = 9, Entreprise = Entreprise("Troisième", "STAT-3") },
            new AcheteurDao { IdAcheteur = 1, Entreprise = Entreprise("Premier", "STAT-1") },
            new AcheteurDao { IdAcheteur = 4, Entreprise = Entreprise("Deuxième", "STAT-2") }
        };

        var lignes = LignesDao.Numeroter(acheteurs);

        Assert.Equal([1, 2, 3], lignes.Select(ligne => ligne.Numero));
        Assert.Equal(["Premier", "Deuxième", "Troisième"], lignes.Select(ligne => ligne.RaisonSociale));
        Assert.Equal(["STAT-1", "STAT-2", "STAT-3"], lignes.Select(ligne => ligne.NumStat));
    }

    [Fact]
    public void Les_lignes_exposent_le_contact_de_l_entreprise()
    {
        var candidat = new Candidat
        {
            IdCandidat = 1,
            Entreprise = Entreprise("ACME", "STAT-1", "034 12 345 67", "contact@acme.mg")
        };

        var ligne = Assert.Single(LignesDao.Numeroter([candidat]));

        Assert.Equal("034 12 345 67", ligne.Telephone);
        Assert.Equal("contact@acme.mg", ligne.Email);
    }

    [Fact]
    public void Numeroter_une_liste_vide_ne_produit_aucune_ligne()
    {
        Assert.Empty(LignesDao.Numeroter(Array.Empty<Candidat>()));
        Assert.Empty(LignesDao.Numeroter(Array.Empty<AcheteurDao>()));
    }
}
