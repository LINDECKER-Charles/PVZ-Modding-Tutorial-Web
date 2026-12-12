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
    /// Tests ReactionService sur EF InMemory : gardes (banni / cible introuvable), retrait d'une
    /// réaction existante (toggle off) et agrégation SummaryFor. L'ajout d'une réaction déclenche
    /// <c>BumpTopicActivity</c> via <c>ExecuteUpdate</c>, non supporté par le provider InMemory :
    /// cette branche n'est donc pas exécutable ici (testée indirectement par l'agrégation).
    /// </summary>
    public class ReactionServiceTests : ForumTestBase
    {
        private ReactionService NewService() => new(Db);

        private void SeedReaction(int userId, ReactionType type, int? topicId = null, int? commentId = null)
        {
            Db.Reactions.Add(new Reaction
            {
                UserId = userId,
                Type = type,
                TopicId = topicId,
                CommentId = commentId,
                CreatedAt = DateTime.UtcNow
            });
            Db.SaveChanges();
        }

        [Fact]
        public async Task Toggle_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Toggle(OtherUserId, Roles.Banned, new ToggleReactionRequest(ReactionTarget.Topic, topic.Id, ReactionType.Heart));
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Toggle_UnknownTopicTarget_Fails()
        {
            ServiceResult result = await NewService().Toggle(UserId, Roles.User, new ToggleReactionRequest(ReactionTarget.Topic, 999, ReactionType.Heart));
            Assert.Equal("Cible introuvable.", result.Message);
        }

        [Fact]
        public async Task Toggle_UnknownCommentTarget_Fails()
        {
            ServiceResult result = await NewService().Toggle(UserId, Roles.User, new ToggleReactionRequest(ReactionTarget.Comment, 999, ReactionType.Heart));
            Assert.Equal("Cible introuvable.", result.Message);
        }

        [Fact]
        public async Task Toggle_ExistingTopicReaction_Removed()
        {
            Topic topic = SeedTopic(UserId);
            SeedReaction(OtherUserId, ReactionType.Heart, topicId: topic.Id);

            ServiceResult result = await NewService().Toggle(OtherUserId, Roles.User, new ToggleReactionRequest(ReactionTarget.Topic, topic.Id, ReactionType.Heart));

            Assert.True(result.Success);
            Assert.Equal("Réaction retirée.", result.Message);
            Assert.False(await Db.Reactions.AnyAsync(r => r.TopicId == topic.Id && r.UserId == OtherUserId));
        }

        [Fact]
        public async Task Toggle_ExistingCommentReaction_Removed()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, UserId);
            SeedReaction(OtherUserId, ReactionType.Rocket, commentId: c.Id);

            ServiceResult result = await NewService().Toggle(OtherUserId, Roles.User, new ToggleReactionRequest(ReactionTarget.Comment, c.Id, ReactionType.Rocket));

            Assert.True(result.Success);
            Assert.False(await Db.Reactions.AnyAsync(r => r.CommentId == c.Id));
        }

        [Fact]
        public async Task SummaryFor_Topic_AggregatesPerTypeAndFlagsCaller()
        {
            Topic topic = SeedTopic(UserId);
            SeedReaction(UserId, ReactionType.Heart, topicId: topic.Id);
            SeedReaction(OtherUserId, ReactionType.Heart, topicId: topic.Id);
            SeedReaction(OtherUserId, ReactionType.Rocket, topicId: topic.Id);

            List<ReactionSummary> summary = await NewService().SummaryFor(ReactionTarget.Topic, topic.Id, UserId);

            ReactionSummary heart = summary.Single(s => s.Type == ReactionType.Heart);
            Assert.Equal(2, heart.Count);
            Assert.True(heart.ReactedByMe);

            ReactionSummary rocket = summary.Single(s => s.Type == ReactionType.Rocket);
            Assert.Equal(1, rocket.Count);
            Assert.False(rocket.ReactedByMe);
        }

        [Fact]
        public async Task Toggle_UnknownReactionTargetEnum_FailsViaDefaultBranch()
        {
            // Valeur d'enum hors domaine -> branche switch par défaut (targetExists=false).
            var req = new ToggleReactionRequest((ReactionTarget)99, 1, ReactionType.Heart);
            ServiceResult result = await NewService().Toggle(UserId, Roles.User, req);
            Assert.Equal("Cible introuvable.", result.Message);
        }

        [Fact]
        public async Task SummaryFor_NoReactions_ReturnsEmpty()
        {
            Topic topic = SeedTopic(UserId);
            List<ReactionSummary> summary = await NewService().SummaryFor(ReactionTarget.Topic, topic.Id, UserId);
            Assert.Empty(summary);
        }

        [Fact]
        public async Task SummaryFor_Comment_AggregatesWithoutCaller()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, UserId);
            SeedReaction(UserId, ReactionType.ThumbsUp, commentId: c.Id);

            List<ReactionSummary> summary = await NewService().SummaryFor(ReactionTarget.Comment, c.Id, null);
            ReactionSummary thumbs = Assert.Single(summary);
            Assert.Equal(1, thumbs.Count);
            Assert.False(thumbs.ReactedByMe);
        }

        [Fact]
        public async Task Toggle_OnSoftDeletedTopic_IsNotFound()
        {
            Topic topic = SeedTopic(UserId, isDeleted: true);

            ServiceResult result = await NewService().Toggle(OtherUserId, Roles.User,
                new ToggleReactionRequest(ReactionTarget.Topic, topic.Id, ReactionType.Heart));

            Assert.False(result.Success);
            Assert.False(await Db.Reactions.AnyAsync());
        }
    }
}
