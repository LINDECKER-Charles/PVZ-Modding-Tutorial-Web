using System.Text.Json;
using BoilerplateJWT.API_Layer.Errors;
using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers
{
    /// <summary>
    /// Couvre <see cref="GlobalExceptionHandler"/> : mapping exception -> statut + ProblemDetails
    /// RFC 7807, exposition du message métier en 4xx, message générique (pas de fuite) en 5xx.
    /// </summary>
    public sealed class GlobalExceptionHandlerTests
    {
        private static async Task<(int status, ProblemDetails problem)> Handle(Exception ex)
        {
            GlobalExceptionHandler handler = new(NullLogger<GlobalExceptionHandler>.Instance);

            DefaultHttpContext ctx = new();
            ctx.Request.Method = "POST";
            ctx.Request.Path = "/api/foo";
            MemoryStream body = new();
            ctx.Response.Body = body;

            bool handled = await handler.TryHandleAsync(ctx, ex, CancellationToken.None);
            Assert.True(handled);

            body.Position = 0;
            ProblemDetails problem = (await JsonSerializer.DeserializeAsync<ProblemDetails>(
                body, new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
            return (ctx.Response.StatusCode, problem);
        }

        [Fact]
        public async Task Unauthorized_Maps401()
        {
            (int status, ProblemDetails problem) = await Handle(new UnauthorizedAccessException("nope"));

            Assert.Equal(StatusCodes.Status401Unauthorized, status);
            Assert.Equal(401, problem.Status);
            Assert.Equal("Unauthorized", problem.Title);
            Assert.Equal("Authentification requise.", problem.Detail);
            Assert.Equal("/api/foo", problem.Instance);
        }

        [Fact]
        public async Task ArgumentException_Maps400_ExposesMessage()
        {
            (int status, ProblemDetails problem) = await Handle(new ArgumentException("champ invalide"));

            Assert.Equal(StatusCodes.Status400BadRequest, status);
            Assert.Equal("Bad Request", problem.Title);
            Assert.Equal("champ invalide", problem.Detail);
        }

        [Fact]
        public async Task InvalidOperationException_Maps400_ExposesMessage()
        {
            (int status, ProblemDetails problem) = await Handle(new InvalidOperationException("état illégal"));

            Assert.Equal(StatusCodes.Status400BadRequest, status);
            Assert.Equal("état illégal", problem.Detail);
        }

        [Fact]
        public async Task PaymentsUnavailable_Maps503_WithoutSettingName()
        {
            (int status, ProblemDetails problem) = await Handle(new PaymentsUnavailableException("Stripe:SecretKey"));

            Assert.Equal(StatusCodes.Status503ServiceUnavailable, status);
            Assert.Equal("Service Unavailable", problem.Title);
            Assert.DoesNotContain("Stripe", problem.Detail!);
        }

        [Fact]
        public async Task UnknownException_Maps500_GenericDetail_NoLeak()
        {
            (int status, ProblemDetails problem) = await Handle(new Exception("secret stack detail"));

            Assert.Equal(StatusCodes.Status500InternalServerError, status);
            Assert.Equal("Internal Server Error", problem.Title);
            Assert.DoesNotContain("secret", problem.Detail!);
            Assert.Equal("Une erreur interne est survenue. Veuillez réessayer plus tard.", problem.Detail);
        }
    }
}
