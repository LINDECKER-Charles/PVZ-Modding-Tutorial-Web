using System.Reflection;
using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using BoilerplateJWT.Infrastructure.Services.External.Logger;

namespace BoilerplateJWT.API_Layer.Errors
{
    /// <summary>
    /// Handler d'exceptions global (<see cref="IExceptionHandler"/>, .NET 8+).
    /// Normalise toute exception non gérée en <see cref="ProblemDetails"/> JSON
    /// (RFC 7807) et remplace les try/catch dispersés des controllers.
    ///
    /// Mapping :
    /// <list type="bullet">
    ///   <item><see cref="BadHttpRequestException"/> → son statut (413 corps trop gros…)</item>
    ///   <item><see cref="UnauthorizedAccessException"/> → 401</item>
    ///   <item><see cref="ArgumentException"/> / <see cref="InvalidOperationException"/> levée par
    ///   l'application → 400, message métier exposé</item>
    ///   <item><see cref="ArgumentException"/> levée par le framework → 400, message générique</item>
    ///   <item><see cref="PaymentsUnavailableException"/> → 503 (configuration Stripe absente)</item>
    ///   <item>défaut (dont <see cref="InvalidOperationException"/> du framework) → 500</item>
    /// </list>
    ///
    /// Seul un message levé par le code de l'application est relayé : celui d'une exception du
    /// framework décrit l'implémentation (EF recopie l'arbre LINQ d'une requête non traduisible,
    /// avec entités et colonnes) et signale un bug serveur, pas une saisie invalide.
    /// L'exception complète est systématiquement loggée.
    /// </summary>
    public sealed class GlobalExceptionHandler : IExceptionHandler
    {
        private const string GenericServerErrorDetail =
            "Une erreur interne est survenue. Veuillez réessayer plus tard.";

        private const string GenericBadRequestDetail = "Requête invalide.";

        private static readonly Assembly ApplicationAssembly = typeof(GlobalExceptionHandler).Assembly;

        private readonly ILogger<GlobalExceptionHandler> _logger;

        public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
        {
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            (int status, string title, string detail) = Map(exception);

            if (status >= StatusCodes.Status500InternalServerError)
                _logger.LogError(exception, "Unhandled exception ({Status}) on {Method} {Path}",
                    status, httpContext.Request.Method, LogRedaction.Path(httpContext.Request.Path.Value));
            else
                _logger.LogWarning(exception, "Handled exception ({Status}) on {Method} {Path}: {Message}",
                    status, httpContext.Request.Method, LogRedaction.Path(httpContext.Request.Path.Value), exception.Message);

            var problem = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path
            };

            httpContext.Response.StatusCode = status;
            await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);

            return true;
        }

        /// <summary>
        /// Vrai si l'exception a été levée par le code de l'application (point de levée d'origine,
        /// conservé par <c>throw;</c>). Une exception jamais levée ou sans métadonnées compte pour
        /// le framework : défaut fermé, le message n'est pas relayé.
        /// </summary>
        internal static bool IsRaisedByApplication(Exception exception) =>
            exception.TargetSite?.DeclaringType?.Assembly == ApplicationAssembly;

        private static (int Status, string Title, string Detail) Map(Exception exception) => exception switch
        {
            BadHttpRequestException bad => (
                bad.StatusCode,
                ReasonPhrases.GetReasonPhrase(bad.StatusCode),
                GenericBadRequestDetail),

            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "Authentification requise."),

            PaymentsUnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                "Les dons sont momentanément indisponibles."),

            ArgumentException or InvalidOperationException when IsRaisedByApplication(exception) => (
                StatusCodes.Status400BadRequest,
                "Bad Request",
                exception.Message),

            ArgumentException => (
                StatusCodes.Status400BadRequest,
                "Bad Request",
                GenericBadRequestDetail),

            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                GenericServerErrorDetail)
        };
    }
}
