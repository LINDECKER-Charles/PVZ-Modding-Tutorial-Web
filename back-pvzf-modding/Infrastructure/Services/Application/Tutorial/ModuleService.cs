using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public class ModuleService : IModuleService
    {
        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly IAuditLogger _auditLogger;

        public ModuleService(AppDbContext context, ISlugService slugService, IAuditLogger auditLogger)
        {
            _context = context;
            _slugService = slugService;
            _auditLogger = auditLogger;
        }

        public async Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateModuleRequest req)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<string>.Fail("Réservé aux modeurs.");

            string title = (req.Title ?? string.Empty).Trim();
            string? validationError = ValidateModule(title, req.Summary, out string? summary);
            if (validationError != null)
                return ServiceResult<string>.Fail(validationError);

            string language = SupportedLanguages.Canonical(req.Language) ?? SupportedLanguages.Default;
            string slug = await _slugService.GenerateUniqueModuleSlugAsync(title);

            int nextOrder = await _context.Modules
                .Where(m => m.Language == language)
                .Select(m => (int?)m.Order)
                .MaxAsync() ?? -1;

            Module module = new()
            {
                Slug = slug,
                Title = title,
                Summary = summary,
                Language = language,
                Order = nextOrder + 1,
                Status = req.Publish ? ContentStatus.Published : ContentStatus.Draft,
                AuthorId = actorId,
                CreatedAt = DateTime.UtcNow
            };

            _context.Modules.Add(module);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("MODULE_CREATED", actorId, $"Module #{module.Id} '{slug}' créé.");
            if (module.Status == ContentStatus.Published)
                await _auditLogger.LogAsync("MODULE_PUBLISHED", actorId, $"Module #{module.Id} '{slug}' publié.");

            return ServiceResult<string>.Ok("Module créé.", slug);
        }

        public async Task<ServiceResult> Update(int actorId, string? actorRole, int moduleId, UpdateModuleRequest req)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult.Fail("Réservé aux modeurs.");

            // Brouillon d'un tiers : introuvable (auteur + ADMIN uniquement, cf. ContentVisibility).
            Module? module = await _context.Modules
                .Where(ContentVisibility.Modules(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(m => m.Id == moduleId);
            if (module == null)
                return ServiceResult.NotFound("Module introuvable.");

            string title = req.Title != null ? req.Title.Trim() : module.Title;
            string? rawSummary = req.Summary ?? module.Summary;

            string? validationError = ValidateModule(title, rawSummary, out string? summary);
            if (validationError != null)
                return ServiceResult.Fail(validationError);

            bool justPublished = req.Status == ContentStatus.Published
                                 && module.Status != ContentStatus.Published;

            module.Title = title;
            module.Summary = summary;
            if (req.Status.HasValue)
                module.Status = req.Status.Value;

            // Langue éditable : un module = une langue. La changer ré-aligne tous ses mini-cours
            // (Module.Language autoritative), de sorte que la copie d'un module puisse basculer de langue.
            if (req.Language != null)
            {
                string newLanguage = SupportedLanguages.Canonical(req.Language) ?? SupportedLanguages.Default;
                if (!string.Equals(newLanguage, module.Language, StringComparison.OrdinalIgnoreCase))
                {
                    module.Language = newLanguage;
                    List<Lesson> lessons = await _context.Lessons
                        .Where(l => l.ModuleId == module.Id && l.Language != newLanguage)
                        .ToListAsync();
                    foreach (Lesson lesson in lessons)
                        lesson.Language = newLanguage;
                }
            }

            module.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("MODULE_UPDATED", actorId, $"Module #{module.Id} '{module.Slug}' mis à jour.");
            if (justPublished)
                await _auditLogger.LogAsync("MODULE_PUBLISHED", actorId, $"Module #{module.Id} '{module.Slug}' publié.");

            return ServiceResult.Ok("Module mis à jour.");
        }

        public async Task<ServiceResult> Delete(int actorId, string? actorRole, int moduleId)
        {
            if (!TutorialContent.CanDelete(actorRole))
                return ServiceResult.Fail("Suppression réservée aux administrateurs.");

            Module? module = await _context.Modules
                .Where(ContentVisibility.Modules(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(m => m.Id == moduleId);
            if (module == null)
                return ServiceResult.NotFound("Module introuvable.");

            string slug = module.Slug;
            _context.Modules.Remove(module);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("MODULE_DELETED", actorId, $"Module #{moduleId} '{slug}' supprimé.");

            return ServiceResult.Ok("Module supprimé.");
        }

        public async Task<ServiceResult> Reorder(int actorId, string? actorRole, ReorderRequest req)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult.Fail("Réservé aux modeurs.");

            if (req.OrderedIds == null || req.OrderedIds.Count == 0)
                return ServiceResult.Fail("Liste d'ordre vide.");

            // Seuls les modules visibles de l'appelant sont réordonnables : un brouillon d'un tiers
            // glissé dans la liste la rend invalide sans en révéler l'existence.
            List<Module> modules = await _context.Modules
                .Where(ContentVisibility.Modules(ContentViewer.Of(actorId, actorRole)))
                .Where(m => req.OrderedIds.Contains(m.Id))
                .ToListAsync();

            if (modules.Count != req.OrderedIds.Count)
                return ServiceResult.NotFound("Un ou plusieurs modules sont introuvables.");

            Dictionary<int, Module> byId = modules.ToDictionary(m => m.Id);
            for (int i = 0; i < req.OrderedIds.Count; i++)
                byId[req.OrderedIds[i]].Order = i;

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("MODULE_REORDERED", actorId,
                $"Réordonnancement de {modules.Count} modules.");

            return ServiceResult.Ok("Modules réordonnés.");
        }

        public async Task<ModuleDetail?> GetBySlug(string slug, ContentViewer viewer, bool includeDrafts)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            Module? module = await _context.Modules
                .AsNoTracking()
                .Include(m => m.Author)
                .Where(ContentVisibility.Modules(viewer))
                .FirstOrDefaultAsync(m => m.Slug == slug);

            if (module == null)
                return null;

            // Mini-cours non publiés : seulement sur demande (includeDrafts) ou quand le module
            // lui-même est un brouillon ouvert par une personne habilitée — et toujours bornés par
            // la règle de visibilité (les brouillons d'un tiers restent invisibles).
            bool withDrafts = includeDrafts || module.Status != ContentStatus.Published;
            List<LessonListItem> lessons = await _context.Lessons
                .AsNoTracking()
                .Where(l => l.ModuleId == module.Id)
                .Where(ContentVisibility.Lessons(withDrafts ? viewer : ContentViewer.Anonymous))
                .OrderBy(l => l.Order)
                .Select(l => new LessonListItem(
                    l.Id, l.Slug, l.Title, l.Summary, l.Order, l.ReadingMinutes, l.Difficulty, l.Status,
                    l.Language))
                .ToListAsync();

            return new ModuleDetail(
                module.Id, module.Slug, module.Title, module.Summary, module.Order, module.Language,
                module.Status, ToPreview(module.Author), module.CreatedAt, module.UpdatedAt, lessons);
        }

        public async Task<IReadOnlyList<ModuleListItem>> ListCurriculum(TutorialQuery query, ContentViewer viewer)
        {
            // Vue publique par défaut ; includeDrafts ajoute les contenus non publiés VISIBLES de
            // l'appelant (les siens, ou tous pour un ADMIN+), jamais ceux d'un tiers.
            ContentViewer effective = query.IncludeDrafts ? viewer : ContentViewer.Anonymous;
            Expression<Func<Lesson, bool>> visibleLesson = ContentVisibility.Lessons(effective);

            IQueryable<Module> q = _context.Modules
                .AsNoTracking()
                .Where(ContentVisibility.Modules(effective));

            if (!query.AllLanguages)
            {
                string language = SupportedLanguages.Canonical(query.Language) ?? SupportedLanguages.Default;
                q = q.Where(m => m.Language == language);
            }

            return await q
                .OrderBy(m => m.Order)
                .Select(m => new ModuleListItem(
                    m.Id, m.Slug, m.Title, m.Summary, m.Order, m.Language,
                    m.Lessons.AsQueryable().Count(visibleLesson), m.Status))
                .ToListAsync();
        }

        public async Task<IReadOnlyList<ModuleListItem>> ListByAuthor(string authorSlug)
        {
            string slug = (authorSlug ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(slug))
                return Array.Empty<ModuleListItem>();

            // Vue publique (profil) : règle de visibilité d'un anonyme quel que soit l'appelant —
            // aucun brouillon n'y est exposé, ni compté. Toutes langues confondues.
            Expression<Func<Lesson, bool>> publicLesson = ContentVisibility.Lessons(ContentViewer.Anonymous);
            return await _context.Modules
                .AsNoTracking()
                .Where(ContentVisibility.Modules(ContentViewer.Anonymous))
                .Where(m => m.Author.Slug == slug)
                .OrderByDescending(m => m.CreatedAt)
                .Select(m => new ModuleListItem(
                    m.Id, m.Slug, m.Title, m.Summary, m.Order, m.Language,
                    m.Lessons.AsQueryable().Count(publicLesson), m.Status))
                .ToListAsync();
        }

        // --- Helpers ---

        private static string? ValidateModule(string title, string? rawSummary, out string? summary)
        {
            summary = string.IsNullOrWhiteSpace(rawSummary) ? null : rawSummary.Trim();

            if (title.Length < TutorialContent.TitleMinLength || title.Length > TutorialContent.ModuleTitleMaxLength)
                return $"Le titre doit contenir entre {TutorialContent.TitleMinLength} et {TutorialContent.ModuleTitleMaxLength} caractères.";

            if (summary != null && summary.Length > TutorialContent.ModuleSummaryMaxLength)
                return $"Le résumé ne peut pas dépasser {TutorialContent.ModuleSummaryMaxLength} caractères.";

            return null;
        }

        private static UserPreview ToPreview(Domain.Entities.Users.User user) =>
            new(user.Id, user.Slug, user.Username, user.PdpPath, user.Role, user.SupporterSince);
    }
}
