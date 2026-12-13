using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Support;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Worker;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Support
{
    /// <summary>
    /// Formulaire de contact public + back-office (feature 21).
    /// Soumission : honeypot rejeté silencieusement, validation stricte, persistance
    /// SYSTÉMATIQUE puis notification email aux admins en tâche de fond (best-effort,
    /// liste d'adresses configurable via <c>Contact:AdminEmails</c> — skip loggé si absente).
    /// </summary>
    public class ContactService : IContactService
    {
        public const string AdminEmailsConfigKey = "Contact:AdminEmails";

        private const int SubjectMinLength = 3;
        private const int SubjectMaxLength = 150;
        private const int MessageMinLength = 10;
        private const int MessageMaxLength = 4000;
        private const int EmailMaxLength = 255;

        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IAuditLogger _auditLogger;
        private readonly IBackgroundTaskQueue _backgroundTaskQueue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ContactService> _logger;

        public ContactService(
            AppDbContext context,
            IConfiguration config,
            IAuditLogger auditLogger,
            IBackgroundTaskQueue backgroundTaskQueue,
            IServiceScopeFactory scopeFactory,
            ILogger<ContactService> logger)
        {
            _context = context;
            _config = config;
            _auditLogger = auditLogger;
            _backgroundTaskQueue = backgroundTaskQueue;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public async Task<ServiceResult> SubmitAsync(CreateContactRequest request, int? userId)
        {
            // Honeypot : un bot a rempli le champ leurre. Réponse succès indiscernable
            // d'une vraie soumission (ne pas aider le spammeur), rien n'est persisté.
            if (!string.IsNullOrWhiteSpace(request.Website))
            {
                _logger.LogInformation("Contact request dropped (honeypot triggered).");
                return ServiceResult.Ok("Demande envoyée.");
            }

            if (request.Type is null)
                return ServiceResult.Fail("Type de demande invalide.");

            string? email = EmailNormalizer.Normalize(request.Email);
            if (email is null || email.Length > EmailMaxLength || !EmailNormalizer.IsValid(email))
                return ServiceResult.Fail("Adresse email invalide.");

            string subject = (request.Subject ?? string.Empty).Trim();
            if (subject.Length is < SubjectMinLength or > SubjectMaxLength)
                return ServiceResult.Fail(
                    $"Le sujet doit contenir entre {SubjectMinLength} et {SubjectMaxLength} caractères.");

            string message = (request.Message ?? string.Empty).Trim();
            if (message.Length is < MessageMinLength or > MessageMaxLength)
                return ServiceResult.Fail(
                    $"Le message doit contenir entre {MessageMinLength} et {MessageMaxLength} caractères.");

            ContactRequest entity = new()
            {
                Type = request.Type.Value,
                Email = email,
                Subject = subject,
                Message = message,
                UserId = userId,
                Status = ContactRequestStatus.New,
                CreatedAt = DateTime.UtcNow
            };

            _context.ContactRequests.Add(entity);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("CONTACT_REQUEST_CREATED", userId,
                $"Demande de contact #{entity.Id} ({entity.Type}) de {email}.");

            // Notification best-effort APRÈS persistance : la demande est déjà en base et
            // visible en admin, un échec SMTP ne doit ni la perdre ni faire échouer le POST.
            NotifyAdmins(entity);

            return ServiceResult.Ok("Demande envoyée.");
        }

        public async Task<PagedResult<ContactRequestItem>> GetRequestsAsync(
            int page, int pageSize, ContactRequestType? type, ContactRequestStatus? status)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize is <= 0 or > 100 ? 20 : pageSize;
            int offset = (page - 1) * pageSize;

            IQueryable<ContactRequest> q = _context.ContactRequests.AsNoTracking();
            if (type.HasValue)
                q = q.Where(c => c.Type == type.Value);
            if (status.HasValue)
                q = q.Where(c => c.Status == status.Value);
            q = q.OrderByDescending(c => c.CreatedAt);

            int total = await q.CountAsync();

            List<ContactRequestItem> items = await q
                .Skip(offset)
                .Take(pageSize)
                .Select(c => new ContactRequestItem(
                    c.Id,
                    c.Type,
                    c.Email,
                    c.Subject,
                    c.Message,
                    c.UserId,
                    c.User == null ? null : c.User.Username,
                    c.Status,
                    c.CreatedAt))
                .ToListAsync();

            return new PagedResult<ContactRequestItem>(items, total, pageSize, offset);
        }

        public async Task<ServiceResult> SetStatusAsync(int adminId, int requestId, ContactRequestStatus status)
        {
            ContactRequest? entity = await _context.ContactRequests
                .FirstOrDefaultAsync(c => c.Id == requestId);
            if (entity == null)
                return ServiceResult.Fail("Demande introuvable.");

            // Idempotence : repasser le même statut est un no-op silencieux.
            if (entity.Status == status)
                return ServiceResult.Ok("Statut inchangé.");

            entity.Status = status;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("CONTACT_REQUEST_STATUS_CHANGED", adminId,
                $"Demande de contact #{requestId} marquée '{status}'.");

            return ServiceResult.Ok("Statut mis à jour.");
        }

        // ---------- Notification admins ----------

        private void NotifyAdmins(ContactRequest entity)
        {
            string[] adminEmails = _config.GetSection(AdminEmailsConfigKey).Get<string[]>()
                ?? Array.Empty<string>();
            adminEmails = adminEmails
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Select(e => e.Trim())
                .ToArray();

            if (adminEmails.Length == 0)
            {
                _logger.LogWarning(
                    "Contact request #{Id} persisted but no admin email configured ({Key}) — notification skipped.",
                    entity.Id, AdminEmailsConfigKey);
                return;
            }

            string appName = _config["App:Name"] ?? "App";
            string baseUrl = _config["App:BaseUrl"] ?? string.Empty;
            EmailContent content = EmailFormateur.FormateContactNotificationEmail(
                appName, baseUrl, entity.Type, entity.Email, entity.Subject, entity.Message, entity.CreatedAt);
            int requestId = entity.Id;

            // Le visiteur n'est jamais l'expéditeur (From = boîte authentifiée) : son adresse va
            // en Reply-To pour répondre directement. Une saisie acceptée par la validation du
            // formulaire mais pas comme boîte nue (« Nom <a@b> ») est omise, la notification part.
            string? replyTo = EmailMessageBuilder.IsValidMailbox(entity.Email) ? entity.Email : null;
            if (replyTo is null)
                _logger.LogWarning(
                    "Contact request #{Id}: visitor address unusable as Reply-To, notification sent without it.",
                    requestId);

            _backgroundTaskQueue.Enqueue(async token =>
            {
                try
                {
                    using IServiceScope scope = _scopeFactory.CreateScope();
                    IMailSender mailSender = scope.ServiceProvider.GetRequiredService<IMailSender>();
                    ILogger<ContactService> logger =
                        scope.ServiceProvider.GetRequiredService<ILogger<ContactService>>();

                    foreach (string adminEmail in adminEmails)
                    {
                        bool sent = await mailSender.SendEmailAsync(
                            OutgoingEmail.For(adminEmail, content, replyTo), token);
                        if (!sent)
                            logger.LogError(
                                "Contact notification for request #{Id} failed for {Recipient} (request remains visible in admin).",
                                requestId, adminEmail);
                    }
                }
                catch (Exception ex)
                {
                    // Jamais propagé : la demande est persistée, l'admin la voit dans le panneau.
                    _logger.LogError(ex,
                        "Contact notification for request #{Id} failed (request remains visible in admin).",
                        requestId);
                }
            });
        }
    }
}
