using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BoilerplateJWT.Domain.Factories
{
    public class UserFactory
    {
        // Nom de l'index unique sur User.Slug (cf. AppDbContext.OnModelCreating /
        // migrations). Sert à distinguer une collision de slug d'une autre violation
        // d'unicité (ex. email) remontée sous la même DbUpdateException.
        private const string SlugUniqueIndexName = "IX_Users_Slug";

        // Le slug est généré best-effort puis garanti par l'index unique DB. Sous charge
        // concurrente, deux inscriptions peuvent générer le même slug entre le check et le
        // SaveChanges (TOCTOU) : on borne les tentatives de régénération.
        private const int MaxSlugRetries = 5;

        public static async Task<User> CreateNewUserAsync(
            RegisterRequest request,
            ISlugService slugService,
            CancellationToken ct = default)
        {
            string slug = await slugService.GenerateUniqueSlugAsync(SlugSeed(request), ct);

            return new User
            {
                Email = request.Email,
                Username = request.Username,
                Password = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Slug = slug,
            };
        }

        /// <summary>
        /// Construit puis persiste un utilisateur en gérant le TOCTOU sur le slug unique :
        /// en cas de violation de l'index unique <c>IX_Users_Slug</c> (course concurrente
        /// entre <see cref="ISlugService.GenerateUniqueSlugAsync"/> et le SaveChanges), le
        /// slug est régénéré et l'insertion réessayée (borné par <see cref="MaxSlugRetries"/>).
        /// </summary>
        /// <remarks>
        /// Toute autre violation d'unicité (ex. <c>IX_Users_Email</c>) est relancée telle
        /// quelle : c'est à l'appelant de la traduire en réponse métier ("email déjà pris").
        /// <paramref name="configure"/> permet d'appliquer les champs additionnels
        /// (ex. <c>PreferredLanguage</c>) avant la première persistance.
        /// </remarks>
        public static async Task<User> CreateAndPersistAsync(
            RegisterRequest request,
            ISlugService slugService,
            AppDbContext context,
            Action<User>? configure = null,
            CancellationToken ct = default)
        {
            User user = await CreateNewUserAsync(request, slugService, ct);
            configure?.Invoke(user);

            string seed = SlugSeed(request);

            for (int attempt = 0; ; attempt++)
            {
                context.Users.Add(user);
                try
                {
                    await context.SaveChangesAsync(ct);
                    return user;
                }
                catch (DbUpdateException ex) when (attempt < MaxSlugRetries && IsSlugUniqueViolation(ex))
                {
                    // Détache l'entité en échec et régénère un slug avant de réessayer.
                    context.Entry(user).State = EntityState.Detached;
                    user.Slug = await slugService.GenerateUniqueSlugAsync(seed, ct);
                }
            }
        }

        private static string SlugSeed(RegisterRequest request) =>
            !string.IsNullOrWhiteSpace(request.Username)
                ? request.Username
                : request.Email.Split('@')[0];

        private static bool IsSlugUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is PostgresException pg
            && pg.SqlState == PostgresErrorCodes.UniqueViolation
            && string.Equals(pg.ConstraintName, SlugUniqueIndexName, StringComparison.Ordinal);
    }
}
