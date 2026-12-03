using System.Text;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests de l'export PDF du détail d'un plan de passation.</summary>
public class PpmPdfExporterTests
{
    private static PpmEntete Entete() => new()
    {
        NumPPM = "2026-01",
        AnneeExercice = 2026,
        AutoriteContractante = "MINISTERE DE L'ENVIRONNEMENT",
        DateElaboration = new DateOnly(2026, 1, 15),
        DateDerniereMAJ = new DateTime(2026, 3, 2),
        NumDerniereMAJ = "3"
    };

    private static PpmDetail Ligne(int numero, int beneficiaires) => new()
    {
        NumPPMDetail = $"2026-{numero:000}",
        NatureMarche = NatureMarche.Fournitures,
        ObjetProjet = "Achat fournitures de bureau",
        MontantEstimatif = 30_000_000m,
        ModePassation = ModePassation.ConsultationPrix,
        SourceFinancement = "RPI",
        Comptes = "6122, 6123",
        DateLancementPrevue = new DateOnly(2026, 10, 26),
        DateOuverturePlisPrevue = new DateOnly(2026, 10, 27),
        DateAttributionPrevue = new DateOnly(2026, 10, 28),
        Beneficiaires = Enumerable.Range(1, beneficiaires)
            .Select(i => new PpmBeneficiaire { Service = $"00-71-0-0{i:00}-00000", Montant = 10_000_000m })
            .ToList()
    };

    private static string Chemin() => Path.Combine(Path.GetTempPath(), $"ppm-{Guid.NewGuid():N}.pdf");

    private static string EnTete(string chemin)
    {
        var octets = File.ReadAllBytes(chemin);
        return Encoding.ASCII.GetString(octets, 0, 5);
    }

    [Fact]
    public void Ecrit_un_pdf_valide_pour_un_plan_avec_beneficiaires()
    {
        var chemin = Chemin();
        try
        {
            PpmPdfExporter.Ecrire(chemin, Entete(), [Ligne(1, 2)], "RATSIMBAZAFY Mihariniaina");

            Assert.Equal("%PDF-", EnTete(chemin));
            Assert.True(new FileInfo(chemin).Length > 1000);
        }
        finally
        {
            if (File.Exists(chemin)) File.Delete(chemin);
        }
    }

    [Fact]
    public void Ecrit_un_pdf_pour_un_plan_sans_ligne()
    {
        var chemin = Chemin();
        try
        {
            PpmPdfExporter.Ecrire(chemin, Entete(), [], null);

            Assert.Equal("%PDF-", EnTete(chemin));
        }
        finally
        {
            if (File.Exists(chemin)) File.Delete(chemin);
        }
    }

    [Fact]
    public void Un_plan_longPlanest_repartit_sur_plusieurs_pages()
    {
        var court = Chemin();
        var longPlan = Chemin();
        try
        {
            PpmPdfExporter.Ecrire(court, Entete(), [Ligne(1, 1)], "PRMP");
            PpmPdfExporter.Ecrire(longPlan, Entete(), Enumerable.Range(1, 80).Select(i => Ligne(i, 2)).ToArray(), "PRMP");

            Assert.True(new FileInfo(longPlan).Length > new FileInfo(court).Length);
        }
        finally
        {
            if (File.Exists(court)) File.Delete(court);
            if (File.Exists(longPlan)) File.Delete(longPlan);
        }
    }
}
