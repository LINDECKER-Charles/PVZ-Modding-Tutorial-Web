using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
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
        /// <summary>Second contributeur : « autre modder » de la matrice de visibilité des brouillons.</summary>
        protected const int OtherModderId = 4;

        // Identités d'appelant (cf. ContentVisibility) : ModderId est l'auteur par défaut des contenus.
        protected static readonly ContentViewer Anon = ContentViewer.Anonymous;
        protected static readonly ContentViewer AsModder = ContentViewer.Of(ModderId, Roles.Moddeur);
        protected static readonly ContentViewer AsOtherModder = ContentViewer.Of(OtherModderId, Roles.Moddeur);
        protected static readonly ContentViewer AsAdmin = ContentViewer.Of(AdminId, Roles.Admin);
        protected static readonly ContentViewer AsUser = ContentViewer.Of(UserId, Roles.User);

        protected readonly AppDbContext Db;
        protected readonly ModuleService Modules;
        protected readonly LessonService Lessons;
        protected readonly ProgressService Progress;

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
            // Façade construite avec ses vrais collaborateurs : le versioning partage le même DbContext
            // (équivalent du scope DI requête) pour que SnapshotLesson soit commité par Update.
            ILessonVersioningService versioning = new LessonVersioningService(Db, audit);
            Lessons = new LessonService(Db, slugService, audit, new FakeTopicService(Db, slugService), new NoOpFileUploadService(), versioning);
            Progress = new ProgressService(Db);
        }

        private void SeedUsers()
        {
            Db.Users.AddRange(
                NewUser(ModderId, "modder", Roles.Moddeur),
                NewUser(AdminId, "admin", Roles.Admin),
                NewUser(UserId, "user", Roles.User),
                NewUser(OtherModderId, "other-modder", Roles.Moddeur));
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

        /// <summary>Upload no-op : les tests Tutoriel n'exercent pas le stockage physique des médias.</summary>
        private sealed class NoOpFileUploadService : IFileUploadService
        {
            public Task<string> UploadAsync(Microsoft.AspNetCore.Http.IFormFile file, string targetFolder, string[] allowedExtensions, long maxSizeBytes, string? fileName = null)
                => Task.FromResult(string.Empty);

            public Task DeleteAsync(string relativePath) => Task.CompletedTask;

            public Task DeleteWithDerivativesAsync(string relativePath) => Task.CompletedTask;

            public Task<string?> MoveWithDerivativesAsync(string sourceRelative, string destFolder) =>
                Task.FromResult<string?>($"{destFolder.TrimEnd('/')}/{System.IO.Path.GetFileName(sourceRelative)}");
        }

        /// <summary>
        /// Implémentation minimale d'<see cref="ITopicService"/> pour les tests Tutoriel :
        /// seul <c>Create</c> est exercé (rattachement d'une discussion). Persiste un topic
        /// réel avec un slug unique pour rester cohérent avec le reste du contexte.
        /// </summary>
        private sealed class FakeTopicService : ITopicService
        {
            private readonly AppDbContext _db;
            private readonly ISlugService _slug;

            public FakeTopicService(AppDbContext db, ISlugService slug)
            {
                _db = db;
                _slug = slug;
            }

            public async Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateTopicRequest req)
            {
                string slug = await _slug.GenerateUniqueTopicSlugAsync(req.Title);
                DateTime now = DateTime.UtcNow;
                Domain.Entities.Forum.Topic topic = new()
                {
                    Slug = slug,
                    Title = req.Title,
                    Type = req.Type,
                    Status = req.Publish ? TopicStatus.Published : TopicStatus.Draft,
                    BodyMarkdown = req.BodyMarkdown,
                    Language = req.Language ?? "en",
                    AuthorId = actorId,
                    CreatedAt = now,
                    LastActivityAt = now
                };
                _db.Topics.Add(topic);
                await _db.SaveChangesAsync();
                return ServiceResult<string>.Ok("Topic créé.", slug);
            }

            public Task<ServiceResult> Update(int actorId, string? actorRole, int topicId, UpdateTopicRequest req) => throw new NotSupportedException();
            public Task<ServiceResult> Delete(int actorId, string? actorRole, int topicId) => throw new NotSupportedException();
            public Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole) => throw new NotSupportedException();
            public Task<PagedResult<TopicListItem>> List(TopicQuery query, int? currentUserId) => throw new NotSupportedException();
            public Task<ServiceResult> Publish(int actorId, int topicId) => throw new NotSupportedException();
            public Task<ServiceResult> Pin(int topicId, bool pinned) => throw new NotSupportedException();
            public Task<ServiceResult> Lock(int topicId, bool locked) => throw new NotSupportedException();
            public Task<ServiceResult> AcceptAnswer(int actorId, string? actorRole, int topicId, int commentId) => throw new NotSupportedException();
            public Task IncrementView(string slug) => throw new NotSupportedException();
            public Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int topicId, string targetSlug) => throw new NotSupportedException();
            public Task<ServiceResult<BookmarkState>> ToggleBookmark(int actorId, string? actorRole, int topicId) => throw new NotSupportedException();
        }
    }
}
