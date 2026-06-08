using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    public class Tag
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(40)]
        public required string Slug { get; set; }   // unique

        [Required, MaxLength(40)]
        public required string Name { get; set; }

        [JsonIgnore]
        public ICollection<TopicTag> TopicTags { get; set; } = new List<TopicTag>();
    }
}
