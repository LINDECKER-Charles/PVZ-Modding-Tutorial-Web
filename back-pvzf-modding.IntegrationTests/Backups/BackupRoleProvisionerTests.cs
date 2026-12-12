using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Data.Roles;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Backups;

/// <summary>
/// Rôle de la sauvegarde d'infra-vps posé sur un vrai serveur, droits prouvés en se CONNECTANT
/// comme lui : lecture de tout, INSERT des neuf colonnes du journal, rien d'autre. Les rôles sont
/// globaux au cluster : nom unique par test, supprimé en fin de test (DROP OWNED BY + DROP ROLE).
/// Connexions du rôle sans pool et une à la fois (CONNECTION LIMIT 2).
/// </summary>
public sealed class BackupRoleProvisionerTests : IAsyncLifetime
{
    private const string InsufficientPrivilege = "42501";
    private const string InvalidPassword = "28P01";

    private readonly string _role = $"it_backup_{Guid.NewGuid():N}"[..22];
    private TestDatabase _database = null!;

    public async Task InitializeAsync() => _database = await PostgresServer.CreateMigratedDatabaseAsync();

    public async Task DisposeAsync()
    {
        try
        {
            await using NpgsqlConnection admin = await OpenSuperuserAsync();
            await ExecuteAsync(admin, $"""
                DO $cleanup$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = '{_role}') THEN
                        DROP OWNED BY "{_role}";
                        DROP ROLE "{_role}";
                    END IF;
                END
                $cleanup$;
                """);
        }
        finally
        {
            await _database.DisposeAsync();
        }
    }

    [Fact]
    public async Task Creates_the_role_with_exact_attributes_then_a_second_pass_changes_nothing()
    {
        string password = NewPassword();

        await EnsureAsync(password);

        await using (NpgsqlConnection admin = await OpenSuperuserAsync())
        {
            await using NpgsqlCommand attributes = new(
                "SELECT rolcanlogin, rolsuper, rolcreatedb, rolcreaterole, rolreplication, rolbypassrls, rolconnlimit " +
                "FROM pg_catalog.pg_roles WHERE rolname = @role", admin);
            attributes.Parameters.AddWithValue("role", _role);
            await using NpgsqlDataReader row = await attributes.ExecuteReaderAsync();
            Assert.True(await row.ReadAsync(), "Rôle absent après le premier passage.");
            Assert.True(row.GetBoolean(0));
            Assert.False(row.GetBoolean(1));
            Assert.False(row.GetBoolean(2));
            Assert.False(row.GetBoolean(3));
            Assert.False(row.GetBoolean(4));
            Assert.False(row.GetBoolean(5));
            Assert.Equal(2, row.GetInt32(6));
        }

        Assert.Equal(["pg_read_all_data"], await MembershipsAsync());
        string verifier = await StoredVerifierAsync();
        Assert.StartsWith("SCRAM-SHA-256$", verifier);

        // Même mot de passe : le vérificateur (sel aléatoire) n'est pas reposé.
        await EnsureAsync(password);
        Assert.Equal(verifier, await StoredVerifierAsync());
        Assert.Equal(["pg_read_all_data"], await MembershipsAsync());
    }

    [Fact]
    public async Task Connected_role_reads_everything_and_journals_but_cannot_alter_anything()
    {
        string password = NewPassword();
        await EnsureAsync(password);

        await using NpgsqlConnection role = await OpenAsRoleAsync(password);

        await ScalarAsync(role, "SELECT count(*) FROM public.\"Users\"");
        await ScalarAsync(role, "SELECT count(*) FROM public.backup_run");
        await ExecuteAsync(role, $"""
            INSERT INTO public.backup_run ({BackupRoleProvisioner.JournalColumns})
            VALUES ('pvzf', 'backup', now() - interval '2 minutes', now(), true, 4096, 512, NULL, NULL)
            """);
        Assert.Equal(1L, await ScalarAsync(role, "SELECT count(*) FROM public.backup_run"));

        await AssertDeniedAsync(role, "UPDATE public.backup_run SET succeeded = false");
        await AssertDeniedAsync(role, "DELETE FROM public.backup_run");
        await AssertDeniedAsync(role,
            "INSERT INTO public.backup_run (base, step, started_at, finished_at, succeeded, recorded_at) " +
            "VALUES ('pvzf', 'backup', now(), now(), true, now())");
        await AssertDeniedAsync(role, "INSERT INTO public.\"Tags\" (\"Slug\", \"Name\") VALUES ('it-intrus', 'intrus')");
        await AssertDeniedAsync(role, "DELETE FROM public.\"Users\"");
    }

