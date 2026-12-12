using System.Net;

namespace BoilerplateJWT.Infrastructure.Services.Application.Mcp
{
    /// <summary>Restriction d'IP optionnelle d'un jeton : adresses exactes ou plages CIDR (IPv4/IPv6).</summary>
    public static class McpIpAllowList
    {
        public const int MaxEntries = 10;

        /// <summary>Normalise une entrée (adresse ou CIDR) ; <c>null</c> si invalide.</summary>
        public static string? Normalize(string? entry)
        {
            string value = (entry ?? string.Empty).Trim();
            if (value.Length == 0)
                return null;

            if (value.Contains('/'))
                return IPNetwork.TryParse(value, out IPNetwork network) ? network.ToString() : null;

            return IPAddress.TryParse(value, out IPAddress? address) ? Canonical(address).ToString() : null;
        }

        public static IReadOnlyList<string> Parse(string? serialized) =>
            string.IsNullOrWhiteSpace(serialized)
                ? Array.Empty<string>()
                : serialized.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        /// <summary>Liste vide ⇒ aucune restriction. Adresse inconnue ⇒ refus si une restriction existe.</summary>
        public static bool Allows(string? serialized, IPAddress? remote)
        {
            IReadOnlyList<string> entries = Parse(serialized);
            if (entries.Count == 0)
                return true;
            if (remote == null)
                return false;

            IPAddress candidate = Canonical(remote);
            foreach (string entry in entries)
            {
                if (entry.Contains('/'))
                {
                    if (IPNetwork.TryParse(entry, out IPNetwork network) && network.Contains(candidate))
                        return true;
                }
                else if (IPAddress.TryParse(entry, out IPAddress? address) && Canonical(address).Equals(candidate))
                {
                    return true;
                }
            }

            return false;
        }

        private static IPAddress Canonical(IPAddress address) =>
            address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
    }
}
