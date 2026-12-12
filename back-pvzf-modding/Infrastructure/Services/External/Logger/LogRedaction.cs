using System.Text.RegularExpressions;
using Serilog;
using Serilog.Events;

namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    /// <summary>
    /// Garde les paramètres sensibles hors des journaux applicatifs. Les jetons de vérification
    /// (<c>?token=</c>), les e-mails (<c>?email=</c>, <c>/api/admin/{email}</c>), les jetons de
    /// connexion SignalR (<c>?id=</c>) voyagent dans l'URL ; or l'hébergement ASP.NET Core journalise
    /// l'URL complète, chaîne de requête comprise (« Request starting … »), et MVC les valeurs de
    /// route, au niveau Information. Ces catégories sont donc relevées à Warning, et les chemins
    /// cités par le code applicatif passent par <see cref="Path(string?)"/>.
    /// </summary>
    public static partial class LogRedaction
    {
        /// <summary>Catégories qui journalisent URL, chaîne de requête ou valeurs de route sous Warning.</summary>
        public static readonly IReadOnlyList<string> UrlLoggingCategories =
        [
            "Microsoft.AspNetCore",
            "System.Net.Http.HttpClient",
        ];

        /// <summary>Journal Serilog de production : console (collecteur de l'hôte) et fichier roulant.</summary>
        public static LoggerConfiguration ConfigureProduction(LoggerConfiguration configuration, string filePath)
        {
            configuration.MinimumLevel.Information();
            foreach (string category in UrlLoggingCategories)
                configuration.MinimumLevel.Override(category, LogEventLevel.Warning);

            return configuration
                .WriteTo.Console()
                .WriteTo.File(filePath, rollingInterval: RollingInterval.Day);
        }

        /// <summary>Même relèvement pour le journal Microsoft.Extensions.Logging (hors Serilog).</summary>
        public static ILoggingBuilder Apply(ILoggingBuilder logging)
        {
            foreach (string category in UrlLoggingCategories)
                logging.AddFilter(category, LogLevel.Warning);
            return logging;
        }

        /// <summary>Chemin journalisable : segments porteurs d'un e-mail masqués, jamais de chaîne de requête.</summary>
        public static string Path(string? path) =>
            string.IsNullOrEmpty(path) ? string.Empty : EmailSegment().Replace(path, "{email}");

        [GeneratedRegex(@"[^/]*(?:@|%40)[^/]*", RegexOptions.IgnoreCase)]
        private static partial Regex EmailSegment();
    }
}
