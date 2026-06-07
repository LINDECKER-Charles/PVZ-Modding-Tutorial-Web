using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BoilerplateJWT.Infrastructure.Data.Converters
{
    /// <summary>
    /// Sérialise un enum en snake_case_lower pour le stockage Postgres
    /// (et inversement). Garde la cohérence avec JsonStringEnumConverter
    /// configuré avec <see cref="JsonNamingPolicy.SnakeCaseLower"/>.
    /// </summary>
    public class SnakeCaseLowerEnumConverter<TEnum> : ValueConverter<TEnum, string>
        where TEnum : struct, Enum
    {
        private static readonly IReadOnlyDictionary<TEnum, string> ToDb;
        private static readonly IReadOnlyDictionary<string, TEnum> FromDb;

        static SnakeCaseLowerEnumConverter()
        {
            var values = Enum.GetValues<TEnum>();
            ToDb = values.ToDictionary(
                v => v,
                v => JsonNamingPolicy.SnakeCaseLower.ConvertName(v.ToString()));
            FromDb = ToDb.ToDictionary(kv => kv.Value, kv => kv.Key);
        }

        public SnakeCaseLowerEnumConverter()
            : base(v => ToDb[v], v => FromDb[v])
        {
        }
    }
}
