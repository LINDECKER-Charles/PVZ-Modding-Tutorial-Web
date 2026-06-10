using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Complète la couverture de <c>ModuleService</c> sur les méthodes de listing non exercées
    /// ailleurs : <c>ListByAuthor</c>. Le clonage de module (feature 37) est couvert par
    /// ModuleTransferServiceTests / ModuleTransferServiceErrorTests.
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
    }
}
