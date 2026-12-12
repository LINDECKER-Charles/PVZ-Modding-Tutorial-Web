using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serilog;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoilerplateJWT.API_Layer.Errors;
using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.API_Layer.Hubs.Core;
using BoilerplateJWT.API_Layer.Mcp;
using BoilerplateJWT.API_Layer.Middleware;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Data.Roles;
using BoilerplateJWT.Infrastructure.Repositories.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Friends;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Messaging;
using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using BoilerplateJWT.Infrastructure.Services.Application.Search;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.External.Worker;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
    });

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Derrière Apache (ProxyPass), Kestrel voit 127.0.0.1. On fait confiance au header
// X-Forwarded-For/Proto uniquement si la requête vient de la loopback.
// En conteneur, le proxy du stack (nginx) a une IP du réseau Docker : ses plages sont
// déclarées par `ForwardedHeaders:KnownNetworks` (CIDR). nginx normalise déjà la
// chaîne (real_ip) et n'envoie qu'un saut : la limite reste à 1.
var trustedProxyNetworks = builder.Configuration
    .GetSection("ForwardedHeaders:KnownNetworks")
    .Get<string[]>() ?? [];
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownProxies.Add(IPAddress.Loopback);
    options.KnownProxies.Add(IPAddress.IPv6Loopback);
    foreach (var network in trustedProxyNetworks)
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
    options.ForwardLimit = 1;
});

builder.Services.AddHealthChecks();

var secretKey = builder.Configuration["App:JWTKey"]
    ?? throw new Exception("App:JWTKey manquant");
var jwtIssuer = builder.Configuration["App:JWTIssuer"]
    ?? throw new Exception("App:JWTIssuer manquant");
var jwtAudience = builder.Configuration["App:JWTAudience"]
    ?? throw new Exception("App:JWTAudience manquant");
var key = Encoding.UTF8.GetBytes(secretKey);

// Enregistre ton service JWT dans le conteneur DI
builder.Services.AddSingleton(new JwtService(secretKey, jwtIssuer, jwtAudience));

// Configure l’authentification JWT
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var token = context.Request.Cookies[AuthCookieNames.AccessToken(builder.Environment)];
            if (!string.IsNullOrEmpty(token))
            {
                context.Token = token;
            }
            return Task.CompletedTask;
        },
        // Rôle et statut relus en base : une rétrogradation, un gel ou un bannissement
        // s'appliquent sans attendre l'expiration du jeton d'accès.
        OnTokenValidated = JwtAccountStateValidator.ApplyAsync
    };
});

if (builder.Environment.IsProduction())
{
    // Console en plus du fichier : en conteneur, la sortie standard est le seul canal
    // que le collecteur de l'hôte lit (journald le capte aussi sous systemd).
    // URL, chaîne de requête et valeurs de route (jetons, e-mails) hors du journal : cf. LogRedaction.
    Log.Logger = LogRedaction.ConfigureProduction(
            new LoggerConfiguration(),
            builder.Configuration["App:SystemLogsPath"] ?? "logs/system/app-.log")
        .CreateLogger();

    builder.Host.UseSerilog();
}

string auditLogPath =
    builder.Configuration["App:LogsPath"]
    ?? throw new Exception("App:LogsPath manquant");

string fullPath = Path.GetFullPath(auditLogPath);
Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

builder.Services.AddHttpContextAccessor();

builder.Services.AddSingleton<IAuditLogger>(sp =>
    new FileAuditLogger(
        fullPath,
        sp.GetRequiredService<IHttpContextAccessor>()
    )
);
builder.Services.AddSingleton<IAuditLogReader>(_ => new AuditLogReader(fullPath));
builder.Services.AddSingleton<IAsyncAuditLogger, AsyncAuditLogger>();

builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, CustomUserIdProvider>();
// Registre de présence in-memory (single-instance ; backplane Redis en scale-out, follow-up).
builder.Services.AddSingleton<IPresenceTracker, PresenceTracker>();
// Présence temps réel (feature 30) : persistance LastSeenAt + diffusion presence_changed.
// Singleton : crée ses propres scopes DI (DbContext), ne capture pas le scope de connexion.
builder.Services.AddSingleton<BoilerplateJWT.Infrastructure.Services.Application.Messaging.IPresenceService,
    BoilerplateJWT.Infrastructure.Services.Application.Messaging.PresenceService>();

builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IMessageMediaService, MessageMediaService>();
builder.Services.AddScoped<MessagingProjections>();
builder.Services.AddScoped<IMessagingService, MessagingService>();


