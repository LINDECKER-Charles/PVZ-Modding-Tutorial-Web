using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Base de tests Tutoriel : contexte EF InMemory isolé par test, services réels
    /// (SlugService + audit no-op) et utilisateurs pré-amorcés pour les FK auteur.
    /// </summary>
    public abstract class TutorialTestBase : IDisposable
    {
        protected const int ModderId = 1;
        protected const int AdminId = 2;
        protected const int UserId = 3;

        protected readonly AppDbContext Db;
        protected readonly ModuleService Modules;
        protected readonly LessonService Lessons;

        protected TutorialTestBase()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"tutorial-tests-{Guid.NewGuid()}")
                .Options;

            Db = new AppDbContext(options);
            SeedUsers();

            ISlugService slugService = new SlugService(Db);
            IAuditLogger audit = new NoOpAuditLogger();

            Modules = new ModuleService(Db, slugService, audit);
            Lessons = new LessonService(Db, slugService, audit);
        }

        private void SeedUsers()
        {
            Db.Users.AddRange(
                NewUser(ModderId, "modder", Roles.Modder),
                NewUser(AdminId, "admin", Roles.Admin),
                NewUser(UserId, "user", Roles.User));
            Db.SaveChanges();
        }

        private static User NewUser(int id, string slug, string role) => new()
        {
            Id = id,
            Email = $"{slug}@test.local",
            Slug = slug,
            Username = slug,
            Password = "x",
            Role = role
        };

        public void Dispose()
        {
            Db.Dispose();
            GC.SuppressFinalize(this);
        }

        private sealed class NoOpAuditLogger : IAuditLogger
        {
            public Task LogAsync(string action, int? userId, string message) => Task.CompletedTask;
            public Task LogAsync(AuditLogEntry entry) => Task.CompletedTask;
        }
    }
}
