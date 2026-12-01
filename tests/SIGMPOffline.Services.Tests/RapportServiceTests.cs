using SIGMPOffline.Services.Reports;
using SIGMPOffline.Services.Tests.Infrastructure;

namespace SIGMPOffline.Services.Tests;

public class RapportServiceTests
{
    [Fact]
    public async Task Rapports_incluent_PPM_DAO_et_marche_et_synthese_annuelle()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db, "M-RAPPORT");
        var service = new RapportService(db.UnitOfWork);

        var rapports = await service.ListerRapportsAsync();
        var synthese = Assert.Single(await service.ObtenirSyntheseAnnuelleAsync());

        Assert.Equal(3, rapports.Count);
        Assert.Contains(rapports[0].Lignes, ligne => ligne.Contains("D-M-RAPPORT"));
        Assert.Contains(rapports[1].Lignes, ligne => ligne.Contains("DOS-M-RAPPORT"));
        Assert.Contains(rapports[2].Lignes, ligne => ligne.Contains("M-RAPPORT"));
        Assert.Equal(2026, synthese.Exercice);
        Assert.Equal(1, synthese.NombrePpm);
        Assert.Equal(1, synthese.NombreOperationsPpm);
        Assert.Equal(1, synthese.NombreDao);
        Assert.Equal(1, synthese.NombreMarches);
        Assert.Equal(1_062_000m, synthese.MontantMarches);
    }
}
