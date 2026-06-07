using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Payments
{
    public class Donation
    {
        [Key]
        public int Id { get; set; }

        public int? UserId { get; set; }
        public User? User { get; set; }

        [Required, MaxLength(254)]
        public required string Email { get; set; }

        [Required]
        public int AmountCents { get; set; }

        [Required, MaxLength(3)]
        public string Currency { get; set; } = "EUR";

        [Required]
        public required DonationType Type { get; set; }

        [Required, MaxLength(255)]
        public required string StripeSessionId { get; set; }

        [MaxLength(255)]
        public string? StripePaymentIntentId { get; set; }

        [MaxLength(255)]
        public string? StripeSubscriptionId { get; set; }

        [MaxLength(255)]
        public string? StripeCustomerId { get; set; }

        [Required]
        public DonationStatus Status { get; set; } = DonationStatus.Pending;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? CompletedAt { get; set; }
    }
}
