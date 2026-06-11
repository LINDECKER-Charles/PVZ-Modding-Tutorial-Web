using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Payments
{
    public class DonationConfiguration : IEntityTypeConfiguration<Donation>
    {
        public void Configure(EntityTypeBuilder<Donation> builder)
        {
            builder.HasIndex(d => d.StripeSessionId)
                .IsUnique();

            builder.HasOne(d => d.User)
                .WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Property(d => d.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<DonationType>())
                .HasMaxLength(30);

            builder.Property(d => d.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<DonationStatus>())
                .HasMaxLength(20);
        }
    }
}
