using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Forum
{
    public class ReportConfiguration : IEntityTypeConfiguration<Report>
    {
        public void Configure(EntityTypeBuilder<Report> builder)
        {
            // Signalement polymorphe (topic/commentaire/message) — file de modération.
            builder.Property(r => r.TargetType)
                .HasConversion(new SnakeCaseLowerEnumConverter<ReportTargetType>()).HasMaxLength(20);
            builder.Property(r => r.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<ReportStatus>()).HasMaxLength(20);
            builder.Property(r => r.Reason).HasMaxLength(1000);
            builder.Property(r => r.ResolutionNote).HasMaxLength(500);
            builder.HasOne(r => r.ReporterUser).WithMany()
                .HasForeignKey(r => r.ReporterUserId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(r => r.ResolvedByUser).WithMany()
                .HasForeignKey(r => r.ResolvedByUserId).OnDelete(DeleteBehavior.SetNull);
            // Anti-doublon : un seul signalement OUVERT par (reporter, type, cible) — index partiel filtré.
            builder.HasIndex(r => new { r.ReporterUserId, r.TargetType, r.TargetId })
                .IsUnique()
                .HasFilter("\"Status\" = 'open'");
            // Listing modération : signalements, plus récents d'abord.
            builder.HasIndex(r => new { r.Status, r.CreatedAt })
                .IsDescending(false, true);
        }
    }
}
