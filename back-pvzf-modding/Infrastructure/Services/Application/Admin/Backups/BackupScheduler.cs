using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups
{
    /// <summary>
    /// Passe nocturne applicative, chaque jour à <see cref="BackupOptions.ScheduleHourUtc"/>
    /// (après celle d'infra-vps, 2 h UTC). Inactive sans <c>Backup:Enabled</c> ou sans
    /// configuration complète : l'API démarre quand même.
    /// </summary>
    public sealed class BackupScheduler : BackgroundService
    {
        private readonly IBackupService _backups;
        private readonly BackupOptions _options;
        private readonly TimeProvider _time;
        private readonly ILogger<BackupScheduler> _logger;

        public BackupScheduler(
            IBackupService backups,
            IOptions<BackupOptions> options,
            TimeProvider time,
            ILogger<BackupScheduler> logger)
        {
            _backups = backups;
            _options = options.Value;
            _time = time;
            _logger = logger;
        }

        /// <summary>Prochaine échéance strictement après <paramref name="now"/>.</summary>
        public static DateTimeOffset NextRun(DateTimeOffset now, int hourUtc)
        {
            DateTimeOffset utc = now.ToUniversalTime();
            DateTimeOffset today = new(utc.Year, utc.Month, utc.Day, Math.Clamp(hourUtc, 0, 23), 0, 0, TimeSpan.Zero);
            return today > utc ? today : today.AddDays(1);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled)
            {
                _logger.LogInformation("Sauvegarde nocturne applicative désactivée (Backup:Enabled).");
                return;
            }
            if (!_options.IsConfigured)
            {
                _logger.LogWarning(
                    "Backup:Enabled est vrai mais la configuration est incomplète (S3, destinataire age ou environnement) : aucune passe nocturne.");
                return;
            }

            _logger.LogInformation(
                "Sauvegarde nocturne applicative planifiée chaque jour à {Hour} h UTC (environnement {Environment}).",
                _options.ScheduleHourUtc, _options.Environment);

            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    DateTimeOffset now = _time.GetUtcNow();
                    await Task.Delay(NextRun(now, _options.ScheduleHourUtc) - now, _time, stoppingToken);
                    await _backups.RunNightlyAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Arrêt de l'hôte.
            }
        }
    }
}
