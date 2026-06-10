using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;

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

            Module? module = await _context.Modules.FirstOrDefaultAsync(m => m.Id == moduleId);
            if (module == null)
                return ServiceResult.Fail("Module introuvable.");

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

            Module? module = await _context.Modules.FirstOrDefaultAsync(m => m.Id == moduleId);
            if (module == null)
                return ServiceResult.Fail("Module introuvable.");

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

            List<Module> modules = await _context.Modules
                .Where(m => req.OrderedIds.Contains(m.Id))
                .ToListAsync();

            if (modules.Count != req.OrderedIds.Count)
                return ServiceResult.Fail("Un ou plusieurs modules sont introuvables.");

            Dictionary<int, Module> byId = modules.ToDictionary(m => m.Id);
            for (int i = 0; i < req.OrderedIds.Count; i++)
                byId[req.OrderedIds[i]].Order = i;

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("MODULE_REORDERED", actorId,
                $"Réordonnancement de {modules.Count} modules.");

            return ServiceResult.Ok("Modules réordonnés.");
        }

        public async Task<ModuleDetail?> GetBySlug(string slug, string? actorRole, bool includeDrafts)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            bool canSeeDrafts = includeDrafts && TutorialContent.CanContribute(actorRole);

            Module? module = await _context.Modules
                .AsNoTracking()
                .Include(m => m.Author)
                .Include(m => m.Lessons)
                .FirstOrDefaultAsync(m => m.Slug == slug);

            if (module == null)
                return null;

            if (module.Status != ContentStatus.Published && !canSeeDrafts)
                return null;

            List<Lesson> visibleLessons = module.Lessons
                .Where(l => canSeeDrafts || l.Status == ContentStatus.Published)
                .ToList();

            List<LessonListItem> lessons = visibleLessons
                .OrderBy(l => l.Order)
                .Select(l => new LessonListItem(
                    l.Id, l.Slug, l.Title, l.Summary, l.Order, l.ReadingMinutes, l.Difficulty, l.Status,
                    l.Language))
                .ToList();

            // PP-T3 : langues réellement couvertes = DISTINCT(langues des leçons visibles).
            IReadOnlyList<string> languages = visibleLessons
                .Select(l => l.Language)
                .Where(lang => !string.IsNullOrEmpty(lang))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(lang => lang, StringComparer.OrdinalIgnoreCase)
                .ToList();

            IReadOnlyList<TranslationLink> translations = await GetModuleTranslations(module.TranslationGroupId, module.Id);

            return new ModuleDetail(
                module.Id, module.Slug, module.Title, module.Summary, module.Order, module.Language,
                module.Status, ToPreview(module.Author), module.CreatedAt, module.UpdatedAt, lessons,
                module.TranslationGroupId, translations, languages);
        }

        public async Task<IReadOnlyList<ModuleListItem>> ListCurriculum(TutorialQuery query, string? actorRole)
        {
            bool canSeeDrafts = query.IncludeDrafts && TutorialContent.CanContribute(actorRole);

            IQueryable<Module> q = _context.Modules.AsNoTracking();

            if (!canSeeDrafts)
                q = q.Where(m => m.Status == ContentStatus.Published);

            if (!query.AllLanguages)
            {
                string language = SupportedLanguages.Canonical(query.Language) ?? SupportedLanguages.Default;
                q = q.Where(m => m.Language == language);
            }

            // PP-T3 : agrège DISTINCT(langues) des leçons visibles par module (sous-requête corrélée,
            // pas de N+1 : un seul aller-retour). Tri/distinct affinés en mémoire (volume borné).
            var rows = await q
                .OrderBy(m => m.Order)
                .Select(m => new
                {
                    m.Id, m.Slug, m.Title, m.Summary, m.Order, m.Language, m.Status,
                    LessonCount = m.Lessons.Count(l => canSeeDrafts || l.Status == ContentStatus.Published),
                    Languages = m.Lessons
                        .Where(l => canSeeDrafts || l.Status == ContentStatus.Published)
                        .Select(l => l.Language)
                        .Distinct()
                        .ToList()
                })
                .ToListAsync();

            return rows
                .Select(m => new ModuleListItem(
                    m.Id, m.Slug, m.Title, m.Summary, m.Order, m.Language, m.LessonCount, m.Status,
                    m.Languages.OrderBy(l => l, StringComparer.OrdinalIgnoreCase).ToList()))
                .ToList();
        }

        public async Task<IReadOnlyList<ModuleListItem>> ListByAuthor(string authorSlug)
        {
            string slug = (authorSlug ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(slug))
                return Array.Empty<ModuleListItem>();

            // Vue publique : uniquement les modules publiés (et leurs leçons publiées comptées).
            // Pas de filtre de langue : on agrège les contributions de l'auteur toutes langues.
            var rows = await _context.Modules
                .AsNoTracking()
                .Where(m => m.Status == ContentStatus.Published && m.Author.Slug == slug)
                .OrderByDescending(m => m.CreatedAt)
                .Select(m => new
                {
                    m.Id, m.Slug, m.Title, m.Summary, m.Order, m.Language, m.Status,
                    LessonCount = m.Lessons.Count(l => l.Status == ContentStatus.Published),
                    Languages = m.Lessons
                        .Where(l => l.Status == ContentStatus.Published)
                        .Select(l => l.Language)
                        .Distinct()
                        .ToList()
                })
                .ToListAsync();

            return rows
                .Select(m => new ModuleListItem(
                    m.Id, m.Slug, m.Title, m.Summary, m.Order, m.Language, m.LessonCount, m.Status,
                    m.Languages.OrderBy(l => l, StringComparer.OrdinalIgnoreCase).ToList()))
                .ToList();
        }

        public async Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int moduleId, LinkTranslationRequest req)
        {
            Module? module = await _context.Modules.FirstOrDefaultAsync(m => m.Id == moduleId);
            if (module == null)
                return ServiceResult.Fail("Module introuvable.");

            if (!TutorialContent.CanContribute(actorRole) && module.AuthorId != actorId)
                return ServiceResult.Fail("Action non autorisée.");

            string? targetSlug = req.TargetSlug?.Trim();
            if (string.IsNullOrEmpty(targetSlug))
                return ServiceResult.Fail("Slug cible requis.");

            Module? target = await _context.Modules.FirstOrDefaultAsync(m => m.Slug == targetSlug);
            if (target == null)
                return ServiceResult.Fail("Module cible introuvable.");

            if (target.Id == module.Id)
                return ServiceResult.Fail("Un module ne peut pas être lié à lui-même.");

            if (string.Equals(module.Language, target.Language, StringComparison.OrdinalIgnoreCase))
                return ServiceResult.Fail("Impossible de lier deux modules de la même langue.");

            Guid group = target.TranslationGroupId ?? module.TranslationGroupId ?? Guid.NewGuid();
            module.TranslationGroupId = group;
            target.TranslationGroupId = group;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("MODULE_TRANSLATION_LINKED", actorId,
                $"Module #{module.Id} '{module.Slug}' lié à #{target.Id} '{target.Slug}' (groupe {group}).");

            return ServiceResult.Ok("Traduction liée.");
        }

        public async Task<ServiceResult<CreatedTranslation>> CreateTranslation(int actorId, string? actorRole, int sourceModuleId, string? targetLanguage)
        {
            // Garde alignée sur LinkTranslation : MODDER+ ou auteur du module source (BANNED exclu via Rank=0).
            Module? source = await _context.Modules.FirstOrDefaultAsync(m => m.Id == sourceModuleId);
            if (source == null)
                return ServiceResult<CreatedTranslation>.Fail("Module introuvable.");

            if (!TutorialContent.CanContribute(actorRole) && source.AuthorId != actorId)
                return ServiceResult<CreatedTranslation>.Fail("Action non autorisée.");

            string? language = SupportedLanguages.Canonical(targetLanguage);
            if (language == null)
                return ServiceResult<CreatedTranslation>.Fail("Langue cible non supportée.");

            if (string.Equals(source.Language, language, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<CreatedTranslation>.Fail("La version source est déjà dans cette langue.");

            // Unicité par langue au sein du groupe : refuse si une version existe déjà dans la langue cible.
            if (source.TranslationGroupId is { } existingGroup &&
                await _context.Modules.AnyAsync(m => m.TranslationGroupId == existingGroup && m.Language == language))
                return ServiceResult<CreatedTranslation>.Fail("Une version existe déjà dans cette langue.");

            // Comme LinkTranslation : crée le groupe si le source n'en a pas et l'assigne AUSSI au source.
            Guid group = source.TranslationGroupId ?? Guid.NewGuid();
            source.TranslationGroupId = group;

            string slug = await _slugService.GenerateUniqueModuleSlugAsync(source.Title);

            int nextOrder = await _context.Modules
                .Where(m => m.Language == language)
                .Select(m => (int?)m.Order)
                .MaxAsync() ?? -1;

            // Amorce de traduction : on copie Title/Summary du source comme point de départ (l'auteur
            // traduira), en brouillon. On NE clone PAS les mini-cours/blocs : la duplication du contenu
            // profond relève de la feature 14 (export/import), hors périmètre ici.
            Module translation = new()
            {
                Slug = slug,
                Title = source.Title,
                Summary = source.Summary,
                Language = language,
                Order = nextOrder + 1,
                Status = ContentStatus.Draft,
                TranslationGroupId = group,
                AuthorId = actorId,
                CreatedAt = DateTime.UtcNow
            };

            _context.Modules.Add(translation);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("MODULE_TRANSLATION_CREATED", actorId,
                $"Module #{translation.Id} '{slug}' ({language}) créé comme traduction de #{source.Id} '{source.Slug}' (groupe {group}).");

            return ServiceResult<CreatedTranslation>.Ok("Traduction créée.",
                new CreatedTranslation(translation.Id, translation.Slug, translation.Language));
        }

        public async Task<IReadOnlyList<TranslationLink>?> ListTranslations(string slug, int? actorId, string? actorRole)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            var module = await _context.Modules
                .AsNoTracking()
                .Where(m => m.Slug == slug)
                .Select(m => new { m.Id, m.TranslationGroupId, m.Status, m.AuthorId })
                .FirstOrDefaultAsync();

            if (module == null)
                return null;

            // Visibilité : un appelant MODDER+ ou l'auteur du module voit aussi les brouillons.
            bool includeDrafts = TutorialContent.CanContribute(actorRole) || (actorId is { } id && module.AuthorId == id);

            if (!includeDrafts && module.Status != ContentStatus.Published)
                return null;

            return await GetModuleTranslations(module.TranslationGroupId, module.Id, includeDrafts);
        }

        public async Task<IReadOnlyList<ModuleTranslationCandidate>> SearchModulesForTranslation(
            int sourceModuleId, string? language, string? search)
        {
            const int MaxResults = 15;

            string? targetLanguage = SupportedLanguages.Canonical(language);
            if (targetLanguage == null)
                return Array.Empty<ModuleTranslationCandidate>();

            var source = await _context.Modules
                .AsNoTracking()
                .Where(m => m.Id == sourceModuleId)
                .Select(m => new { m.Language, m.TranslationGroupId })
                .FirstOrDefaultAsync();

            if (source == null)
                return Array.Empty<ModuleTranslationCandidate>();

            // On ne peut pas lier deux versions de même langue (cf. LinkTranslation).
            if (string.Equals(source.Language, targetLanguage, StringComparison.OrdinalIgnoreCase))
                return Array.Empty<ModuleTranslationCandidate>();

            IQueryable<Module> q = _context.Modules
                .AsNoTracking()
                .Where(m => m.Language == targetLanguage && m.Id != sourceModuleId);

            // Exclut le groupe de traduction de la source (déjà reliés) ; si la source n'a pas de
            // groupe, rien à exclure (les modules sans groupe restent candidats).
            if (source.TranslationGroupId is { } group)
                q = q.Where(m => m.TranslationGroupId != group);

            string? term = search?.Trim();
            if (!string.IsNullOrEmpty(term))
            {
                string pattern = $"%{term}%";
                q = q.Where(m => EF.Functions.ILike(m.Title, pattern));
            }

            return await q
                .OrderByDescending(m => m.CreatedAt)
                .Take(MaxResults)
                .Select(m => new ModuleTranslationCandidate(m.Id, m.Slug, m.Title, m.Language))
                .ToListAsync();
        }

        /// <summary>
        /// Autres modules partageant le même groupe de traduction non-null, soi-même exclu.
        /// Par défaut seulement les versions PUBLIÉES ; <paramref name="includeDrafts"/> lève le filtre
        /// (appelant MODDER+/auteur). Groupe null -> liste vide.
        /// </summary>
        private async Task<IReadOnlyList<TranslationLink>> GetModuleTranslations(Guid? groupId, int selfId, bool includeDrafts = false)
        {
            if (groupId is not { } group)
                return Array.Empty<TranslationLink>();

            return await _context.Modules
                .AsNoTracking()
                .Where(m => m.TranslationGroupId == group && m.Id != selfId &&
                            (includeDrafts || m.Status == ContentStatus.Published))
                .Select(m => new TranslationLink(m.Language, m.Slug, m.Title))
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
