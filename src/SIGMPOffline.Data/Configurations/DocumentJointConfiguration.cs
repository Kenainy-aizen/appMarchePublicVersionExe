using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Data.Configurations;

public sealed class DocumentJointConfiguration : IEntityTypeConfiguration<DocumentJoint>
{
    public void Configure(EntityTypeBuilder<DocumentJoint> builder)
    {
        builder.ToTable("DocumentJoint");
        builder.HasKey(d => d.IdDocument);
        builder.Property(d => d.TypeEntite).HasMaxLength(30).IsRequired();
        builder.Property(d => d.ReferenceEntite).HasMaxLength(120).IsRequired();
        builder.Property(d => d.NomFichier).HasMaxLength(255).IsRequired();
        builder.Property(d => d.TypeContenu).HasMaxLength(120).IsRequired();
        builder.Property(d => d.TailleOctets).IsRequired();
        builder.Property(d => d.DateAjout).IsRequired();
        builder.Property(d => d.Contenu).IsRequired();
        builder.HasIndex(d => new { d.IdProvince, d.TypeEntite, d.ReferenceEntite });
        builder.HasOne<Province>().WithMany().HasForeignKey(d => d.IdProvince).OnDelete(DeleteBehavior.Cascade);
    }
}
