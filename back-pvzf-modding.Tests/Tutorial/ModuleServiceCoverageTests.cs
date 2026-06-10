using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Complète la couverture de <c>ModuleService</c> sur les méthodes traduction/listing non
    /// exercées ailleurs : <c>ListByAuthor</c>, <c>LinkTranslation</c> (gardes + lien),
    /// <c>CreateTranslation</c> (amorce brouillon, unicité de langue), <c>ListTranslations</c>
    /// et <c>SearchModulesForTranslation</c> (sans terme, ILike non requis).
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

        // ----------------------------- LinkTranslation -----------------------------

        [Fact]
        public async Task LinkTranslation_UnknownSource_Fails()
        {
            Assert.False((await Modules.LinkTranslation(ModderId, Roles.Moddeur, 99999,
                new LinkTranslationRequest("x"))).Success);
        }

        [Fact]
        public async Task LinkTranslation_NonContributorNonAuthor_Fails()
        {
            (int id, _) = await NewModuleAsync(authorId: ModderId);
            ServiceResult res = await Modules.LinkTranslation(UserId, Roles.User, id, new LinkTranslationRequest("x"));
            Assert.False(res.Success);
            Assert.Equal("Action non autorisée.", res.Message);
        }

        [Fact]
        public async Task LinkTranslation_BlankTarget_Fails()
        {
            (int id, _) = await NewModuleAsync();
            Assert.False((await Modules.LinkTranslation(ModderId, Roles.Moddeur, id,
                new LinkTranslationRequest("   "))).Success);
        }

        [Fact]
        public async Task LinkTranslation_UnknownTarget_Fails()
        {
            (int id, _) = await NewModuleAsync();
            ServiceResult res = await Modules.LinkTranslation(ModderId, Roles.Moddeur, id,
                new LinkTranslationRequest("ghost"));
            Assert.Equal("Module cible introuvable.", res.Message);
        }

        [Fact]
        public async Task LinkTranslation_SelfTarget_Fails()
        {
            (int id, string slug) = await NewModuleAsync();
            Assert.False((await Modules.LinkTranslation(ModderId, Roles.Moddeur, id,
                new LinkTranslationRequest(slug))).Success);
        }

        [Fact]
        public async Task LinkTranslation_SameLanguage_Fails()
        {
            (int a, _) = await NewModuleAsync("Module A", "fr");
            (_, string bSlug) = await NewModuleAsync("Module B", "fr");

            ServiceResult res = await Modules.LinkTranslation(ModderId, Roles.Moddeur, a,
                new LinkTranslationRequest(bSlug));
            Assert.False(res.Success);
        }

        [Fact]
        public async Task LinkTranslation_DifferentLanguages_GroupsBoth()
        {
            (int fr, string frSlug) = await NewModuleAsync("Module FR", "fr");
            (_, string enSlug) = await NewModuleAsync("Module EN", "en");

            ServiceResult res = await Modules.LinkTranslation(ModderId, Roles.Moddeur, fr,
                new LinkTranslationRequest(enSlug));

            Assert.True(res.Success);
            Module frMod = await Db.Modules.SingleAsync(m => m.Slug == frSlug);
            Module enMod = await Db.Modules.SingleAsync(m => m.Slug == enSlug);
            Assert.NotNull(frMod.TranslationGroupId);
            Assert.Equal(frMod.TranslationGroupId, enMod.TranslationGroupId);
        }

        // ----------------------------- CreateTranslation -----------------------------

        [Fact]
        public async Task CreateTranslation_UnknownSource_Fails()
        {
            Assert.False((await Modules.CreateTranslation(ModderId, Roles.Moddeur, 99999, "en")).Success);
        }

        [Fact]
        public async Task CreateTranslation_Unauthorized_Fails()
        {
            (int id, _) = await NewModuleAsync(authorId: ModderId);
            ServiceResult<CreatedTranslation> res = await Modules.CreateTranslation(UserId, Roles.User, id, "en");
            Assert.False(res.Success);
        }

        [Fact]
        public async Task CreateTranslation_UnsupportedLanguage_Fails()
        {
            (int id, _) = await NewModuleAsync();
            Assert.False((await Modules.CreateTranslation(ModderId, Roles.Moddeur, id, "klingon")).Success);
        }

        [Fact]
        public async Task CreateTranslation_SameLanguageAsSource_Fails()
        {
            (int id, _) = await NewModuleAsync(lang: "fr");
            ServiceResult<CreatedTranslation> res = await Modules.CreateTranslation(ModderId, Roles.Moddeur, id, "fr");
            Assert.False(res.Success);
        }

        [Fact]
        public async Task CreateTranslation_CreatesDraftCopy_InTargetLanguage()
        {
            (int id, _) = await NewModuleAsync("Prise en main", "fr");

            ServiceResult<CreatedTranslation> res = await Modules.CreateTranslation(ModderId, Roles.Moddeur, id, "en");

            Assert.True(res.Success);
            Assert.Equal("en", res.Data!.Language);
            Module created = await Db.Modules.SingleAsync(m => m.Id == res.Data.Id);
            Assert.Equal(ContentStatus.Draft, created.Status);
            Assert.Equal("Prise en main", created.Title); // amorce copiée du source
            Assert.NotNull(created.TranslationGroupId);
        }

        [Fact]
        public async Task CreateTranslation_DuplicateLanguageInGroup_Fails()
        {
            (int id, _) = await NewModuleAsync("Prise en main", "fr");
            await Modules.CreateTranslation(ModderId, Roles.Moddeur, id, "en");

            // Une 2e EN dans le même groupe -> refusée.
            ServiceResult<CreatedTranslation> second = await Modules.CreateTranslation(ModderId, Roles.Moddeur, id, "en");
            Assert.False(second.Success);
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
            (int fr, string frSlug) = await NewModuleAsync("Module FR", "fr");
            (_, string enSlug) = await NewModuleAsync("Module EN", "en");
            await Modules.LinkTranslation(ModderId, Roles.Moddeur, fr, new LinkTranslationRequest(enSlug));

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
            (int fr, _) = await NewModuleAsync("Source FR", "fr");
            (_, string enSlug) = await NewModuleAsync("Déjà liée EN", "en");
            await NewModuleAsync("Libre EN", "en");
            await Modules.LinkTranslation(ModderId, Roles.Moddeur, fr, new LinkTranslationRequest(enSlug));

            IReadOnlyList<ModuleTranslationCandidate> candidates =
                await Modules.SearchModulesForTranslation(fr, "en", null);

            // La version déjà liée (même groupe) est exclue ; reste la libre.
            ModuleTranslationCandidate only = Assert.Single(candidates);
            Assert.Equal("Libre EN", only.Title);
        }
    }
}