    [Fact]
    public async Task A_new_password_replaces_the_old_one()
    {
        string first = NewPassword();
        string second = NewPassword();
        await EnsureAsync(first);
        string firstVerifier = await StoredVerifierAsync();

        await EnsureAsync(second);

        Assert.NotEqual(firstVerifier, await StoredVerifierAsync());
        await using (NpgsqlConnection _ = await OpenAsRoleAsync(second)) { }
        PostgresException refused = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await using NpgsqlConnection _ = await OpenAsRoleAsync(first);
        });
        Assert.Equal(InvalidPassword, refused.SqlState);
    }

    [Fact]
    public async Task A_parasite_membership_granted_by_hand_is_revoked_on_the_next_pass()
    {
        string password = NewPassword();
        await EnsureAsync(password);
        const string Intrusion = "INSERT INTO public.\"Tags\" (\"Slug\", \"Name\") VALUES ('it-intrus', 'intrus')";

        await using (NpgsqlConnection admin = await OpenSuperuserAsync())
            await ExecuteAsync(admin, $"GRANT pg_write_all_data TO \"{_role}\"");
        await using (NpgsqlConnection role = await OpenAsRoleAsync(password))
            await ExecuteAsync(role, Intrusion); // la dérive est bien effective…

        await EnsureAsync(password);

        Assert.Equal(["pg_read_all_data"], await MembershipsAsync());
        await using (NpgsqlConnection role = await OpenAsRoleAsync(password))
            await AssertDeniedAsync(role, Intrusion.Replace("it-intrus", "it-intrus-2")); // …puis reprise
    }

    // --------------------------------------------------------------------------------------

    private static string NewPassword() => $"{Guid.NewGuid():N}";

    private async Task EnsureAsync(string password)
    {
        await using AppDbContext db = _database.CreateContext();
        await BackupRoleProvisioner.EnsureAsync(
            db, new BackupRoleOptions { Name = _role, Password = password }, NullLogger.Instance);
    }

    private async Task<string> StoredVerifierAsync()
    {
        await using NpgsqlConnection admin = await OpenSuperuserAsync();
        await using NpgsqlCommand command = new("SELECT rolpassword FROM pg_catalog.pg_authid WHERE rolname = @role", admin);
        command.Parameters.AddWithValue("role", _role);
        return (string)(await command.ExecuteScalarAsync())!;
    }

    private async Task<List<string>> MembershipsAsync()
    {
        await using NpgsqlConnection admin = await OpenSuperuserAsync();
        await using NpgsqlCommand command = new(
            "SELECT m.roleid::regrole::text FROM pg_catalog.pg_auth_members m " +
            "WHERE m.member = (SELECT oid FROM pg_catalog.pg_roles WHERE rolname = @role) ORDER BY 1", admin);
        command.Parameters.AddWithValue("role", _role);
        List<string> roles = [];
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            roles.Add(reader.GetString(0));
        return roles;
    }

    private async Task<NpgsqlConnection> OpenSuperuserAsync()
    {
        NpgsqlConnection connection = new(_database.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private async Task<NpgsqlConnection> OpenAsRoleAsync(string password)
    {
        NpgsqlConnection connection = new(new NpgsqlConnectionStringBuilder(_database.ConnectionString)
        {
            Username = _role,
            Password = password,
            Pooling = false,
        }.ConnectionString);
        try
        {
            await connection.OpenAsync();
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using NpgsqlCommand command = new(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using NpgsqlCommand command = new(sql, connection);
        return await command.ExecuteScalarAsync();
    }

    private static async Task AssertDeniedAsync(NpgsqlConnection connection, string sql)
    {
        PostgresException denied = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(connection, sql));
        Assert.Equal(InsufficientPrivilege, denied.SqlState);
    }
}
