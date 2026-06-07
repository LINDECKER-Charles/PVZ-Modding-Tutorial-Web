using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.Domain.Entities.Payments
{
    public class ProcessedStripeEvent
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(255)]
        public required string EventId { get; set; }

        [Required, MaxLength(100)]
        public required string EventType { get; set; }

        [Required]
        public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
    }
}
