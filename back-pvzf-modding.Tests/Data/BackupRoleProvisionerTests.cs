using BoilerplateJWT.Infrastructure.Data.Roles;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using Xunit;

namespace BoilerplateJWT.Tests.Data
{
    /// <summary>
    /// Rôle de la sauvegarde d'infra-vps : SQL d'un passage (création seulement si absent,
    /// mot de passe seulement s'il change, droits exacts du contrat APPLICATIONS §7), validation
    /// de la configuration et vérificateur SCRAM.
    /// </summary>
    public sealed class BackupRoleProvisionerTests
    {
        private const string Password = "0123456789abcdef0123456789abcdef";

        [Fact]
        public void Sql_ForNewRole_CreatesItWithExactRights()
        {
            string sql = BackupRoleProvisioner.BuildSql("pvzf_modding_sauvegarde", exists: false);

            Assert.Contains("CREATE ROLE \"pvzf_modding_sauvegarde\";", sql);
            Assert.Contains(
                "LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS CONNECTION LIMIT 2", sql);
            Assert.DoesNotContain("PASSWORD", sql);
            Assert.Contains("GRANT pg_read_all_data TO \"pvzf_modding_sauvegarde\";", sql);
            Assert.Contains("REVOKE ALL ON public.backup_run FROM \"pvzf_modding_sauvegarde\";", sql);
            Assert.Contains(
                "GRANT INSERT (base, step, started_at, finished_at, succeeded, bytes_read, bytes_added, repository_bytes, detail) "
                + "ON public.backup_run TO \"pvzf_modding_sauvegarde\";",
                sql);
            Assert.DoesNotContain(Password, sql);
            // ExecuteSqlRaw formate la chaîne : aucune accolade ne doit y entrer.
            Assert.DoesNotContain("{", sql);
        }

        [Fact]
        public void Sql_ForExistingRole_DoesNotRecreateIt()
        {
            string sql = BackupRoleProvisioner.BuildSql("pvzf_modding_sauvegarde", exists: true);

            Assert.DoesNotContain("CREATE ROLE", sql);
            Assert.Contains("GRANT INSERT", sql);
        }

        [Fact]
        public void PasswordSql_SetsOnlyTheVerifier()
        {
            string verifier = ScramVerifier.Create(Password);

            string sql = BackupRoleProvisioner.BuildPasswordSql("pvzf_modding_sauvegarde", verifier);

            Assert.Equal($"ALTER ROLE \"pvzf_modding_sauvegarde\" PASSWORD '{verifier}';", sql);
            Assert.DoesNotContain(Password, sql);
        }

        [Theory]
        [InlineData("Bad-Name", Password)]
        [InlineData("x\"; DROP TABLE users; --", Password)]
        [InlineData("pvzf_modding_sauvegarde", "short")]
        [InlineData("pvzf_modding_sauvegarde", "0123456789abcdef'; --")]
        public void Validate_RejectsWhatCannotEnterSql(string name, string password)
        {
            Assert.Throws<InvalidOperationException>(() =>
                BackupRoleProvisioner.Validate(new BackupRoleOptions { Name = name, Password = password }));
        }

        [Fact]
        public void BuildSql_RejectsForgedVerifier()
        {
            Assert.Throws<ArgumentException>(() =>
                BackupRoleProvisioner.BuildPasswordSql("pvzf_modding_sauvegarde", "x'; DROP ROLE postgres; --"));
            Assert.Throws<ArgumentException>(() => BackupRoleProvisioner.BuildSql("x\"; DROP ROLE postgres; --", exists: true));
        }

        [Fact]
        public void Scram_Create_Matches_OnlyItsPassword()
        {
            string verifier = ScramVerifier.Create(Password);

            Assert.StartsWith("SCRAM-SHA-256$4096:", verifier);
            Assert.True(ScramVerifier.Matches(Password, verifier));
            Assert.False(ScramVerifier.Matches(Password + "x", verifier));
            Assert.NotEqual(verifier, ScramVerifier.Create(Password));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("md5a3556571e93b0d20722ba62be61e8c2d")]
        [InlineData("SCRAM-SHA-256$4096:%%%$a:b")]
        public void Scram_Matches_RejectsOtherForms(string? stored)
        {
            Assert.False(ScramVerifier.Matches(Password, stored));
        }

        [Fact]
        public void Scram_Matches_RejectsOtherIterationCount()
        {
            byte[] salt = new byte[16];
            Assert.False(ScramVerifier.Matches(Password, ScramVerifier.Format(Password, salt, ScramVerifier.Iterations + 1)));
            Assert.True(ScramVerifier.Matches(Password, ScramVerifier.Format(Password, salt, ScramVerifier.Iterations)));
        }

        [Fact]
        public void Scram_MatchesVerifierWrittenByPostgres()
        {
            // Écrit par PostgreSQL 18 (CREATE ROLE … PASSWORD 'pencil', puis pg_authid.rolpassword).
            const string written =
                "SCRAM-SHA-256$4096:MP85PSEMnsdkETrjMQhbTg==$0AeNAmrVY/XbcTWCq8sjZB46lbr2cA+guEgx0++rU9s="
                + ":tPFudlI0wcEEdFUs2Izt3aVe6ouuRhDhLWyzobu+0WE=";

            Assert.True(ScramVerifier.Matches("pencil", written));
            Assert.Equal(written, ScramVerifier.Format("pencil", Convert.FromBase64String("MP85PSEMnsdkETrjMQhbTg=="), 4096));
        }
    }
}
