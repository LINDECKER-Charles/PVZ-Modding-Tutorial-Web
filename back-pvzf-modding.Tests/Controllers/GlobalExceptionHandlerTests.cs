using System.Text.Json;
using BoilerplateJWT.API_Layer.Errors;
using BoilerplateJWT.Infrastructure.Data.Roles;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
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

        /// <summary>Capture une exception réellement levée (point de levée renseigné).</summary>
        private static Exception Raised(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                return ex;
            }
            throw new Xunit.Sdk.XunitException("Aucune exception levée.");
        }

        [Fact]
        public async Task ArgumentException_RaisedByTheApplication_Maps400_ExposesMessage()
        {
            Exception ex = Raised(() => HexaToken.GenerateHexToken(3));

            (int status, ProblemDetails problem) = await Handle(ex);

            Assert.Equal(StatusCodes.Status400BadRequest, status);
            Assert.Equal("Bad Request", problem.Title);
            Assert.Equal("La longueur doit être paire (2 chars = 1 byte).", problem.Detail);
        }

        [Fact]
        public async Task InvalidOperationException_RaisedByTheApplication_Maps400_ExposesMessage()
        {
            Exception ex = Raised(() => BackupRoleProvisioner.Validate(new BackupRoleOptions { Name = "Bad Name" }));

            (int status, ProblemDetails problem) = await Handle(ex);

            Assert.Equal(StatusCodes.Status400BadRequest, status);
            Assert.StartsWith("Backup:Role:Name", problem.Detail);
        }

        [Fact]
        public async Task ArgumentException_RaisedByTheFramework_Maps400_WithoutItsMessage()
        {
            Exception ex = Raised(() => Enum.Parse<DayOfWeek>("internal-detail"));

            (int status, ProblemDetails problem) = await Handle(ex);

            Assert.Equal(StatusCodes.Status400BadRequest, status);
            Assert.Equal("Requête invalide.", problem.Detail);
        }

        [Fact]
        public async Task InvalidOperationException_RaisedByTheFramework_Maps500_WithoutItsMessage()
        {
            // Même famille que l'erreur EF « could not be translated », qui recopie l'arbre LINQ.
            Exception ex = Raised(() => Array.Empty<int>().First());

            (int status, ProblemDetails problem) = await Handle(ex);

            Assert.Equal(StatusCodes.Status500InternalServerError, status);
            Assert.Equal("Une erreur interne est survenue. Veuillez réessayer plus tard.", problem.Detail);
        }

        [Fact]
        public async Task NeverThrownException_IsTreatedAsFramework()
        {
            (int status, ProblemDetails problem) = await Handle(new InvalidOperationException("état illégal"));

            Assert.Equal(StatusCodes.Status500InternalServerError, status);
            Assert.DoesNotContain("illégal", problem.Detail!);
        }

        [Fact]
        public async Task BadHttpRequest_KeepsItsStatus()
        {
            (int status, ProblemDetails problem) = await Handle(
                new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge));

            Assert.Equal(StatusCodes.Status413PayloadTooLarge, status);
            Assert.Equal("Payload Too Large", problem.Title);
            Assert.Equal("Requête invalide.", problem.Detail);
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