builder.Services.AddSingleton<IBackgroundTaskQueue, BackgroundTaskQueue>();
builder.Services.AddSingleton<IRateLimiter, RateLimiter>();

builder.Services.AddHostedService<QueuedHostedService>();
// SMTP facultatif : validé à l'envoi (journal explicite), jamais au démarrage — la pile
// locale, l'E2E et le one-shot `migrate` tournent sans messagerie.
builder.Services.AddOptions<EmailSettings>()
    .BindConfiguration(EmailSettings.SectionName)
    .PostConfigure<IConfiguration>((settings, config) => settings.ApplyDefaults(config["App:Name"]));
builder.Services.AddScoped<IMailSender, EmailSender>();

builder.Services.AddOptions<AuthSessionOptions>()
    .BindConfiguration(AuthSessionOptions.SectionName)
    .Validate(o => o.SessionMaxAgeDays is >= 1 and <= 365, "Auth:SessionMaxAgeDays doit être compris entre 1 et 365.")
    .ValidateOnStart();
builder.Services.AddScoped<IRefreshService, RefreshService>();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAccountStateCache, AccountStateCache>();
builder.Services.AddScoped<IAccountSessionRevoker, AccountSessionRevoker>();
// Garde de décodage des images : un seul budget de créneaux pour tout le processus.
builder.Services.AddSingleton(_ => new ImageDecodeGuard());
builder.Services.AddScoped<IFileUploadService, FileUploadService>();
builder.Services.AddScoped<IImageProcessingService, ImageProcessingService>();
builder.Services.AddScoped<IUserUploadService, UserUploadService>();
builder.Services.AddScoped<ITutorialMediaUploadService, TutorialMediaUploadService>();
builder.Services.AddScoped<IForumMediaUploadService, ForumMediaUploadService>();

builder.Services.AddScoped<IUserRepository, UserRepository>();

builder.Services.AddScoped<IFriendRequestService, FriendRequestService>();
builder.Services.AddScoped<ISlugService, SlugService>();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IStripeWebhookVerifier, StripeWebhookVerifier>();
builder.Services.AddScoped<IStripeService, StripeService>();
builder.Services.AddScoped<IDonationService, DonationService>();

// Services applicatifs Users extraits des controllers (sortie de l'accès EF).
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISecurityService, SecurityService>();
builder.Services.AddScoped<IUserAccountService, UserAccountService>();
builder.Services.AddScoped<IAdminUserService, AdminUserService>();

builder.Services.AddScoped<ITopicQueryService, TopicQueryService>();
builder.Services.AddScoped<ITopicControlService, TopicControlService>();
builder.Services.AddScoped<ITopicTranslationService, TopicTranslationService>();
builder.Services.AddScoped<ITopicService, TopicService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<IReactionService, ReactionService>();
builder.Services.AddScoped<IVoteService, VoteService>();
builder.Services.AddScoped<BoilerplateJWT.Infrastructure.Services.Application.Forum.IReportService,
    BoilerplateJWT.Infrastructure.Services.Application.Forum.ReportService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();

builder.Services.AddScoped<IModuleService, ModuleService>();
builder.Services.AddScoped<IModuleTransferService, ModuleTransferService>();
builder.Services.AddScoped<IModuleExportService, ModuleExportService>();
builder.Services.AddScoped<IModuleImportService, ModuleImportService>();
builder.Services.AddScoped<IModuleDuplicationService, ModuleDuplicationService>();
builder.Services.AddScoped<ILessonVersioningService, LessonVersioningService>();
builder.Services.AddScoped<ILessonService, LessonService>();
builder.Services.AddScoped<IProgressService, ProgressService>();
builder.Services.AddScoped<IAdminContentService, AdminContentService>();
builder.Services.AddScoped<IAdminModerationService, AdminModerationService>();
builder.Services.AddScoped<BoilerplateJWT.Infrastructure.Services.Application.Moderation.IModerationService,
    BoilerplateJWT.Infrastructure.Services.Application.Moderation.ModerationService>();

builder.Services.AddScoped<ISearchService, SearchService>();

// Inventaire SEO (feature 09) : alimente le sitemap dynamique généré par le front SSR.
builder.Services.AddScoped<BoilerplateJWT.Infrastructure.Services.Application.Seo.ISeoInventoryService,
    BoilerplateJWT.Infrastructure.Services.Application.Seo.SeoInventoryService>();

