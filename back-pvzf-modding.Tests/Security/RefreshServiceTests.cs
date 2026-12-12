using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    public class RefreshServiceTests : IDisposable
    {
        private readonly DbContextOptions<AppDbContext> _options;
        private readonly AppDbContext _db;
        private readonly RefreshService _service;

        public RefreshServiceTests()
        {
            _options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"refresh-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(_options);
            _service = new RefreshService(_db);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private async Task<User> SeedUser()
        {
            User u = new() { Email = "u@test.local", Slug = "u", Password = "x" };
            _db.Users.Add(u);
            await _db.SaveChangesAsync();
            return u;
        }

        [Fact]
        public async Task StartSessionAsync_PersistsHashedToken_AndReturnsPlain()
        {
            User user = await SeedUser();

            string plain = await _service.StartSessionAsync(user);

            Assert.Equal(64, plain.Length); // 256 bits hex
            RefreshToken stored = await _db.RefreshTokens.SingleAsync();
            Assert.NotEqual(plain, stored.Token);                 // hash, pas plain
            Assert.Equal(user.Id, stored.UserId);
            Assert.True(stored.ExpiresAt > DateTime.UtcNow.AddDays(6));
        }

        [Fact]
        public async Task StartSessionAsync_RotatesExistingToken()
        {
            User user = await SeedUser();
            string first = await _service.StartSessionAsync(user);

            // recharge la nav property pour simuler l'état applicatif
            user.RefreshToken = await _db.RefreshTokens.SingleAsync();

            string second = await _service.StartSessionAsync(user);

            Assert.NotEqual(first, second);
            // un seul RT subsiste : l'ancien a été supprimé
            Assert.Equal(1, await _db.RefreshTokens.CountAsync());
        }

        [Fact]
        public async Task InvalidateRefreshTokenAsync_RemovesToken()
        {
            User user = await SeedUser();
            await _service.StartSessionAsync(user);
            user.RefreshToken = await _db.RefreshTokens.SingleAsync();

            await _service.InvalidateRefreshTokenAsync(user);

            Assert.Equal(0, await _db.RefreshTokens.CountAsync());
        }

        [Fact]
        public async Task InvalidateRefreshTokenAsync_NoToken_IsNoOp()
        {
            User user = await SeedUser();
            await _service.InvalidateRefreshTokenAsync(user); // user.RefreshToken == null
            Assert.Equal(0, await _db.RefreshTokens.CountAsync());
        }

        // --- Courses entre deux requêtes simultanées du même user (logins concurrents) ---

        [Fact]
        public async Task StartSessionAsync_TokenDeletedByConcurrentRequest_StillIssuesNewToken()
        {
            // Reproduit la course observée : deux POST /login simultanés. Le perdant
            // tente de supprimer une ligne RT déjà supprimée par le gagnant
            // -> DELETE affecte 0 ligne -> DbUpdateConcurrencyException (réelle ici,
            // levée par le store partagé entre les deux contextes).
            User user = await SeedUser();
            await _service.StartSessionAsync(user);
            user.RefreshToken = await _db.RefreshTokens.SingleAsync();

            // La requête concurrente (autre contexte, même store) supprime la ligne.
            using (AppDbContext concurrent = new(_options))
            {
                RefreshToken row = await concurrent.RefreshTokens.SingleAsync();
                concurrent.RefreshTokens.Remove(row);
                await concurrent.SaveChangesAsync();
            }

            string plain = await _service.StartSessionAsync(user); // ne doit pas throw

            Assert.Equal(64, plain.Length);
            RefreshToken stored = await _db.RefreshTokens.AsNoTracking().SingleAsync();
            Assert.Equal(user.Id, stored.UserId);
        }

        [Fact]
        public async Task StartSessionAsync_ConcurrentInsertWonRace_RetriesOnceAndWins()
        {
            // Le login concurrent a déjà roté le token : sa ligne existe (index unique
            // sur UserId, relation 1-1) et notre premier SaveChanges d'insertion échoue.
            // Attendu : purge du token concurrent + un retry -> succès, pas d'exception.
            User user = await SeedUser();

            using (AppDbContext concurrent = new(_options))
            {
                concurrent.RefreshTokens.Add(new RefreshToken
                {
                    Token = new string('a', 64),
                    ExpiresAt = DateTime.UtcNow.AddDays(7),
                    SessionExpiresAt = DateTime.UtcNow.AddDays(30),
                    UserId = user.Id
                });
                await concurrent.SaveChangesAsync();
            }

            using FailingSaveDbContext db = new(_options, new DbUpdateException("unique index IX_RefreshTokens_UserId"));
            RefreshService service = new(db);
            User tracked = await db.Users.SingleAsync(u => u.Id == user.Id); // RefreshToken non chargé : on se croit sans RT

            string plain = await service.StartSessionAsync(tracked); // ne doit pas throw

            Assert.Equal(64, plain.Length);
            RefreshToken stored = await _db.RefreshTokens.AsNoTracking().SingleAsync();
            Assert.Equal(user.Id, stored.UserId);
            Assert.NotEqual(new string('a', 64), stored.Token); // le dernier login a gagné
        }

        [Fact]
        public async Task StartSessionAsync_ConcurrencyExceptionOnFirstSave_RecoversWithoutThrowing()
        {
            // Variante simulée : DbUpdateConcurrencyException au premier SaveChanges
            // (le delete du RT existant). Le service détache l'entrée et poursuit
            // l'émission du nouveau token sans remonter d'exception.
            User user = await SeedUser();
            await _service.StartSessionAsync(user);

            using FailingSaveDbContext db = new(_options, new DbUpdateConcurrencyException("expected to affect 1 row(s), but actually affected 0"));
            RefreshService service = new(db);
            User tracked = await db.Users.Include(u => u.RefreshToken).SingleAsync(u => u.Id == user.Id);

            // Le gagnant de la course a déjà supprimé la ligne côté store : le delete
            // du perdant lèvera la concurrency exception simulée ci-dessus.
            using (AppDbContext concurrent = new(_options))
            {
                RefreshToken row = await concurrent.RefreshTokens.SingleAsync();
                concurrent.RefreshTokens.Remove(row);
                await concurrent.SaveChangesAsync();
            }

            string plain = await service.StartSessionAsync(tracked); // ne doit pas throw

            Assert.Equal(64, plain.Length);
            Assert.Equal(1, await _db.RefreshTokens.AsNoTracking().CountAsync(rt => rt.UserId == user.Id));
        }

        [Fact]
        public async Task InvalidateRefreshTokenAsync_TokenDeletedByConcurrentRequest_DoesNotThrow()
        {
            User user = await SeedUser();
            await _service.StartSessionAsync(user);
            user.RefreshToken = await _db.RefreshTokens.SingleAsync();

            using (AppDbContext concurrent = new(_options))
            {
                RefreshToken row = await concurrent.RefreshTokens.SingleAsync();
                concurrent.RefreshTokens.Remove(row);
                await concurrent.SaveChangesAsync();
            }

            await _service.InvalidateRefreshTokenAsync(user); // ne doit pas throw

            Assert.Equal(0, await _db.RefreshTokens.AsNoTracking().CountAsync());
        }

        /// <summary>
        /// Contexte dont le premier SaveChangesAsync échoue avec l'exception fournie,
        /// pour simuler le perdant d'une course (concurrency sur delete, index unique
        /// sur insert) que le provider InMemory ne reproduit pas toujours nativement.
        /// </summary>
        private sealed class FailingSaveDbContext : AppDbContext
        {
            private Exception? _pending;

            public FailingSaveDbContext(DbContextOptions<AppDbContext> options, Exception toThrowOnce)
                : base(options)
            {
                _pending = toThrowOnce;
            }

            public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
            {
                Exception? pending = _pending;
                if (pending != null)
                {
                    _pending = null;
                    throw pending;
                }
                return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
        }
            [Fact]
        public async Task StartSessionAsync_SetsAbsoluteSessionDeadline()
        {
            User user = await SeedUser();

            await _service.StartSessionAsync(user);

            RefreshToken stored = await _db.RefreshTokens.SingleAsync();
            Assert.InRange(stored.SessionExpiresAt, DateTime.UtcNow.AddDays(29), DateTime.UtcNow.AddDays(31));
        }

        [Fact]
        public async Task RotateAsync_KeepsSessionDeadline_AndNeverExtendsPastIt()
        {
            User user = await SeedUser();
            DateTime deadline = DateTime.UtcNow.AddDays(2);
            _db.RefreshTokens.Add(new RefreshToken
            {
                Token = new string('b', 64),
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                SessionExpiresAt = deadline,
                UserId = user.Id
            });
            await _db.SaveChangesAsync();
            user.RefreshToken = await _db.RefreshTokens.SingleAsync();

            await _service.RotateAsync(user);

            RefreshToken rotated = await _db.RefreshTokens.AsNoTracking().SingleAsync();
            Assert.Equal(deadline, rotated.SessionExpiresAt);
            Assert.Equal(deadline, rotated.ExpiresAt); // 7 j glissants plafonnés par l'échéance absolue
        }

        [Fact]
        public async Task SessionMaxAge_IsConfigurable()
        {
            RefreshService shortSessions = new(_db, Microsoft.Extensions.Options.Options.Create(new AuthSessionOptions { SessionMaxAgeDays = 3 }));
            User user = await SeedUser();

            await shortSessions.StartSessionAsync(user);

            RefreshToken stored = await _db.RefreshTokens.SingleAsync();
            Assert.InRange(stored.SessionExpiresAt, DateTime.UtcNow.AddDays(2.9), DateTime.UtcNow.AddDays(3.1));
            Assert.True(stored.ExpiresAt <= stored.SessionExpiresAt);
        }
    }
}
