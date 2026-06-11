using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Factories;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using BoilerplateJWT.Infrastructure.Services.Security.Password;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Data
{
    /// <summary>
    /// Seed idempotent réservé à l'environnement <c>Development</c> (enregistré et invoqué
    /// uniquement depuis le bloc Development de <c>Program.cs</c>, jamais en Test/Production).
    ///
    /// Crée le compte E2E pré-vérifié attendu par les parcours authentifiés Playwright
    /// (groupe C, <c>PVZF_E2E_EMAIL</c>/<c>PVZF_E2E_PASSWORD</c>). Les identifiants sont lus
    /// dans la configuration (<c>E2e:TestUser</c>, cf. appsettings.Development.json) avec des
    /// défauts locaux non sensibles. La création passe par <see cref="UserFactory"/> — même
    /// chemin que l'inscription réelle (hash bcrypt, slug unique) — avec <c>IsVerified</c>
    /// forcé pour contourner le flux d'email de vérification, inopérant en local/CI.
    /// </summary>
    public sealed class DevelopmentSeeder
    {
        public const string DefaultEmail = "e2e@local.test";
        public const string DefaultPassword = "E2e!Local-Passw0rd";
        private const string Username = "E2E Tester";

        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<DevelopmentSeeder> _logger;

        public DevelopmentSeeder(
            AppDbContext context,
            ISlugService slugService,
            IConfiguration configuration,
            ILogger<DevelopmentSeeder> logger)
        {
            _context = context;
            _slugService = slugService;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task SeedAsync(CancellationToken ct = default)
        {
            string email = _configuration["E2e:TestUser:Email"] ?? DefaultEmail;
            string password = _configuration["E2e:TestUser:Password"] ?? DefaultPassword;

            string? normalizedEmail = EmailNormalizer.Normalize(email);
            if (normalizedEmail is null)
            {
                _logger.LogWarning("Seed E2E ignoré : email invalide ({Email}).", email);
                return;
            }

            PasswordPolicyResult policy = PasswordPolicy.Validate(password);
            if (!policy.IsValid)
            {
                _logger.LogWarning("Seed E2E ignoré : mot de passe non conforme ({Error}).", policy.Error);
                return;
            }

            // Idempotent : silencieux si le compte existe déjà (le mot de passe n'est pas
            // resynchronisé — supprimer la ligne en DB pour re-seeder après un changement).
            if (await _context.Users.AsNoTracking().AnyAsync(u => u.Email == normalizedEmail, ct))
                return;

            await UserFactory.CreateAndPersistAsync(
                new RegisterRequest(normalizedEmail, password, Username),
                _slugService,
                _context,
                configure: u => u.IsVerified = true,
                ct: ct);

            _logger.LogInformation(
                "Compte E2E Development seedé : {Email} (rôle USER, email vérifié).", normalizedEmail);
        }
    }
}
