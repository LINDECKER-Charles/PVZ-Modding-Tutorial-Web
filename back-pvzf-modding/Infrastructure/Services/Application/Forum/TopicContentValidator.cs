using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Entities.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    /// <summary>
    /// Validation et normalisation du contenu d'un topic (titre, corps, résumé, extraits de
    /// code, tags). Pur et sans état : consommé par la façade <see cref="TopicService"/>.
    /// </summary>
    public static class TopicContentValidator
    {
        private const int TitleMinLength = 3;
        private const int TitleMaxLength = 200;
        private const int BodyMaxLength = 50_000;
        private const int ExcerptMaxLength = 280;
        private const int CodeMaxLength = 50_000;
        private const int MaxSnippets = 20;
        private const int MaxTags = 8;

        /// <summary>Bornes des slugs de tags, partagées avec l'application des tags (façade).</summary>
        public const int TagMinLength = 2;
        public const int TagMaxLength = 40;

        private static readonly HashSet<string> AllowedLanguages = new(StringComparer.OrdinalIgnoreCase)
        {
            "csharp", "cpp", "lua", "python", "js", "ts",
            "json", "xml", "glsl", "hlsl", "bash", "plaintext"
        };

        public static string? ValidateContent(
            string title,
            string? rawBody,
            string? rawExcerpt,
            IReadOnlyList<CodeSnippetInput>? snippets,
            IReadOnlyList<string>? tags,
            out string body,
            out string? excerpt)
        {
            body = (rawBody ?? string.Empty).Trim();
            excerpt = string.IsNullOrWhiteSpace(rawExcerpt) ? null : rawExcerpt.Trim();

            if (title.Length < TitleMinLength || title.Length > TitleMaxLength)
                return $"Le titre doit contenir entre {TitleMinLength} et {TitleMaxLength} caractères.";

            if (body.Length == 0)
                return "Le corps ne peut pas être vide.";

            if (body.Length > BodyMaxLength)
                return $"Le corps ne peut pas dépasser {BodyMaxLength} caractères.";

            if (excerpt != null && excerpt.Length > ExcerptMaxLength)
                return $"Le résumé ne peut pas dépasser {ExcerptMaxLength} caractères.";

            if (snippets != null)
            {
                if (snippets.Count > MaxSnippets)
                    return $"Un topic ne peut pas contenir plus de {MaxSnippets} extraits de code.";

                foreach (CodeSnippetInput snippet in snippets)
                {
                    string code = (snippet.Code ?? string.Empty).Trim();
                    if (code.Length == 0)
                        return "Un extrait de code ne peut pas être vide.";

                    if (code.Length > CodeMaxLength)
                        return $"Un extrait de code ne peut pas dépasser {CodeMaxLength} caractères.";

                    if (string.IsNullOrWhiteSpace(snippet.Language) ||
                        !AllowedLanguages.Contains(snippet.Language.Trim()))
                        return $"Langage non supporté : '{snippet.Language}'.";
                }
            }

            if (tags != null && tags.Count > MaxTags)
                return $"Un topic ne peut pas avoir plus de {MaxTags} tags.";

            return null;
        }

        public static List<CodeSnippet> BuildSnippets(IReadOnlyList<CodeSnippetInput> inputs) =>
            inputs.Select(s => new CodeSnippet
            {
                Title = s.Title,
                FileName = s.FileName,
                Language = s.Language.Trim().ToLowerInvariant(),
                Code = s.Code.Trim(),
                Order = s.Order
            }).ToList();
    }
}
