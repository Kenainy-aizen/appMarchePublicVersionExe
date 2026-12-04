using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Data.Configurations;

/// <summary>Configuration EF Core de <see cref="Entreprise"/>.</summary>
public class EntrepriseConfiguration : IEntityTypeConfiguration<Entreprise>
{
    public void Configure(EntityTypeBuilder<Entreprise> builder)
    {
        builder.ToTable("Entreprise");

        builder.HasKey(x => x.IdEntreprise);

        builder.Property(x => x.IdEntreprise).ValueGeneratedOnAdd();
        builder.Property(x => x.NumStat).HasMaxLength(50).IsRequired();
        builder.Property(x => x.NumNIF).HasMaxLength(50).IsRequired();
        builder.Property(x => x.RaisonSociale).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Adresse).HasMaxLength(300);
        builder.Property(x => x.Telephone).HasMaxLength(30);
        builder.Property(x => x.Email).HasMaxLength(200);

        // Un même numéro de statistique ne peut désigner qu'une entreprise.
        builder.HasIndex(x => x.NumStat).IsUnique();
        builder.HasIndex(x => x.RaisonSociale);

        builder.Ignore(x => x.LibelleSelection);
    }
}
