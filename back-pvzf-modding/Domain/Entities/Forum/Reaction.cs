using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    public class Reaction
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int? TopicId { get; set; }
        public Topic? Topic { get; set; }

        public int? CommentId { get; set; }
        public Comment? Comment { get; set; }

        [Required]
        public ReactionType Type { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
