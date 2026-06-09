using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    /// <summary>
    /// Sujet enregistré (favori) par un utilisateur. Un seul enregistrement par couple
    /// (user, topic), garanti par index unique. Le toggle insère/supprime la ligne. Cf. feature 26.
    /// </summary>
    public class TopicBookmark
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int TopicId { get; set; }
        public Topic Topic { get; set; } = null!;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
