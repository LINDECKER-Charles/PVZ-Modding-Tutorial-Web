using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public class CategoryService : ICategoryService
    {
        private const int NameMin = 2;
        private const int CategoryNameMax = 60;
        private const int SlugMax = 60;
        private const int DescriptionMax = 255;

        private const int TagNameMax = 40;
        private const int TagSlugMax = 40;

        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly IAuditLogger _auditLogger;

        public CategoryService(
            AppDbContext context,
            ISlugService slugService,
            IAuditLogger auditLogger)
        {
            _context = context;
            _slugService = slugService;
            _auditLogger = auditLogger;
        }

        public async Task<List<CategoryDto>> List()
        {
            return await _context.Categories
                .OrderBy(c => c.Order)
                .ThenBy(c => c.Name)
                .Select(c => new CategoryDto(c.Id, c.Slug, c.Name, c.Description, c.Order))
                .ToListAsync();
        }

        public async Task<ServiceResult> Create(int actorId, CreateCategoryRequest req)
        {
            string name = (req.Name ?? string.Empty).Trim();
            if (name.Length < NameMin || name.Length > CategoryNameMax)
                return ServiceResult.Fail($"Le nom doit contenir entre {NameMin} et {CategoryNameMax} caractères.");

            string? description = NormalizeDescription(req.Description);
            if (description != null && description.Length > DescriptionMax)
                return ServiceResult.Fail($"La description ne peut dépasser {DescriptionMax} caractères.");

            string slug = _slugService.Normalize(name, SlugMax);
            if (slug.Length == 0)
                return ServiceResult.Fail("Nom de catégorie invalide.");
            if (slug.Length > SlugMax)
                slug = slug.Substring(0, SlugMax).TrimEnd('-');

            if (await _context.Categories.AnyAsync(c => c.Slug == slug))
                return ServiceResult.Fail("Catégorie déjà existante.");

            Category category = new()
            {
                Slug = slug,
                Name = name,
                Description = description,
                Order = req.Order
            };

            _context.Categories.Add(category);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "CATEGORY_CREATED",
                actorId,
                $"Category {category.Slug} (id={category.Id}) created");

            return ServiceResult.Ok("Catégorie créée.");
        }

        public async Task<ServiceResult> Update(int actorId, int id, UpdateCategoryRequest req)
        {
            Category? category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == id);
            if (category == null)
                return ServiceResult.Fail("Catégorie introuvable.");

            if (req.Name != null)
            {
                string name = req.Name.Trim();
                if (name.Length < NameMin || name.Length > CategoryNameMax)
                    return ServiceResult.Fail($"Le nom doit contenir entre {NameMin} et {CategoryNameMax} caractères.");

                string slug = _slugService.Normalize(name, SlugMax);
                if (slug.Length == 0)
                    return ServiceResult.Fail("Nom de catégorie invalide.");
                if (slug.Length > SlugMax)
                    slug = slug.Substring(0, SlugMax).TrimEnd('-');

                if (await _context.Categories.AnyAsync(c => c.Slug == slug && c.Id != id))
                    return ServiceResult.Fail("Catégorie déjà existante.");

                category.Name = name;
                category.Slug = slug;
            }

            if (req.Description != null)
            {
                string? description = NormalizeDescription(req.Description);
                if (description != null && description.Length > DescriptionMax)
                    return ServiceResult.Fail($"La description ne peut dépasser {DescriptionMax} caractères.");
                category.Description = description;
            }

            if (req.Order.HasValue)
                category.Order = req.Order.Value;

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "CATEGORY_UPDATED",
                actorId,
                $"Category {category.Slug} (id={category.Id}) updated");

            return ServiceResult.Ok("Catégorie mise à jour.");
        }

        public async Task<ServiceResult> Delete(int actorId, int id)
        {
            Category? category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == id);
            if (category == null)
                return ServiceResult.Fail("Catégorie introuvable.");

            // FK Topic.CategoryId est SetNull : pas de cascade destructive sur les topics.
            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "CATEGORY_DELETED",
                actorId,
                $"Category {category.Slug} (id={category.Id}) deleted");

            return ServiceResult.Ok("Catégorie supprimée.");
        }

        public async Task<List<TagDto>> ListTags()
        {
            return await _context.Tags
                .OrderBy(t => t.Name)
                .Select(t => new TagDto(t.Id, t.Slug, t.Name))
                .ToListAsync();
        }

        public async Task<ServiceResult> CreateTag(int actorId, CreateTagRequest req)
        {
            string name = (req.Name ?? string.Empty).Trim();
            if (name.Length < NameMin || name.Length > TagNameMax)
                return ServiceResult.Fail($"Le nom du tag doit contenir entre {NameMin} et {TagNameMax} caractères.");

            string slug = _slugService.Normalize(name, TagSlugMax);
            if (slug.Length == 0)
                return ServiceResult.Fail("Nom de tag invalide.");
            if (slug.Length > TagSlugMax)
                slug = slug.Substring(0, TagSlugMax).TrimEnd('-');

            if (await _context.Tags.AnyAsync(t => t.Slug == slug))
                return ServiceResult.Fail("Tag déjà existant.");

            Tag tag = new() { Slug = slug, Name = name };

            _context.Tags.Add(tag);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "TAG_CREATED",
                actorId,
                $"Tag {tag.Slug} (id={tag.Id}) created");

            return ServiceResult.Ok("Tag créé.");
        }

        public async Task<ServiceResult> DeleteTag(int actorId, int id)
        {
            Tag? tag = await _context.Tags.FirstOrDefaultAsync(t => t.Id == id);
            if (tag == null)
                return ServiceResult.Fail("Tag introuvable.");

            _context.Tags.Remove(tag);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "TAG_DELETED",
                actorId,
                $"Tag {tag.Slug} (id={tag.Id}) deleted");

            return ServiceResult.Ok("Tag supprimé.");
        }

        private static string? NormalizeDescription(string? description)
        {
            if (description == null)
                return null;
            string trimmed = description.Trim();
            return trimmed.Length == 0 ? null : trimmed;
        }
    }
}
