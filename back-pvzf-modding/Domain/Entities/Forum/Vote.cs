using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    /// <summary>
    /// Vote (+1 / -1) d'un utilisateur sur un topic. Un seul vote par couple (user, topic),
    /// garanti par index unique. Le cumul est dénormalisé dans <see cref="Topic.Score"/>.
    /// </summary>
    public class Vote
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int TopicId { get; set; }
        public Topic Topic { get; set; } = null!;

        /// <summary>+1 (up) ou -1 (down). Contrainte CHECK en base.</summary>
        [Required]
        public short Value { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
