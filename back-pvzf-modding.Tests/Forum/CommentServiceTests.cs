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
    /// Tests CommentService sur EF InMemory : création (verrou, parent, profondeur 1, notifications),
    /// édition, soft-delete (auteur / modération), listing paginé trié et visibilité du corps masqué.
    /// </summary>
    public class CommentServiceTests : ForumTestBase
    {
        private CommentService NewService() => new(Db, Notifications, Audit, Uploads);

        // ----------------------------- Create -----------------------------

        [Fact]
        public async Task Create_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Create(OtherUserId, Roles.Banned, topic.Id, new CreateCommentRequest("salut", null));
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Create_UnknownTopic_Fails()
        {
            ServiceResult result = await NewService().Create(UserId, Roles.User, 999, new CreateCommentRequest("salut", null));
            Assert.Equal("Topic introuvable.", result.Message);
        }

        [Fact]
        public async Task Create_LockedTopic_Fails()
        {
            Topic topic = SeedTopic(UserId, isLocked: true);
            ServiceResult result = await NewService().Create(OtherUserId, Roles.User, topic.Id, new CreateCommentRequest("salut", null));
            Assert.Equal("Topic verrouillé.", result.Message);
        }

        [Theory]
        [InlineData("   ")]
        [InlineData("")]
        public async Task Create_EmptyBody_Fails(string body)
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Create(OtherUserId, Roles.User, topic.Id, new CreateCommentRequest(body, null));
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Create_BodyTooLong_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Create(OtherUserId, Roles.User, topic.Id, new CreateCommentRequest(new string('x', 50_001), null));
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Create_UnknownParent_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Create(OtherUserId, Roles.User, topic.Id, new CreateCommentRequest("rep", 999));
            Assert.Equal("Commentaire parent introuvable.", result.Message);
        }

        [Fact]
        public async Task Create_ParentFromAnotherTopic_Fails()
        {
            Topic a = SeedTopic(UserId);
            Topic b = SeedTopic(UserId);
            Comment parent = SeedComment(b.Id, UserId);
            ServiceResult result = await NewService().Create(OtherUserId, Roles.User, a.Id, new CreateCommentRequest("rep", parent.Id));
            Assert.Contains("n'appartient pas", result.Message);
        }

        [Fact]
        public async Task Create_RootComment_BumpsActivityNotifiesTopicAuthorAndAudits()
        {
            Topic topic = SeedTopic(UserId, lastActivityAt: DateTime.UtcNow.AddDays(-1));
            DateTime before = topic.LastActivityAt;

            ServiceResult result = await NewService().Create(OtherUserId, Roles.User, topic.Id, new CreateCommentRequest("Mon commentaire", null));

            Assert.True(result.Success);
            Topic reloaded = await Db.Topics.SingleAsync(t => t.Id == topic.Id);
            Assert.True(reloaded.LastActivityAt > before);
            // Lien vers la route front du sujet (/forum/:slug), pas vers l'API.
            Assert.Contains(Notifications.Created, n => n.userId == UserId && n.type == NotificationTypes.TopicComment
                && n.link == $"/forum/{topic.Slug}");
            Assert.Contains(Audit.Entries, e => e.action == "COMMENT_CREATED");
        }

        [Fact]
        public async Task Create_NoSelfNotificationForTopicAuthor()
        {
            Topic topic = SeedTopic(UserId);
            await NewService().Create(UserId, Roles.User, topic.Id, new CreateCommentRequest("auto", null));
            Assert.DoesNotContain(Notifications.Created, n => n.type == NotificationTypes.TopicComment);
        }

        [Fact]
        public async Task Create_Reply_NotifiesParentAuthor_AndFlattensDepth()
        {
            Topic topic = SeedTopic(UserId);
            Comment root = SeedComment(topic.Id, OtherUserId);

            // Réponse de UserId à la racine d'OtherUserId.
            ServiceResult result = await NewService().Create(UserId, Roles.User, topic.Id, new CreateCommentRequest("réponse", root.Id));
            Assert.True(result.Success);
            Comment created = await Db.Comments.OrderBy(c => c.Id).LastAsync();
            Assert.Contains(Notifications.Created, n => n.userId == OtherUserId && n.type == NotificationTypes.CommentReply
                && n.link == $"/forum/{topic.Slug}#c{created.Id}");

            // Réponse à la réponse : rattachée à la racine (profondeur 1).
            Comment reply = await Db.Comments.OrderBy(c => c.Id).LastAsync();
            await NewService().Create(AdminId, Roles.Admin, topic.Id, new CreateCommentRequest("réponse imbriquée", reply.Id));
            Comment nested = await Db.Comments.OrderBy(c => c.Id).LastAsync();
            Assert.Equal(root.Id, nested.ParentCommentId);
        }

        [Fact]
        public async Task Create_ReplyToOwnComment_NoSelfNotification()
        {
            Topic topic = SeedTopic(UserId);
            Comment root = SeedComment(topic.Id, OtherUserId);
            Notifications.Created.Clear();

            await NewService().Create(OtherUserId, Roles.User, topic.Id, new CreateCommentRequest("auto-réponse", root.Id));
            Assert.DoesNotContain(Notifications.Created, n => n.type == NotificationTypes.CommentReply);
        }

        // ----------------------------- Update -----------------------------

        [Fact]
        public async Task Update_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            Assert.False((await NewService().Update(OtherUserId, Roles.Banned, c.Id, new UpdateCommentRequest("edit"))).Success);
        }

        [Fact]
        public async Task Update_Unknown_Fails()
        {
            Assert.Equal("Commentaire introuvable.", (await NewService().Update(UserId, Roles.User, 999, new UpdateCommentRequest("edit"))).Message);
        }

        [Fact]
        public async Task Update_NotAuthor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            ServiceResult result = await NewService().Update(UserId, Roles.User, c.Id, new UpdateCommentRequest("edit"));
            Assert.Equal("Action non autorisée.", result.Message);
        }

        [Fact]
        public async Task Update_Deleted_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId, isDeleted: true);
            ServiceResult result = await NewService().Update(OtherUserId, Roles.User, c.Id, new UpdateCommentRequest("edit"));
            Assert.Equal("Commentaire supprimé.", result.Message);
        }

        [Fact]
        public async Task Update_EmptyBody_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            Assert.False((await NewService().Update(OtherUserId, Roles.User, c.Id, new UpdateCommentRequest("   "))).Success);
        }

        [Fact]
        public async Task Update_ByAuthor_PersistsAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            ServiceResult result = await NewService().Update(OtherUserId, Roles.User, c.Id, new UpdateCommentRequest("  nouveau contenu  "));
            Assert.True(result.Success);
            Comment reloaded = await Db.Comments.SingleAsync(x => x.Id == c.Id);
            Assert.Equal("nouveau contenu", reloaded.BodyMarkdown);
            Assert.NotNull(reloaded.UpdatedAt);
            Assert.Contains(Audit.Entries, e => e.action == "COMMENT_UPDATED");
        }

        // ----------------------------- Delete -----------------------------

        [Fact]
        public async Task Delete_Unknown_Fails()
        {
            Assert.Equal("Commentaire introuvable.", (await NewService().Delete(UserId, Roles.User, 999)).Message);
        }

        [Fact]
        public async Task Delete_AlreadyDeleted_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId, isDeleted: true);
            Assert.Equal("Commentaire déjà supprimé.", (await NewService().Delete(OtherUserId, Roles.User, c.Id)).Message);
        }

        [Fact]
        public async Task Delete_ByAuthor_SoftDeletesCleansMediaAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            c.BodyMarkdown = $"![x](uploads/users/{OtherUserId}/forum/c.webp)";
            await Db.SaveChangesAsync();

            ServiceResult result = await NewService().Delete(OtherUserId, Roles.User, c.Id);

            Assert.True(result.Success);
            Assert.True((await Db.Comments.SingleAsync(x => x.Id == c.Id)).IsDeleted);
            Assert.Contains($"uploads/users/{OtherUserId}/forum/c.webp", Uploads.DeletedWithDerivatives);
            Assert.Contains(Audit.Entries, e => e.action == "COMMENT_DELETED_SELF");
        }

        [Fact]
        public async Task Delete_NeverRemovesMediaOfOtherMembersCitedInTheBody()
        {
            // Attaque : citer l'URL publique des médias d'autrui (ou un chemin de traversée vers
            // un avatar), puis supprimer son propre commentaire pour les faire effacer.
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            c.BodyMarkdown =
                $"![a](uploads/users/{UserId}/forum/victim.webp) " +
                $"![b](uploads/users/{UserId}/lesson/lesson.png) " +
                $"![c](uploads/users/{OtherUserId}/forum/../../{UserId}/avatar/{UserId}_pdp.webp) " +
                "![d](uploads/forum-media/legacy.webp)";
            await Db.SaveChangesAsync();

            ServiceResult result = await NewService().Delete(OtherUserId, Roles.User, c.Id);

            Assert.True(result.Success);
            Assert.Empty(Uploads.DeletedWithDerivatives);
        }

        [Fact]
        public async Task Delete_ByModerator_RemovesOnlyTheAuthorsOwnMedia()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            c.BodyMarkdown =
                $"![own](uploads/users/{OtherUserId}/forum/own.webp) ![mod](uploads/users/{ModderId}/forum/mod.webp)";
            await Db.SaveChangesAsync();

            ServiceResult result = await NewService().Delete(ModderId, Roles.Moddeur, c.Id);

            Assert.True(result.Success);
            Assert.Equal(new[] { $"uploads/users/{OtherUserId}/forum/own.webp" }, Uploads.DeletedWithDerivatives);
        }

        [Fact]
        public async Task Delete_ByModerator_SoftDeletesAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            ServiceResult result = await NewService().Delete(ModderId, Roles.Moddeur, c.Id);
            Assert.True(result.Success);
            Assert.Contains(Audit.Entries, e => e.action == "COMMENT_DELETED_BY_MOD");
        }

        [Fact]
        public async Task Delete_ByOtherNonStaff_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            ServiceResult result = await NewService().Delete(UserId, Roles.User, c.Id);
            Assert.Equal("Action non autorisée.", result.Message);
        }

        // ----------------------------- Topic supprimé par la modération -----------------------------

        [Fact]
        public async Task SoftDeletedTopic_CommentsUnreachableExceptForAdmin()
        {
            Topic topic = SeedTopic(UserId, isDeleted: true);
            SeedComment(topic.Id, OtherUserId);

            Assert.Null(await NewService().ListForTopic(topic.Id, null, null, 20, 0, CommentSort.Newest));
            Assert.Null(await NewService().ListForTopic(topic.Id, UserId, Roles.User, 20, 0, CommentSort.Newest));
            Assert.Null(await NewService().ListForTopic(topic.Id, ModeratorId, Roles.Moderateur, 20, 0, CommentSort.Newest));
            Assert.NotNull(await NewService().ListForTopic(topic.Id, AdminId, Roles.Admin, 20, 0, CommentSort.Newest));
        }

        [Fact]
        public async Task SoftDeletedTopic_RefusesNewComments()
        {
            Topic topic = SeedTopic(UserId, isDeleted: true);

            ServiceResult result = await NewService().Create(OtherUserId, Roles.User, topic.Id, new CreateCommentRequest("salut", null));

            Assert.False(result.Success);
            Assert.False(await Db.Comments.AnyAsync(c => c.TopicId == topic.Id));
        }

        // ----------------------------- ListForTopic -----------------------------

        [Fact]
        public async Task ListForTopic_PaginatesRootsAndNestsReplies()
        {
            Topic topic = SeedTopic(UserId);
            Comment root1 = SeedComment(topic.Id, OtherUserId);
            SeedComment(topic.Id, UserId, parentCommentId: root1.Id);
            SeedComment(topic.Id, AdminId); // root2

            PagedResult<CommentDto> page = await NewService().ListForTopic(topic.Id, UserId, Roles.User, 20, 0, CommentSort.Newest);

            Assert.Equal(2, page.Total); // 2 racines
            CommentDto rootWithReply = page.Items.Single(c => c.Id == root1.Id);
            Assert.Single(rootWithReply.Replies);
        }

        [Fact]
        public async Task ListForTopic_NewestSort_OrdersRootsByCreationDesc()
        {
            Topic topic = SeedTopic(UserId);
            Comment a = SeedComment(topic.Id, UserId);
            await Task.Delay(2);
            Comment b = SeedComment(topic.Id, UserId);

            PagedResult<CommentDto> page = await NewService().ListForTopic(topic.Id, UserId, Roles.User, 20, 0, CommentSort.Newest);
            Assert.Equal(b.Id, page.Items[0].Id);
        }

        [Fact]
        public async Task ListForTopic_TopSort_OrdersByReactionCount()
        {
            Topic topic = SeedTopic(UserId);
            Comment low = SeedComment(topic.Id, UserId);
            Comment high = SeedComment(topic.Id, UserId);
            Db.Reactions.Add(new Reaction { UserId = UserId, CommentId = high.Id, Type = ReactionType.Heart, CreatedAt = DateTime.UtcNow });
            Db.Reactions.Add(new Reaction { UserId = OtherUserId, CommentId = high.Id, Type = ReactionType.ThumbsUp, CreatedAt = DateTime.UtcNow });
            await Db.SaveChangesAsync();

            PagedResult<CommentDto> page = await NewService().ListForTopic(topic.Id, UserId, Roles.User, 20, 0, CommentSort.Top);
            Assert.Equal(high.Id, page.Items[0].Id);
            Assert.Equal(low.Id, page.Items[1].Id);
        }

        [Fact]
        public async Task ListForTopic_MarksAcceptedAnswerAndAggregatesReactions()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            topic.AcceptedAnswerId = c.Id;
            Db.Reactions.Add(new Reaction { UserId = UserId, CommentId = c.Id, Type = ReactionType.Heart, CreatedAt = DateTime.UtcNow });
            await Db.SaveChangesAsync();

            PagedResult<CommentDto> page = await NewService().ListForTopic(topic.Id, UserId, Roles.User, 20, 0);
            CommentDto dto = Assert.Single(page.Items);
            Assert.True(dto.IsAcceptedAnswer);
            ReactionSummary summary = Assert.Single(dto.Reactions);
            Assert.Equal(1, summary.Count);
            Assert.True(summary.ReactedByMe);
        }

        [Fact]
        public async Task ListForTopic_SoftDeletedBodyHidden()
        {
            Topic topic = SeedTopic(UserId);
            SeedComment(topic.Id, OtherUserId, isDeleted: true);

            PagedResult<CommentDto> page = await NewService().ListForTopic(topic.Id, UserId, Roles.User, 20, 0);
            CommentDto dto = Assert.Single(page.Items);
            Assert.True(dto.IsDeleted);
            Assert.Null(dto.BodyMarkdown);
        }

        [Fact]
        public async Task ListForTopic_HiddenBody_HiddenForNonStaff_ExposedForStaff()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            c.HiddenAt = DateTime.UtcNow;
            c.HiddenReason = "motif";
            await Db.SaveChangesAsync();

            CommentDto asUser = Assert.Single((await NewService().ListForTopic(topic.Id, UserId, Roles.User, 20, 0)).Items);
            Assert.True(asUser.IsHidden);
            Assert.Null(asUser.BodyMarkdown);

            CommentDto asMod = Assert.Single((await NewService().ListForTopic(topic.Id, ModderId, Roles.Moddeur, 20, 0)).Items);
            Assert.Equal("corps du commentaire", asMod.BodyMarkdown);
        }

        [Fact]
        public async Task ListForTopic_NonPositivePaging_Defaults()
        {
            Topic topic = SeedTopic(UserId);
            SeedComment(topic.Id, UserId);
            PagedResult<CommentDto> page = await NewService().ListForTopic(topic.Id, UserId, Roles.User, 0, -3);
            Assert.Equal(20, page.Limit);
            Assert.Equal(0, page.Offset);
        }
    }
}
