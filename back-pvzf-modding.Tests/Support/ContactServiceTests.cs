using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Support;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Support;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BoilerplateJWT.Tests.Support
{
    /// <summary>
    /// Couvre <see cref="ContactService"/> (feature 21) sur EF InMemory : validation stricte
    /// (type/email/longueurs), honeypot rejeté silencieusement (succès sans persistance),
    /// persistance SYSTÉMATIQUE avant notification (un échec email ne fait pas échouer la
    /// soumission), skip loggé si <c>Contact:AdminEmails</c> absent, liste paginée/filtrée
    /// et changement de statut idempotent + audité.
    /// </summary>
    public sealed class ContactServiceTests : IDisposable
    {
        private const string ValidSubject = "Sujet de test";
        private const string ValidMessage = "Un message suffisamment long pour la validation.";

        private readonly AppDbContext _db;
        private readonly DrainableBackgroundQueue _queue = new();
        private readonly RecordingAuditLogger _audit = new();
        private readonly RecordingMailSender _mail = new();

        public ContactServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"contact-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private ContactService NewService(params string[] adminEmails)
        {
            Dictionary<string, string?> settings = new() { ["App:Name"] = "PVZF" };
            for (int i = 0; i < adminEmails.Length; i++)
                settings[$"{ContactService.AdminEmailsConfigKey}:{i}"] = adminEmails[i];

            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(settings)
                .Build();

            // Le scope factory expose le IMailSender du test à la tâche de fond.
            IServiceScopeFactory scopeFactory = new ServiceCollection()
                .AddLogging()
                .AddSingleton<IMailSender>(_mail)
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>();

            return new ContactService(
                _db, config, _audit, _queue, scopeFactory, NullLogger<ContactService>.Instance);
        }

        private static CreateContactRequest ValidRequest(
            ContactRequestType? type = ContactRequestType.Problem,
            string? email = "visitor@test.local",
            string? subject = ValidSubject,
            string? message = ValidMessage,
            string? website = null)
            => new(type, email, subject, message, website);

        private async Task<User> SeedUser(int id = 7)
        {
            User u = new()
            {
                Id = id,
                Email = $"user{id}@test.local",
                Slug = $"user{id}",
                Username = $"user{id}",
                Password = "x",
                Role = "USER"
            };
            _db.Users.Add(u);
            await _db.SaveChangesAsync();
            return u;
        }

        // ----------------------------- Soumission : validation -----------------------------

        [Fact]
        public async Task Submit_MissingType_Fails_NothingPersisted()
        {
            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(type: null), null);

            Assert.False(result.Success);
            Assert.Equal(0, await _db.ContactRequests.CountAsync());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not-an-email")]
        [InlineData("a@")]
        public async Task Submit_InvalidEmail_Fails_NothingPersisted(string? email)
        {
            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(email: email), null);

            Assert.False(result.Success);
            Assert.Equal(0, await _db.ContactRequests.CountAsync());
        }

        [Theory]
        [InlineData("ab")]   // < 3
        [InlineData("")]
        public async Task Submit_SubjectTooShort_Fails(string subject)
        {
            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(subject: subject), null);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Submit_SubjectTooLong_Fails()
        {
            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(subject: new string('s', 151)), null);
            Assert.False(result.Success);
        }

        [Theory]
        [InlineData("court")] // < 10
        [InlineData("")]
        public async Task Submit_MessageTooShort_Fails(string message)
        {
            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(message: message), null);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Submit_MessageTooLong_Fails()
        {
            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(message: new string('m', 4001)), null);
            Assert.False(result.Success);
        }

        // ----------------------------- Soumission : honeypot -----------------------------

        [Fact]
        public async Task Submit_HoneypotFilled_SilentSuccess_NothingPersisted_NoEmail()
        {
            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(website: "https://spam.example"), null);

            // Succès indiscernable d'une vraie soumission, mais rien n'est persisté ni envoyé.
            Assert.True(result.Success);
            Assert.Equal(0, await _db.ContactRequests.CountAsync());
            Assert.Equal(0, _queue.Count);
            Assert.Empty(_mail.Sent);
        }

        // ----------------------------- Soumission : persistance + notification -----------------------------

        [Fact]
        public async Task Submit_Valid_Persists_Normalizes_Audits_AndNotifiesAllAdmins()
        {
            ServiceResult result = await NewService("admin1@test.local", "admin2@test.local")
                .SubmitAsync(ValidRequest(email: "  Visitor@Test.LOCAL "), userId: null);

            Assert.True(result.Success);

            ContactRequest saved = Assert.Single(await _db.ContactRequests.ToListAsync());
            Assert.Equal(ContactRequestType.Problem, saved.Type);
            Assert.Equal("visitor@test.local", saved.Email); // normalisation Trim + lower
            Assert.Equal(ValidSubject, saved.Subject);
            Assert.Equal(ContactRequestStatus.New, saved.Status);
            Assert.Null(saved.UserId);

            Assert.Contains(_audit.Entries, e => e.action == "CONTACT_REQUEST_CREATED");

            await _queue.DrainAsync();
            Assert.Equal(2, _mail.Sent.Count);
            Assert.Contains(_mail.Sent, m => m.To == "admin1@test.local");
            Assert.Contains(_mail.Sent, m => m.To == "admin2@test.local");
            Assert.All(_mail.Sent, m => Assert.Contains("visitor@test.local", m.HtmlBody));
            // Le visiteur n'est jamais l'expéditeur : il est joignable par Reply-To.
            Assert.All(_mail.Sent, m => Assert.Equal("visitor@test.local", m.ReplyTo));
        }

        [Fact]
        public async Task Submit_VisitorAddressNotABareMailbox_NotifiesWithoutReplyTo()
        {
            // Accepté par la validation du formulaire (System.Net.Mail), refusé comme Reply-To.
            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(email: "Visitor <visitor@test.local>"), null);
            await _queue.DrainAsync();

            Assert.True(result.Success);
            OutgoingEmail sent = Assert.Single(_mail.Sent);
            Assert.Equal("admin@test.local", sent.To);
            Assert.Null(sent.ReplyTo);
        }

        [Fact]
        public async Task Submit_Authenticated_PersistsUserId()
        {
            User user = await SeedUser();

            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(type: ContactRequestType.Feedback), user.Id);

            Assert.True(result.Success);
            ContactRequest saved = Assert.Single(await _db.ContactRequests.ToListAsync());
            Assert.Equal(user.Id, saved.UserId);
            Assert.Equal(ContactRequestType.Feedback, saved.Type);
        }

        [Fact]
        public async Task Submit_EmailSenderThrows_RequestStillPersisted_AndSubmitSucceeds()
        {
            _mail.ThrowOnSend = true;

            ServiceResult result = await NewService("admin@test.local")
                .SubmitAsync(ValidRequest(), null);

            Assert.True(result.Success);
            Assert.Equal(1, await _db.ContactRequests.CountAsync());

            // L'exception SMTP est avalée dans la tâche de fond : rien ne remonte.
            Exception? ex = await Record.ExceptionAsync(() => _queue.DrainAsync());
            Assert.Null(ex);
            Assert.Equal(1, await _db.ContactRequests.CountAsync());
        }

        [Fact]
        public async Task Submit_EmailSenderReturnsFalse_RequestStillPersisted()
        {
            _mail.FailOnSend = true;

            ServiceResult result = await NewService("admin@test.local").SubmitAsync(ValidRequest(), null);
            await _queue.DrainAsync();

            Assert.True(result.Success);
            Assert.Equal(1, await _db.ContactRequests.CountAsync());
        }

        [Fact]
        public async Task Submit_NoAdminEmailConfigured_SkipsNotification_StillPersists()
        {
            ServiceResult result = await NewService(/* aucune adresse */).SubmitAsync(ValidRequest(), null);

            Assert.True(result.Success);
            Assert.Equal(1, await _db.ContactRequests.CountAsync());
            Assert.Equal(0, _queue.Count);
            Assert.Empty(_mail.Sent);
        }

        [Fact]
        public async Task Submit_BlankAdminEmailsConfigured_SkipsNotification()
        {
            ServiceResult result = await NewService("   ", "").SubmitAsync(ValidRequest(), null);

            Assert.True(result.Success);
            Assert.Equal(0, _queue.Count);
        }

        // ----------------------------- Liste admin -----------------------------

        [Fact]
        public async Task GetRequests_FiltersByTypeAndStatus_PaginatesNewestFirst()
        {
            ContactService service = NewService();
            DateTime now = DateTime.UtcNow;

            _db.ContactRequests.AddRange(
                new ContactRequest { Type = ContactRequestType.Problem, Email = "a@x.com", Subject = "Sujet A", Message = "Message AAAA", CreatedAt = now.AddMinutes(-3) },
                new ContactRequest { Type = ContactRequestType.Feedback, Email = "b@x.com", Subject = "Sujet B", Message = "Message BBBB", CreatedAt = now.AddMinutes(-2) },
                new ContactRequest { Type = ContactRequestType.Problem, Email = "c@x.com", Subject = "Sujet C", Message = "Message CCCC", Status = ContactRequestStatus.Processed, CreatedAt = now.AddMinutes(-1) });
            await _db.SaveChangesAsync();

            PagedResult<ContactRequestItem> all = await service.GetRequestsAsync(1, 20, null, null);
            Assert.Equal(3, all.Total);
            Assert.Equal("c@x.com", all.Items[0].Email); // plus récent d'abord

            PagedResult<ContactRequestItem> problems = await service.GetRequestsAsync(1, 20, ContactRequestType.Problem, null);
            Assert.Equal(2, problems.Total);

            PagedResult<ContactRequestItem> open = await service.GetRequestsAsync(1, 20, null, ContactRequestStatus.New);
            Assert.Equal(2, open.Total);

            PagedResult<ContactRequestItem> page2 = await service.GetRequestsAsync(2, 1, null, null);
            Assert.Equal(3, page2.Total);
            ContactRequestItem item = Assert.Single(page2.Items);
            Assert.Equal("b@x.com", item.Email);
        }

        [Fact]
        public async Task GetRequests_ProjectsUsernameWhenLinkedToAccount()
        {
            User user = await SeedUser();
            _db.ContactRequests.AddRange(
                new ContactRequest { Type = ContactRequestType.Problem, Email = "anon@x.com", Subject = "Sujet", Message = "Message anonyme.", CreatedAt = DateTime.UtcNow.AddMinutes(-1) },
                new ContactRequest { Type = ContactRequestType.Problem, Email = user.Email, Subject = "Sujet", Message = "Message du membre.", UserId = user.Id, CreatedAt = DateTime.UtcNow });
            await _db.SaveChangesAsync();

            PagedResult<ContactRequestItem> result = await NewService().GetRequestsAsync(1, 20, null, null);

            Assert.Equal(user.Username, result.Items[0].Username);
            Assert.Null(result.Items[1].Username);
        }

        // ----------------------------- Changement de statut -----------------------------

        [Fact]
        public async Task SetStatus_UnknownId_Fails()
        {
            ServiceResult result = await NewService().SetStatusAsync(2, 999, ContactRequestStatus.Processed);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task SetStatus_MarksProcessed_AndAudits()
        {
            ContactRequest entity = new() { Type = ContactRequestType.Problem, Email = "a@x.com", Subject = "Sujet", Message = "Message valide." };
            _db.ContactRequests.Add(entity);
            await _db.SaveChangesAsync();

            ServiceResult result = await NewService().SetStatusAsync(2, entity.Id, ContactRequestStatus.Processed);

            Assert.True(result.Success);
            Assert.Equal(ContactRequestStatus.Processed, (await _db.ContactRequests.SingleAsync()).Status);
            Assert.Contains(_audit.Entries, e => e.action == "CONTACT_REQUEST_STATUS_CHANGED" && e.userId == 2);
        }

        [Fact]
        public async Task SetStatus_SameStatus_IdempotentNoAudit()
        {
            ContactRequest entity = new() { Type = ContactRequestType.Problem, Email = "a@x.com", Subject = "Sujet", Message = "Message valide." };
            _db.ContactRequests.Add(entity);
            await _db.SaveChangesAsync();

            ServiceResult result = await NewService().SetStatusAsync(2, entity.Id, ContactRequestStatus.New);

            Assert.True(result.Success);
            Assert.Empty(_audit.Entries);
        }

        [Fact]
        public async Task SetStatus_Reopen_Succeeds()
        {
            ContactRequest entity = new()
            {
                Type = ContactRequestType.Feedback,
                Email = "a@x.com",
                Subject = "Sujet",
                Message = "Message valide.",
                Status = ContactRequestStatus.Processed
            };
            _db.ContactRequests.Add(entity);
            await _db.SaveChangesAsync();

            ServiceResult result = await NewService().SetStatusAsync(2, entity.Id, ContactRequestStatus.New);

            Assert.True(result.Success);
            Assert.Equal(ContactRequestStatus.New, (await _db.ContactRequests.SingleAsync()).Status);
        }

        // ----------------------------- Doubles -----------------------------

        /// <summary>File de fond drainable : exécute les tâches enregistrées à la demande.</summary>
        private sealed class DrainableBackgroundQueue : IBackgroundTaskQueue
        {
            private readonly List<Func<CancellationToken, Task>> _items = new();
            public int Count => _items.Count;

            public void Enqueue(Func<CancellationToken, Task> workItem) => _items.Add(workItem);

            public Task<Func<CancellationToken, Task>> DequeueAsync(CancellationToken ct) =>
                throw new NotSupportedException();

            public async Task DrainAsync()
            {
                foreach (Func<CancellationToken, Task> item in _items)
                    await item(CancellationToken.None);
                _items.Clear();
            }
        }

        private sealed class RecordingMailSender : IMailSender
        {
            public List<OutgoingEmail> Sent { get; } = new();
            public bool ThrowOnSend { get; set; }
            public bool FailOnSend { get; set; }

            public Task<bool> SendEmailAsync(OutgoingEmail email, CancellationToken ct = default)
            {
                if (ThrowOnSend)
                    throw new InvalidOperationException("SMTP down");
                if (FailOnSend)
                    return Task.FromResult(false);

                Sent.Add(email);
                return Task.FromResult(true);
            }
        }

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
    }
}
