using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    public class CodeSnippet
    {
        [Key]
        public int Id { get; set; }

        public int TopicId { get; set; }
        public Topic Topic { get; set; } = null!;

        [MaxLength(120)]
        public string? Title { get; set; }   // ex: "PlantFactory.cs"

        [MaxLength(120)]
        public string? FileName { get; set; }   // chemin/nom de fichier optionnel

        [Required, MaxLength(30)]
        public required string Language { get; set; } // ex: "csharp", "lua"

        [Required]
        public required string Code { get; set; }     // code brut (colonne text)

        [Required]
        public int Order { get; set; } = 0;           // ordre d'affichage
    }
}
