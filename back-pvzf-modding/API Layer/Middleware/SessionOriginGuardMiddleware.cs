using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;

namespace BoilerplateJWT.API_Layer.Middleware
{
    /// <summary>
    /// Anti-CSRF des requêtes authentifiées par cookie de session : toute requête mutante
    /// (POST, PUT, PATCH, DELETE) qui porte un cookie de session, et toute requête vers les hubs
    /// SignalR (dont l'upgrade WebSocket, en GET, que SameSite ne couvre pas entre sous-domaines),
    /// doit venir d'une origine du site. L'origine est lue dans <c>Origin</c>, à défaut dans
    /// <c>Referer</c> ; sans l'un ni l'autre, la requête est refusée (fail-closed).
    /// <para>
    /// Hors périmètre, sans cookie de session : le webhook Stripe (serveur à serveur), le point
    /// d'accès MCP (jeton Bearer, contrôlé en amont par sa passerelle), le SSR (qui ne relaie
    /// jamais les cookies du visiteur).
    /// </para>
    /// </summary>
    public sealed class SessionOriginGuardMiddleware
    {
        private static readonly PathString HubsPath = new("/api/hubs");

        private readonly RequestDelegate _next;
        private readonly SiteOrigins _origins;
        private readonly ILogger<SessionOriginGuardMiddleware> _logger;
        private readonly string _accessCookie;
        private readonly string _refreshCookie;

        public SessionOriginGuardMiddleware(
            RequestDelegate next, SiteOrigins origins, IHostEnvironment env, ILogger<SessionOriginGuardMiddleware> logger)
        {
            _next = next;
            _origins = origins;
            _logger = logger;
            _accessCookie = AuthCookieNames.AccessToken(env);
            _refreshCookie = AuthCookieNames.RefreshToken(env);
        }

        public async Task InvokeAsync(HttpContext context)
        {
            HttpRequest request = context.Request;
            if (!RequiresCheck(request) || IsFromSite(request))
            {
                await _next(context);
                return;
            }

            _logger.LogWarning(
                "Requête {Method} {Path} avec cookie de session refusée : origine absente ou étrangère au site.",
                request.Method, LogRedaction.Path(request.Path.Value));
            await Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Origine de la requête refusée.")
                .ExecuteAsync(context);
        }

        // Le point d'accès MCP n'authentifie jamais par cookie (sa passerelle l'ignore) : un cookie
        // de session présent par accident n'y confère aucun droit, rien à protéger.
        private bool RequiresCheck(HttpRequest request) =>
            HasSessionCookie(request)
            && !request.Path.StartsWithSegments(McpOptions.EndpointPath, StringComparison.OrdinalIgnoreCase)
            && (request.Path.StartsWithSegments(HubsPath) || IsUnsafe(request.Method));

        private bool HasSessionCookie(HttpRequest request) =>
            request.Cookies.ContainsKey(_accessCookie) || request.Cookies.ContainsKey(_refreshCookie);

        private static bool IsUnsafe(string method) =>
            !(HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method));

        private bool IsFromSite(HttpRequest request)
        {
            string? origin = request.Headers.Origin;
            if (!string.IsNullOrEmpty(origin))
                return _origins.Allows(origin);

            return _origins.Allows(request.Headers.Referer);
        }
    }
}
