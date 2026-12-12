using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Moderation;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Moderation
{
    /// <summary>
    /// Tests ModerationService sur EF InMemory : hiérarchie (CanActOn), gel/dégel, masquage
    /// topic/commentaire, motif obligatoire, projection masquée selon viewerRole, audit et
    /// notifications émis. Cf. feature 05.
    /// </summary>
    public class ModerationServiceTests : IDisposable
    {
        private const int ModderId = 1;
        private const int AdminId = 2;
        private const int UserId = 3;
        private const int OtherModderId = 4;

        private readonly AppDbContext _db;
        private readonly RecordingAuditLogger _audit = new();
        private readonly RecordingNotificationService _notifications = new();
        private readonly RecordingRefreshService _refresh;
        private readonly ModerationService _service;

        public ModerationServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"moderation-tests-{Guid.NewGuid()}")
                .Options;

            _db = new AppDbContext(options);
            SeedUsers();
            _refresh = new RecordingRefreshService(_db);
            _service = new ModerationService(_db, _audit, _notifications, _refresh);
        }

        private void SeedUsers()
        {
            _db.Users.AddRange(
                NewUser(ModderId, "modder", Roles.Moderateur),
                NewUser(AdminId, "admin", Roles.Admin),
                NewUser(UserId, "user", Roles.User),
                NewUser(OtherModderId, "modder2", Roles.Moderateur));
            _db.SaveChanges();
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

        private int SeedTopic(int authorId)
        {
            Topic topic = new()
            {
                Slug = $"topic-{Guid.NewGuid():N}",
                Title = "Titre",
                Type = TopicType.Question,
                Status = TopicStatus.Published,
                Language = "en",
                BodyMarkdown = "corps du topic",
                AuthorId = authorId,
                CreatedAt = DateTime.UtcNow,
                LastActivityAt = DateTime.UtcNow
            };
            _db.Topics.Add(topic);
            _db.SaveChanges();
            return topic.Id;
        }

        private int SeedComment(int topicId, int authorId)
        {
            Comment comment = new()
            {
                TopicId = topicId,
                AuthorId = authorId,
                BodyMarkdown = "corps du commentaire",
                CreatedAt = DateTime.UtcNow
            };
            _db.Comments.Add(comment);
            _db.SaveChanges();
            return comment.Id;
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        // ----------------------------- Gel -----------------------------

        [Fact]
        public async Task Freeze_RefusedWhenActorDoesNotOutrankTarget()
        {
            // MODDER ne peut pas geler un ADMIN.
            ServiceResult result = await _service.FreezeUser(ModderId, Roles.Moderateur, AdminId, "motif");

            Assert.False(result.Success);
            Assert.Equal(ModerationService.ForbiddenMessage, result.Message);

            User admin = await _db.Users.SingleAsync(u => u.Id == AdminId);
            Assert.Equal(Roles.Admin, admin.Role); // inchangé
        }

        [Fact]
        public async Task Freeze_RefusedOnPeer()
        {
            // MODDER ne peut pas geler un autre MODDER (rang égal).
            ServiceResult result = await _service.FreezeUser(ModderId, Roles.Moderateur, OtherModderId, "motif");
            Assert.False(result.Success);
            Assert.Equal(ModerationService.ForbiddenMessage, result.Message);
        }

        [Fact]
        public async Task Freeze_RequiresReason()
        {
            ServiceResult result = await _service.FreezeUser(ModderId, Roles.Moderateur, UserId, "   ");
            Assert.False(result.Success);

            User user = await _db.Users.SingleAsync(u => u.Id == UserId);
            Assert.Equal(Roles.User, user.Role);
        }

        [Fact]
        public async Task Freeze_SetsBanned_StoresPreviousRole_RevokesTokens_AuditsAndNotifies()
        {
            _db.RefreshTokens.AddRange(
                new RefreshToken { Token = "t1", ExpiresAt = DateTime.UtcNow.AddDays(7), UserId = UserId },
                new RefreshToken { Token = "t2", ExpiresAt = DateTime.UtcNow.AddDays(7), UserId = UserId });
            await _db.SaveChangesAsync();

            ServiceResult result = await _service.FreezeUser(ModderId, Roles.Moderateur, UserId, "spam");

            Assert.True(result.Success);

            User user = await _db.Users.SingleAsync(u => u.Id == UserId);
            Assert.Equal(Roles.Banned, user.Role);
            Assert.Equal(Roles.User, user.PreviousRole);
            Assert.NotNull(user.FrozenAt);
            Assert.Equal("spam", user.FrozenReason);

            Assert.Equal(0, await _db.RefreshTokens.CountAsync(rt => rt.UserId == UserId));
            Assert.Contains(UserId, _refresh.RevokedUserIds);

            Assert.Contains(_audit.Entries, e => e.action == "ADMIN_USER_FROZEN");
            Assert.Contains(_notifications.Created,
                n => n.userId == UserId && n.type == NotificationTypes.AccountFrozen);
        }

        [Fact]
        public async Task Freeze_AlreadyFrozen_Fails()
        {
            await _service.FreezeUser(AdminId, Roles.Admin, UserId, "x");
            ServiceResult second = await _service.FreezeUser(AdminId, Roles.Admin, UserId, "y");
            Assert.False(second.Success);
        }

        [Fact]
        public async Task Unfreeze_RestoresPreviousRole_ClearsState_AuditsAndNotifies()
        {
            // Cible un MODDER gelé par un ADMIN pour vérifier la restauration du rôle exact.
            await _service.FreezeUser(AdminId, Roles.Admin, ModderId, "abus");

            ServiceResult result = await _service.UnfreezeUser(AdminId, Roles.Admin, ModderId);

            Assert.True(result.Success);

            User modder = await _db.Users.SingleAsync(u => u.Id == ModderId);
            Assert.Equal(Roles.Moderateur, modder.Role);
            Assert.Null(modder.PreviousRole);
            Assert.Null(modder.FrozenAt);
            Assert.Null(modder.FrozenReason);

            Assert.Contains(_audit.Entries, e => e.action == "ADMIN_USER_UNFROZEN");
            Assert.Contains(_notifications.Created,
                n => n.userId == ModderId && n.type == NotificationTypes.AccountUnfrozen);
        }

        [Fact]
        public async Task Unfreeze_NotFrozen_Fails()
        {
            ServiceResult result = await _service.UnfreezeUser(AdminId, Roles.Admin, UserId);
            Assert.False(result.Success);
        }

        // ----------------------------- Hide topic -----------------------------

        [Fact]
        public async Task HideTopic_RequiresReason()
        {
            int topicId = SeedTopic(UserId);
            ServiceResult result = await _service.HideTopic(ModderId, Roles.Moderateur, topicId, "");
            Assert.False(result.Success);

            Topic topic = await _db.Topics.SingleAsync(t => t.Id == topicId);
            Assert.Null(topic.HiddenAt);
        }

        [Fact]
        public async Task HideTopic_RefusedWhenAuthorOutranksActor()
        {
            // MODDER ne peut pas masquer le topic d'un ADMIN.
            int topicId = SeedTopic(AdminId);
            ServiceResult result = await _service.HideTopic(ModderId, Roles.Moderateur, topicId, "motif");

            Assert.False(result.Success);
            Assert.Equal(ModerationService.ForbiddenMessage, result.Message);
        }

        [Fact]
        public async Task HideTopic_AllowsSelfModeration_EvenWithoutOutranking()
        {
            // Self-modération : un ADMIN masque SON propre topic (CanActOn faux sur un pair),
            // autorisé car actorId == authorId.
            int topicId = SeedTopic(AdminId);

            ServiceResult result = await _service.HideTopic(AdminId, Roles.Admin, topicId, "auto-masquage");

            Assert.True(result.Success);
            Topic topic = await _db.Topics.SingleAsync(t => t.Id == topicId);
            Assert.NotNull(topic.HiddenAt);
            Assert.Equal(AdminId, topic.HiddenByUserId);
        }

        [Fact]
        public async Task HideComment_AllowsSelfModeration_EvenWithoutOutranking()
        {
            int topicId = SeedTopic(UserId);
            int commentId = SeedComment(topicId, AdminId);

            ServiceResult result = await _service.HideComment(AdminId, Roles.Admin, commentId, "auto-masquage");

            Assert.True(result.Success);
            Comment comment = await _db.Comments.SingleAsync(c => c.Id == commentId);
            Assert.NotNull(comment.HiddenAt);
        }

        [Fact]
        public async Task HideTopic_SetsHiddenState_AuditsAndNotifiesAuthor()
        {
            int topicId = SeedTopic(UserId);

            ServiceResult result = await _service.HideTopic(ModderId, Roles.Moderateur, topicId, "hors-sujet");

            Assert.True(result.Success);

            Topic topic = await _db.Topics.SingleAsync(t => t.Id == topicId);
            Assert.Equal(ModderId, topic.HiddenByUserId);
            Assert.Equal("hors-sujet", topic.HiddenReason);
            Assert.NotNull(topic.HiddenAt);
            Assert.False(topic.IsDeleted); // distinct du soft-delete

            Assert.Contains(_audit.Entries, e => e.action == "TOPIC_HIDDEN_BY_MOD");
            Assert.Contains(_notifications.Created,
                n => n.userId == UserId && n.type == NotificationTypes.ContentHidden && n.link == $"/forum/{topic.Slug}");
        }

        [Fact]
        public async Task UnhideTopic_ClearsHiddenState()
        {
            int topicId = SeedTopic(UserId);
            await _service.HideTopic(ModderId, Roles.Moderateur, topicId, "motif");

            ServiceResult result = await _service.UnhideTopic(ModderId, Roles.Moderateur, topicId);
            Assert.True(result.Success);

            Topic topic = await _db.Topics.SingleAsync(t => t.Id == topicId);
            Assert.Null(topic.HiddenAt);
            Assert.Null(topic.HiddenReason);
            Assert.Null(topic.HiddenByUserId);
            Assert.Contains(_audit.Entries, e => e.action == "TOPIC_UNHIDDEN_BY_MOD");
        }

        // ----------------------------- Hide comment -----------------------------

        [Fact]
        public async Task HideComment_RequiresReason()
        {
            int topicId = SeedTopic(UserId);
            int commentId = SeedComment(topicId, UserId);

            ServiceResult result = await _service.HideComment(ModderId, Roles.Moderateur, commentId, "  ");
            Assert.False(result.Success);
        }

        [Fact]
        public async Task HideComment_SetsHiddenState_AuditsAndNotifiesAuthor()
        {
            int topicId = SeedTopic(UserId);
            int commentId = SeedComment(topicId, UserId);

            ServiceResult result = await _service.HideComment(ModderId, Roles.Moderateur, commentId, "insulte");

            Assert.True(result.Success);

            Comment comment = await _db.Comments.SingleAsync(c => c.Id == commentId);
            Assert.Equal(ModderId, comment.HiddenByUserId);
            Assert.Equal("insulte", comment.HiddenReason);
            Assert.NotNull(comment.HiddenAt);
            Assert.False(comment.IsDeleted);

            Assert.Contains(_audit.Entries, e => e.action == "COMMENT_HIDDEN_BY_MOD");
            string topicSlug = (await _db.Topics.SingleAsync(t => t.Id == topicId)).Slug;
            Assert.Contains(_notifications.Created,
                n => n.userId == UserId && n.type == NotificationTypes.ContentHidden
                    && n.link == $"/forum/{topicSlug}#c{commentId}");
        }

        [Fact]
        public async Task UnhideComment_ClearsHiddenState()
        {
            int topicId = SeedTopic(UserId);
            int commentId = SeedComment(topicId, UserId);
            await _service.HideComment(ModderId, Roles.Moderateur, commentId, "motif");

            ServiceResult result = await _service.UnhideComment(ModderId, Roles.Moderateur, commentId);
            Assert.True(result.Success);

            Comment comment = await _db.Comments.SingleAsync(c => c.Id == commentId);
            Assert.Null(comment.HiddenAt);
            Assert.Contains(_audit.Entries, e => e.action == "COMMENT_UNHIDDEN_BY_MOD");
        }

        // ----------------------------- Projection masquée selon viewerRole -----------------------------

        [Fact]
        public async Task HiddenComment_BodyHiddenForNonStaff_ExposedForStaff()
        {
            int topicId = SeedTopic(UserId);
            int commentId = SeedComment(topicId, UserId);
            await _service.HideComment(ModderId, Roles.Moderateur, commentId, "motif visible");

            CommentService comments = new(_db, _notifications, _audit, new NoOpFileUploadService());

            // Non-staff : corps caché, mais IsHidden + motif exposés (transparence).
            PagedResult<CommentDto> asUser =
                await comments.ListForTopic(topicId, UserId, Roles.User, 20, 0);
            CommentDto seenByUser = Assert.Single(asUser.Items);
            Assert.True(seenByUser.IsHidden);
            Assert.Equal("motif visible", seenByUser.HiddenReason);
            Assert.Null(seenByUser.BodyMarkdown);
            Assert.False(seenByUser.IsDeleted); // le commentaire reste affiché (≠ soft-delete)

            // Staff : corps exposé + IsHidden=true.
            PagedResult<CommentDto> asMod =
                await comments.ListForTopic(topicId, ModderId, Roles.Moderateur, 20, 0);
            CommentDto seenByMod = Assert.Single(asMod.Items);
            Assert.True(seenByMod.IsHidden);
            Assert.Equal("corps du commentaire", seenByMod.BodyMarkdown);
        }

        // ----------------------------- Branches restantes -----------------------------

        [Fact]
        public async Task HideTopic_ReasonTooLong_Fails()
        {
            int topicId = SeedTopic(UserId);
            string longReason = new('x', 501);

            ServiceResult result = await _service.HideTopic(ModderId, Roles.Moderateur, topicId, longReason);

            Assert.False(result.Success);
            Assert.Contains("500", result.Message);
        }

        [Fact]
        public async Task HideTopic_NotFound_Fails()
        {
            ServiceResult result = await _service.HideTopic(ModderId, Roles.Moderateur, 99999, "motif");
            Assert.Equal(ModerationService.NotFoundMessage, result.Message);
        }

        [Fact]
        public async Task UnhideTopic_NotFound_Fails()
        {
            ServiceResult result = await _service.UnhideTopic(ModderId, Roles.Moderateur, 99999);
            Assert.Equal(ModerationService.NotFoundMessage, result.Message);
        }

        [Fact]
        public async Task HideComment_NotFound_Fails()
        {
            ServiceResult result = await _service.HideComment(ModderId, Roles.Moderateur, 99999, "motif");
            Assert.Equal(ModerationService.NotFoundMessage, result.Message);
        }

        [Fact]
        public async Task UnhideComment_NotFound_Fails()
        {
            ServiceResult result = await _service.UnhideComment(ModderId, Roles.Moderateur, 99999);
            Assert.Equal(ModerationService.NotFoundMessage, result.Message);
        }

        [Fact]
        public async Task Freeze_RefusedOnSelf()
        {
            // Acteur == cible -> CanActOn faux (interdit self).
            ServiceResult result = await _service.FreezeUser(AdminId, Roles.Admin, AdminId, "motif");
            Assert.False(result.Success);
            Assert.Equal(ModerationService.ForbiddenMessage, result.Message);
        }

        [Fact]
        public async Task Freeze_NotFound_Fails()
        {
            ServiceResult result = await _service.FreezeUser(AdminId, Roles.Admin, 99999, "motif");
            Assert.Equal(ModerationService.NotFoundMessage, result.Message);
        }

        [Fact]
        public async Task Unfreeze_NotFound_Fails()
        {
            ServiceResult result = await _service.UnfreezeUser(AdminId, Roles.Admin, 99999);
            Assert.Equal(ModerationService.NotFoundMessage, result.Message);
        }

        [Fact]
        public async Task Unfreeze_InvalidPreviousRole_RestoresToUser()
        {
            // Gel manuel avec un PreviousRole invalide -> restauration au rôle USER par défaut.
            User target = await _db.Users.SingleAsync(u => u.Id == UserId);
            target.Role = Roles.Banned;
            target.PreviousRole = "GARBAGE_ROLE";
            target.FrozenAt = DateTime.UtcNow;
            target.FrozenReason = "x";
            await _db.SaveChangesAsync();

            ServiceResult result = await _service.UnfreezeUser(AdminId, Roles.Admin, UserId);

            Assert.True(result.Success);
            User after = await _db.Users.SingleAsync(u => u.Id == UserId);
            Assert.Equal(Roles.User, after.Role);
            Assert.Null(after.PreviousRole);
        }

        [Fact]
        public async Task Unfreeze_Self_IsRefused_EvenWithAStillValidAccessToken()
        {
            // Le modérateur gelé rejoue son jeton d'accès (rôle MODERATEUR figé dans le JWT).
            await _service.FreezeUser(AdminId, Roles.Admin, ModderId, "abus");

            ServiceResult result = await _service.UnfreezeUser(ModderId, Roles.Moderateur, ModderId);

            Assert.False(result.Success);
            Assert.Equal(ModerationService.ForbiddenMessage, result.Message);
            User modder = await _db.Users.SingleAsync(u => u.Id == ModderId);
            Assert.Equal(Roles.Banned, modder.Role);
            Assert.DoesNotContain(_audit.Entries, e => e.action == "ADMIN_USER_UNFROZEN");
        }

        [Fact]
        public async Task Unfreeze_ByModerator_OfFrozenAdmin_IsRefused()
        {
            User admin = await _db.Users.SingleAsync(u => u.Id == AdminId);
            admin.PreviousRole = Roles.Admin;
            admin.Role = Roles.Banned;
            admin.FrozenAt = DateTime.UtcNow;
            admin.FrozenReason = "incident";
            await _db.SaveChangesAsync();

            ServiceResult result = await _service.UnfreezeUser(ModderId, Roles.Moderateur, AdminId);

            Assert.False(result.Success);
            Assert.Equal(ModerationService.ForbiddenMessage, result.Message);
            Assert.Equal(Roles.Banned, (await _db.Users.SingleAsync(u => u.Id == AdminId)).Role);
        }

        [Fact]
        public async Task Unfreeze_ByPeer_IsRefused()
        {
            await _service.FreezeUser(AdminId, Roles.Admin, OtherModderId, "abus");

            ServiceResult result = await _service.UnfreezeUser(ModderId, Roles.Moderateur, OtherModderId);

            Assert.False(result.Success);
            Assert.Equal(ModerationService.ForbiddenMessage, result.Message);
        }

        // ----------------------------- Doubles -----------------------------

        private sealed class RecordingAuditLogger : IAuditLogger
        {
            public List<(string action, int? userId, string message)> Entries { get; } = new();

            public Task LogAsync(string action, int? userId, string message)
            {
                Entries.Add((action, userId, message));
                return Task.CompletedTask;
            }

            public Task LogAsync(AuditLogEntry entry)
            {
                Entries.Add((entry.Action, entry.UserId, entry.Message ?? string.Empty));
                return Task.CompletedTask;
            }
        }

        private sealed class RecordingNotificationService : INotificationService
        {
            public List<(int userId, string type, string? link)> Created { get; } = new();

            public Task CreateAsync(int userId, string type, string? link = null, IReadOnlyDictionary<string, string?>? metadata = null)
            {
                Created.Add((userId, type, link));
                return Task.CompletedTask;
            }

            public Task CreateAsync(int userId, string type, string message, string? link = null)
            {
                Created.Add((userId, type, link));
                return Task.CompletedTask;
            }

            public Task<PagedResult<BoilerplateJWT.API_Layer.Dtos.Users.NotificationDto>> ListForUser(int userId, int limit, int offset) => throw new NotSupportedException();
            public Task<int> CountUnread(int userId) => throw new NotSupportedException();
            public Task<bool> MarkRead(int userId, int notificationId) => throw new NotSupportedException();
            public Task MarkAllRead(int userId) => throw new NotSupportedException();
            public Task MarkAsReadAsync(int userId, int notificationId) => throw new NotSupportedException();
            public Task MarkAllAsReadAsync(int userId) => throw new NotSupportedException();
            public Task ClearAllAsync(int userId) => throw new NotSupportedException();
            public Task<List<Notification>> GetUserNotifications(int userId) => throw new NotSupportedException();
        }

        private sealed class RecordingRefreshService : IRefreshService
        {
            private readonly AppDbContext _db;
            public List<int> RevokedUserIds { get; } = new();

            public RecordingRefreshService(AppDbContext db) => _db = db;

            public Task<string> RefreshTokenAsync(User user) => throw new NotSupportedException();
            public Task InvalidateRefreshTokenAsync(User user) => throw new NotSupportedException();

            public async Task RevokeAllForUserAsync(int userId)
            {
                // ExecuteDelete n'est pas supporté par le provider InMemory : on supprime en mémoire.
                RevokedUserIds.Add(userId);
                List<RefreshToken> tokens = await _db.RefreshTokens
                    .Where(rt => rt.UserId == userId)
                    .ToListAsync();
                _db.RefreshTokens.RemoveRange(tokens);
                await _db.SaveChangesAsync();
            }
        }

        private sealed class NoOpFileUploadService : IFileUploadService
        {
            public Task<string> UploadAsync(Microsoft.AspNetCore.Http.IFormFile file, string targetFolder, string[] allowedExtensions, long maxSizeBytes, string? fileName = null)
                => Task.FromResult(string.Empty);
            public Task DeleteAsync(string relativePath) => Task.CompletedTask;
            public Task DeleteWithDerivativesAsync(string relativePath) => Task.CompletedTask;
            public Task<string?> MoveWithDerivativesAsync(string sourceRelative, string destFolder) =>
                Task.FromResult<string?>($"{destFolder.TrimEnd('/')}/{System.IO.Path.GetFileName(sourceRelative)}");
        }
    }
}
