using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    /// <summary>
    /// Onglet Sauvegardes : état des copies hors hôte et instantané à la demande. Réservé
    /// SUPER_ADMIN (lecture comprise : le journal et la liste des archives décrivent
    /// l'infrastructure). Ni téléchargement ni restauration ici : les archives ne se déchiffrent
    /// qu'avec une identité gardée hors de l'hôte (runbook docs/SAUVEGARDES.md).
    /// </summary>
    [Authorize(Roles = Roles.SuperAdmin)]
    [ApiController]
    [Route("api/admin/backups")]
    public class AdminBackupsController : ControllerBase
    {
        private readonly IBackupStatusService _status;
        private readonly IBackupService _backups;
        private readonly IAuditLogger _auditLogger;

        public AdminBackupsController(IBackupStatusService status, IBackupService backups, IAuditLogger auditLogger)
        {
            _status = status;
            _backups = backups;
            _auditLogger = auditLogger;
        }

        [HttpGet]
        [RateLimit(120, 1)]
        public async Task<IActionResult> Get(CancellationToken ct) => Ok(await _status.GetAsync(ct));

        /// <summary>
        /// Lance un instantané complet (base + médias) en arrière-plan : 202 et l'état de la
        /// passe, que le panneau suit ensuite par GET. 409 si une passe tourne déjà ou si les
        /// sauvegardes ne sont pas configurées. Borné à quelques déclenchements par heure.
        /// </summary>
        [HttpPost("run")]
        [RateLimit(4, 60)]
        public async Task<IActionResult> Run()
        {
            int? userId = User.GetUserIdOrNull();
            BackupStartOutcome outcome = _backups.TryStartManual(userId);

            switch (outcome.Status)
            {
                case BackupStartStatus.NotConfigured:
                    return Conflict(ConflictProblem("Sauvegardes non configurées.",
                        "Bucket, clé d'accès, destinataire age ou environnement manquant sur ce serveur."));
                case BackupStartStatus.Busy:
                    return Conflict(ConflictProblem("Une sauvegarde est déjà en cours.",
                        "Attendre la fin de la passe en cours avant d'en relancer une."));
            }

            await _auditLogger.LogAsync(
                "ADMIN_BACKUP_TRIGGERED",
                userId,
                "Manual backup started (database + media)");

            BackupRunState state = outcome.State;
            return Accepted(new BackupRunStateResponse(state.Running, state.Trigger, state.StartedAt, null));
        }

        private static ProblemDetails ConflictProblem(string title, string detail) => new()
        {
            Status = StatusCodes.Status409Conflict,
            Title = title,
            Detail = detail,
        };
    }
}
