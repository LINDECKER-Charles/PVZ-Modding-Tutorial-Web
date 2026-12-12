namespace BoilerplateJWT.Infrastructure.Data
{
    /// <summary>
    /// Motif <c>LIKE</c>/<c>ILIKE</c> « contient » construit depuis une saisie libre. Les jokers
    /// <c>%</c> et <c>_</c> et le caractère d'échappement par défaut de PostgreSQL (<c>\</c>) sont
    /// échappés : la saisie est cherchée telle quelle (« _ » ne correspond plus à tout, un « \ »
    /// final ne fait plus échouer la requête), et sa longueur est bornée.
    /// </summary>
    public static class LikePattern
    {
        public const int MaxTermLength = 100;

        public static string Contains(string term)
        {
            string trimmed = term.Trim();
            if (trimmed.Length > MaxTermLength)
                trimmed = trimmed[..MaxTermLength];

            string escaped = trimmed
                .Replace(@"\", @"\\", StringComparison.Ordinal)
                .Replace("%", @"\%", StringComparison.Ordinal)
                .Replace("_", @"\_", StringComparison.Ordinal);
            return $"%{escaped}%";
        }
    }
}
