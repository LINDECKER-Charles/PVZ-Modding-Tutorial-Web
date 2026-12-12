using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BoilerplateJWT.API_Layer.Mcp
{
    /// <summary>
    /// Résumé d'arguments d'outil pour l'audit, SANS contenu : seules les valeurs scalaires courtes
    /// d'identification (ids, slugs, statuts, langues, pagination) sont recopiées ; les textes et
    /// binaires sont réduits à leur longueur, les tableaux à leur cardinalité.
    /// </summary>
    public static partial class McpArgumentSummary
    {
        private const int MaxLength = 500;
        private const int MaxScalarLength = 80;

        private static readonly HashSet<string> IdentifyingKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "slug", "moduleSlug", "lessonSlug", "topicSlug", "targetSlug", "status", "language",
            "targetLanguage", "type", "targetType", "decision", "sort", "role", "action", "category", "tag",
        };

        public static string Summarize(IDictionary<string, JsonElement>? arguments)
        {
            if (arguments == null || arguments.Count == 0)
                return "{}";

            StringBuilder sb = new("{");
            foreach ((string key, JsonElement value) in arguments.OrderBy(a => a.Key, StringComparer.Ordinal))
            {
                if (sb.Length > 1) sb.Append(' ');
                sb.Append(SafeKey(key)).Append('=').Append(Describe(key, value));
                if (sb.Length >= MaxLength) break;
            }
            sb.Append('}');

            return sb.Length <= MaxLength ? sb.ToString() : sb.ToString(0, MaxLength) + "…";
        }

        private static string Describe(string key, JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null => "null",
            JsonValueKind.Array => string.Create(CultureInfo.InvariantCulture, $"[n={value.GetArrayLength()}]"),
            JsonValueKind.Object => "{…}",
            JsonValueKind.String => DescribeString(key, value.GetString() ?? string.Empty),
            _ => "?",
        };

        private static string DescribeString(string key, string text) =>
            IdentifyingKeys.Contains(key) && text.Length <= MaxScalarLength && SafeToken().IsMatch(text)
                ? text
                : string.Create(CultureInfo.InvariantCulture, $"(len={text.Length})");

        private static string SafeKey(string key) =>
            key.Length <= 40 && SafeToken().IsMatch(key) ? key : "?";

        [GeneratedRegex(@"^[A-Za-z0-9_\-:.]+$")]
        private static partial Regex SafeToken();
    }
}
