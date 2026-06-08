using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Tutorial
{
    /// <summary>
    /// Progression d'un utilisateur sur un mini-cours (une ligne par couple user/lesson).
    /// Index unique (UserId, LessonId) garantissant l'upsert. Suppression du compte ou
    /// du mini-cours -> cascade.
    /// </summary>
    public class LessonProgress
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int LessonId { get; set; }
        public Lesson Lesson { get; set; } = null!;

        [Required]
        public LessonProgressState State { get; set; } = LessonProgressState.Seen;

        [Required]
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
