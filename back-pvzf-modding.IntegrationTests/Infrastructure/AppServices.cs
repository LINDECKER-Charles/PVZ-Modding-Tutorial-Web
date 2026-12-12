using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Search;
using BoilerplateJWT.Infrastructure.Services.Application.Seo;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using Microsoft.AspNetCore.Http;

namespace BoilerplateJWT.IntegrationTests.Infrastructure;

/// <summary>
/// Services applicatifs RÉELS câblés sur un même <see cref="AppDbContext"/> (équivalent du scope
/// DI d'une requête). Seuls les effets hors base sont des doubles (audit, notifications, médias).
/// Aucun HttpContext : la langue d'appelant retombe sur la langue par défaut, l'appelant n'est
/// pas staff (seuls GetBySlug/ContentViewer décident de la visibilité).
/// </summary>
public sealed class AppServices(AppDbContext db)
{
    public AppDbContext Db { get; } = db;

    public ModuleService Modules => new(Db, new SlugService(Db), NoOpAuditLogger.Instance);

    public LessonService Lessons => new(
        Db, new SlugService(Db), NoOpAuditLogger.Instance, Topics, NoOpFileUploadService.Instance,
        new LessonVersioningService(Db, NoOpAuditLogger.Instance));

    public TopicTranslationService TopicTranslations => new(Db, NoOpAuditLogger.Instance);

    public TopicQueryService TopicQuery => new(Db, new LanguageResolver(), new HttpContextAccessor(), TopicTranslations);

    public TopicService Topics => new(
        Db, new SlugService(Db), NoOpAuditLogger.Instance, NoOpFileUploadService.Instance, TopicQuery,
        new TopicControlService(Db, NoOpNotificationService.Instance, NoOpAuditLogger.Instance), TopicTranslations);

    public ReactionService Reactions => new(Db);

    public SearchService Search => new(Db, Topics);

    public SeoInventoryService Seo => new(Db);

    public AdminContentService AdminContent => new(Db);
}
