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
    /// Tests TopicControlService sur EF InMemory : publication, épinglage, verrouillage,
    /// acceptation de réponse (notification incluse) et bookmark.
    /// </summary>
    public class TopicControlServiceTests : ForumTestBase
    {
        private TopicControlService NewService() => new(Db, Notifications, Audit);

        // ----------------------------- Publish -----------------------------

        [Fact]
        public async Task Publish_UnknownTopic_Fails()
        {
            ServiceResult result = await NewService().Publish(UserId, 999);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Publish_NotAuthor_Fails()
        {
            Topic topic = SeedTopic(UserId, status: TopicStatus.Draft);
            ServiceResult result = await NewService().Publish(OtherUserId, topic.Id);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Publish_AlreadyPublished_Fails()
        {
            Topic topic = SeedTopic(UserId, status: TopicStatus.Published);
            ServiceResult result = await NewService().Publish(UserId, topic.Id);
            Assert.False(result.Success);
            Assert.Contains("déjà publié", result.Message);
        }

        [Fact]
        public async Task Publish_DraftByAuthor_Succeeds()
        {
            Topic topic = SeedTopic(UserId, status: TopicStatus.Draft);
            ServiceResult result = await NewService().Publish(UserId, topic.Id);
            Assert.True(result.Success);
            Assert.Equal(TopicStatus.Published, (await Db.Topics.SingleAsync(t => t.Id == topic.Id)).Status);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_PUBLISHED");
        }

        // ----------------------------- Pin / Lock -----------------------------

        [Fact]
        public async Task Pin_UnknownTopic_Fails()
        {
            Assert.False((await NewService().Pin(999, true)).Success);
        }

        [Fact]
        public async Task Pin_TogglesAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            Assert.True((await NewService().Pin(topic.Id, true)).Success);
            Assert.True((await Db.Topics.SingleAsync(t => t.Id == topic.Id)).IsPinned);
            Assert.True((await NewService().Pin(topic.Id, false)).Success);
            Assert.False((await Db.Topics.SingleAsync(t => t.Id == topic.Id)).IsPinned);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_PINNED");
        }

        [Fact]
        public async Task Lock_UnknownTopic_Fails()
        {
            Assert.False((await NewService().Lock(999, true)).Success);
        }

        [Fact]
        public async Task Lock_TogglesAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            Assert.True((await NewService().Lock(topic.Id, true)).Success);
            Assert.True((await Db.Topics.SingleAsync(t => t.Id == topic.Id)).IsLocked);
            Assert.True((await NewService().Lock(topic.Id, false)).Success);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_LOCKED");
        }

        // ----------------------------- AcceptAnswer -----------------------------

        [Fact]
        public async Task AcceptAnswer_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            Assert.False((await NewService().AcceptAnswer(UserId, Roles.Banned, topic.Id, c.Id)).Success);
        }

        [Fact]
        public async Task AcceptAnswer_UnknownTopicOrComment_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Assert.Equal("Topic introuvable.", (await NewService().AcceptAnswer(UserId, Roles.User, 999, 1)).Message);
            Assert.Equal("Commentaire introuvable.", (await NewService().AcceptAnswer(UserId, Roles.User, topic.Id, 999)).Message);
        }

        [Fact]
        public async Task AcceptAnswer_CommentFromAnotherTopic_Fails()
        {
            Topic a = SeedTopic(UserId);
            Topic b = SeedTopic(UserId);
            Comment c = SeedComment(b.Id, OtherUserId);
            ServiceResult result = await NewService().AcceptAnswer(UserId, Roles.User, a.Id, c.Id);
            Assert.False(result.Success);
            Assert.Contains("n'appartient pas", result.Message);
        }

        [Fact]
        public async Task AcceptAnswer_NotOwnerNotModder_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            ServiceResult result = await NewService().AcceptAnswer(OtherUserId, Roles.User, topic.Id, c.Id);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task AcceptAnswer_ByOwner_SetsAcceptedNotifiesAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);

            ServiceResult result = await NewService().AcceptAnswer(UserId, Roles.User, topic.Id, c.Id);

            Assert.True(result.Success);
            Assert.Equal(c.Id, (await Db.Topics.SingleAsync(t => t.Id == topic.Id)).AcceptedAnswerId);
            Assert.Contains(Notifications.Created, n => n.userId == OtherUserId && n.type == "answer_accepted"
                && n.link == $"/forum/{topic.Slug}#c{c.Id}");
            Assert.Contains(Audit.Entries, e => e.action == "ANSWER_ACCEPTED");
        }

        [Fact]
        public async Task AcceptAnswer_ByModder_NoSelfNotification()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, ModderId); // commentaire de l'acteur modérateur lui-même

            ServiceResult result = await NewService().AcceptAnswer(ModderId, Roles.Moddeur, topic.Id, c.Id);

            Assert.True(result.Success);
            Assert.DoesNotContain(Notifications.Created, n => n.type == "answer_accepted");
        }

        // ----------------------------- ToggleBookmark -----------------------------

        [Fact]
        public async Task ToggleBookmark_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Assert.False((await NewService().ToggleBookmark(OtherUserId, Roles.Banned, topic.Id)).Success);
        }

        [Fact]
        public async Task ToggleBookmark_UnpublishedOrDeleted_Fails()
        {
            Topic draft = SeedTopic(UserId, status: TopicStatus.Draft);
            Assert.False((await NewService().ToggleBookmark(OtherUserId, Roles.User, draft.Id)).Success);

            Topic deleted = SeedTopic(UserId, isDeleted: true);
            Assert.False((await NewService().ToggleBookmark(OtherUserId, Roles.User, deleted.Id)).Success);
        }

        [Fact]
        public async Task ToggleBookmark_AddsThenRemoves()
        {
            Topic topic = SeedTopic(UserId);

            ServiceResult<BookmarkState> first = await NewService().ToggleBookmark(OtherUserId, Roles.User, topic.Id);
            Assert.True(first.Success);
            Assert.True(first.Data!.IsSaved);
            Assert.True(await Db.TopicBookmarks.AnyAsync(b => b.TopicId == topic.Id && b.UserId == OtherUserId));

            ServiceResult<BookmarkState> second = await NewService().ToggleBookmark(OtherUserId, Roles.User, topic.Id);
            Assert.False(second.Data!.IsSaved);
            Assert.False(await Db.TopicBookmarks.AnyAsync(b => b.TopicId == topic.Id && b.UserId == OtherUserId));
        }
    }
}
