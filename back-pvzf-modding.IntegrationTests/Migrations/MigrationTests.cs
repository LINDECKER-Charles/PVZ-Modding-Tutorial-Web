using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace BoilerplateJWT.IntegrationTests.Migrations;

/// <summary>
/// Garde des migrations EF, sur le moteur de la prod :
/// <list type="bullet">
/// <item>le modèle du code n'a aucun changement sans migration (<c>has-pending-model-changes</c>) ;</item>
/// <item>toutes les migrations s'appliquent sur une base vide (installation neuve, pile locale) ;</item>
/// <item>une base au schéma de la release précédente, peuplée, monte à la version courante sans
/// perdre une ligne (c'est le chemin réel d'un déploiement : le one-shot <c>migrate</c>).</item>
/// </list>
/// </summary>
public sealed class MigrationTests(ITestOutputHelper output)
{
    /// <summary>
    /// Dernière migration de la release en production. La CI la lit sur <c>origin/main</c>
    /// (scripts/ci/baseline-migration.sh), <c>test.ps1</c> sur <c>main</c> ; à défaut,
    /// l'avant-dernière migration du code (au moins la dernière est éprouvée sur données).
    /// </summary>
    public const string BaselineVariable = "PVZF_IT_BASELINE_MIGRATION";

    /// <summary>
    /// Tables qu'une migration postérieure à la baseline vide VOLONTAIREMENT (justifier chaque entrée).
    /// Toute autre perte de ligne fait échouer la montée de version.
    /// </summary>
    private static readonly HashSet<string> IntendedDataLoss = [];

    [Fact]
    public async Task Model_has_no_change_missing_a_migration()
    {
        await using TestDatabase database = await PostgresServer.CreateEmptyDatabaseAsync();
        await using AppDbContext db = database.CreateContext();

        Assert.False(
            db.Database.HasPendingModelChanges(),
            "Le modèle EF diffère du dernier instantané : ajouter une migration (dotnet ef migrations add <Nom>).");
    }

    [Fact]
    public async Task Every_migration_applies_on_an_empty_database()
    {
        await using TestDatabase database = await PostgresServer.CreateEmptyDatabaseAsync();
        await using AppDbContext db = database.CreateContext();

        await db.Database.MigrateAsync();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task Previous_release_schema_with_data_upgrades_without_losing_rows()
    {
        await using TestDatabase database = await PostgresServer.CreateEmptyDatabaseAsync();
        string[] migrations;
        string baseline;
        await using (AppDbContext db = database.CreateContext())
        {
            migrations = db.Database.GetMigrations().ToArray();
            baseline = ResolveBaseline(migrations);
            await db.GetService<IMigrator>().MigrateAsync(baseline);
        }

        IReadOnlyDictionary<string, long> before;
        await using (NpgsqlConnection connection = new(database.ConnectionString))
        {
            await connection.OpenAsync();
            SchemaSeeder seeder = new(connection);
            before = await seeder.SeedAllTablesAsync();
            foreach (string line in seeder.Log)
                output.WriteLine(line);
        }

        int upgradeSteps = migrations.Length - 1 - Array.IndexOf(migrations, baseline);
        output.WriteLine($"Baseline {baseline} : {before.Count} tables amorcées, {upgradeSteps} migration(s) à monter.");
        Assert.All(before, table => Assert.True(table.Value > 0, $"Table {table.Key} vide après amorçage."));

        await using (AppDbContext db = database.CreateContext())
        {
            await db.Database.MigrateAsync();
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }

        await using (NpgsqlConnection connection = new(database.ConnectionString))
        {
            await connection.OpenAsync();
            HashSet<string> remaining = await SchemaSeeder.ReadTablesAsync(connection);
            IReadOnlyDictionary<string, long> after = await SchemaSeeder.CountRowsAsync(
                connection, before.Keys.Where(remaining.Contains));

            List<string> lost = after
                .Where(t => t.Value < before[t.Key] && !IntendedDataLoss.Contains(t.Key))
                .Select(t => $"{t.Key} : {before[t.Key]} -> {t.Value}")
                .ToList();
            Assert.True(lost.Count == 0, "Lignes perdues par la montée de version : " + string.Join("; ", lost));
        }
    }

    private static string ResolveBaseline(string[] migrations)
    {
        string? configured = Environment.GetEnvironmentVariable(BaselineVariable);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            Assert.True(migrations.Contains(configured.Trim()),
                $"{BaselineVariable}={configured} : migration inconnue du code (historique réécrit ?).");
            return configured.Trim();
        }

        Assert.True(migrations.Length >= 2, "Au moins deux migrations sont nécessaires pour une montée de version.");
        return migrations[^2];
    }
}
