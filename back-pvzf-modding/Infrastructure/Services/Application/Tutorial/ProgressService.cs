using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public class ProgressService : IProgressService
    {
        private readonly AppDbContext _context;

        public ProgressService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<LessonProgressItem>> GetForUser(int userId, string? userRole, string? moduleSlug = null)
        {
            // Un mini-cours repassé en brouillon (ou dont le module l'est) disparaît de la
            // progression de quiconque n'en est ni l'auteur ni ADMIN+.
            IQueryable<Lesson> visibleLessons = _context.Lessons
                .Where(ContentVisibility.Lessons(ContentViewer.Of(userId, userRole)));

            IQueryable<LessonProgress> q = _context.LessonProgresses
                .AsNoTracking()
                .Where(p => p.UserId == userId)
                .Where(p => visibleLessons.Any(l => l.Id == p.LessonId));

            if (!string.IsNullOrWhiteSpace(moduleSlug))
                q = q.Where(p => p.Lesson.Module.Slug == moduleSlug);

            return await q
                .Select(p => new LessonProgressItem(p.LessonId, p.State))
                .ToListAsync();
        }

        public async Task<ServiceResult> Set(int userId, string? userRole, int lessonId, LessonProgressState state)
        {
            bool visible = await _context.Lessons
                .Where(ContentVisibility.Lessons(ContentViewer.Of(userId, userRole)))
                .AnyAsync(l => l.Id == lessonId);
            if (!visible)
                return ServiceResult.NotFound("Mini-cours introuvable.");

            LessonProgress? progress = await _context.LessonProgresses
                .FirstOrDefaultAsync(p => p.UserId == userId && p.LessonId == lessonId);

            if (progress == null)
            {
                progress = new LessonProgress
                {
                    UserId = userId,
                    LessonId = lessonId,
                    State = state,
                    UpdatedAt = DateTime.UtcNow
                };
                _context.LessonProgresses.Add(progress);
            }
            else
            {
                progress.State = state;
                progress.UpdatedAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            return ServiceResult.Ok("Progression enregistrée.");
        }

        public async Task<ServiceResult> Clear(int userId, int lessonId)
        {
            LessonProgress? progress = await _context.LessonProgresses
                .FirstOrDefaultAsync(p => p.UserId == userId && p.LessonId == lessonId);

            if (progress != null)
            {
                _context.LessonProgresses.Remove(progress);
                await _context.SaveChangesAsync();
            }

            return ServiceResult.Ok("Progression supprimée.");
        }
    }
}
