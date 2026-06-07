using System.Security.Cryptography;
using System.Text;

namespace BoilerplateJWT.Infrastructure.Services.Security.Token
{
    /// <summary>
    /// Hash SHA-256 des tokens (refresh, reset, verify) avant stockage en base.
    /// Les tokens font déjà 128+ bits aléatoires (CSPRNG) donc pas besoin de salt/bcrypt :
    /// impossible de brute-forcer, impossible de rainbow-table.
    /// </summary>
    public static class TokenHasher
    {
        public static string Hash(string token)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            return Convert.ToHexString(bytes);
        }

        public static bool FixedTimeEquals(string hashA, string hashB)
        {
            if (hashA.Length != hashB.Length) return false;
            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(hashA),
                Encoding.ASCII.GetBytes(hashB));
        }
    }
}
