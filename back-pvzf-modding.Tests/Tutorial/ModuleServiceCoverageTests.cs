using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Complète la couverture de <c>ModuleService</c> sur les méthodes listing/traduction non
    /// exercées ailleurs : <c>ListByAuthor</c>, <c>ListTranslations</c> et
    /// <c>SearchModulesForTranslation</c>. Le clonage par copie liée (feature 37) est couvert par
    /// ModuleTransferServiceTests.
    /// </summary>
    public sealed class ModuleServiceCoverageTests : TutorialTestBase
    {
        private async Task<(int id, string slug)> NewModuleAsync(
            string title = "Module test", string lang = "fr", bool publish = true, int? authorId = null)
        {
            string slug = (await Modules.Create(authorId ?? ModderId, Roles.Moddeur,
                new CreateModuleRequest(title, "résumé", lang, publish))).Data!;
            int id = (await Db.Modules.SingleAsync(m => m.Slug == slug)).Id;
            return (id, slug);
        }

        /// <summary>Rattache deux modules au même groupe de traduction (sans passer par l'API supprimée).</summary>
        private async Task GroupAsync(string slugA, string slugB)
        {
            Guid group = Guid.NewGuid();
            Module a = await Db.Modules.SingleAsync(m => m.Slug == slugA);
            Module b = await Db.Modules.SingleAsync(m => m.Slug == slugB);
            a.TranslationGroupId = group;
            b.TranslationGroupId = group;
            await Db.SaveChangesAsync();
        }

        // ----------------------------- ListByAuthor -----------------------------

        [Fact]
        public async Task ListByAuthor_BlankSlug_ReturnsEmpty()
        {
            Assert.Empty(await Modules.ListByAuthor("   "));
        }

        [Fact]
        public async Task ListByAuthor_ReturnsOnlyPublishedOfAuthor()
        {
            await NewModuleAsync("Module publié", "fr", publish: true);
            await NewModuleAsync("Module brouillon", "fr", publish: false);

            IReadOnlyList<ModuleListItem> list = await Modules.ListByAuthor("modder");

            ModuleListItem only = Assert.Single(list);
            Assert.Equal("Module publié", only.Title);
            Assert.Equal(ContentStatus.Published, only.Status);
        }

        [Fact]
        public async Task ListByAuthor_UnknownAuthor_ReturnsEmpty()
        {
            await NewModuleAsync();
            Assert.Empty(await Modules.ListByAuthor("ghost"));
        }

        // ----------------------------- ListTranslations -----------------------------

        [Fact]
        public async Task ListTranslations_BlankSlug_ReturnsNull()
        {
            Assert.Null(await Modules.ListTranslations("   ", null, null));
        }

        [Fact]
        public async Task ListTranslations_UnknownSlug_ReturnsNull()
        {
            Assert.Null(await Modules.ListTranslations("ghost", null, null));
        }

        [Fact]
        public async Task ListTranslations_DraftHiddenFromPublic_VisibleToModder()
        {
            (_, string slug) = await NewModuleAsync(publish: false);

            Assert.Null(await Modules.ListTranslations(slug, null, null));

            IReadOnlyList<TranslationLink>? asMod = await Modules.ListTranslations(slug, ModderId, Roles.Moddeur);
            Assert.NotNull(asMod);
            Assert.Empty(asMod!);
        }

        [Fact]
        public async Task ListTranslations_PublishedWithLinkedVersion_ReturnsIt()
        {
            (_, string frSlug) = await NewModuleAsync("Module FR", "fr");
            (_, string enSlug) = await NewModuleAsync("Module EN", "en");
            await GroupAsync(frSlug, enSlug);

            IReadOnlyList<TranslationLink>? links = await Modules.ListTranslations(frSlug, null, null);
            TranslationLink link = Assert.Single(links!);
            Assert.Equal(enSlug, link.Slug);
            Assert.Equal("en", link.Language);
        }

        // ----------------------------- SearchModulesForTranslation -----------------------------

        [Fact]
        public async Task SearchForTranslation_UnsupportedLanguage_ReturnsEmpty()
        {
            (int id, _) = await NewModuleAsync();
            Assert.Empty(await Modules.SearchModulesForTranslation(id, "klingon", null));
        }

        [Fact]
        public async Task SearchForTranslation_UnknownSource_ReturnsEmpty()
        {
            Assert.Empty(await Modules.SearchModulesForTranslation(99999, "en", null));
        }

        [Fact]
        public async Task SearchForTranslation_SameLanguageAsSource_ReturnsEmpty()
        {
            (int id, _) = await NewModuleAsync(lang: "fr");
            Assert.Empty(await Modules.SearchModulesForTranslation(id, "fr", null));
        }

        [Fact]
        public async Task SearchForTranslation_ReturnsCandidatesInTargetLanguage()
        {
            (int fr, _) = await NewModuleAsync("Source FR", "fr");
            await NewModuleAsync("Cible EN 1", "en");
            await NewModuleAsync("Cible EN 2", "en");

            IReadOnlyList<ModuleTranslationCandidate> candidates =
                await Modules.SearchModulesForTranslation(fr, "en", null);

            Assert.Equal(2, candidates.Count);
            Assert.All(candidates, c => Assert.Equal("en", c.Language));
        }

        [Fact]
        public async Task SearchForTranslation_ExcludesAlreadyLinkedGroup()
        {
            (int fr, string frSlug) = await NewModuleAsync("Source FR", "fr");
            (_, string enSlug) = await NewModuleAsync("Déjà liée EN", "en");
            await NewModuleAsync("Libre EN", "en");
            await GroupAsync(frSlug, enSlug);

            IReadOnlyList<ModuleTranslationCandidate> candidates =
                await Modules.SearchModulesForTranslation(fr, "en", null);

            // La version déjà liée (même groupe) est exclue ; reste la libre.
            ModuleTranslationCandidate only = Assert.Single(candidates);
            Assert.Equal("Libre EN", only.Title);
        }
    }
}