// Formulaire de contact (feature 21) : soumission publique + back-office admin.
builder.Services.AddScoped<BoilerplateJWT.Infrastructure.Services.Application.Support.IContactService,
    BoilerplateJWT.Infrastructure.Services.Application.Support.ContactService>();

// Admin maintenance (features 17/19) : services sans état, mémoïsés / lecture config.
builder.Services.AddSingleton<BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage.IStorageStatsService,
    BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage.StorageStatsService>();
builder.Services.AddSingleton<BoilerplateJWT.Infrastructure.Services.Application.Admin.Logs.ILogArchiveService,
    BoilerplateJWT.Infrastructure.Services.Application.Admin.Logs.LogArchiveService>();
// Migration one-shot des uploads vers le schéma par utilisateur (feature 40) : dépend d'AppDbContext -> Scoped.
builder.Services.AddScoped<BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage.IUploadMigrationService,
    BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage.UploadMigrationService>();

// Analytics admin (feature 35) : dépend d'AppDbContext scoped -> Scoped. Cache trafic 60 s interne.
builder.Services.AddScoped<BoilerplateJWT.Infrastructure.Services.Application.Admin.Stats.IAdminStatsService,
    BoilerplateJWT.Infrastructure.Services.Application.Admin.Stats.AdminStatsService>();

// Serveur MCP (connexion d'IA par les administrateurs) : jetons, scopes, outils. Cf. docs/MCP.md.
builder.Services.AddPvzfMcp(builder.Configuration);

// Sauvegardes (onglet super-admin + passe nocturne des médias) : inertes sans section Backup.
builder.Services.AddBackups(builder.Configuration);

// i18n : résolveur sans état (cf. spec i18n-system §3) + RequestLocalization.
builder.Services.AddSingleton<ILanguageResolver, LanguageResolver>();

// Development uniquement : seed du compte E2E pré-vérifié (cf. DevelopmentSeeder).
// Non enregistré dans les autres environnements — toute résolution hors Development échoue.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddScoped<DevelopmentSeeder>();
}


builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(builder.Environment.IsDevelopment() ? LogLevel.Debug : LogLevel.Information);
// Détail complet en Development uniquement ; ailleurs, URL et chaînes de requête restent hors du journal.
if (!builder.Environment.IsDevelopment())
{
    LogRedaction.Apply(builder.Logging);
}

builder.Services.AddMemoryCache();

// Contrat d'erreur normalisé (RFC 7807) + handler global : remplace les try/catch
// dispersés des controllers et l'exposition d'ex.Message en 500.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Origines front autorisées : partagées par CORS et le contrôle anti-CSRF des sessions.
SiteOrigins siteOrigins = SiteOrigins.FromConfiguration(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(siteOrigins);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular",
        p => p.WithOrigins(siteOrigins.All.ToArray())
              // Restreint aux méthodes/headers réellement utilisés (au lieu de AllowAny*).
              .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
              .WithHeaders("Content-Type", "Authorization", "X-Requested-With", "x-signalr-user-agent")
              .AllowCredentials());
});

var app = builder.Build();

// One-shot `migrate` (service compose `migrate`, restart "no") : applique les migrations
// EF puis rend la main, avant que la nouvelle version de l'API ne démarre. Un échec
// arrête le déploiement pendant que l'ancienne version continue de servir.
if (args.Contains("migrate", StringComparer.Ordinal))
{
    using var migrationScope = app.Services.CreateScope();
    var migrationDb = migrationScope.ServiceProvider.GetRequiredService<AppDbContext>();
    await migrationDb.Database.MigrateAsync();
    // Rôle de lecture de la sauvegarde d'infra-vps : seulement si le calque prod fournit son mot de passe.
    await BackupRoleProvisioner.EnsureAsync(
        migrationDb,
        migrationScope.ServiceProvider.GetRequiredService<IOptions<BackupOptions>>().Value.Role,
        app.Logger);
    return;
}

// Development uniquement : applique les migrations EF au démarrage puis seed le compte
// E2E pré-vérifié (parcours authentifiés Playwright). Jamais en Test/Production, où les
// migrations restent pilotées par la CI (`dotnet ef database update`, cf. workflows).
if (app.Environment.IsDevelopment())
{
    using var startupScope = app.Services.CreateScope();
    var db = startupScope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await startupScope.ServiceProvider.GetRequiredService<DevelopmentSeeder>().SeedAsync();
}

// En tête de pipeline : toute exception non gérée est convertie en ProblemDetails
// par GlobalExceptionHandler (401/400/500 selon le type), sans fuiter de détails en 500.
app.UseExceptionHandler();

