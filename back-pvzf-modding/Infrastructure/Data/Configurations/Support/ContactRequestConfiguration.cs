using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Support
{
    public class ContactRequestConfiguration : IEntityTypeConfiguration<ContactRequest>
    {
        public void Configure(EntityTypeBuilder<ContactRequest> builder)
        {
            // Demandes du formulaire de contact public : enums en snake_case (cohérent
            // avec Donation/Report), email borné, lien optionnel vers le compte émetteur.
            builder.Property(c => c.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContactRequestType>()).HasMaxLength(20);
            builder.Property(c => c.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContactRequestStatus>()).HasMaxLength(20);
            builder.HasOne(c => c.User).WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.SetNull);
            // Listing admin : filtre statut + tri récent d'abord (cf. AdminContactController).
            builder.HasIndex(c => new { c.Status, c.CreatedAt })
                .IsDescending(false, true);
        }
    }
}
