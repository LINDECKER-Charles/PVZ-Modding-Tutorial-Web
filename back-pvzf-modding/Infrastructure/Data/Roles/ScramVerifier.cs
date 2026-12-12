using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace BoilerplateJWT.Infrastructure.Data.Roles
{
    /// <summary>
    /// Vérificateur SCRAM-SHA-256 que PostgreSQL stocke pour un mot de passe
    /// (<c>pg_authid.rolpassword</c>) : <c>SCRAM-SHA-256$itérations:sel$StoredKey:ServerKey</c>
    /// (RFC 5802). <c>migrate</c> pose le vérificateur, jamais le mot de passe : il ne transite
    /// pas vers le serveur et n'apparaît dans aucune requête qu'un journal garderait.
    /// </summary>
    internal static class ScramVerifier
    {
        private const string Mechanism = "SCRAM-SHA-256";
        private const char PartSeparator = '$';
        private const char ValueSeparator = ':';
        private const int SaltLength = 16;

        // scram_iterations par défaut de PostgreSQL.
        internal const int Iterations = 4096;

        private static readonly byte[] ClientKeyLabel = "Client Key"u8.ToArray();
        private static readonly byte[] ServerKeyLabel = "Server Key"u8.ToArray();

        /// <summary>Vérificateur de <paramref name="password"/>, sel aléatoire neuf.</summary>
        public static string Create(string password)
        {
            ArgumentNullException.ThrowIfNull(password);
            return Format(password, RandomNumberGenerator.GetBytes(SaltLength), Iterations);
        }

        /// <summary>
        /// Vrai si <paramref name="verifier"/> vérifie <paramref name="password"/> au nombre
        /// d'itérations de <see cref="Create"/> ; faux pour un vérificateur absent, MD5, mal formé
        /// ou d'un autre coût (réécrit alors, au prix d'une requête).
        /// </summary>
        public static bool Matches(string password, string? verifier)
        {
            ArgumentNullException.ThrowIfNull(password);
            if (!TryParseSalt(verifier, out byte[] salt))
                return false;

            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(Format(password, salt, Iterations)),
                Encoding.ASCII.GetBytes(verifier));
        }

        internal static string Format(string password, byte[] salt, int iterations)
        {
            byte[] salted = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, SHA256.HashSizeInBytes);
            byte[] storedKey = SHA256.HashData(HMACSHA256.HashData(salted, ClientKeyLabel));
            byte[] serverKey = HMACSHA256.HashData(salted, ServerKeyLabel);

            return string.Concat(
                Mechanism, PartSeparator,
                iterations.ToString(CultureInfo.InvariantCulture), ValueSeparator, Convert.ToBase64String(salt),
                PartSeparator,
                Convert.ToBase64String(storedKey), ValueSeparator, Convert.ToBase64String(serverKey));
        }

        private static bool TryParseSalt([NotNullWhen(true)] string? verifier, out byte[] salt)
        {
            salt = [];
            string[]? parts = verifier?.Split(PartSeparator);
            if (parts is not { Length: 3 } || parts[0] != Mechanism)
                return false;

            string[] cost = parts[1].Split(ValueSeparator);
            if (cost.Length != 2
                || !int.TryParse(cost[0], NumberStyles.None, CultureInfo.InvariantCulture, out int iterations)
                || iterations != Iterations)
            {
                return false;
            }

            byte[] buffer = new byte[cost[1].Length];
            if (!Convert.TryFromBase64String(cost[1], buffer, out int written) || written == 0)
                return false;

            salt = buffer[..written];
            return true;
        }
    }
}
