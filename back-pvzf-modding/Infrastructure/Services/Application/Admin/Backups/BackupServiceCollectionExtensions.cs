using BoilerplateJWT.Infrastructure.Services.External.Backup;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups
{
    public static class BackupServiceCollectionExtensions
    {
        /// <summary>
        /// Sauvegardes applicatives (onglet super-admin, passe nocturne). Toujours enregistrées :
        /// sans configuration, elles restent inertes et l'onglet le dit.
        /// </summary>
        public static IServiceCollection AddBackups(this IServiceCollection services, IConfiguration configuration)
        {
            services.Configure<BackupOptions>(configuration.GetSection(BackupOptions.SectionName));
            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton<IBackupStore, S3BackupStore>();
            services.AddSingleton<IBackupArchiver, BackupArchiver>();
            services.AddSingleton<IBackupService, BackupService>();
            services.AddScoped<IBackupStatusService, BackupStatusService>();
            services.AddHostedService<BackupScheduler>();
            return services;
        }
    }
}
