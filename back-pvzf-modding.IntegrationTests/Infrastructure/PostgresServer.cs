using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace BoilerplateJWT.IntegrationTests.Infrastructure;

/// <summary>
/// Un seul serveur PostgreSQL pour tout le run (conteneur Testcontainers, même image que
/// <c>compose.yaml</c>), et une base modèle migrée UNE fois : chaque test reçoit sa propre base,
/// clonée du modèle (<c>CREATE DATABASE … TEMPLATE</c>, quelques dizaines de ms), donc isolée
/// sans payer les migrations à chaque fois. Le conteneur est retiré par le reaper de
/// Testcontainers à la fin du processus.
/// </summary>
public static class PostgresServer
{
    /// <summary>Image de <c>compose.yaml</c> : on teste le moteur de la prod, pas un autre.</summary>
    public const string Image = "postgres:18-alpine";

    private const string TemplateDatabase = "pvzf_it_template";

    private static readonly Lazy<Task<PostgreSqlContainer>> Container =
        new(StartAsync, LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly Lazy<Task> Template =
        new(MigrateTemplateAsync, LazyThreadSafetyMode.ExecutionAndPublication);

    // CREATE DATABASE … TEMPLATE refuse toute autre session sur le modèle : les clones passent un par un.
    private static readonly SemaphoreSlim CreateLock = new(1, 1);

    /// <summary>Base clonée du modèle migré (schéma courant, vide de données).</summary>
    public static async Task<TestDatabase> CreateMigratedDatabaseAsync()
    {
        await Template.Value;
        return await CreateDatabaseAsync(TemplateDatabase);
    }

    /// <summary>Base vide (aucune migration) : migrations depuis zéro, montée de version.</summary>
    public static Task<TestDatabase> CreateEmptyDatabaseAsync() => CreateDatabaseAsync(template: null);

    /// <summary>Chaîne de connexion superutilisateur sur une base donnée du serveur.</summary>
    public static async Task<string> ConnectionStringAsync(string database)
    {
        PostgreSqlContainer container = await Container.Value;
        return new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = database }.ConnectionString;
    }

    internal static async Task DropDatabaseAsync(string name)
    {
        await using NpgsqlConnection admin = await OpenAdminAsync();
        await using NpgsqlCommand drop = new($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }

    internal static async Task<NpgsqlConnection> OpenAdminAsync()
    {
        NpgsqlConnection connection = new(await ConnectionStringAsync("postgres"));
        await connection.OpenAsync();
        return connection;
    }

    private static async Task<TestDatabase> CreateDatabaseAsync(string? template)
    {
        string name = $"it_{Guid.NewGuid():N}";
        string sql = template is null
            ? $"CREATE DATABASE \"{name}\""
            : $"CREATE DATABASE \"{name}\" TEMPLATE \"{template}\"";

        await CreateLock.WaitAsync();
        try
        {
            await using NpgsqlConnection admin = await OpenAdminAsync();
            await using NpgsqlCommand create = new(sql, admin);
            await create.ExecuteNonQueryAsync();
        }
        finally
        {
            CreateLock.Release();
        }

        return new TestDatabase(name, await ConnectionStringAsync(name));
    }

    private static async Task<PostgreSqlContainer> StartAsync()
    {
        PostgreSqlContainer container = new PostgreSqlBuilder(Image)
            .WithDatabase("postgres")
            .WithUsername("postgres")
            .WithPassword("postgres")
            // Durabilité inutile pour des bases jetables : divise le temps des migrations.
            .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off")
            .Build();
        await container.StartAsync();
        return container;
    }

    private static async Task MigrateTemplateAsync()
    {
        await using (NpgsqlConnection admin = await OpenAdminAsync())
        await using (NpgsqlCommand create = new($"CREATE DATABASE \"{TemplateDatabase}\"", admin))
        {
            await create.ExecuteNonQueryAsync();
        }

        string connectionString = await ConnectionStringAsync(TemplateDatabase);
        await using (AppDbContext db = TestDatabase.CreateContext(connectionString))
        {
            await db.Database.MigrateAsync();
        }

        // Plus aucune session sur le modèle, sinon le premier clone échoue.
        await using NpgsqlConnection pooled = new(connectionString);
        NpgsqlConnection.ClearPool(pooled);
    }
}
