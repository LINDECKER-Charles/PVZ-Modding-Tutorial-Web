using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Infrastructure;

/// <summary>
/// Le VRAI pipeline HTTP (Program.cs : middlewares, auth par cookie, filtres, contrôleurs,
/// services) branché sur une base PostgreSQL réelle. Environnement « Testing » : ni migration au
/// démarrage (la base est déjà migrée), ni seed, ni Serilog. Racine de contenu temporaire : aucun
/// appsettings du poste, médias et journal d'audit isolés.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string JwtKey = "integration-tests-signing-key-0123456789abcdef0123";
    public const string SiteOrigin = "http://site.it";

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"pvzf-it-{Guid.NewGuid():N}");
    private readonly string _connectionString;
    private readonly IReadOnlyDictionary<string, string?> _settings;

    public ApiFactory(string connectionString, IReadOnlyDictionary<string, string?>? settings = null)
    {
        _connectionString = connectionString;
        _settings = settings ?? new Dictionary<string, string?>();
        Directory.CreateDirectory(Path.Combine(_root, "wwwroot"));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseContentRoot(_root);
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseSetting("App:JWTKey", JwtKey);
        builder.UseSetting("App:JWTIssuer", "pvzf-it");
        builder.UseSetting("App:JWTAudience", "pvzf-it");
        builder.UseSetting("App:LogsPath", Path.Combine(_root, "audit") + Path.DirectorySeparatorChar);
        builder.UseSetting("App:BaseUrl", SiteOrigin);
        foreach ((string key, string? value) in _settings)
            builder.UseSetting(key, value);

        // Ceinture et bretelles : la chaîne est déjà lue par Program, mais on réenregistre le
        // contexte pour ne dépendre d'aucun ordre de chargement de la configuration.
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseNpgsql(_connectionString));
        });
    }

    /// <summary>
    /// Client authentifié comme <paramref name="user"/> par le cookie de session du site, avec
    /// l'<c>Origin</c> du site comme le navigateur (contrôle anti-CSRF des requêtes mutantes).
    /// </summary>
    public HttpClient ClientFor(User? user)
    {
        HttpClient client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Origin", SiteOrigin);
        if (user != null)
        {
            string cookie = AuthCookieNames.AccessToken(Services.GetRequiredService<IHostEnvironment>());
            client.DefaultRequestHeaders.Add("Cookie", $"{cookie}={SessionJwtFor(user)}");
        }
        return client;
    }

    public string SessionJwtFor(User user) => Services.GetRequiredService<JwtService>().GenerateToken(user);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>
/// Fixture de classe pour les tests d'API : une base migrée + l'hôte HTTP, partagés par les tests
/// de la classe (démarrer l'hôte coûte ~1 s). Chaque test amorce ses propres données (slugs
/// uniques) et n'affirme que sur elles.
/// </summary>
public class ApiFixture : IAsyncLifetime
{
    public TestDatabase Database { get; private set; } = null!;

    public ApiFactory Factory { get; private set; } = null!;

    protected virtual IReadOnlyDictionary<string, string?> Settings { get; } = new Dictionary<string, string?>();

    public async Task InitializeAsync()
    {
        Database = await PostgresServer.CreateMigratedDatabaseAsync();
        Factory = new ApiFactory(Database.ConnectionString, Settings);
        _ = Factory.Server; // démarre l'hôte maintenant : une erreur de configuration échoue ici, pas au 1er test.
    }

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using AppDbContext db = Database.CreateContext();
        return await action(db);
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }
}
