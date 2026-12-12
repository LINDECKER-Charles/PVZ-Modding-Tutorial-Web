using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Admin
{
    /// <summary>
    /// Tests d'<see cref="AdminModerationService"/> sur EF InMemory : agrégation lecture seule
    /// des messages / médias / conversations d'un utilisateur (vue RGPD modération). Vérifie le
    /// résolveur d'interlocuteur, la réécriture d'URL média (endpoint gaté pour les messages vs URL
    /// statique pour forum/tuto/avatar), la collecte multi-sources, le garde-fou de participation
    /// (non-participant -> null), et la pagination.
    /// </summary>
    public sealed class AdminModerationServiceTests : IDisposable
    {
        private const int Alice = 1;
        private const int Bob = 2;
        private const int Carol = 3;
        private static readonly ContentViewer AdminViewer = ContentViewer.Of(999, Roles.Admin);

        private readonly AppDbContext _db;
        private readonly AdminModerationService _service;
        private readonly string _webRoot;

        public AdminModerationServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"adminmod-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
            _db.Users.AddRange(NewUser(Alice, "alice"), NewUser(Bob, "bob"), NewUser(Carol, "carol"));
            _db.SaveChanges();
            _webRoot = Path.Combine(Path.GetTempPath(), $"adminmod-webroot-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_webRoot);
            _service = new AdminModerationService(
                _db, HttpContextWith("https", "host.test"), new FakeWebHostEnvironment(_webRoot));
        }

        private sealed class FakeWebHostEnvironment : IWebHostEnvironment
        {
            public FakeWebHostEnvironment(string webRoot)
            {
                WebRootPath = webRoot;
                ContentRootPath = webRoot;
            }

            public string EnvironmentName { get; set; } = "Development";
            public string ApplicationName { get; set; } = "test";
            public string WebRootPath { get; set; }
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; }
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }

        /// <summary>Crée un fichier (vide par défaut) sous le webroot temporaire et retourne son chemin relatif.</summary>
        private string SeedFile(string relativePath)
        {
            string fullPath = Path.Combine(_webRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllBytes(fullPath, new byte[] { 0x1 });
            return relativePath;
        }

        private static User NewUser(int id, string slug) => new()
        {
            Id = id, Email = $"{slug}@t", Slug = slug, Username = slug, Password = "x", Role = Roles.User
        };

        private static IHttpContextAccessor HttpContextWith(string scheme, string host)
        {
            DefaultHttpContext ctx = new();
            ctx.Request.Scheme = scheme;
            ctx.Request.Host = new HostString(host);
            return new HttpContextAccessor { HttpContext = ctx };
        }

        public void Dispose()
        {
            _db.Dispose();
            try { Directory.Delete(_webRoot, recursive: true); } catch { /* best effort */ }
            GC.SuppressFinalize(this);
        }

        private Conversation SeedConversation(int a, int b)
        {
            Conversation c = new()
            {
                ParticipantAId = Math.Min(a, b), ParticipantBId = Math.Max(a, b),
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
            };
            _db.Conversations.Add(c);
            _db.SaveChanges();
            return c;
        }

        private Message SeedTextMessage(int convId, int senderId, string body, DateTime createdAt)
        {
            Message m = new() { ConversationId = convId, SenderId = senderId, Type = MessageType.Text, Body = body, CreatedAt = createdAt };
            _db.Messages.Add(m);
            _db.SaveChanges();
            return m;
        }

        private Message SeedImageMessage(int convId, int senderId, string imageUrl, DateTime createdAt, string? srcset = null)
        {
            Message m = new() { ConversationId = convId, SenderId = senderId, Type = MessageType.Image, Body = "", ImageUrl = imageUrl, Srcset = srcset, CreatedAt = createdAt };
            _db.Messages.Add(m);
            _db.SaveChanges();
            return m;
        }

        // ---- GetUserMessages ----

        [Fact]
        public async Task GetUserMessages_OnlySent_WithOtherParticipant_AndGatedImageUrl()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            SeedTextMessage(conv.Id, Alice, "hi bob", DateTime.UtcNow.AddMinutes(-2));
            SeedTextMessage(conv.Id, Bob, "received - excluded", DateTime.UtcNow.AddMinutes(-1));
            SeedImageMessage(conv.Id, Alice, "uploads/messages/5/pic.webp", DateTime.UtcNow, srcset: "uploads/messages/5/pic.480.webp 480w");

            PagedResult<AdminUserMessageItem> page = await _service.GetUserMessages(Alice, 1, 20);

            Assert.Equal(2, page.Total); // seulement les messages envoyés par Alice
            AdminUserMessageItem image = page.Items.Single(i => i.Type == "image");
            // URL média réécrite vers l'endpoint gaté (jamais statique).
            Assert.Equal("https://host.test/api/messages/media/5/pic.webp", image.ImageUrl);
            Assert.Equal("https://host.test/api/messages/media/5/pic.480.webp 480w", image.Srcset);
            Assert.Equal(Bob, image.OtherParticipantId);
            Assert.Equal("bob", image.OtherParticipantUsername);
        }

        [Fact]
        public async Task GetUserMessages_Pagination()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            for (int i = 0; i < 5; i++)
                SeedTextMessage(conv.Id, Alice, $"m{i}", DateTime.UtcNow.AddSeconds(i));

            PagedResult<AdminUserMessageItem> page = await _service.GetUserMessages(Alice, 2, 2);
            Assert.Equal(5, page.Total);
            Assert.Equal(2, page.Items.Count);
        }

        // ---- GetUserMedia ----

        [Fact]
        public async Task GetUserMedia_AggregatesAllSources()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            SeedImageMessage(conv.Id, Alice, "uploads/messages/9/m.webp", DateTime.UtcNow);

            // Forum topic avec image embarquée dans le markdown.
            _db.Topics.Add(new Domain.Entities.Forum.Topic
            {
                Slug = "tp", Title = "T", Type = Domain.Entities.Forum.TopicType.Question,
                Status = Domain.Entities.Forum.TopicStatus.Published, Language = "en",
                BodyMarkdown = "![x](uploads/forum-media/a.png)", AuthorId = Alice,
                CreatedAt = DateTime.UtcNow, LastActivityAt = DateTime.UtcNow
            });
            _db.SaveChanges();

            // Avatar sous uploads/profile-pictures.
            User alice = await _db.Users.SingleAsync(u => u.Id == Alice);
            alice.PdpPath = "uploads/profile-pictures/alice.webp";
            await _db.SaveChangesAsync();

            PagedResult<AdminUserMediaItem> page = await _service.GetUserMedia(AdminViewer, Alice, 1, 50);

            Assert.Contains(page.Items, m => m.Source == AdminMediaSource.Message);
            Assert.Contains(page.Items, m => m.Source == AdminMediaSource.Forum && m.Url.Contains("uploads/forum-media/a.png"));
            Assert.Contains(page.Items, m => m.Source == AdminMediaSource.Avatar);

            // Chaque item expose son chemin de stockage relatif pour l'aperçu authentifié.
            Assert.Equal("uploads/messages/9/m.webp",
                page.Items.Single(m => m.Source == AdminMediaSource.Message).Path);
            Assert.Equal("uploads/forum-media/a.png",
                page.Items.Single(m => m.Source == AdminMediaSource.Forum).Path);
            Assert.Equal("uploads/profile-pictures/alice.webp",
                page.Items.Single(m => m.Source == AdminMediaSource.Avatar).Path);
        }

        [Fact]
        public async Task GetUserMedia_TutorialBlocks()
        {
            Module m = new() { Slug = "m", Title = "M", Language = "en", AuthorId = Alice, Status = ContentStatus.Draft, CreatedAt = DateTime.UtcNow };
            _db.Modules.Add(m);
            _db.SaveChanges();
            Lesson l = new() { ModuleId = m.Id, Slug = "l", Title = "L", BodyMarkdown = "b", Language = "en", AuthorId = Alice, Status = ContentStatus.Draft, CreatedAt = DateTime.UtcNow };
            _db.Lessons.Add(l);
            _db.SaveChanges();
            _db.ContentBlocks.Add(new ContentBlock
            {
                LessonId = l.Id, Order = 0, Type = ContentBlockType.Image,
                ImagesJson = "[\"uploads/lesson-media/b.png\"]"
            });
            _db.SaveChanges();

            PagedResult<AdminUserMediaItem> page = await _service.GetUserMedia(AdminViewer, Alice, 1, 50);
            Assert.Contains(page.Items, x => x.Source == AdminMediaSource.Tutorial && x.Url.Contains("uploads/lesson-media/b.png"));
        }

        [Fact]
        public async Task GetUserMedia_ModeratorBelowAdmin_DoesNotSeeDraftSources()
        {
            _db.Topics.Add(new Domain.Entities.Forum.Topic
            {
                Slug = "brouillon", Title = "Brouillon", Type = Domain.Entities.Forum.TopicType.Question,
                Status = Domain.Entities.Forum.TopicStatus.Draft, Language = "en",
                BodyMarkdown = "![x](uploads/forum-media/draft.png)", AuthorId = Alice,
                CreatedAt = DateTime.UtcNow, LastActivityAt = DateTime.UtcNow
            });
            Module m = new() { Slug = "m", Title = "M", Language = "en", AuthorId = Alice, Status = ContentStatus.Draft, CreatedAt = DateTime.UtcNow };
            _db.Modules.Add(m);
            _db.SaveChanges();
            Lesson l = new() { ModuleId = m.Id, Slug = "l", Title = "L", BodyMarkdown = "b", Language = "en", AuthorId = Alice, Status = ContentStatus.Draft, CreatedAt = DateTime.UtcNow };
            _db.Lessons.Add(l);
            _db.SaveChanges();
            _db.ContentBlocks.Add(new ContentBlock
            {
                LessonId = l.Id, Order = 0, Type = ContentBlockType.Image,
                ImagesJson = "[\"uploads/lesson-media/draft.png\"]"
            });
            _db.SaveChanges();

            PagedResult<AdminUserMediaItem> asModerator =
                await _service.GetUserMedia(ContentViewer.Of(Carol, Roles.Moderateur), Alice, 1, 50);
            PagedResult<AdminUserMediaItem> asAdmin = await _service.GetUserMedia(AdminViewer, Alice, 1, 50);

            Assert.DoesNotContain(asModerator.Items, x => x.Source is AdminMediaSource.Forum or AdminMediaSource.Tutorial);
            Assert.Contains(asAdmin.Items, x => x.Source == AdminMediaSource.Forum);
            Assert.Contains(asAdmin.Items, x => x.Source == AdminMediaSource.Tutorial);
        }

        [Fact]
        public async Task GetUserMedia_IgnoresPlaceholderAvatar()
        {
            // PdpPath par défaut (public/assets/...) : pas un upload -> exclu.
            PagedResult<AdminUserMediaItem> page = await _service.GetUserMedia(AdminViewer, Bob, 1, 50);
            Assert.DoesNotContain(page.Items, m => m.Source == AdminMediaSource.Avatar);
        }

        // ---- GetUserConversations ----

        [Fact]
        public async Task GetUserConversations_ReturnsOtherParticipant_Preview_AndCount()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            SeedTextMessage(conv.Id, Alice, "first", DateTime.UtcNow.AddMinutes(-1));
            SeedTextMessage(conv.Id, Bob, "last text", DateTime.UtcNow);
            conv.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            PagedResult<AdminUserConversationItem> page = await _service.GetUserConversations(Alice, 1, 20);

            AdminUserConversationItem item = Assert.Single(page.Items);
            Assert.Equal(Bob, item.OtherParticipantId);
            Assert.Equal("last text", item.LastMessageBody);
            Assert.Equal(2, item.MessageCount);
        }

        [Fact]
        public async Task GetUserConversations_ImageLastMessage_HasNullPreview()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            SeedImageMessage(conv.Id, Bob, "uploads/messages/1/x.webp", DateTime.UtcNow);
            conv.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            PagedResult<AdminUserConversationItem> page = await _service.GetUserConversations(Alice, 1, 20);
            Assert.Null(Assert.Single(page.Items).LastMessageBody); // image -> pas d'aperçu texte
        }

        // ---- GetConversationMessages ----

        [Fact]
        public async Task GetConversationMessages_NonParticipant_ReturnsNull()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            SeedTextMessage(conv.Id, Alice, "hi", DateTime.UtcNow);

            // Carol n'est pas participante : aucune révélation (null -> 404).
            Assert.Null(await _service.GetConversationMessages(Carol, conv.Id, 1, 20));
        }

        [Fact]
        public async Task GetConversationMessages_Participant_ReturnsFullThread_RecentFirst()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            SeedTextMessage(conv.Id, Alice, "older", DateTime.UtcNow.AddMinutes(-1));
            SeedTextMessage(conv.Id, Bob, "newer", DateTime.UtcNow);

            PagedResult<AdminConversationMessageItem>? page = await _service.GetConversationMessages(Alice, conv.Id, 1, 20);

            Assert.NotNull(page);
            Assert.Equal(2, page!.Total); // fil complet (envoyés + reçus)
            Assert.Equal("newer", page.Items[0].Body); // plus récent d'abord
            Assert.Equal(Bob, page.Items[0].SenderId);
        }

        [Fact]
        public async Task GetConversationMessages_ImageMessage_ExposesImagePath()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            SeedImageMessage(conv.Id, Bob, $"uploads/users/{Bob}/messages/{conv.Id}/x.webp", DateTime.UtcNow);

            PagedResult<AdminConversationMessageItem>? page = await _service.GetConversationMessages(Alice, conv.Id, 1, 20);

            AdminConversationMessageItem item = Assert.Single(page!.Items);
            Assert.Equal($"uploads/users/{Bob}/messages/{conv.Id}/x.webp", item.ImagePath);
        }

        // ---- ResolveUserMediaFileAsync ----

        [Fact]
        public async Task ResolveUserMediaFile_PublicForumImage_Resolves()
        {
            string path = SeedFile("uploads/forum-media/a.png");

            AdminUserMediaFile? file = await _service.ResolveUserMediaFileAsync(Alice, path);

            Assert.NotNull(file);
            Assert.Equal("image/png", file!.ContentType);
            Assert.True(File.Exists(file.PhysicalPath));
        }

        [Fact]
        public async Task ResolveUserMediaFile_UserScopedPublicCategories_Resolve()
        {
            // forum/lesson/avatar rangés par utilisateur : publics, y compris ceux d'un AUTRE
            // utilisateur (une image d'autrui peut être référencée dans les posts de l'inspecté).
            Assert.NotNull(await _service.ResolveUserMediaFileAsync(Alice, SeedFile($"uploads/users/{Alice}/forum/f.webp")));
            Assert.NotNull(await _service.ResolveUserMediaFileAsync(Alice, SeedFile($"uploads/users/{Bob}/lesson/l.jpg")));
            Assert.NotNull(await _service.ResolveUserMediaFileAsync(Alice, SeedFile($"uploads/users/{Alice}/avatar/a.webp")));
        }

        [Fact]
        public async Task ResolveUserMediaFile_MessageMedia_RequiresInspectedUserMembership()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            string path = SeedFile($"uploads/users/{Alice}/messages/{conv.Id}/m.webp");

            // Membres (expéditeur ET interlocuteur inspectés) : OK.
            Assert.NotNull(await _service.ResolveUserMediaFileAsync(Alice, path));
            Assert.NotNull(await _service.ResolveUserMediaFileAsync(Bob, path));
            // Carol n'est pas membre : refus même si le fichier existe.
            Assert.Null(await _service.ResolveUserMediaFileAsync(Carol, path));
        }

        [Fact]
        public async Task ResolveUserMediaFile_LegacyMessageMedia_RequiresMembership()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            string path = SeedFile($"uploads/messages/{conv.Id}/m.webp");

            Assert.NotNull(await _service.ResolveUserMediaFileAsync(Alice, path));
            Assert.Null(await _service.ResolveUserMediaFileAsync(Carol, path));
        }

        [Fact]
        public async Task ResolveUserMediaFile_MessageMedia_OwnerMustBeMember()
        {
            Conversation conv = SeedConversation(Alice, Bob);
            // Dossier rattaché à Carol (non-membre) : jamais servi, même pour un membre inspecté.
            string path = SeedFile($"uploads/users/{Carol}/messages/{conv.Id}/m.webp");

            Assert.Null(await _service.ResolveUserMediaFileAsync(Alice, path));
        }

        [Fact]
        public async Task ResolveUserMediaFile_RejectsTraversalDisallowedRootsAndNonImages()
        {
            SeedFile("appsettings.json");
            SeedFile("uploads/forum-media/notes.txt");

            // Traversal hors racine autorisée.
            Assert.Null(await _service.ResolveUserMediaFileAsync(Alice, "uploads/forum-media/../../appsettings.json"));
            // Racine hors catégories médias (fichier applicatif).
            Assert.Null(await _service.ResolveUserMediaFileAsync(Alice, "appsettings.json"));
            // Type non-image sous une racine autorisée.
            Assert.Null(await _service.ResolveUserMediaFileAsync(Alice, "uploads/forum-media/notes.txt"));
            // Fichier inexistant.
            Assert.Null(await _service.ResolveUserMediaFileAsync(Alice, "uploads/forum-media/missing.png"));
            // Entrées vides.
            Assert.Null(await _service.ResolveUserMediaFileAsync(Alice, null));
            Assert.Null(await _service.ResolveUserMediaFileAsync(Alice, "  "));
        }
    }
}
