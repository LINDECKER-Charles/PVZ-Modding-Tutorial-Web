using BoilerplateJWT.API_Layer.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers
{
    /// <summary>
    /// Traduction uniforme d'un <see cref="ServiceResult"/> en réponse HTTP, le corps restant le
    /// résultat lui-même : succès → 200, <see cref="ServiceErrorKind.NotFound"/> → 404 (ressource
    /// absente ou brouillon invisible pour l'appelant), <see cref="ServiceErrorKind.RateLimited"/>
    /// → 429, tout autre échec métier → 400.
    /// </summary>
    public static class ServiceResultHttpExtensions
    {
        public static IActionResult ToHttpResult(this ControllerBase controller, ServiceResult result) =>
            Map(controller, result, result.Success, result.ErrorKind);

        public static IActionResult ToHttpResult<T>(this ControllerBase controller, ServiceResult<T> result) =>
            Map(controller, result, result.Success, result.ErrorKind);

        private static IActionResult Map(ControllerBase controller, object body, bool success, ServiceErrorKind kind)
        {
            if (success)
                return controller.Ok(body);

            return kind switch
            {
                ServiceErrorKind.NotFound => controller.NotFound(body),
                ServiceErrorKind.RateLimited => controller.StatusCode(StatusCodes.Status429TooManyRequests, body),
                _ => controller.BadRequest(body)
            };
        }
    }
}
