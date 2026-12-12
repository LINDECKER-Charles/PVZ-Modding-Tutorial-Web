using System.Net;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Tests.Mcp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    /// <summary>
    /// Rôle et statut relus en base à chaque requête (pipeline HTTP réel) : un jeton d'accès émis
    /// avant une rétrogradation, un gel ou une suppression ne conserve pas ses droits jusqu'à
    /// son expiration. Couvre les contrôles par attribut ET les contrôles de rôle faits en service.
    /// </summary>
    public sealed class AccountStatePipelineTests : IDisposable
    {
        private const string DraftSlug = "brouillon-tiers";

        private readonly McpApiFactory _factory = new();
        private readonly HttpClient _http;

        public AccountStatePipelineTests()
        {
            _http = _factory.CreateClient();
        }

        public void Dispose()
        {
            _http.Dispose();
            _factory.Dispose();
        }

        [Fact]
        public async Task Demoted_admin_loses_admin_endpoints_immediately()
        {
            User admin = await _factory.SeedUserAsync(10, Roles.Admin);
            string jwt = _factory.SessionJwtFor(admin);
            Assert.Equal(HttpStatusCode.OK, (await GetAsync("/api/admin/mcp/config", jwt)).StatusCode);

            await SetRoleAsync(admin.Id, Roles.User);

            Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync("/api/admin/mcp/config", jwt)).StatusCode);
        }

        [Fact]
        public async Task Demoted_admin_loses_service_level_privileges_too()
        {
            // Endpoint anonyme dont la visibilité dépend du rôle lu par le service (ContentViewer).
            User admin = await _factory.SeedUserAsync(11, Roles.Admin);
            await SeedThirdPartyDraftAsync(authorId: 12);
            string jwt = _factory.SessionJwtFor(admin);
            Assert.Equal(HttpStatusCode.OK, (await GetAsync($"/api/tutorial/lessons/{DraftSlug}", jwt)).StatusCode);

            await SetRoleAsync(admin.Id, Roles.User);

            Assert.Equal(HttpStatusCode.NotFound, (await GetAsync($"/api/tutorial/lessons/{DraftSlug}", jwt)).StatusCode);
        }

        [Fact]
        public async Task Frozen_or_banned_account_is_rejected_with_a_still_valid_token()
        {
            User user = await _factory.SeedUserAsync(13, Roles.Moddeur);
            string jwt = _factory.SessionJwtFor(user);
            Assert.Equal(HttpStatusCode.OK, (await GetAsync("/api/user", jwt)).StatusCode);

            await SetRoleAsync(user.Id, Roles.Banned);

            Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/api/user", jwt)).StatusCode);
        }

        [Fact]
        public async Task Deleted_account_is_rejected_with_a_still_valid_token()
        {
            User user = await _factory.SeedUserAsync(14, Roles.User);
            string jwt = _factory.SessionJwtFor(user);

            await _factory.WithDbAsync(async db =>
            {
                db.Users.Remove(await db.Users.SingleAsync(u => u.Id == user.Id));
                await db.SaveChangesAsync();
            });

            Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/api/user", jwt)).StatusCode);
        }

        [Fact]
        public async Task Cache_serves_recent_state_until_evicted()
        {
            await _factory.SeedUserAsync(15, Roles.Moderateur);
            await _factory.WithDbAsync(async db =>
            {
                AccountStateCache cache = new(db, new MemoryCache(new MemoryCacheOptions()));
                Assert.Equal(Roles.Moderateur, (await cache.GetAsync(15))!.Role);

                (await db.Users.SingleAsync(u => u.Id == 15)).Role = Roles.User;
                await db.SaveChangesAsync();
                Assert.Equal(Roles.Moderateur, (await cache.GetAsync(15))!.Role); // fenêtre bornée à Lifetime

                cache.Evict(15);
                Assert.Equal(Roles.User, (await cache.GetAsync(15))!.Role);
                Assert.Null(await cache.GetAsync(999));
            });
        }

        private Task<HttpResponseMessage> GetAsync(string path, string jwt)
        {
            HttpRequestMessage request = new(HttpMethod.Get, path);
            request.Headers.Add("Cookie", _factory.SessionCookie(jwt));
            return _http.SendAsync(request);
        }

        private async Task SetRoleAsync(int userId, string role)
        {
            await _factory.WithDbAsync(async db =>
            {
                (await db.Users.SingleAsync(u => u.Id == userId)).Role = role;
                await db.SaveChangesAsync();
            });
            // Simule l'éviction faite par le révocateur : le test porte sur la relecture en base,
            // pas sur la fenêtre de cache (couverte par Cache_serves_recent_state_until_evicted).
            using IServiceScope scope = _factory.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<IAccountStateCache>().Evict(userId);
        }

        private async Task SeedThirdPartyDraftAsync(int authorId)
        {
            await _factory.SeedUserAsync(authorId, Roles.Moddeur);
            await _factory.WithDbAsync(async (AppDbContext db) =>
            {
                Module module = new()
                {
                    Slug = "module-tiers", Title = "Module tiers", Language = "fr",
                    AuthorId = authorId, Status = ContentStatus.Published,
                };
                db.Modules.Add(module);
                await db.SaveChangesAsync();
                db.Lessons.Add(new Lesson
                {
                    ModuleId = module.Id, Slug = DraftSlug, Title = "Brouillon", Language = "fr",
                    BodyMarkdown = "texte", AuthorId = authorId, Status = ContentStatus.Draft,
                });
                await db.SaveChangesAsync();
            });
        }
    }
}
