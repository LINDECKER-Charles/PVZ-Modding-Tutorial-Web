using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Admin
{
    /// <summary>
    /// Test d'intégration de la migration des uploads vers le schéma par utilisateur (feature 40)
    /// sur un wwwroot temporaire réel + EF InMemory. Jeu de données mixte (avatar + forum + leçon +
    /// message + orphelins) : vérifie l'arbo finale, la réécriture des références, et l'idempotence
    /// (ré-exécution sans effet).
    /// </summary>
    public sealed class UploadMigrationServiceTests : IDisposable
    {
        private const int AuthorId = 1;
        private const int OtherId = 2;

        private readonly string _root;
        private readonly AppDbContext _db;
        private readonly UploadMigrationService _service;

        public UploadMigrationServiceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "pvzf-migration-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);

            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"migration-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);

            _service = new UploadMigrationService(_db, new FileUploadService(new FakeEnv(_root), new ImageDecodeGuard()), new FakeEnv(_root));
        }

        public void Dispose()
        {
            _db.Dispose();
            try { Directory.Delete(_root, recursive: true); } catch { /* best-effort */ }
        }

        [Fact]
        public async Task Migrate_MovesFiles_RewritesReferences_AndIsIdempotent()
        {
            // --- Seed disque (anciens dossiers par type) ---
            WriteFile("uploads/profile-pictures/1_pdp.webp");
            WriteFile("uploads/profile-pictures/1_pdp.png");        // brut
            WriteFile("uploads/profile-pictures/1_pdp.128.webp");   // dérivé
            WriteFile("uploads/profile-pictures/9_pdp.webp");        // orphelin (aucun user)
            WriteFile("uploads/forum-media/topicimg.png");
            WriteFile("uploads/forum-media/commentimg.png");
            WriteFile("uploads/forum-media/orphan.png");             // orphelin (non référencé)
            WriteFile("uploads/lesson-media/lessonimg.png");

            // --- Seed DB ---
            _db.Users.AddRange(
                NewUser(AuthorId, "author", "uploads/profile-pictures/1_pdp.webp"),
                NewUser(OtherId, "other", null));

            _db.Topics.Add(new Topic
            {
                Slug = "t1", Title = "T", Language = "fr", AuthorId = AuthorId,
                BodyMarkdown = "voir ![x](uploads/forum-media/topicimg.png) ici"
            });
            Module module = new()
            {
                Slug = "m1", Title = "M", Language = "fr", AuthorId = AuthorId,
                Lessons = new List<Lesson>
                {
                    new()
                    {
                        Slug = "l1", Title = "L", Language = "fr", BodyMarkdown = "", AuthorId = AuthorId,
                        ContentBlocks = new List<ContentBlock>
                        {
                            new()
                            {
                                Order = 0, Type = ContentBlockType.Image,
                                ImagesJson = "[{\"url\":\"uploads/lesson-media/lessonimg.png\",\"alt\":\"a\"}]"
                            }
                        }
                    }
                }
            };
            _db.Modules.Add(module);

            Conversation conv = new() { ParticipantAId = AuthorId, ParticipantBId = OtherId };
            _db.Conversations.Add(conv);
            await _db.SaveChangesAsync();

            _db.Comments.Add(new Comment
            {
                TopicId = (await _db.Topics.SingleAsync()).Id, AuthorId = AuthorId,
                BodyMarkdown = "réponse ![y](uploads/forum-media/commentimg.png)"
            });
            WriteFile($"uploads/messages/{conv.Id}/msgimg.webp");
            _db.Messages.Add(new Message
            {
                ConversationId = conv.Id, SenderId = AuthorId, Type = MessageType.Image, Body = "",
                ImageUrl = $"uploads/messages/{conv.Id}/msgimg.webp"
            });
            await _db.SaveChangesAsync();

            // --- Exécution ---
            UploadMigrationReport report = await _service.MigrateAsync();

            // --- Compteurs ---
            Assert.Empty(report.Errors);
            Assert.Equal(1, report.AvatarsMoved);
            Assert.Equal(2, report.ForumFilesMoved);
            Assert.Equal(1, report.LessonFilesMoved);
            Assert.Equal(1, report.MessageFilesMoved);
            Assert.Equal(5, report.ReferencesRewritten);
            Assert.Equal(2, report.OrphansMoved); // 9_pdp.webp + orphan.png

            // --- Références réécrites en base ---
            User author = await _db.Users.SingleAsync(u => u.Id == AuthorId);
            Assert.Equal("uploads/users/1/avatar/1_pdp.webp", author.PdpPath);

            Topic topic = await _db.Topics.SingleAsync();
            Assert.Contains("uploads/users/1/forum/topicimg.png", topic.BodyMarkdown);

            Comment comment = await _db.Comments.SingleAsync();
            Assert.Contains("uploads/users/1/forum/commentimg.png", comment.BodyMarkdown);

            ContentBlock block = await _db.ContentBlocks.SingleAsync();
            Assert.Contains("uploads/users/1/lesson/lessonimg.png", block.ImagesJson!);

            Message message = await _db.Messages.SingleAsync();
            Assert.Equal($"uploads/users/1/messages/{conv.Id}/msgimg.webp", message.ImageUrl);

            // --- Fichiers physiquement déplacés (avatar : original + brut + dérivé) ---
            Assert.True(Exists("uploads/users/1/avatar/1_pdp.webp"));
            Assert.True(Exists("uploads/users/1/avatar/1_pdp.png"));
            Assert.True(Exists("uploads/users/1/avatar/1_pdp.128.webp"));
            Assert.True(Exists("uploads/users/1/forum/topicimg.png"));
            Assert.True(Exists("uploads/users/1/forum/commentimg.png"));
            Assert.True(Exists("uploads/users/1/lesson/lessonimg.png"));
            Assert.True(Exists($"uploads/users/1/messages/{conv.Id}/msgimg.webp"));

            // --- Orphelins mis à l'écart (jamais supprimés) ---
            Assert.True(Exists("uploads/users/_orphans/profile-pictures/9_pdp.webp"));
            Assert.True(Exists("uploads/users/_orphans/forum-media/orphan.png"));

            // --- Anciens emplacements vidés ---
            Assert.False(Exists("uploads/profile-pictures/1_pdp.webp"));
            Assert.False(Exists("uploads/forum-media/topicimg.png"));

            // --- Idempotence : une ré-exécution ne fait rien ---
            UploadMigrationReport rerun = await _service.MigrateAsync();
            Assert.Empty(rerun.Errors);
            Assert.Equal(0, rerun.AvatarsMoved);
            Assert.Equal(0, rerun.ForumFilesMoved);
            Assert.Equal(0, rerun.LessonFilesMoved);
            Assert.Equal(0, rerun.MessageFilesMoved);
            Assert.Equal(0, rerun.ReferencesRewritten);
            Assert.Equal(0, rerun.OrphansMoved);
        }

        // ----------------------------- helpers -----------------------------

        private void WriteFile(string relative)
        {
            string full = Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, "x");
        }

        private bool Exists(string relative) =>
            File.Exists(Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar)));

        private static User NewUser(int id, string slug, string? pdp) => new()
        {
            Id = id, Email = $"{slug}@t.local", Slug = slug, Username = slug,
            Password = "x", Role = Roles.User, PdpPath = pdp
        };

        private sealed class FakeEnv : IWebHostEnvironment
        {
            public FakeEnv(string webRoot) { WebRootPath = webRoot; ContentRootPath = webRoot; }
            public string WebRootPath { get; set; }
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "tests";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; }
            public string EnvironmentName { get; set; } = "Development";
        }
    }
}
