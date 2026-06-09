using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Forum
{
    /// <summary>
    /// Tests CategoryService sur EF InMemory : CRUD catégories (validation nom/description/slug,
    /// unicité, ordre) et CRUD tags, avec audit émis.
    /// </summary>
    public class CategoryServiceTests : ForumTestBase
    {
        private CategoryService NewService() => new(Db, new SlugService(Db), Audit);

        // ----------------------------- List -----------------------------

        [Fact]
        public async Task List_OrdersByOrderThenName()
        {
            Db.Categories.AddRange(
                new Category { Slug = "b", Name = "Bravo", Order = 1 },
                new Category { Slug = "a", Name = "Alpha", Order = 0 },
                new Category { Slug = "c", Name = "Charlie", Order = 0 });
            await Db.SaveChangesAsync();

            List<CategoryDto> list = await NewService().List();
            Assert.Equal(new[] { "Alpha", "Charlie", "Bravo" }, list.Select(c => c.Name).ToArray());
        }

        // ----------------------------- Create -----------------------------

        [Theory]
        [InlineData("a")]   // trop court
        [InlineData("")]
        public async Task Create_InvalidName_Fails(string name)
        {
            ServiceResult result = await NewService().Create(AdminId, new CreateCategoryRequest(name, null, 0));
            Assert.False(result.Success);
            Assert.Contains("nom", result.Message);
        }

        [Fact]
        public async Task Create_DescriptionTooLong_Fails()
        {
            ServiceResult result = await NewService().Create(AdminId, new CreateCategoryRequest("Valide", new string('x', 256), 0));
            Assert.False(result.Success);
            Assert.Contains("description", result.Message);
        }

        [Fact]
        public async Task Create_NameNormalizesToEmptySlug_Fails()
        {
            // Caractères non slugifiables -> slug vide.
            ServiceResult result = await NewService().Create(AdminId, new CreateCategoryRequest("###", null, 0));
            Assert.False(result.Success);
            Assert.Contains("invalide", result.Message);
        }

        [Fact]
        public async Task Create_Duplicate_Fails()
        {
            await NewService().Create(AdminId, new CreateCategoryRequest("Général", null, 0));
            ServiceResult result = await NewService().Create(AdminId, new CreateCategoryRequest("Général", null, 0));
            Assert.Contains("déjà existante", result.Message);
        }

        [Fact]
        public async Task Create_HappyPath_PersistsAndAudits()
        {
            ServiceResult result = await NewService().Create(AdminId, new CreateCategoryRequest("  Mon Sujet  ", "  desc  ", 3));
            Assert.True(result.Success);
            Category cat = await Db.Categories.SingleAsync();
            Assert.Equal("Mon Sujet", cat.Name);
            Assert.Equal("mon-sujet", cat.Slug);
            Assert.Equal("desc", cat.Description);
            Assert.Equal(3, cat.Order);
            Assert.Contains(Audit.Entries, e => e.action == "CATEGORY_CREATED");
        }

        // ----------------------------- Update -----------------------------

        [Fact]
        public async Task Update_Unknown_Fails()
        {
            Assert.Equal("Catégorie introuvable.", (await NewService().Update(AdminId, 999, new UpdateCategoryRequest("Nom", null, null))).Message);
        }

        [Fact]
        public async Task Update_InvalidName_Fails()
        {
            int id = SeedCategory();
            ServiceResult result = await NewService().Update(AdminId, id, new UpdateCategoryRequest("a", null, null));
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Update_DuplicateSlug_Fails()
        {
            SeedCategory("alpha", "Alpha");
            int id = SeedCategory("beta", "Beta");
            ServiceResult result = await NewService().Update(AdminId, id, new UpdateCategoryRequest("Alpha", null, null));
            Assert.Contains("déjà existante", result.Message);
        }

        [Fact]
        public async Task Update_DescriptionTooLong_Fails()
        {
            int id = SeedCategory();
            ServiceResult result = await NewService().Update(AdminId, id, new UpdateCategoryRequest(null, new string('x', 256), null));
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Update_AppliesNameDescriptionOrder_AndAudits()
        {
            int id = SeedCategory("old", "Old", 0);
            ServiceResult result = await NewService().Update(AdminId, id, new UpdateCategoryRequest("Nouveau Nom", "nouvelle desc", 7));
            Assert.True(result.Success);
            Category cat = await Db.Categories.SingleAsync(c => c.Id == id);
            Assert.Equal("Nouveau Nom", cat.Name);
            Assert.Equal("nouveau-nom", cat.Slug);
            Assert.Equal("nouvelle desc", cat.Description);
            Assert.Equal(7, cat.Order);
            Assert.Contains(Audit.Entries, e => e.action == "CATEGORY_UPDATED");
        }

        [Fact]
        public async Task Update_ClearsDescriptionWithWhitespace()
        {
            int id = SeedCategory();
            Db.Categories.Single(c => c.Id == id).Description = "présent";
            await Db.SaveChangesAsync();

            await NewService().Update(AdminId, id, new UpdateCategoryRequest(null, "   ", null));
            Assert.Null((await Db.Categories.SingleAsync(c => c.Id == id)).Description);
        }

        // ----------------------------- Delete -----------------------------

        [Fact]
        public async Task Delete_Unknown_Fails()
        {
            Assert.Equal("Catégorie introuvable.", (await NewService().Delete(AdminId, 999)).Message);
        }

        [Fact]
        public async Task Delete_RemovesAndAudits()
        {
            int id = SeedCategory();
            ServiceResult result = await NewService().Delete(AdminId, id);
            Assert.True(result.Success);
            Assert.False(await Db.Categories.AnyAsync(c => c.Id == id));
            Assert.Contains(Audit.Entries, e => e.action == "CATEGORY_DELETED");
        }

        // ----------------------------- Tags -----------------------------

        [Fact]
        public async Task ListTags_OrdersByName()
        {
            Db.Tags.AddRange(
                new Tag { Slug = "b", Name = "Beta" },
                new Tag { Slug = "a", Name = "Alpha" });
            await Db.SaveChangesAsync();

            List<TagDto> tags = await NewService().ListTags();
            Assert.Equal(new[] { "Alpha", "Beta" }, tags.Select(t => t.Name).ToArray());
        }

        [Theory]
        [InlineData("a")]
        [InlineData("")]
        public async Task CreateTag_InvalidName_Fails(string name)
        {
            ServiceResult result = await NewService().CreateTag(AdminId, new CreateTagRequest(name));
            Assert.False(result.Success);
        }

        [Fact]
        public async Task CreateTag_EmptySlug_Fails()
        {
            ServiceResult result = await NewService().CreateTag(AdminId, new CreateTagRequest("##"));
            Assert.Contains("invalide", result.Message);
        }

        [Fact]
        public async Task CreateTag_Duplicate_Fails()
        {
            await NewService().CreateTag(AdminId, new CreateTagRequest("Modding"));
            ServiceResult result = await NewService().CreateTag(AdminId, new CreateTagRequest("Modding"));
            Assert.Contains("déjà existant", result.Message);
        }

        [Fact]
        public async Task CreateTag_HappyPath_PersistsAndAudits()
        {
            ServiceResult result = await NewService().CreateTag(AdminId, new CreateTagRequest("  Net Modding  "));
            Assert.True(result.Success);
            Tag tag = await Db.Tags.SingleAsync();
            Assert.Equal("Net Modding", tag.Name);
            Assert.Equal("net-modding", tag.Slug);
            Assert.Contains(Audit.Entries, e => e.action == "TAG_CREATED");
        }

        [Fact]
        public async Task DeleteTag_Unknown_Fails()
        {
            Assert.Equal("Tag introuvable.", (await NewService().DeleteTag(AdminId, 999)).Message);
        }

        [Fact]
        public async Task DeleteTag_RemovesAndAudits()
        {
            await NewService().CreateTag(AdminId, new CreateTagRequest("Supprimable"));
            int id = (await Db.Tags.SingleAsync()).Id;
            ServiceResult result = await NewService().DeleteTag(AdminId, id);
            Assert.True(result.Success);
            Assert.False(await Db.Tags.AnyAsync(t => t.Id == id));
            Assert.Contains(Audit.Entries, e => e.action == "TAG_DELETED");
        }
    }
}