// DOIT être enregistré AVANT UseAuthentication pour que Connection.RemoteIpAddress
// reflète l'IP réelle du client et non 127.0.0.1 (proxy Apache).
app.UseForwardedHeaders();

// Headers de sécurité transverses. HSTS uniquement en prod (HTTPS effectif).
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    // API JSON : aucune ressource active n'est servie en document → CSP verrouillée.
    headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
    if (app.Environment.IsProduction())
    {
        headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
    }
    await next();
});

// Médias publics servis en statique, directement consommables dans un <img src>.
// Scope STRICT aux sous-dossiers concernés :
//   - forum-media / lesson-media : médias embarqués dans le markdown public.
//   - profile-pictures : avatars, déjà publics (exposés à tout visiteur via
//     GET /api/user/public/{slug}/pdp) ; nécessaires aux previews admin (storage)
//     et à l'affichage des médias utilisateur.
// Les médias privés (uploads/messages) restent NON exposés : accès gaté par leur
// endpoint contrôleur dédié (cf. MessagingController).
var webRoot = app.Environment.WebRootPath
    ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
foreach (var mediaFolder in new[] { "forum-media", "lesson-media", "profile-pictures" })
{
    var mediaPath = Path.Combine(webRoot, "uploads", mediaFolder);
    Directory.CreateDirectory(mediaPath);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(mediaPath),
        RequestPath = $"/uploads/{mediaFolder}",
    });
}

// Schéma par utilisateur (feature 40) : uploads/users/{id}/{forum|lesson|avatar} sont les
// équivalents PUBLICS des dossiers hérités ci-dessus (médias markdown forum/leçon, avatar) et
// doivent donc être servis en statique, exactement comme leurs prédécesseurs. Faute de quoi tout
// média uploadé après la bascule renvoie 404 (markdown public + previews admin/médias).
// Default-deny : on whiteliste STRICTEMENT les catégories publiques ; uploads/users/{id}/messages
// reste EXCLU et n'est accessible que via son endpoint contrôleur gaté (cf. MessagingController).
var userMediaRoot = Path.Combine(webRoot, "uploads", "users");
Directory.CreateDirectory(userMediaRoot);
var publicUserMedia = new System.Text.RegularExpressions.Regex(
    @"^/uploads/users/\d+/(?:forum|lesson|avatar)/",
    System.Text.RegularExpressions.RegexOptions.Compiled
        | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
app.UseWhen(
    ctx => publicUserMedia.IsMatch(ctx.Request.Path.Value ?? string.Empty),
    branch => branch.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(userMediaRoot),
        RequestPath = "/uploads/users",
    }));

// /api/mcp : kill switch, Origin, taille, jeton MCP et débit, AVANT CORS et l'auth du site.
app.UsePvzfMcpGateway();

app.UseCors("AllowAngular");

// Anti-CSRF : requête mutante ou hub SignalR avec cookie de session => Origin/Referer du site.
// Après la passerelle MCP (jeton Bearer, jamais de cookie) et avant l'authentification.
app.UseMiddleware<SessionOriginGuardMiddleware>();

// Sonde de vivacité (healthcheck conteneur) : aucune dépendance vérifiée, pour qu'une
// panne de base ne fasse pas boucler l'API en redémarrages. Court-circuitée après le
// routage : ni audit, ni authentification à chaque sonde.
app.MapHealthChecks("/health/live").ShortCircuit();

// Connexion fermée à l'expiration du jeton d'accès : un compte révoqué, gelé ou rétrogradé ne
// garde pas un canal temps réel ouvert ; le client rouvre sa session puis se reconnecte.
app.MapHub<NotificationHub>("/api/hubs/notification", o => o.CloseOnAuthenticationExpiration = true);

// Ces deux middlewares doivent venir avant MapControllers()
app.UseAuthentication();
app.UseAuthorization();

// Après l'authentification : le claim `lang` est disponible pour le provider i18n.
var supportedCultures = SupportedLanguages.All.Keys
    .Select(c => new CultureInfo(c))
    .ToList();
var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(SupportedLanguages.Default),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures,
};
localizationOptions.RequestCultureProviders.Insert(
    0, new ResolvedLanguageCultureProvider(app.Services.GetRequiredService<ILanguageResolver>()));
app.UseRequestLocalization(localizationOptions);

app.UseMiddleware<AuditLogMiddleware>();

app.MapControllers();
app.MapPvzfMcp();
app.Run();

// Point d'entrée exposé aux tests d'intégration (WebApplicationFactory).
public partial class Program;
