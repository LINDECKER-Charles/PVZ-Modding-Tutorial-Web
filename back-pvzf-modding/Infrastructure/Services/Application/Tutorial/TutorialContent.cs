using BoilerplateJWT.Domain.Authorization;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Constantes, gardes de rôle et helpers partagés par les services Tutoriel.
    /// </summary>
    internal static class TutorialContent
    {
        public const int TitleMinLength = 3;
        public const int ModuleTitleMaxLength = 150;
        public const int LessonTitleMaxLength = 160;
        public const int ModuleSummaryMaxLength = 500;
        public const int LessonSummaryMaxLength = 300;
        public const int BodyMaxLength = 80_000;
        public const int WordsPerMinute = 200;

        /// <summary>Création / édition / réordonnancement / publication : rang ≥ MODDER.</summary>
        public static bool CanContribute(string? role) =>
            Roles.Rank(role) >= Roles.Rank(Roles.Modder);

        /// <summary>Suppression : rang ≥ ADMIN.</summary>
        public static bool CanDelete(string? role) =>
            Roles.Rank(role) >= Roles.Rank(Roles.Admin);

        /// <summary>Estimation simple de la durée de lecture (≥ 1 min).</summary>
        public static int EstimateReadingMinutes(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return 1;

            int words = body.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries).Length;

            return Math.Max(1, (int)Math.Ceiling(words / (double)WordsPerMinute));
        }
    }
}
