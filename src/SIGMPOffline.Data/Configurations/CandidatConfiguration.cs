using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIGMPOffline.Data.Converters;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Data.Configurations;

/// <summary>Configuration EF Core de <see cref="Candidat"/>.</summary>
public class CandidatConfiguration : IEntityTypeConfiguration<Candidat>
{
    public void Configure(EntityTypeBuilder<Candidat> builder)
    {
        builder.ToTable("Candidat");

        builder.HasKey(x => x.IdCandidat);

        builder.Property(x => x.IdCandidat).ValueGeneratedOnAdd();
        builder.Property(x => x.RefDossier).HasMaxLength(50).IsRequired();
        builder.Property(x => x.IdEntreprise).IsRequired();
        builder.Property(x => x.MontantOffre).HasConversion(DecimalConverters.Money);

        builder.HasIndex(x => x.RefDossier);
        builder.HasIndex(x => x.IdEntreprise);
        builder.HasIndex(x => x.EstRetenu);

        // Une entreprise n'apparaît qu'une fois comme candidate pour un dossier.
        builder.HasIndex(x => new { x.RefDossier, x.IdEntreprise }).IsUnique();

        builder.HasOne(x => x.Dossier)
            .WithMany(x => x.Candidats)
            .HasForeignKey(x => x.RefDossier)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Entreprise)
            .WithMany(x => x.Candidats)
            .HasForeignKey(x => x.IdEntreprise)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
