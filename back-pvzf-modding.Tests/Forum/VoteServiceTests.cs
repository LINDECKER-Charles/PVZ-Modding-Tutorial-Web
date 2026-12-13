using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Forum
{
    /// <summary>
    /// Tests VoteService sur EF InMemory : gardes (banni / valeur invalide / topic introuvable),
    /// premier vote, retrait (même valeur), bascule (valeur opposée) avec maintien du score
    /// dénormalisé, et notification de l'auteur sur upvote (jamais sur auto-vote).
    /// </summary>
    public class VoteServiceTests : ForumTestBase
    {
        private VoteService NewService() => new(Db, Notifications);

        [Fact]
        public async Task Cast_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult<VoteState> result = await NewService().Cast(OtherUserId, Roles.Banned, topic.Id, 1);
            Assert.False(result.Success);
        }

        [Theory]
        [InlineData((short)0)]
        [InlineData((short)2)]
        [InlineData((short)-2)]
        public async Task Cast_InvalidValue_Fails(short value)
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult<VoteState> result = await NewService().Cast(OtherUserId, Roles.User, topic.Id, value);
            Assert.False(result.Success);
            Assert.Contains("invalide", result.Message);
        }

        [Fact]
        public async Task Cast_UnknownOrDeletedTopic_Fails()
        {
            Assert.Equal("Topic introuvable.", (await NewService().Cast(OtherUserId, Roles.User, 999, 1)).Message);

            Topic deleted = SeedTopic(UserId, isDeleted: true);
            Assert.Equal("Topic introuvable.", (await NewService().Cast(OtherUserId, Roles.User, deleted.Id, 1)).Message);
        }

        [Fact]
        public async Task Cast_FirstUpvote_IncrementsScoreAndNotifiesAuthor()
        {
            Topic topic = SeedTopic(UserId);

            ServiceResult<VoteState> result = await NewService().Cast(OtherUserId, Roles.User, topic.Id, 1);

            Assert.True(result.Success);
            Assert.Equal(1, result.Data!.Score);
            Assert.Equal(1, result.Data.MyVote);
            Assert.Equal(1, (await Db.Topics.SingleAsync(t => t.Id == topic.Id)).Score);
            Assert.Contains(Notifications.Created, n => n.userId == UserId && n.type == NotificationTypes.TopicVote
                && n.link == $"/forum/{topic.Slug}");
        }

        [Fact]
        public async Task Cast_FirstDownvote_NoNotification()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult<VoteState> result = await NewService().Cast(OtherUserId, Roles.User, topic.Id, -1);
            Assert.Equal(-1, result.Data!.Score);
            Assert.DoesNotContain(Notifications.Created, n => n.type == NotificationTypes.TopicVote);
        }

        [Fact]
        public async Task Cast_SelfUpvote_NoNotification()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult<VoteState> result = await NewService().Cast(UserId, Roles.User, topic.Id, 1);
            Assert.True(result.Success);
            Assert.DoesNotContain(Notifications.Created, n => n.type == NotificationTypes.TopicVote);
        }

        [Fact]
        public async Task Cast_SameValueAgain_ClearsVote()
        {
            Topic topic = SeedTopic(UserId);
            await NewService().Cast(OtherUserId, Roles.User, topic.Id, 1);

            ServiceResult<VoteState> result = await NewService().Cast(OtherUserId, Roles.User, topic.Id, 1);

            Assert.Equal(0, result.Data!.Score);
            Assert.Null(result.Data.MyVote);
            Assert.False(await Db.Votes.AnyAsync(v => v.TopicId == topic.Id && v.UserId == OtherUserId));
        }

        [Fact]
        public async Task Cast_OppositeValue_FlipsWithDoubleDelta()
        {
            Topic topic = SeedTopic(UserId);
            await NewService().Cast(OtherUserId, Roles.User, topic.Id, -1); // score -1

            ServiceResult<VoteState> result = await NewService().Cast(OtherUserId, Roles.User, topic.Id, 1); // -1 + 2 = +1

            Assert.Equal(1, result.Data!.Score);
            Assert.Equal(1, result.Data.MyVote);
            Vote vote = await Db.Votes.SingleAsync(v => v.TopicId == topic.Id && v.UserId == OtherUserId);
            Assert.Equal((short)1, vote.Value);
        }
    }
}
