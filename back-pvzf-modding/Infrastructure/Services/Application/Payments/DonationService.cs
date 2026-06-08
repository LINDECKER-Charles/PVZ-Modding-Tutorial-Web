using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Payments;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Payments
{
    /// <summary>
    /// Lectures EF des dons d'un utilisateur, extraites du <c>DonationController</c>.
    /// </summary>
    public class DonationService : IDonationService
    {
        private const int MaxPageSize = 100;

        private readonly AppDbContext _context;

        public DonationService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<PagedResult<DonationSummary>> GetMyDonationsAsync(
            int userId, int limit, int offset, CancellationToken ct = default)
        {
            limit = limit <= 0 ? MaxPageSize : Math.Min(limit, MaxPageSize);
            offset = offset < 0 ? 0 : offset;

            return await _context.Donations
                .AsNoTracking()
                .Where(d => d.UserId == userId)
                .OrderByDescending(d => d.CreatedAt)
                .Select(d => new DonationSummary(
                    d.Id,
                    d.AmountCents,
                    d.Currency,
                    d.Type,
                    d.Status,
                    d.CreatedAt,
                    d.CompletedAt,
                    d.StripeSubscriptionId != null && d.Status == DonationStatus.Completed
                ))
                .ToPagedResultAsync(limit, offset, ct);
        }

        public async Task<SupporterStatusResponse?> GetSupporterStatusAsync(int userId, CancellationToken ct = default)
        {
            // Projection en wrapper nullable : un seul aller-retour, distingue
            // "user introuvable" (null) de "user sans SupporterSince" (Value null).
            var row = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.SupporterSince })
                .FirstOrDefaultAsync(ct);

            if (row == null)
                return null;

            int? durationDays = row.SupporterSince.HasValue
                ? (int)(DateTime.UtcNow - row.SupporterSince.Value).TotalDays
                : null;

            return new SupporterStatusResponse(row.SupporterSince.HasValue, row.SupporterSince, durationDays);
        }
    }
}
