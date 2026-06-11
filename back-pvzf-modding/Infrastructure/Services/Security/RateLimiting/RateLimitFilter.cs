using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Hosting;

namespace BoilerplateJWT.Infrastructure.Services.Security.RateLimiting
{
    public class RateLimitFilter : IAsyncActionFilter
    {
        /// <summary>
        /// En Development les suites E2E rejouent les memes endpoints en boucle :
        /// on assouplit le plafond (x10) sans toucher a la configuration prod.
        /// </summary>
        internal const int DevelopmentMultiplier = 10;

        private readonly IRateLimiter _rateLimiter;
        private readonly int _max;
        private readonly TimeSpan _window;

        public RateLimitFilter(IRateLimiter rateLimiter, IHostEnvironment environment, int max, TimeSpan window)
        {
            _rateLimiter = rateLimiter;
            _max = environment.IsDevelopment() ? max * DevelopmentMultiplier : max;
            _window = window;
        }

        public async Task OnActionExecutionAsync(
            ActionExecutingContext context,
            ActionExecutionDelegate next)
        {
            HttpContext http = context.HttpContext;

            string ip = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            string path = http.Request.Path;

            // Si l'utilisateur est authentifié on ajoute son id au bucket,
            // sinon un attaquant qui tournerait d'IP en IP contournerait le plafond.
            string? userId = http.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            string subject = string.IsNullOrEmpty(userId) ? $"ip:{ip}" : $"uid:{userId}";

            string key = $"rl:{subject}:{path}";

            if (!_rateLimiter.IsAllowed(key, _max, _window))
            {
                context.Result = new StatusCodeResult(429);
                return;
            }

            await next();
        }
    }

}
