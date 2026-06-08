using System.Text.Json;
using System.Text.Json.Serialization;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Entities.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// (Dé)sérialisation JSON des données média des blocs (<c>ImagesJson</c>) et des snapshots
    /// de versions (liste ordonnée de blocs). Camel-case pour rester aligné sur le contrat front.
    /// </summary>
    internal static class LessonContentSerializer
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        // --- Images (image / gallery) ---

        public static string SerializeImages(IEnumerable<MediaImage> images) =>
            JsonSerializer.Serialize(images, Options);

        public static IReadOnlyList<MediaImage> DeserializeImages(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return Array.Empty<MediaImage>();
            try
            {
                return JsonSerializer.Deserialize<List<MediaImage>>(json, Options)
                       ?? (IReadOnlyList<MediaImage>)Array.Empty<MediaImage>();
            }
            catch (JsonException)
            {
                return Array.Empty<MediaImage>();
            }
        }

        // --- Snapshots de blocs (historique des versions) ---

        public static string SerializeBlocks(IEnumerable<ContentBlockDto> blocks) =>
            JsonSerializer.Serialize(blocks, Options);

        public static IReadOnlyList<ContentBlockDto> DeserializeBlocks(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return Array.Empty<ContentBlockDto>();
            try
            {
                return JsonSerializer.Deserialize<List<ContentBlockDto>>(json, Options)
                       ?? (IReadOnlyList<ContentBlockDto>)Array.Empty<ContentBlockDto>();
            }
            catch (JsonException)
            {
                return Array.Empty<ContentBlockDto>();
            }
        }
    }
}
