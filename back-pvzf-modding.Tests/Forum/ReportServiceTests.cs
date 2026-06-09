using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Forum
{
    /// <summary>
    /// Tests ReportService sur EF InMemory : signalement polymorphe (topic / commentaire / message),
    /// validation du motif, anti-doublon idempotent, file paginée/filtrée avec contexte de cible,
    /// et résolution/rejet idempotent.
    /// </summary>
    public class ReportServiceTests : ForumTestBase
    {
        private ReportService NewService() => new(Db, Audit);

        private const string ValidReason = "Contenu inapproprié et hors-charte.";

        private int SeedConversationWithMessage(int participantA, int participantB, string body = "message privé")
        {
            Conversation conv = new()
            {
                ParticipantAId = Math.Min(participantA, participantB),
                ParticipantBId = Math.Max(participantA, participantB),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            Db.Conversations.Add(conv);
            Db.SaveChanges();

            Message msg = new()
            {
                ConversationId = conv.Id,
                SenderId = participantA,
                Body = body,
                Type = MessageType.Text,
                CreatedAt = DateTime.UtcNow
            };
            Db.Messages.Add(msg);
            Db.SaveChanges();
            return msg.Id;
        }

        // ----------------------------- Validation -----------------------------

        [Fact]
        public async Task ReportTopic_BannedReporter_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().ReportTopic(OtherUserId, Roles.Banned, topic.Id, ValidReason);
            Assert.False(result.Success);
        }

        [Theory]
        [InlineData("ab")]   // < 5
        [InlineData("")]
        public async Task ReportTopic_ReasonTooShort_Fails(string reason)
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, reason);
            Assert.False(result.Success);
            Assert.Contains("motif", result.Message);
        }

        [Fact]
        public async Task ReportTopic_ReasonTooLong_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, new string('x', 1001));
            Assert.False(result.Success);
        }

        // ----------------------------- ReportTopic -----------------------------

        [Fact]
        public async Task ReportTopic_UnknownOrUnpublished_Fails()
        {
            Assert.Equal("Topic introuvable.", (await NewService().ReportTopic(OtherUserId, Roles.User, 999, ValidReason)).Message);

            Topic draft = SeedTopic(UserId, status: TopicStatus.Draft);
            Assert.Equal("Topic introuvable.", (await NewService().ReportTopic(OtherUserId, Roles.User, draft.Id, ValidReason)).Message);

            Topic deleted = SeedTopic(UserId, isDeleted: true);
            Assert.Equal("Topic introuvable.", (await NewService().ReportTopic(OtherUserId, Roles.User, deleted.Id, ValidReason)).Message);
        }

        [Fact]
        public async Task ReportTopic_HappyPath_PersistsAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, ValidReason);

            Assert.True(result.Success);
            Report report = await Db.Reports.SingleAsync();
            Assert.Equal(ReportTargetType.Topic, report.TargetType);
            Assert.Equal(topic.Id, report.TargetId);
            Assert.Equal(ReportStatus.Open, report.Status);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_REPORTED");
        }

        [Fact]
        public async Task ReportTopic_Duplicate_IdempotentSuccessNoSecondRow()
        {
            Topic topic = SeedTopic(UserId);
            await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, ValidReason);
            ServiceResult second = await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, ValidReason);

            Assert.True(second.Success);
            Assert.Equal(1, await Db.Reports.CountAsync());
        }

        // ----------------------------- ReportComment -----------------------------

        [Fact]
        public async Task ReportComment_UnknownOrDeleted_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Assert.Equal("Commentaire introuvable.", (await NewService().ReportComment(OtherUserId, Roles.User, 999, ValidReason)).Message);

            Comment deleted = SeedComment(topic.Id, UserId, isDeleted: true);
            Assert.Equal("Commentaire introuvable.", (await NewService().ReportComment(OtherUserId, Roles.User, deleted.Id, ValidReason)).Message);
        }

        [Fact]
        public async Task ReportComment_HappyPath()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, UserId);
            ServiceResult result = await NewService().ReportComment(OtherUserId, Roles.User, c.Id, ValidReason);
            Assert.True(result.Success);
            Assert.Contains(Audit.Entries, e => e.action == "COMMENT_REPORTED");
        }

        // ----------------------------- ReportMessage -----------------------------

        [Fact]
        public async Task ReportMessage_NonParticipant_Fails()
        {
            int messageId = SeedConversationWithMessage(UserId, OtherUserId);
            ServiceResult result = await NewService().ReportMessage(AdminId, Roles.Admin, messageId, ValidReason);
            Assert.Equal("Message introuvable.", result.Message);
        }

        [Fact]
        public async Task ReportMessage_ByParticipant_Succeeds()
        {
            int messageId = SeedConversationWithMessage(UserId, OtherUserId);
            ServiceResult result = await NewService().ReportMessage(OtherUserId, Roles.User, messageId, ValidReason);
            Assert.True(result.Success);
            Assert.Contains(Audit.Entries, e => e.action == "MESSAGE_REPORTED");
        }

        // ----------------------------- GetReports -----------------------------

        [Fact]
        public async Task GetReports_PaginatesFiltersAndResolvesContext()
        {
            Topic topic = SeedTopic(UserId);
            Comment comment = SeedComment(topic.Id, UserId);
            int messageId = SeedConversationWithMessage(UserId, OtherUserId);

            await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, ValidReason);
            await NewService().ReportComment(OtherUserId, Roles.User, comment.Id, ValidReason);
            await NewService().ReportMessage(OtherUserId, Roles.User, messageId, ValidReason);

            PagedResult<ReportItem> all = await NewService().GetReports(1, 50, null, null);
            Assert.Equal(3, all.Total);

            // Contexte de cible résolu : extrait + lien renseignés pour chaque type.
            ReportItem topicReport = all.Items.Single(r => r.TargetType == ReportTargetType.Topic);
            Assert.Equal(topic.Slug, topicReport.TargetLink);
            Assert.False(string.IsNullOrEmpty(topicReport.TargetExcerpt));

            ReportItem commentReport = all.Items.Single(r => r.TargetType == ReportTargetType.Comment);
            Assert.Contains("#comment-", commentReport.TargetLink);

            ReportItem messageReport = all.Items.Single(r => r.TargetType == ReportTargetType.Message);
            Assert.False(string.IsNullOrEmpty(messageReport.TargetExcerpt));

            // Filtre par type.
            PagedResult<ReportItem> onlyTopics = await NewService().GetReports(1, 50, null, ReportTargetType.Topic);
            Assert.Equal(1, onlyTopics.Total);

            // Filtre par statut (aucun résolu encore).
            PagedResult<ReportItem> resolved = await NewService().GetReports(1, 50, ReportStatus.Resolved, null);
            Assert.Equal(0, resolved.Total);
        }

        [Fact]
        public async Task GetReports_NormalizesPagingBounds()
        {
            Topic topic = SeedTopic(UserId);
            await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, ValidReason);

            PagedResult<ReportItem> result = await NewService().GetReports(0, 0, null, null);
            Assert.Equal(20, result.Limit);
            Assert.Equal(0, result.Offset);
        }

        [Fact]
        public async Task GetReports_DeletedCommentContext_ShowsPlaceholder()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, UserId);
            await NewService().ReportComment(OtherUserId, Roles.User, c.Id, ValidReason);
            // Le commentaire est ensuite supprimé : le contexte doit refléter [supprimé].
            c.IsDeleted = true;
            await Db.SaveChangesAsync();

            ReportItem item = Assert.Single((await NewService().GetReports(1, 50, null, ReportTargetType.Comment)).Items);
            Assert.Equal("[supprimé]", item.TargetExcerpt);
        }

        // ----------------------------- ResolveReport -----------------------------

        [Fact]
        public async Task ResolveReport_Unknown_Fails()
        {
            Assert.Equal("Signalement introuvable.", (await NewService().ResolveReport(ModeratorId, 999, true, null)).Message);
        }

        [Fact]
        public async Task ResolveReport_Approve_SetsResolvedAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, ValidReason);
            int reportId = (await Db.Reports.SingleAsync()).Id;

            ServiceResult result = await NewService().ResolveReport(ModeratorId, reportId, true, "Traité.");

            Assert.True(result.Success);
            Report report = await Db.Reports.SingleAsync(r => r.Id == reportId);
            Assert.Equal(ReportStatus.Resolved, report.Status);
            Assert.Equal(ModeratorId, report.ResolvedByUserId);
            Assert.Equal("Traité.", report.ResolutionNote);
            Assert.Contains(Audit.Entries, e => e.action == "REPORT_RESOLVED");
        }

        [Fact]
        public async Task ResolveReport_Reject_SetsRejected()
        {
            Topic topic = SeedTopic(UserId);
            await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, ValidReason);
            int reportId = (await Db.Reports.SingleAsync()).Id;

            ServiceResult result = await NewService().ResolveReport(ModeratorId, reportId, false, null);
            Assert.True(result.Success);
            Assert.Equal(ReportStatus.Rejected, (await Db.Reports.SingleAsync(r => r.Id == reportId)).Status);
            Assert.Contains(Audit.Entries, e => e.action == "REPORT_REJECTED");
        }

        [Fact]
        public async Task ResolveReport_NoteTooLong_Fails()
        {
            Topic topic = SeedTopic(UserId);
            await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, ValidReason);
            int reportId = (await Db.Reports.SingleAsync()).Id;

            ServiceResult result = await NewService().ResolveReport(ModeratorId, reportId, true, new string('x', 501));
            Assert.False(result.Success);
        }

        [Fact]
        public async Task ResolveReport_AlreadyResolved_FailsIdempotent()
        {
            Topic topic = SeedTopic(UserId);
            await NewService().ReportTopic(OtherUserId, Roles.User, topic.Id, ValidReason);
            int reportId = (await Db.Reports.SingleAsync()).Id;

            await NewService().ResolveReport(ModeratorId, reportId, true, null);
            ServiceResult second = await NewService().ResolveReport(ModeratorId, reportId, false, null);
            Assert.Equal("Signalement déjà traité.", second.Message);
        }
    }
}
