using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using Xunit;

namespace BoilerplateJWT.Tests.Admin.Backups
{
    public sealed class BackupObjectKeyTests
    {
        [Theory]
        [InlineData(BackupTrigger.Nightly, BackupContent.Media, "prod/2026/01/20260105T030000Z-nuit-medias.tar.gz.age")]
        [InlineData(BackupTrigger.Manual, BackupContent.Database, "prod/2026/01/20260105T030000Z-manuelle-base.dump.age")]
        public void Key_IsReadable_AndRoundTrips(BackupTrigger trigger, BackupContent content, string expected)
        {
            BackupObjectKey key = new("prod", new DateTimeOffset(2026, 1, 5, 4, 0, 0, TimeSpan.FromHours(1)), trigger, content);

            Assert.Equal(expected, key.Key);
            Assert.True(BackupObjectKey.TryParse(expected, out BackupObjectKey parsed));
            Assert.Equal(key with { CreatedAt = key.CreatedAt.ToUniversalTime() }, parsed);
        }

        [Theory]
        [InlineData("prod/2026/01/20260105T030000Z-nuit-medias.dump.age")]        // extension du mauvais contenu
        [InlineData("prod/2026/02/20260105T030000Z-nuit-medias.tar.gz.age")]      // dossier mois incohérent
        [InlineData("prod/2026/01/20261305T030000Z-nuit-medias.tar.gz.age")]      // date impossible
        [InlineData("Prod/2026/01/20260105T030000Z-nuit-medias.tar.gz.age")]      // environnement hors schéma
        [InlineData("prod/2026/01/20260105T030000Z-hebdo-medias.tar.gz.age")]
        [InlineData("prod/notes.txt")]
        public void TryParse_RejectsForeignKeys(string key)
        {
            Assert.False(BackupObjectKey.TryParse(key, out _));
        }

        [Fact]
        public void Prefix_EndsWithSlash()
        {
            Assert.Equal("local/", BackupObjectKey.PrefixOf("local"));
        }
    }
}
