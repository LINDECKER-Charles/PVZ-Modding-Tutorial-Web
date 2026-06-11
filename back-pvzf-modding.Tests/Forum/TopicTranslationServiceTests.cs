using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Forum
{
    /// <summary>
    /// Tests TopicTranslationService sur EF InMemory : liaison de traduction (droits,
    /// validations slug/langue, partage du groupe) et lecture des traductions publiées.
    /// </summary>
    public class TopicTranslationServiceTests : ForumTestBase
    {
        private TopicTranslationService NewService() => new(Db, Audit);

        // ----------------------------- LinkTranslation -----------------------------

        [Fact]
        public async Task LinkTranslation_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Assert.False((await NewService().LinkTranslation(UserId, Roles.Banned, topic.Id, "x")).Success);
        }

        [Fact]
        public async Task LinkTranslation_UnknownSourceTopic_Fails()
        {
            Assert.Equal("Topic introuvable.", (await NewService().LinkTranslation(UserId, Roles.User, 999, "x")).Message);
        }

        [Fact]
        public async Task LinkTranslation_NotAuthorNorModder_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().LinkTranslation(OtherUserId, Roles.User, topic.Id, "x");
            Assert.False(result.Success);
        }

        [Fact]
        public async Task LinkTranslation_EmptyTargetSlug_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, topic.Id, "   ");
            Assert.Equal("Slug cible requis.", result.Message);
        }

        [Fact]
        public async Task LinkTranslation_UnknownTarget_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, topic.Id, "nope");
            Assert.Equal("Topic cible introuvable.", result.Message);
        }

        [Fact]
        public async Task LinkTranslation_SelfLink_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, topic.Id, topic.Slug);
            Assert.Contains("lui-même", result.Message);
        }

        [Fact]
        public async Task LinkTranslation_SameLanguage_Fails()
        {
            Topic a = SeedTopic(UserId, language: "en");
            Topic b = SeedTopic(UserId, language: "en");
            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, a.Id, b.Slug);
            Assert.Contains("même langue", result.Message);
        }

        [Fact]
        public async Task LinkTranslation_DistinctLanguages_SharesGroupAndAudits()
        {
            Topic en = SeedTopic(UserId, language: "en");
            Topic fr = SeedTopic(UserId, language: "fr");

            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, en.Id, fr.Slug);

            Assert.True(result.Success);
            Topic enReloaded = await Db.Topics.SingleAsync(t => t.Id == en.Id);
            Topic frReloaded = await Db.Topics.SingleAsync(t => t.Id == fr.Id);
            Assert.NotNull(enReloaded.TranslationGroupId);
            Assert.Equal(enReloaded.TranslationGroupId, frReloaded.TranslationGroupId);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_TRANSLATION_LINKED");
        }

        [Fact]
        public async Task LinkTranslation_ByModderOnOthersTopic_Succeeds()
        {
            Topic en = SeedTopic(UserId, language: "en");
            Topic fr = SeedTopic(UserId, language: "fr");
            ServiceResult result = await NewService().LinkTranslation(ModderId, Roles.Moddeur, en.Id, fr.Slug);
            Assert.True(result.Success);
        }

        [Fact]
        public async Task LinkTranslation_ReusesExistingTargetGroup()
        {
            Guid existing = Guid.NewGuid();
            Topic fr = SeedTopic(UserId, language: "fr");
            fr.TranslationGroupId = existing;
            await Db.SaveChangesAsync();
            Topic en = SeedTopic(UserId, language: "en");

            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, en.Id, fr.Slug);

            Assert.True(result.Success);
            Assert.Equal(existing, (await Db.Topics.SingleAsync(t => t.Id == en.Id)).TranslationGroupId);
        }

        // ----------------------------- GetTopicTranslations -----------------------------

        [Fact]
        public async Task GetTopicTranslations_NullGroup_ReturnsEmpty()
        {
            Topic topic = SeedTopic(UserId);
            Assert.Empty(await NewService().GetTopicTranslations(null, topic.Id));
        }

        [Fact]
        public async Task GetTopicTranslations_ReturnsPublishedSiblingsOnly_SelfExcluded()
        {
            Guid group = Guid.NewGuid();
            Topic en = SeedTopic(UserId, language: "en");
            Topic fr = SeedTopic(UserId, language: "fr");
            Topic esDraft = SeedTopic(UserId, language: "es", status: TopicStatus.Draft);
            en.TranslationGroupId = group;
            fr.TranslationGroupId = group;
            esDraft.TranslationGroupId = group;
            await Db.SaveChangesAsync();

            IReadOnlyList<TopicTranslationLink> links = await NewService().GetTopicTranslations(group, en.Id);

            TopicTranslationLink link = Assert.Single(links);
            Assert.Equal("fr", link.Language);
            Assert.Equal(fr.Slug, link.Slug);
        }
    }
}
