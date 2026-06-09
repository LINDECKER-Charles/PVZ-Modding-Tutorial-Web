using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Feature 06 — création de version traduite (clone d'amorçage) et listing des langues d'un groupe.
    /// </summary>
    public class TranslationServiceTests : TutorialTestBase
    {
        private async Task<Module> CreateModuleAsync(string title, string language, bool publish = true, int authorId = ModderId)
        {
            string slug = (await Modules.Create(authorId, Roles.Moddeur,
                new CreateModuleRequest(title, "Résumé source", language, publish))).Data!;
            return await Db.Modules.SingleAsync(m => m.Slug == slug);
        }

        // --- CreateTranslation ---

        [Fact]
        public async Task CreateTranslation_UnsupportedLanguage_Fails()
        {
            Module source = await CreateModuleAsync("Prise en main", "fr");

            ServiceResult<CreatedTranslation> res =
                await Modules.CreateTranslation(ModderId, Roles.Moddeur, source.Id, "xx");

            Assert.False(res.Success);
            Assert.Equal(1, await Db.Modules.CountAsync());
        }

        [Fact]
        public async Task CreateTranslation_SameLanguageAsSource_Fails()
        {
            Module source = await CreateModuleAsync("Prise en main", "fr");

            ServiceResult<CreatedTranslation> res =
                await Modules.CreateTranslation(ModderId, Roles.Moddeur, source.Id, "fr");

            Assert.False(res.Success);
        }

        [Fact]
        public async Task CreateTranslation_LanguageAlreadyInGroup_Fails()
        {
            Module source = await CreateModuleAsync("Prise en main", "fr");

            // Première traduction EN -> OK, crée le groupe.
            ServiceResult<CreatedTranslation> first =
                await Modules.CreateTranslation(ModderId, Roles.Moddeur, source.Id, "en");
            Assert.True(first.Success);

            // Seconde EN dans le même groupe -> refusée (unicité par langue).
            ServiceResult<CreatedTranslation> second =
                await Modules.CreateTranslation(ModderId, Roles.Moddeur, source.Id, "en");

            Assert.False(second.Success);
            Assert.Equal(2, await Db.Modules.CountAsync());
        }

        [Fact]
        public async Task CreateTranslation_AsUserNonAuthor_IsRejected()
        {
            Module source = await CreateModuleAsync("Prise en main", "fr", authorId: ModderId);

            ServiceResult<CreatedTranslation> res =
                await Modules.CreateTranslation(UserId, Roles.User, source.Id, "en");

            Assert.False(res.Success);
            Assert.Equal(1, await Db.Modules.CountAsync());
        }

        [Fact]
        public async Task CreateTranslation_Success_CreatesDraft_SharingGroup_AndStampsSource()
        {
            Module source = await CreateModuleAsync("Prise en main", "fr");
            Assert.Null(source.TranslationGroupId); // pas de groupe au départ

            ServiceResult<CreatedTranslation> res =
                await Modules.CreateTranslation(ModderId, Roles.Moddeur, source.Id, "EN");

            Assert.True(res.Success);
            CreatedTranslation created = res.Data!;
            Assert.Equal("en", created.Language); // canonicalisée

            Module translation = await Db.Modules.SingleAsync(m => m.Id == created.Id);
            Assert.Equal(ContentStatus.Draft, translation.Status);
            Assert.Equal("en", translation.Language);
            Assert.Equal(source.Title, translation.Title);   // amorce copiée
            Assert.Equal(source.Summary, translation.Summary);
            Assert.NotEqual(source.Slug, translation.Slug);
            Assert.Equal(ModderId, translation.AuthorId);

            // Source rechargé : groupe désormais renseigné et partagé.
            Module reloadedSource = await Db.Modules.SingleAsync(m => m.Id == source.Id);
            Assert.NotNull(reloadedSource.TranslationGroupId);
            Assert.Equal(reloadedSource.TranslationGroupId, translation.TranslationGroupId);
        }

        [Fact]
        public async Task CreateTranslation_DoesNotCloneLessons()
        {
            Module source = await CreateModuleAsync("Prise en main", "fr");
            await Lessons.Create(ModderId, Roles.Moddeur, source.Id,
                new CreateLessonRequest(Title: "Leçon source", Summary: null, Publish: true, BodyMarkdown: "corps"));

            ServiceResult<CreatedTranslation> res =
                await Modules.CreateTranslation(ModderId, Roles.Moddeur, source.Id, "en");

            int translatedLessonCount = await Db.Lessons.CountAsync(l => l.ModuleId == res.Data!.Id);
            Assert.Equal(0, translatedLessonCount); // contenu profond non dupliqué (feature 14)
        }

        // --- ListTranslations (visibilité publié vs brouillon) ---

        [Fact]
        public async Task ListModuleTranslations_Public_SeesOnlyPublished_ModderSeesDrafts()
        {
            Module fr = await CreateModuleAsync("Module FR", "fr");

            // Traduction EN reste en brouillon.
            CreatedTranslation en = (await Modules.CreateTranslation(ModderId, Roles.Moddeur, fr.Id, "en")).Data!;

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
            CreatedTranslation en = (await Modules.CreateTranslation(ModderId, Roles.Moddeur, fr.Id, "en")).Data!;
            await Modules.Update(ModderId, Roles.Moddeur, en.Id, new UpdateModuleRequest(null, null, ContentStatus.Published));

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
