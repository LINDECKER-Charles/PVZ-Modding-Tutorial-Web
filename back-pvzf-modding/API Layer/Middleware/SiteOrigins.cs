namespace BoilerplateJWT.API_Layer.Middleware
{
    /// <summary>
    /// Origines du front autorisées à appeler l'API avec la session de l'utilisateur : source unique
    /// pour la politique CORS et le contrôle anti-CSRF (<see cref="SessionOriginGuardMiddleware"/>).
    /// Le front configuré (<c>App:BaseUrl</c>), plus, en Development uniquement, le serveur SSR local
    /// du build prod (mesures Lighthouse sur :4000).
    /// </summary>
    public sealed class SiteOrigins
    {
        private const string DefaultFrontOrigin = "http://localhost:4200";
        private const string LocalSsrOrigin = "http://localhost:4000";

        private readonly HashSet<string> _normalized;

        public SiteOrigins(IEnumerable<string> origins)
        {
            All = origins.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim().TrimEnd('/')).ToArray();
            _normalized = new HashSet<string>(
                All.Select(Normalize).OfType<string>(), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Origines telles que configurées (sans « / » final), pour <c>WithOrigins</c>.</summary>
        public IReadOnlyList<string> All { get; }

        public static SiteOrigins FromConfiguration(IConfiguration configuration, IHostEnvironment env)
        {
            List<string> origins = [configuration["App:BaseUrl"] ?? DefaultFrontOrigin];
            if (env.IsDevelopment())
                origins.Add(LocalSsrOrigin);
            return new SiteOrigins(origins);
        }

        /// <summary>Vrai si <paramref name="url"/> (en-tête Origin ou URL complète du Referer) est une origine autorisée.</summary>
        public bool Allows(string? url) => Normalize(url) is string origin && _normalized.Contains(origin);

        /// <summary><c>scheme://hôte[:port]</c> d'une URL absolue http(s), port par défaut omis ; sinon null.</summary>
        private static string? Normalize(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)
                || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return null;
            return uri.GetLeftPart(UriPartial.Authority);
        }
    }
}
