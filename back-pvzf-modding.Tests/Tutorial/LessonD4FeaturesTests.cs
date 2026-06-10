using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Couverture des features Lot G / D4 : blocs média, historique de versions et
    /// groupes de traduction (mini-cours).
    /// </summary>
    public class LessonD4FeaturesTests : TutorialTestBase
    {
        private const string AllowedUploadUrl = "uploads/lesson-media/abc.png";
        private const string AllowedHostUrl = "https://i.imgur.com/abc.png";

        private async Task<int> NewModuleAsync(string title = "Module", string lang = "fr", bool publish = true)
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest(title, null, lang, publish));
            return (await Db.Modules.OrderByDescending(m => m.Id).FirstAsync()).Id;
        }

        private static CreateLessonRequest LessonWithBlocks(params ContentBlockInput[] blocks) =>
            new(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "x", Blocks: blocks.ToList());

        // --- Part 1 : blocs média ---

        [Fact]
        public async Task Create_ImageBlock_PersistsImagesJson_AndProjectsImages()
        {
            int moduleId = await NewModuleAsync();
            ContentBlockInput input = new(0, 0, ContentBlockType.Image,
                Images: new[] { new MediaImage(AllowedUploadUrl, "légende", "alt") });

            string slug = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input))).Data!;

            LessonDetail? detail = await Lessons.GetBySlug(slug, Roles.Moddeur, includeDrafts: true);
            ContentBlockDto block = Assert.Single(detail!.ContentBlocks);
            Assert.Equal(ContentBlockType.Image, block.Type);
            MediaImage image = Assert.Single(block.Images!);
            Assert.Equal(AllowedUploadUrl, image.Url);
            Assert.Equal("alt", image.Alt);
        }

        [Fact]
        public async Task Create_ImageBlock_RejectsNonAllowedHost()
        {
            int moduleId = await NewModuleAsync();
            ContentBlockInput input = new(0, 0, ContentBlockType.Image,
                Images: new[] { new MediaImage("https://evil.example.com/x.png", null, "alt") });

            ServiceResult<string> res = await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input));
            Assert.False(res.Success);
        }

        [Fact]
        public async Task Create_ImageBlock_RejectsHttp()
        {
            int moduleId = await NewModuleAsync();
            ContentBlockInput input = new(0, 0, ContentBlockType.Image,
                Images: new[] { new MediaImage("http://i.imgur.com/x.png", null, "alt") });

            Assert.False((await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input))).Success);
        }

        [Fact]
        public async Task Create_ImageBlock_RejectsBlankAlt_EvenWithCaption()
        {
            // Feature 02 : alt explicite obligatoire (a11y/SEO), pas de repli sur la légende.
            int moduleId = await NewModuleAsync();
            ContentBlockInput input = new(0, 0, ContentBlockType.Image,
                Images: new[] { new MediaImage(AllowedHostUrl, "ma légende", "   ") });

            Assert.False((await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input))).Success);
        }

        [Fact]
        public async Task Create_ImageBlock_RejectsMissingAlt()
        {
            int moduleId = await NewModuleAsync();
            ContentBlockInput input = new(0, 0, ContentBlockType.Image,
                Images: new[] { new MediaImage(AllowedHostUrl, "ma légende", null) });

            Assert.False((await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input))).Success);
        }

        [Fact]
        public async Task Create_ImageBlock_RequiresExactlyOneImage()
        {
            int moduleId = await NewModuleAsync();
            ContentBlockInput input = new(0, 0, ContentBlockType.Image,
                Images: new[]
                {
                    new MediaImage(AllowedHostUrl, null, "a"),
                    new MediaImage(AllowedHostUrl, null, "b")
                });

            Assert.False((await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input))).Success);
        }

        [Fact]
        public async Task Create_GalleryBlock_RejectsOverTwelve()
        {
            int moduleId = await NewModuleAsync();
            MediaImage[] images = Enumerable.Range(0, 13)
                .Select(_ => new MediaImage(AllowedHostUrl, null, "alt")).ToArray();
            ContentBlockInput input = new(0, 0, ContentBlockType.Gallery, Images: images);

            Assert.False((await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input))).Success);
        }

        [Fact]
        public async Task Create_CompareBlock_PersistsAndProjects()
        {
            int moduleId = await NewModuleAsync();
            ContentBlockInput input = new(0, 0, ContentBlockType.Compare,
                Compare: new CompareMedia(AllowedUploadUrl, AllowedHostUrl, "Avant", "Après", "alt avant", "alt après"));

            string slug = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input))).Data!;
            LessonDetail? detail = await Lessons.GetBySlug(slug, Roles.Moddeur, true);
            ContentBlockDto block = Assert.Single(detail!.ContentBlocks);
            Assert.Equal(AllowedUploadUrl, block.Compare!.BeforeUrl);
            Assert.Equal("Après", block.Compare.AfterLabel);
            Assert.Equal("alt avant", block.Compare.BeforeAlt);
            Assert.Equal("alt après", block.Compare.AfterAlt);
        }

        [Fact]
        public async Task Create_CompareBlock_RejectsInvalidUrl()
        {
            int moduleId = await NewModuleAsync();
            ContentBlockInput input = new(0, 0, ContentBlockType.Compare,
                Compare: new CompareMedia(AllowedHostUrl, "https://nope.example.com/a.png", BeforeAlt: "a", AfterAlt: "b"));

            Assert.False((await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input))).Success);
        }

        [Fact]
        public async Task Create_CompareBlock_RejectsMissingAlt()
        {
            // Feature 02 : beforeAlt/afterAlt obligatoires (a11y/SEO).
            int moduleId = await NewModuleAsync();
            ContentBlockInput input = new(0, 0, ContentBlockType.Compare,
                Compare: new CompareMedia(AllowedUploadUrl, AllowedHostUrl, "Avant", "Après"));

            Assert.False((await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(input))).Success);
        }

        // --- Part 4 : versions ---

        [Fact]
        public async Task Update_SnapshotsCurrentStateAsVersion()
        {
            int moduleId = await NewModuleAsync();
            string slug = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Titre A", Summary: null, Publish: true, BodyMarkdown: "corps A"))).Data!;
            int id = (await Db.Lessons.SingleAsync()).Id;

            Assert.Equal(0, await Db.LessonVersions.CountAsync()); // pas de snapshot à la création

            await Lessons.Update(ModderId, Roles.Moddeur, id, new UpdateLessonRequest("Titre B", null, "corps B", null));

            LessonVersion version = await Db.LessonVersions.SingleAsync();
            Assert.Equal(1, version.VersionNumber);
            Assert.Equal("Titre A", version.Title); // snapshot = état AVANT update
        }

        [Fact]
        public async Task GetVersions_RequiresModder()
        {
            int moduleId = await NewModuleAsync();
            string slug = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "corps"))).Data!;
            int id = (await Db.Lessons.SingleAsync()).Id;

            Assert.False((await Lessons.GetVersions(Roles.User, id)).Success);
        }

        [Fact]
        public async Task RestoreVersion_ReappliesSnapshot_AndSnapshotsCurrent()
        {
            int moduleId = await NewModuleAsync();
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Version un", Summary: null, Publish: true, BodyMarkdown: "corps un"));
            int id = (await Db.Lessons.SingleAsync()).Id;

            // Update -> snapshot v1 (= "Version un"), état courant devient "Version deux".
            await Lessons.Update(ModderId, Roles.Moddeur, id, new UpdateLessonRequest("Version deux", null, "corps deux", null));
            Assert.Equal("Version deux", (await Db.Lessons.SingleAsync()).Title);

            // Restore v1 : snapshot v2 puis réapplication de "Version un".
            ServiceResult restore = await Lessons.RestoreVersion(ModderId, Roles.Moddeur, id, 1);
            Assert.True(restore.Success);
            Assert.Equal("Version un", (await Db.Lessons.SingleAsync()).Title);
            Assert.Equal(2, await Db.LessonVersions.CountAsync());
        }

        [Fact]
        public async Task GetVersion_ReturnsSnapshotBlocks()
        {
            int moduleId = await NewModuleAsync();
            ContentBlockInput img = new(0, 0, ContentBlockType.Image,
                Images: new[] { new MediaImage(AllowedUploadUrl, null, "alt") });
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId, LessonWithBlocks(img));
            int id = (await Db.Lessons.SingleAsync()).Id;

            await Lessons.Update(ModderId, Roles.Moddeur, id,
                new UpdateLessonRequest(null, null, "remplacé", null));

            ServiceResult<LessonVersionDetail> res = await Lessons.GetVersion(Roles.Moddeur, id, 1);
            Assert.True(res.Success);
            ContentBlockDto block = Assert.Single(res.Data!.Blocks);
            Assert.Equal(ContentBlockType.Image, block.Type);
            Assert.Equal(AllowedUploadUrl, block.Images!.Single().Url);
        }

        // --- Part 3 : traductions ---

        [Fact]
        public async Task LinkTranslation_GroupsTwoLessons_AndExposesTranslations()
        {
            int frModule = await NewModuleAsync("Module FR", "fr");
            int enModule = await NewModuleAsync("Module EN", "en");
            string frSlug = (await Lessons.Create(ModderId, Roles.Moddeur, frModule,
                new CreateLessonRequest(Title: "Bonjour", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;
            string enSlug = (await Lessons.Create(ModderId, Roles.Moddeur, enModule,
                new CreateLessonRequest(Title: "Hello", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;
            int frId = (await Db.Lessons.SingleAsync(l => l.Slug == frSlug)).Id;

            ServiceResult res = await Lessons.LinkTranslation(ModderId, Roles.Moddeur, frId,
                new LinkTranslationRequest(enSlug));
            Assert.True(res.Success);

            LessonDetail? fr = await Lessons.GetBySlug(frSlug, null, false);
            TranslationLink link = Assert.Single(fr!.Translations);
            Assert.Equal("en", link.Language);
            Assert.Equal(enSlug, link.Slug);
            Assert.NotNull(fr.TranslationGroupId);
        }

        [Fact]
        public async Task LinkTranslation_RejectsSameLanguage()
        {
            int moduleId = await NewModuleAsync("Module FR", "fr");
            string a = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Cours A", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;
            string b = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Cours B", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;
            int aId = (await Db.Lessons.SingleAsync(l => l.Slug == a)).Id;

            Assert.False((await Lessons.LinkTranslation(ModderId, Roles.Moddeur, aId,
                new LinkTranslationRequest(b))).Success);
        }

        [Fact]
        public async Task LinkTranslation_NullGroup_YieldsEmptyTranslations()
        {
            int moduleId = await NewModuleAsync();
            string slug = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Seul", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;

            LessonDetail? detail = await Lessons.GetBySlug(slug, null, false);
            Assert.Null(detail!.TranslationGroupId);
            Assert.Empty(detail.Translations);
        }
    }
}
