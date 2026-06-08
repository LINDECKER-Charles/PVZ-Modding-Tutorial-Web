using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Localization;
using Serilog;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.API_Layer.Hubs.Core;
using BoilerplateJWT.API_Layer.Middleware;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Repositories.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Friends;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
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
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownProxies.Add(IPAddress.Loopback);
    options.KnownProxies.Add(IPAddress.IPv6Loopback);
    options.ForwardLimit = 1;
});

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
            var token = context.Request.Cookies["access_token"];
            if (!string.IsNullOrEmpty(token))
            {
                context.Token = token;
            }
            return Task.CompletedTask;
        }
    };
});

if (builder.Environment.IsProduction())
{
    Log.Logger = new LoggerConfiguration()
        .WriteTo.File(
            builder.Configuration["App:SystemLogsPath"]
            ?? "logs/system/app-.log",
            rollingInterval: RollingInterval.Day
        )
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

builder.Services.AddScoped<INotificationService, NotificationService>();


builder.Services.AddSingleton<IBackgroundTaskQueue, BackgroundTaskQueue>();
builder.Services.AddSingleton<IRateLimiter, RateLimiter>();

builder.Services.AddHostedService<QueuedHostedService>();
builder.Services.AddScoped<IMailSender, EmailSender>();

builder.Services.AddScoped<IRefreshService, RefreshService>();
builder.Services.AddScoped<IFileUploadService, FileUploadService>();
builder.Services.AddScoped<IUserUploadService, UserUploadService>();
builder.Services.AddScoped<ITutorialMediaUploadService, TutorialMediaUploadService>();

builder.Services.AddScoped<IUserRepository, UserRepository>();

builder.Services.AddScoped<IFriendRequestService, FriendRequestService>();
builder.Services.AddScoped<ISlugService, SlugService>();
builder.Services.AddScoped<IStripeService, StripeService>();

builder.Services.AddScoped<ITopicService, TopicService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<IReactionService, ReactionService>();
builder.Services.AddScoped<IVoteService, VoteService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();

builder.Services.AddScoped<IModuleService, ModuleService>();
builder.Services.AddScoped<ILessonService, LessonService>();
builder.Services.AddScoped<IProgressService, ProgressService>();
builder.Services.AddScoped<IAdminContentService, AdminContentService>();

builder.Services.AddScoped<ISearchService, SearchService>();

// i18n : résolveur sans état (cf. spec i18n-system §3) + RequestLocalization.
builder.Services.AddSingleton<ILanguageResolver, LanguageResolver>();


builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Debug);

builder.Services.AddMemoryCache();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular",
        p => p.WithOrigins(builder.Configuration["App:BaseUrl"] ?? "http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials());
});

var app = builder.Build();

// DOIT être enregistré AVANT UseAuthentication pour que Connection.RemoteIpAddress
// reflète l'IP réelle du client et non 127.0.0.1 (proxy Apache).
app.UseForwardedHeaders();

app.UseCors("AllowAngular");

app.MapHub<NotificationHub>("/api/hubs/notification");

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
app.Run();
