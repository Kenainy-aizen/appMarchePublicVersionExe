using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Documents;
using SIGMPOffline.Services.Tests.Infrastructure;

namespace SIGMPOffline.Services.Tests;

public class DocumentServiceTests
{
    [Fact]
    public async Task Document_est_stocke_hors_ligne_liste_et_supprime()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db, "M-DOC");
        var chemin = Path.Combine(Path.GetTempPath(), $"sigmp-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(chemin, "contenu test");
        try
        {
            var service = new DocumentService(db.Context);
            await Assert.ThrowsAsync<SIGMPOffline.Domain.Common.DomainException>(
                () => service.AjouterAsync("DAO", "DOS-INEXISTANT", chemin));
            var ajoute = await service.AjouterAsync("DAO", "DOS-M-DOC", chemin);
            var liste = await service.ListerAsync("DAO", "DOS-M-DOC");
            var lu = await service.ObtenirAsync(ajoute.IdDocument);

            Assert.Single(liste);
            Assert.Empty(liste[0].Contenu);
            Assert.Equal("contenu test", System.Text.Encoding.UTF8.GetString(lu.Contenu));
            await service.SupprimerAsync(ajoute.IdDocument);
            Assert.Empty(await service.ListerAsync("DAO", "DOS-M-DOC"));
        }
        finally { File.Delete(chemin); }
    }

    [Fact]
    public async Task Refuse_les_fichiers_trop_volumineux_et_les_extensions_non_autorisees()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db, "M-DOC2");
        var service = new DocumentService(db.Context);
        var exe = Path.Combine(Path.GetTempPath(), $"sigmp-{Guid.NewGuid():N}.exe");
        var grand = Path.Combine(Path.GetTempPath(), $"sigmp-{Guid.NewGuid():N}.pdf");
        await File.WriteAllTextAsync(exe, "test");
        try
        {
            await Assert.ThrowsAsync<SIGMPOffline.Domain.Common.DomainException>(
                () => service.AjouterAsync("PPM", "PPM-M-DOC2", exe));
            await using (var flux = new FileStream(grand, FileMode.CreateNew))
                flux.SetLength(DocumentService.TailleMaximale + 1);
            await Assert.ThrowsAsync<SIGMPOffline.Domain.Common.DomainException>(
                () => service.AjouterAsync("PPM", "PPM-M-DOC2", grand));
        }
        finally { File.Delete(exe); File.Delete(grand); }
    }
}
