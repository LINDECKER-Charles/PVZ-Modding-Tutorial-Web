using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    public class Category
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(60)]
        public required string Slug { get; set; }  // unique

        [Required, MaxLength(60)]
        public required string Name { get; set; }

        [MaxLength(255)]
        public string? Description { get; set; }

        [Required]
        public int Order { get; set; } = 0;
    }
}
