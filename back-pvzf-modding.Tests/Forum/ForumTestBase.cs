using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Tests.Forum
{
    /// <summary>
    /// Base commune aux tests des services Forum : contexte EF InMemory isolé,
    /// utilisateurs pré-amorcés (FK auteur) et doubles enregistreurs (audit / notifications),
    /// upload no-op et accesseur HttpContext pilotable (langue + rôle de l'appelant).
    /// </summary>
    public abstract class ForumTestBase : IDisposable
    {
        protected const int ModderId = 1;
        protected const int AdminId = 2;
        protected const int UserId = 3;
        protected const int OtherUserId = 4;
        protected const int ModeratorId = 5;

        protected readonly AppDbContext Db;
        protected readonly RecordingAuditLogger Audit = new();
        protected readonly RecordingNotificationService Notifications = new();
        protected readonly NoOpFileUploadService Uploads = new();

        protected ForumTestBase()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"forum-tests-{Guid.NewGuid()}")
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                .Options;

            Db = new AppDbContext(options);
            SeedUsers();
        }

        private void SeedUsers()
        {
            Db.Users.AddRange(
                NewUser(ModderId, "modder", Roles.Moddeur),
                NewUser(AdminId, "admin", Roles.Admin),
                NewUser(UserId, "user", Roles.User),
                NewUser(OtherUserId, "other", Roles.User),
                NewUser(ModeratorId, "moderator", Roles.Moderateur));
            Db.SaveChanges();
        }

        protected static User NewUser(int id, string slug, string role, string preferredLanguage = "en") => new()
        {
            Id = id,
            Email = $"{slug}@test.local",
            Slug = slug,
            Username = slug,
            Password = "x",
            Role = role,
            PreferredLanguage = preferredLanguage
        };

        protected int SeedCategory(string slug = "general", string name = "Général", int order = 0)
        {
            Category cat = new() { Slug = slug, Name = name, Order = order };
            Db.Categories.Add(cat);
            Db.SaveChanges();
            return cat.Id;
        }

        protected Topic SeedTopic(
            int authorId,
            TopicStatus status = TopicStatus.Published,
            TopicType type = TopicType.Question,
            string language = "en",
            bool isDeleted = false,
            bool isLocked = false,
            bool isPinned = false,
            int? categoryId = null,
            string? slug = null,
            DateTime? lastActivityAt = null)
        {
            DateTime now = DateTime.UtcNow;
            Topic topic = new()
            {
                Slug = slug ?? $"topic-{Guid.NewGuid():N}",
                Title = "Titre du sujet",
                Type = type,
                Status = status,
                Language = language,
                BodyMarkdown = "corps du topic",
                AuthorId = authorId,
                CategoryId = categoryId,
                IsDeleted = isDeleted,
                IsLocked = isLocked,
                IsPinned = isPinned,
                CreatedAt = now,
                LastActivityAt = lastActivityAt ?? now
            };
            Db.Topics.Add(topic);
            Db.SaveChanges();
            return topic;
        }

        protected Comment SeedComment(int topicId, int authorId, int? parentCommentId = null, bool isDeleted = false)
        {
            Comment comment = new()
            {
                TopicId = topicId,
                AuthorId = authorId,
                ParentCommentId = parentCommentId,
                BodyMarkdown = "corps du commentaire",
                IsDeleted = isDeleted,
                CreatedAt = DateTime.UtcNow
            };
            Db.Comments.Add(comment);
            Db.SaveChanges();
            return comment;
        }

        /// <summary>Accesseur HttpContext porteur d'un claim de langue + rôle, pour le filtrage de List/GetBySlug.</summary>
        protected static IHttpContextAccessor HttpContextWith(string? langClaim = null, string? role = null, string? acceptLanguage = null)
        {
            DefaultHttpContext ctx = new();

            List<Claim> claims = new();
            if (langClaim != null)
                claims.Add(new Claim(JwtService.LangClaim, langClaim));
            if (role != null)
                claims.Add(new Claim(ClaimTypes.Role, role));

            if (claims.Count > 0)
                ctx.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));

            if (acceptLanguage != null)
                ctx.Request.Headers.AcceptLanguage = acceptLanguage;

            return new HttpContextAccessor { HttpContext = ctx };
        }

        public void Dispose()
        {
            Db.Dispose();
            GC.SuppressFinalize(this);
        }

        // ----------------------------- Doubles -----------------------------

        protected sealed class RecordingAuditLogger : IAuditLogger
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

        protected sealed class RecordingNotificationService : INotificationService
        {
            public List<(int userId, string type, string? link, IReadOnlyDictionary<string, string?>? metadata)> Created { get; } = new();

            public Task CreateAsync(int userId, string type, string? link = null, IReadOnlyDictionary<string, string?>? metadata = null)
            {
                Created.Add((userId, type, link, metadata));
                return Task.CompletedTask;
            }

            public Task CreateAsync(int userId, string type, string message, string? link = null)
            {
                Created.Add((userId, type, link, null));
                return Task.CompletedTask;
            }

            public Task<PagedResult<API_Layer.Dtos.Users.NotificationDto>> ListForUser(int userId, int limit, int offset) => throw new NotSupportedException();
            public Task<int> CountUnread(int userId) => throw new NotSupportedException();
            public Task<bool> MarkRead(int userId, int notificationId) => throw new NotSupportedException();
            public Task MarkAllRead(int userId) => throw new NotSupportedException();
            public Task MarkAsReadAsync(int userId, int notificationId) => throw new NotSupportedException();
            public Task MarkAllAsReadAsync(int userId) => throw new NotSupportedException();
            public Task ClearAllAsync(int userId) => throw new NotSupportedException();
            public Task<List<Notification>> GetUserNotifications(int userId) => throw new NotSupportedException();
        }

        /// <summary>Upload no-op qui enregistre les chemins demandés en suppression (cleanup média).</summary>
        protected sealed class NoOpFileUploadService : IFileUploadService
        {
            public List<string> DeletedWithDerivatives { get; } = new();

            public Task<string> UploadAsync(IFormFile file, string targetFolder, string[] allowedExtensions, long maxSizeBytes, string? fileName = null)
                => Task.FromResult(string.Empty);

            public Task DeleteAsync(string relativePath) => Task.CompletedTask;

            public Task DeleteWithDerivativesAsync(string relativePath)
            {
                DeletedWithDerivatives.Add(relativePath);
                return Task.CompletedTask;
            }

            public Task<string?> MoveWithDerivativesAsync(string sourceRelative, string destFolder) =>
                Task.FromResult<string?>($"{destFolder.TrimEnd('/')}/{System.IO.Path.GetFileName(sourceRelative)}");
        }
    }
}
