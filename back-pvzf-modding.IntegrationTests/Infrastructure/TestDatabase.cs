using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Infrastructure;

/// <summary>Base jetable du serveur de test, supprimée (WITH FORCE) à la libération.</summary>
public sealed class TestDatabase(string name, string connectionString) : IAsyncDisposable
{
    public string Name { get; } = name;

    public string ConnectionString { get; } = connectionString;

    public AppDbContext CreateContext() => CreateContext(ConnectionString);

    /// <summary>Même configuration que Program.cs (UseNpgsql sur la chaîne de connexion).</summary>
    public static AppDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .Options);

    public async ValueTask DisposeAsync()
    {
        await using (NpgsqlConnection pooled = new(ConnectionString))
        {
            NpgsqlConnection.ClearPool(pooled);
        }
        await PostgresServer.DropDatabaseAsync(Name);
    }
}

/// <summary>
/// Base des tests de services : une base neuve, migrée, par test (xUnit instancie la classe à
/// chaque test). <see cref="Db"/> sert à amorcer ; <see cref="NewContext"/> donne un contexte
/// vierge (sans cache de suivi) pour relire ce que le service a vraiment écrit.
/// </summary>
public abstract class DatabaseTest : IAsyncLifetime
{
    private readonly List<AppDbContext> _contexts = [];

    protected TestDatabase Database { get; private set; } = null!;

    protected AppDbContext Db { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Database = await PostgresServer.CreateMigratedDatabaseAsync();
        Db = NewContext();
    }

    protected AppDbContext NewContext()
    {
        AppDbContext context = Database.CreateContext();
        _contexts.Add(context);
        return context;
    }

    public async Task DisposeAsync()
    {
        foreach (AppDbContext context in _contexts)
            await context.DisposeAsync();
        await Database.DisposeAsync();
    }
}
