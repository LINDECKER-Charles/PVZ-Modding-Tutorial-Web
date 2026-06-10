using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Feature 06 / 37 — listing des langues d'un groupe de traduction (modules et mini-cours).
    /// Le clonage de module par copie liée (feature 37) est couvert par ModuleTransferServiceTests.
    /// </summary>
    public class TranslationServiceTests : TutorialTestBase
    {
        private async Task<Module> CreateModuleAsync(string title, string language, bool publish = true, int authorId = ModderId)
        {
            string slug = (await Modules.Create(authorId, Roles.Moddeur,
                new CreateModuleRequest(title, "Résumé source", language, publish))).Data!;
            return await Db.Modules.SingleAsync(m => m.Slug == slug);
        }

        // --- ListTranslations (visibilité publié vs brouillon) ---

        [Fact]
        public async Task ListModuleTranslations_Public_SeesOnlyPublished_ModderSeesDrafts()
        {
            Module fr = await CreateModuleAsync("Module FR", "fr");

            // Version EN brouillon, rattachée manuellement au même groupe pour le test de visibilité.
            Guid group = Guid.NewGuid();
            fr.TranslationGroupId = group;
            Module en = await CreateModuleAsync("Module EN", "en", publish: false);
            en.TranslationGroupId = group;
            await Db.SaveChangesAsync();

            // Public depuis le module FR publié : ne voit pas la version EN brouillon.
            IReadOnlyList<TranslationLink>? asPublic = await Modules.ListTranslations(fr.Slug, null, null);
            Assert.NotNull(asPublic);
            Assert.Empty(asPublic!);

            // MODDER : voit la version EN brouillon.
            IReadOnlyList<TranslationLink>? asModder = await Modules.ListTranslations(fr.Slug, ModderId, Roles.Moddeur);
            TranslationLink link = Assert.Single(asModder!);
            Assert.Equal("en", link.Language);
            Assert.Equal(en.Slug, link.Slug);
        }

        [Fact]
        public async Task ListModuleTranslations_PublishedTranslation_VisibleToPublic()
        {
            Module fr = await CreateModuleAsync("Module FR", "fr");
            Guid group = Guid.NewGuid();
            fr.TranslationGroupId = group;
            Module en = await CreateModuleAsync("Module EN", "en", publish: true);
            en.TranslationGroupId = group;
            await Db.SaveChangesAsync();

            IReadOnlyList<TranslationLink>? asPublic = await Modules.ListTranslations(fr.Slug, null, null);
            Assert.Equal("en", Assert.Single(asPublic!).Language);
        }

        [Fact]
        public async Task ListModuleTranslations_UnknownSlug_ReturnsNull()
        {
            Assert.Null(await Modules.ListTranslations("inexistant", null, null));
        }

        [Fact]
        public async Task ListModuleTranslations_DraftModule_HiddenFromPublic()
        {
            Module fr = await CreateModuleAsync("Module FR brouillon", "fr", publish: false);

            Assert.Null(await Modules.ListTranslations(fr.Slug, null, null));
            Assert.NotNull(await Modules.ListTranslations(fr.Slug, ModderId, Roles.Moddeur));
        }

        [Fact]
        public async Task ListLessonTranslations_Public_SeesOnlyPublished_ModderSeesDrafts()
        {
            // FR publié + leçon publiée.
            Module fr = await CreateModuleAsync("Module FR", "fr");
            string frLessonSlug = (await Lessons.Create(ModderId, Roles.Moddeur, fr.Id,
                new CreateLessonRequest(Title: "Leçon FR", Summary: null, Publish: true, BodyMarkdown: "corps"))).Data!;
            Lesson frLesson = await Db.Lessons.SingleAsync(l => l.Slug == frLessonSlug);

            // EN publié + leçon EN en brouillon, liées par TranslationGroupId.
            Module en = await CreateModuleAsync("Module EN", "en");
            string enLessonSlug = (await Lessons.Create(ModderId, Roles.Moddeur, en.Id,
                new CreateLessonRequest(Title: "Lesson EN", Summary: null, Publish: false, BodyMarkdown: "body"))).Data!;
            await Lessons.LinkTranslation(ModderId, Roles.Moddeur, frLesson.Id, new LinkTranslationRequest(enLessonSlug));

            // Public : la leçon EN brouillon n'apparaît pas.
            IReadOnlyList<TranslationLink>? asPublic = await Lessons.ListTranslations(frLessonSlug, null, null);
            Assert.NotNull(asPublic);
            Assert.Empty(asPublic!);

            // MODDER : voit la leçon EN brouillon, langue = celle du module porteur.
            IReadOnlyList<TranslationLink>? asModder = await Lessons.ListTranslations(frLessonSlug, ModderId, Roles.Moddeur);
            TranslationLink link = Assert.Single(asModder!);
            Assert.Equal("en", link.Language);
            Assert.Equal(enLessonSlug, link.Slug);
        }
    }
}
