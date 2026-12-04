using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SIGMPOffline.Data;
using SIGMPOffline.Data.Database;

namespace SIGMPOffline.Data.Tests;

/// <summary>
/// Vérifie la chaîne de migrations EF Core sur un vrai fichier SQLite :
/// le schéma doit être complet et cohérent (intégrité référentielle).
/// </summary>
public class MigrationTests
{
    [Fact]
    public async Task Les_migrations_produisent_un_schema_complet_et_coherent()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"sigmp-migrations-{Guid.NewGuid():N}.db");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={chemin}")
                .Options;

            await using var context = new AppDbContext(options, new ProvinceAccessor());
            await context.Database.MigrateAsync();

            // Toutes les migrations sont appliquées.
            Assert.Empty(await context.Database.GetPendingMigrationsAsync());

            // Les tables d'authentification existent.
            var tables = await context.Database
                .SqlQuery<string>($"SELECT name AS \"Value\" FROM sqlite_master WHERE type = 'table'")
                .ToListAsync();
            Assert.Contains("Province", tables);
            Assert.Contains("ConfigurationApp", tables);
            Assert.Contains("Utilisateur", tables);
            Assert.Contains("PermissionProvince", tables);

            var colonnesUtilisateur = await context.Database
                .SqlQuery<string>($"SELECT name AS \"Value\" FROM pragma_table_info('Utilisateur')")
                .ToListAsync();
            Assert.Contains("NomUtilisateur", colonnesUtilisateur);
            Assert.Contains("EstAdministrateur", colonnesUtilisateur);

            var colonnesDroits = await context.Database
                .SqlQuery<string>($"SELECT name AS \"Value\" FROM pragma_table_info('PermissionProvince')")
                .ToListAsync();
            Assert.Contains("IdProvince", colonnesDroits);
            Assert.Contains("PeutModifier", colonnesDroits);

            // La clé d'isolation multi-provinces est présente sur les agrégats racines.
            foreach (var table in new[] { "PPMEntete", "DossierDAO", "Marche" })
            {
                var colonnes = await context.Database
                    .SqlQuery<string>($"SELECT name AS \"Value\" FROM pragma_table_info({table})")
                    .ToListAsync();
                Assert.Contains("IdProvince", colonnes);
            }

            // Aucune violation de clé étrangère après application des migrations.
            var connexion = context.Database.GetDbConnection();
            await context.Database.OpenConnectionAsync();
            await using var commande = connexion.CreateCommand();
            commande.CommandText = "PRAGMA foreign_key_check";
            await using var lecteur = await commande.ExecuteReaderAsync();
            Assert.False(await lecteur.ReadAsync(), "La base contient des violations de clé étrangère.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(chemin))
            {
                File.Delete(chemin);
            }
        }
    }

    [Fact]
    public async Task Refactor_entreprise_preserve_et_fusionne_les_donnees_existantes()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"sigmp-entreprises-{Guid.NewGuid():N}.db");

        try
        {
            await using var context = await CreerContexteAncienAsync(chemin);
            var migrateur = context.GetService<IMigrator>();
            await SemerAnciennesEntreprisesAsync(context);

            await migrateur.MigrateAsync(null);

            // Fusion sur UPPER(TRIM(NumStat)) : stat-001 et STAT-001 donnent une
            // seule entreprise, avec les informations de l'acheteur DAO.
            var entreprises = await context.Entreprises.AsNoTracking()
                .OrderBy(e => e.NumStat)
                .ToListAsync();
            Assert.Equal(3, entreprises.Count);

            var fusionnee = Assert.Single(entreprises, e => e.NumStat == "STAT-001");
            Assert.Equal("NIF-ACHETEUR", fusionnee.NumNIF);
            Assert.Equal("Acheteur Alpha", fusionnee.RaisonSociale);
            Assert.Equal("Adresse A", fusionnee.Adresse);

            // Aucune ligne perdue ; les clés étrangères sont renseignées.
            var candidats = await context.Candidats.AsNoTracking().OrderBy(c => c.IdCandidat).ToListAsync();
            var acheteurs = await context.AcheteursDao.AsNoTracking().OrderBy(a => a.IdAcheteur).ToListAsync();
            Assert.Equal(2, candidats.Count);
            Assert.Equal(2, acheteurs.Count);
            Assert.Equal(fusionnee.IdEntreprise, candidats[0].IdEntreprise);
            Assert.Equal(
                entreprises.Single(e => e.NumStat == "STAT-002").IdEntreprise,
                candidats[1].IdEntreprise);
            Assert.Equal(fusionnee.IdEntreprise, acheteurs[0].IdEntreprise);
            Assert.Equal(
                entreprises.Single(e => e.NumStat == "STAT-003").IdEntreprise,
                acheteurs[1].IdEntreprise);
            Assert.Equal(fusionnee.IdEntreprise, acheteurs[0].IdEntreprise);

            var marche = await context.Marches.AsNoTracking().SingleAsync();
            Assert.Equal(fusionnee.IdEntreprise, marche.IdEntrepriseTitulaire);

            // Les index d'unicité du nouveau modèle sont en place.
            var index = await context.Database
                .SqlQuery<string>($"SELECT name AS \"Value\" FROM sqlite_master WHERE type = 'index'")
                .ToListAsync();
            Assert.Contains("IX_Entreprise_NumStat", index);
            Assert.Contains("IX_Candidat_RefDossier_IdEntreprise", index);
            Assert.Contains("IX_AcheteurDAO_RefDossier_IdEntreprise", index);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(chemin))
            {
                File.Delete(chemin);
            }
        }
    }

    [Fact]
    public async Task Refactor_entreprise_Down_restaure_le_schema_et_les_donnees()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"sigmp-entreprises-down-{Guid.NewGuid():N}.db");

        try
        {
            await using var context = await CreerContexteAncienAsync(chemin);
            var migrateur = context.GetService<IMigrator>();
            await SemerAnciennesEntreprisesAsync(context);

            await migrateur.MigrateAsync(null);
            await migrateur.MigrateAsync("20261202112529_SuppressionMontantTtc");

            var colonnesCandidat = await context.Database
                .SqlQuery<string>($"SELECT name AS \"Value\" FROM pragma_table_info('Candidat')")
                .ToListAsync();
            Assert.Contains("NumStat", colonnesCandidat);
            Assert.Contains("NomEntreprise", colonnesCandidat);
            Assert.DoesNotContain("IdEntreprise", colonnesCandidat);

            var colonnesAcheteur = await context.Database
                .SqlQuery<string>($"SELECT name AS \"Value\" FROM pragma_table_info('AcheteurDAO')")
                .ToListAsync();
            Assert.Contains("NumStat", colonnesAcheteur);
            Assert.Contains("RaisonSociale", colonnesAcheteur);
            Assert.DoesNotContain("IdEntreprise", colonnesAcheteur);

            var statsAcheteurs = await context.Database
                .SqlQuery<string>($"SELECT NumStat AS \"Value\" FROM AcheteurDAO ORDER BY IdAcheteur")
                .ToListAsync();
            Assert.Equal(["STAT-001", "STAT-003"], statsAcheteurs);

            var statTitulaire = await context.Database
                .SqlQuery<string>($"SELECT NumStatTitulaire AS \"Value\" FROM Marche WHERE RefMarche = 'M-001'")
                .SingleAsync();
            Assert.Equal("STAT-001", statTitulaire);

            var tables = await context.Database
                .SqlQuery<string>($"SELECT name AS \"Value\" FROM sqlite_master WHERE type = 'table'")
                .ToListAsync();
            Assert.DoesNotContain("Entreprise", tables);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(chemin))
            {
                File.Delete(chemin);
            }
        }
    }

    private static async Task<AppDbContext> CreerContexteAncienAsync(string chemin)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={chemin}")
            .Options;

        var context = new AppDbContext(options, new ProvinceAccessor());
        var migrateur = context.GetService<IMigrator>();
        await migrateur.MigrateAsync("20261202112529_SuppressionMontantTtc");
        return context;
    }

    private static async Task SemerAnciennesEntreprisesAsync(AppDbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO PPMEntete (NumPPM, AnneeExercice, AutoriteContractante, DateElaboration) " +
            "VALUES ('PPM-1', 2026, 'PRMP Test', '2026-01-01')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO PPMDetail (NumPPMDetail, NumPPMEntete, NatureMarche, ObjetProjet, MontantEstimatif, ModePassation) " +
            "VALUES ('D-1', 'PPM-1', 'Travaux', 'Route', 100000, 'AppelOffresOuvert')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO DossierDAO (RefDossier, NumPPMDetail, DateCreation, ObjetDossier, CoutCahierCharges, MontantCaution) " +
            "VALUES ('DOS-1', 'D-1', '2026-01-01 00:00:00', 'DAO de test', 1000, 2000)");

        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO Candidat (IdCandidat, RefDossier, NumStat, NumNIF, NomEntreprise, MontantOffre, EstRetenu) " +
            "VALUES (1, 'DOS-1', ' stat-001 ', 'NIF-CANDIDAT', 'Ancien Candidat', 900000, 1)");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO Candidat (IdCandidat, RefDossier, NumStat, NumNIF, NomEntreprise, MontantOffre, EstRetenu) " +
            "VALUES (2, 'DOS-1', 'STAT-002', 'NIF-002', 'Candidat Seul', 800000, 0)");

        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO AcheteurDAO (IdAcheteur, RefDossier, NumStat, NumNIF, RaisonSociale, Adresse, DateAchat) " +
            "VALUES (1, 'DOS-1', 'STAT-001', 'NIF-ACHETEUR', 'Acheteur Alpha', 'Adresse A', '2026-01-05 00:00:00')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO AcheteurDAO (IdAcheteur, RefDossier, NumStat, NumNIF, RaisonSociale, Adresse, DateAchat) " +
            "VALUES (2, 'DOS-1', 'STAT-003', 'NIF-003', 'Acheteur Beta', NULL, '2026-01-06 00:00:00')");

        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO Marche (RefMarche, RefDossier, NumStatTitulaire, ObjetMarche, MontantHT, DelaiExecutionJours, StatutExecution) " +
            "VALUES ('M-001', 'DOS-1', 'STAT-001', 'Marché de test', 900000, 30, 'NonDemarre')");
    }

    [Fact]
    public async Task Migration_des_comptes_preserve_le_compte_prmp_et_les_visiteurs_existants()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"sigmp-comptes-{Guid.NewGuid():N}.db");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={chemin}")
                .Options;
            await using var context = new AppDbContext(options, new ProvinceAccessor());
            var migrateur = context.GetService<IMigrator>();
            await migrateur.MigrateAsync("20261125185738_AccesVisiteur");

            await context.Database.ExecuteSqlRawAsync(
                "INSERT INTO ConfigurationApp (NomProprietairePRMP, DateInstallation) VALUES ('PRMP Jean', '2026-01-01 00:00:00')");
            await context.Database.ExecuteSqlRawAsync(
                "INSERT INTO Province (NomProvince, PasswordHash, Salt, DateCreation, VisitorPasswordHash, VisitorSalt) " +
                "VALUES ('Province A', 'admin-hash', 'admin-salt', '2026-01-01 00:00:00', NULL, NULL)");
            await context.Database.ExecuteSqlRawAsync(
                "INSERT INTO Province (NomProvince, PasswordHash, Salt, DateCreation, VisitorPasswordHash, VisitorSalt) " +
                "VALUES ('Province B', 'autre-hash', 'autre-salt', '2026-01-02 00:00:00', 'visiteur-hash', 'visiteur-salt')");

            await migrateur.MigrateAsync(null);

            var admin = await context.Utilisateurs.AsNoTracking().SingleAsync(x => x.EstAdministrateur);
            Assert.Equal("PRMP Jean", admin.NomUtilisateur);
            Assert.Equal("admin-hash", admin.PasswordHash);
            Assert.Equal("admin-salt", admin.Salt);

            var ancienCompteProvince = await context.Utilisateurs.AsNoTracking()
                .Include(x => x.PermissionsProvinces)
                .SingleAsync(x => x.NomUtilisateur == "Province-2");
            Assert.Equal("autre-hash", ancienCompteProvince.PasswordHash);
            Assert.Single(ancienCompteProvince.PermissionsProvinces);
            Assert.True(ancienCompteProvince.PermissionsProvinces.Single().PeutModifier);

            var visiteur = await context.Utilisateurs.AsNoTracking()
                .Include(x => x.PermissionsProvinces)
                .SingleAsync(x => x.NomUtilisateur == "Visiteur-2");
            Assert.Equal("visiteur-hash", visiteur.PasswordHash);
            Assert.Single(visiteur.PermissionsProvinces);
            Assert.Equal(2, visiteur.PermissionsProvinces.Single().IdProvince);
            Assert.False(visiteur.PermissionsProvinces.Single().PeutModifier);

            await migrateur.MigrateAsync("20261125185738_AccesVisiteur");
            var motDePasseAdminRestaure = await context.Database
                .SqlQuery<string>($"SELECT PasswordHash AS \"Value\" FROM Province WHERE IdProvince = 1")
                .SingleAsync();
            var motDePasseProvinceBRestaure = await context.Database
                .SqlQuery<string>($"SELECT PasswordHash AS \"Value\" FROM Province WHERE IdProvince = 2")
                .SingleAsync();
            var motDePasseVisiteurRestaure = await context.Database
                .SqlQuery<string>($"SELECT VisitorPasswordHash AS \"Value\" FROM Province WHERE IdProvince = 2")
                .SingleAsync();
            Assert.Equal("admin-hash", motDePasseAdminRestaure);
            Assert.Equal("autre-hash", motDePasseProvinceBRestaure);
            Assert.Equal("visiteur-hash", motDePasseVisiteurRestaure);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(chemin))
            {
                File.Delete(chemin);
            }
        }
    }
}
