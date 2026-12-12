using BoilerplateJWT.API_Layer.Controllers;
using BoilerplateJWT.API_Layer.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers
{
    public class ServiceResultHttpExtensionsTests
    {
        private sealed class Probe : ControllerBase;

        [Fact]
        public void Maps_Success_NotFound_RateLimited_And_Generic()
        {
            Probe c = new();

            Assert.IsType<OkObjectResult>(c.ToHttpResult(ServiceResult.Ok("ok")));
            Assert.IsType<NotFoundObjectResult>(c.ToHttpResult(ServiceResult.NotFound("absent")));
            Assert.IsType<NotFoundObjectResult>(c.ToHttpResult(ServiceResult<int>.NotFound("absent")));
            Assert.IsType<BadRequestObjectResult>(c.ToHttpResult(ServiceResult.Fail("non")));

            ObjectResult throttled = Assert.IsType<ObjectResult>(
                c.ToHttpResult(ServiceResult.Fail("vite", ServiceErrorKind.RateLimited)));
            Assert.Equal(StatusCodes.Status429TooManyRequests, throttled.StatusCode);
        }
    }
}
