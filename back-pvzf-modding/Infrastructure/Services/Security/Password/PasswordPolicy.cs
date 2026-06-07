using System.Text;

namespace BoilerplateJWT.Infrastructure.Services.Security.Password
{
    /// <summary>
    /// Politique de mot de passe alignée sur la recommandation CNIL
    /// (délibération 2022-100, cas 1 "mot de passe seul, sans restriction d'accès au compte") :
    /// minimum 12 caractères avec au moins 1 majuscule, 1 minuscule, 1 chiffre et 1 caractère spécial.
    /// On impose également la limite 72 octets de bcrypt pour éviter la troncature silencieuse.
    /// </summary>
    public static class PasswordPolicy
    {
        public const int MinLength = 12;
        public const int MaxBcryptBytes = 72;

        public static PasswordPolicyResult Validate(string? password)
        {
            if (string.IsNullOrEmpty(password))
                return PasswordPolicyResult.Fail("Le mot de passe est requis.");

            if (password.Length < MinLength)
                return PasswordPolicyResult.Fail($"Le mot de passe doit contenir au moins {MinLength} caractères.");

            if (Encoding.UTF8.GetByteCount(password) > MaxBcryptBytes)
                return PasswordPolicyResult.Fail($"Le mot de passe ne doit pas dépasser {MaxBcryptBytes} octets (≈ {MaxBcryptBytes} caractères ASCII).");

            bool hasUpper = false, hasLower = false, hasDigit = false, hasSpecial = false;
            foreach (char c in password)
            {
                if (char.IsUpper(c)) hasUpper = true;
                else if (char.IsLower(c)) hasLower = true;
                else if (char.IsDigit(c)) hasDigit = true;
                else hasSpecial = true;
            }

            if (!hasUpper || !hasLower || !hasDigit || !hasSpecial)
                return PasswordPolicyResult.Fail("Le mot de passe doit contenir au moins une majuscule, une minuscule, un chiffre et un caractère spécial.");

            return PasswordPolicyResult.Ok();
        }
    }

    public readonly record struct PasswordPolicyResult(bool IsValid, string? Error)
    {
        public static PasswordPolicyResult Ok() => new(true, null);
        public static PasswordPolicyResult Fail(string error) => new(false, error);
    }
}
