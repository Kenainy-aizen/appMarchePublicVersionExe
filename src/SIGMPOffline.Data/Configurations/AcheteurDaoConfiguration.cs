using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Data.Configurations;

/// <summary>Configuration EF Core de <see cref="AcheteurDao"/>.</summary>
public class AcheteurDaoConfiguration : IEntityTypeConfiguration<AcheteurDao>
{
    public void Configure(EntityTypeBuilder<AcheteurDao> builder)
    {
        builder.ToTable("AcheteurDAO");

        builder.HasKey(x => x.IdAcheteur);

        builder.Property(x => x.IdAcheteur).ValueGeneratedOnAdd();
        builder.Property(x => x.RefDossier).HasMaxLength(50).IsRequired();
        builder.Property(x => x.IdEntreprise).IsRequired();
        builder.Property(x => x.DateAchat).IsRequired();

        builder.HasIndex(x => x.RefDossier);
        builder.HasIndex(x => x.IdEntreprise);

        // Une entreprise n'achète qu'une fois le cahier des charges d'un dossier,
        // mais peut être acheteuse de plusieurs dossiers.
        builder.HasIndex(x => new { x.RefDossier, x.IdEntreprise }).IsUnique();

        builder.HasOne(x => x.Dossier)
            .WithMany(x => x.Acheteurs)
            .HasForeignKey(x => x.RefDossier)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Entreprise)
            .WithMany(x => x.Acheteurs)
            .HasForeignKey(x => x.IdEntreprise)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
