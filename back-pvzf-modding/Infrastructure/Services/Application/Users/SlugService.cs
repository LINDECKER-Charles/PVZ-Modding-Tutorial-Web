using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Users
{
    public class SlugService : ISlugService
    {
        private const int MinLength = 3;
        private const int MaxLength = 30;
        private const int TopicMaxLength = 80;
        private const int RandomSuffixLength = 4;
        private const int MaxCollisionRetries = 10;
        private const string SuffixAlphabet = "abcdefghijklmnopqrstuvwxyz0123456789";

        private static readonly Regex UserProvidedSlugRegex =
            new(@"^[a-z0-9](?:[a-z0-9-]{1,28}[a-z0-9])?$", RegexOptions.Compiled);

        private static readonly Regex ConsecutiveHyphens =
            new(@"-{2,}", RegexOptions.Compiled);

        private readonly AppDbContext _context;

        public SlugService(AppDbContext context)
        {
            _context = context;
        }

        public string Normalize(string input, int? maxLength = null)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            int cap = maxLength ?? MaxLength;

            string normalized = input.Normalize(NormalizationForm.FormD);

            StringBuilder sb = new(normalized.Length);
            foreach (char c in normalized)
            {
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.NonSpacingMark)
                    continue;

                char lower = char.ToLowerInvariant(c);

                if (lower is >= 'a' and <= 'z' or >= '0' and <= '9')
                    sb.Append(lower);
                else if (lower == '-' || lower == '_' || char.IsWhiteSpace(lower))
                    sb.Append('-');
            }

            string result = ConsecutiveHyphens.Replace(sb.ToString(), "-").Trim('-');

            if (result.Length > cap)
                result = result.Substring(0, cap).TrimEnd('-');

            return result;
        }

        public async Task<string> GenerateUniqueSlugAsync(string baseName, CancellationToken ct = default)
        {
            string normalized = Normalize(baseName);

            if (normalized.Length < MinLength)
                normalized = PadBase(normalized);

            string truncatedBase = normalized.Length > MaxLength - RandomSuffixLength - 1
                ? normalized.Substring(0, MaxLength - RandomSuffixLength - 1).TrimEnd('-')
                : normalized;

            if (!await IsSlugTakenAsync(normalized, excludeUserId: null, ct))
                return normalized;

            for (int i = 0; i < MaxCollisionRetries; i++)
            {
                string candidate = $"{truncatedBase}-{RandomSuffix(RandomSuffixLength)}";

                if (!await IsSlugTakenAsync(candidate, excludeUserId: null, ct))
                    return candidate;
            }

            // Ultime repli : suffixe long pour virtuellement garantir l'unicité.
            string fallback = $"{truncatedBase}-{RandomSuffix(RandomSuffixLength * 2)}";
            return fallback.Length > MaxLength ? fallback.Substring(0, MaxLength) : fallback;
        }

        public async Task<string> GenerateUniqueTopicSlugAsync(string title, CancellationToken ct = default)
        {
            string normalized = Normalize(title, TopicMaxLength);

            if (normalized.Length < MinLength)
                normalized = PadBase(normalized);

            if (normalized.Length > TopicMaxLength)
                normalized = normalized.Substring(0, TopicMaxLength).TrimEnd('-');

            string truncatedBase = normalized.Length > TopicMaxLength - RandomSuffixLength - 1
                ? normalized.Substring(0, TopicMaxLength - RandomSuffixLength - 1).TrimEnd('-')
                : normalized;

            if (!await _context.Topics.AnyAsync(t => t.Slug == normalized, ct))
                return normalized;

            for (int i = 0; i < MaxCollisionRetries; i++)
            {
                string candidate = $"{truncatedBase}-{RandomSuffix(RandomSuffixLength)}";

                if (!await _context.Topics.AnyAsync(t => t.Slug == candidate, ct))
                    return candidate;
            }

            // Ultime repli : suffixe long pour virtuellement garantir l'unicité.
            string fallback = $"{truncatedBase}-{RandomSuffix(RandomSuffixLength * 2)}";
            return fallback.Length > TopicMaxLength ? fallback.Substring(0, TopicMaxLength) : fallback;
        }

        public bool IsValidUserProvidedSlug(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return false;

            if (slug.Length < MinLength || slug.Length > MaxLength)
                return false;

            if (slug.Contains("--"))
                return false;

            return UserProvidedSlugRegex.IsMatch(slug);
        }

        public Task<bool> IsSlugTakenAsync(string slug, int? excludeUserId = null, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return Task.FromResult(false);

            IQueryable<Domain.Entities.Users.User> query = _context.Users.Where(u => u.Slug == slug);

            if (excludeUserId.HasValue)
                query = query.Where(u => u.Id != excludeUserId.Value);

            return query.AnyAsync(ct);
        }

        private static string PadBase(string seed)
        {
            StringBuilder sb = new(MinLength);
            sb.Append(seed);
            while (sb.Length < MinLength)
                sb.Append(SuffixAlphabet[RandomNumberGenerator.GetInt32(SuffixAlphabet.Length)]);
            return sb.ToString();
        }

        private static string RandomSuffix(int length)
        {
            char[] buffer = new char[length];
            for (int i = 0; i < length; i++)
                buffer[i] = SuffixAlphabet[RandomNumberGenerator.GetInt32(SuffixAlphabet.Length)];
            return new string(buffer);
        }
    }
}
