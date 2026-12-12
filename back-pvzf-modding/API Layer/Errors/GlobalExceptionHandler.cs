using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace BoilerplateJWT.API_Layer.Errors
{
    /// <summary>
    /// Handler d'exceptions global (<see cref="IExceptionHandler"/>, .NET 8+).
    /// Normalise toute exception non gérée en <see cref="ProblemDetails"/> JSON
    /// (RFC 7807) et remplace les try/catch dispersés des controllers.
    ///
    /// Mapping :
    /// <list type="bullet">
    ///   <item><see cref="UnauthorizedAccessException"/> → 401</item>
    ///   <item><see cref="ArgumentException"/> / <see cref="InvalidOperationException"/> → 400</item>
    ///   <item><see cref="PaymentsUnavailableException"/> → 503 (configuration Stripe absente)</item>
    ///   <item>défaut → 500</item>
    /// </list>
    ///
    /// En 4xx le message métier (<c>ex.Message</c>) est exposé ; en 5xx un message
    /// générique est renvoyé pour ne pas fuiter de détails d'implémentation.
    /// L'exception complète est systématiquement loggée.
    /// </summary>
    public sealed class GlobalExceptionHandler : IExceptionHandler
    {
        private const string GenericServerErrorDetail =
            "Une erreur interne est survenue. Veuillez réessayer plus tard.";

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
                    status, httpContext.Request.Method, httpContext.Request.Path);
            else
                _logger.LogWarning(exception, "Handled exception ({Status}) on {Method} {Path}: {Message}",
                    status, httpContext.Request.Method, httpContext.Request.Path, exception.Message);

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

        private static (int Status, string Title, string Detail) Map(Exception exception) => exception switch
        {
            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "Authentification requise."),

            PaymentsUnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                "Les dons sont momentanément indisponibles."),

            ArgumentException or InvalidOperationException => (
                StatusCodes.Status400BadRequest,
                "Bad Request",
                exception.Message),

            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                GenericServerErrorDetail)
        };
    }
}
