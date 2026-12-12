using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Seo;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Moderation;
using BoilerplateJWT.Infrastructure.Services.Application.Seo;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using Xunit;

namespace BoilerplateJWT.Tests.Forum
{
    /// <summary>
    /// Matrice de visibilité des brouillons du forum (cf. <see cref="ContentVisibility"/>) :
    /// appelant (anonyme, utilisateur, modder tiers, modérateur, auteur, admin) × surface (détail,
    /// liste publique, commentaires, réactions, votes, édition, traductions, sitemap). Le brouillon
    /// appartient à <see cref="ForumTestBase.UserId"/>.
    /// </summary>
    public sealed class TopicDraftVisibilityMatrixTests : ForumTestBase
    {
        public static TheoryData<int?, string?, bool> Viewers => new()
        {
            { null, null, false },                        // anonyme
            { OtherUserId, Roles.User, false },           // autre utilisateur
            { ModderId, Roles.Moddeur, false },           // contributeur tiers
            { ModeratorId, Roles.Moderateur, false },     // modérateur (< ADMIN)
            { UserId, Roles.User, true },                 // auteur
            { AdminId, Roles.Admin, true }                // admin
        };

        public static TheoryData<int, string, bool> Accounts => new()
        {
            { OtherUserId, Roles.User, false },
            { ModderId, Roles.Moddeur, false },
            { ModeratorId, Roles.Moderateur, false },
            { UserId, Roles.User, true },
            { AdminId, Roles.Admin, true }
        };

        private TopicTranslationService Translations() => new(Db, Audit);

        private TopicQueryService Query() =>
            new(Db, new LanguageResolver(), HttpContextWith(), Translations());

        private TopicService Topics() => new(
            Db, new SlugService(Db), Audit, Uploads, Query(),
            new TopicControlService(Db, Notifications, Audit), Translations());

        [Theory]
        [MemberData(nameof(Viewers))]
        public async Task Detail_Draft_OnlyAuthorAndAdmin(int? userId, string? role, bool canSee)
        {
            Topic draft = SeedTopic(UserId, TopicStatus.Draft);

            TopicDetail? detail = await Query().GetBySlug(draft.Slug, userId, role);

            Assert.Equal(canSee, detail != null);
        }

        [Theory]
        [MemberData(nameof(Viewers))]
        public async Task PublicList_NeverContainsDrafts(int? userId, string? role, bool _)
        {
            SeedTopic(UserId, TopicStatus.Published, slug: "public");
            SeedTopic(UserId, TopicStatus.Draft, slug: "draft");

            PagedResult<TopicListItem> page = await Query().List(new TopicQuery(AllLanguages: true), userId);

            TopicListItem only = Assert.Single(page.Items);
            Assert.Equal("public", only.Slug);
            Assert.Equal(1, page.Total);
            Assert.Equal(TopicStatus.Published, only.Status);
        }

        [Fact]
        public async Task MyDrafts_ListsOnlyOwnDrafts_WithDraftStatus()
        {
            SeedTopic(UserId, TopicStatus.Draft, slug: "mine");
            SeedTopic(OtherUserId, TopicStatus.Draft, slug: "theirs");

            PagedResult<TopicListItem> page = await Query().List(
                new TopicQuery(Mine: true, Status: TopicStatus.Draft, AllLanguages: true), UserId);

            TopicListItem only = Assert.Single(page.Items);
            Assert.Equal("mine", only.Slug);
            Assert.Equal(TopicStatus.Draft, only.Status);
        }

        [Fact]
        public async Task PublicProfileFilter_ByAuthor_HidesDrafts()
        {
            SeedTopic(UserId, TopicStatus.Published, slug: "public");
            SeedTopic(UserId, TopicStatus.Draft, slug: "draft");

            PagedResult<TopicListItem> page = await Query().List(
                new TopicQuery(Author: "user", AllLanguages: true), AdminId);

            Assert.Equal("public", Assert.Single(page.Items).Slug);
        }

        [Theory]
        [MemberData(nameof(Viewers))]
        public async Task Comments_OfDraft_ListedOnlyForAuthorAndAdmin(int? userId, string? role, bool canSee)
        {
            Topic draft = SeedTopic(UserId, TopicStatus.Draft);
            SeedComment(draft.Id, UserId);

            PagedResult<CommentDto>? page = await new CommentService(Db, Notifications, Audit, Uploads)
                .ListForTopic(draft.Id, userId, role, 20, 0);

            Assert.Equal(canSee, page != null);
        }

        [Theory]
        [MemberData(nameof(Accounts))]
        public async Task Interactions_OnDraft_NotFoundForThirdParties_NoNotification(int userId, string role, bool canSee)
        {
            Topic draft = SeedTopic(UserId, TopicStatus.Draft);

            ServiceResult comment = await new CommentService(Db, Notifications, Audit, Uploads)
                .Create(userId, role, draft.Id, new CreateCommentRequest("Un commentaire", null));
            ServiceResult<VoteState> vote = await new VoteService(Db, Notifications).Cast(userId, role, draft.Id, 1);

            Assert.Equal(canSee, comment.Success);
            Assert.Equal(canSee, vote.Success);
            if (!canSee)
            {
                // Le chemin succès de la réaction (ExecuteUpdate) n'est pas exécutable sur InMemory :
                // seul le refus est vérifié ici ; le succès est couvert par le scénario Postgres.
                ServiceResult reaction = await new ReactionService(Db)
                    .Toggle(userId, role, new ToggleReactionRequest(ReactionTarget.Topic, draft.Id, ReactionType.Heart));
                Assert.Equal(ServiceErrorKind.NotFound, comment.ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, reaction.ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, vote.ErrorKind);
                Assert.Empty(Notifications.Created); // aucun signal vers l'auteur ni vers des tiers
            }
        }

        [Theory]
        [MemberData(nameof(Accounts))]
        public async Task Edit_Draft_OnlyAuthorAndAdmin_ElseNotFound(int userId, string role, bool canEdit)
        {
            Topic draft = SeedTopic(UserId, TopicStatus.Draft);

            ServiceResult res = await Topics().Update(userId, role, draft.Id,
                new UpdateTopicRequest("Titre modifié du sujet", null, null, null, null, null));

            Assert.Equal(canEdit, res.Success);
            if (!canEdit)
                Assert.Equal(ServiceErrorKind.NotFound, res.ErrorKind);
        }

        [Fact]
        public async Task Publish_ThirdPartyDraft_IsNotFound()
        {
            Topic draft = SeedTopic(UserId, TopicStatus.Draft);

            ServiceResult res = await Topics().Publish(AdminId, draft.Id);

            Assert.Equal(ServiceErrorKind.NotFound, res.ErrorKind);
        }

        [Fact]
        public async Task Translations_NeverLinkOrExposeThirdPartyDraft()
        {
            Topic mine = SeedTopic(ModderId, TopicStatus.Published, language: "en");
            Topic draft = SeedTopic(UserId, TopicStatus.Draft, language: "fr");

            ServiceResult link = await Translations().LinkTranslation(ModderId, Roles.Moddeur, mine.Id, draft.Slug);
            Assert.Equal(ServiceErrorKind.NotFound, link.ErrorKind);

            // Même liés (par l'auteur), un brouillon n'apparaît jamais dans les variantes publiques.
            Guid group = Guid.NewGuid();
            mine.TranslationGroupId = group;
            draft.TranslationGroupId = group;
            await Db.SaveChangesAsync();
            Assert.Empty(await Translations().GetTopicTranslations(group, mine.Id));
        }

        [Fact]
        public async Task Moderation_CommentOnDraft_NotFoundForModerator_AdminCanHide()
        {
            Topic draft = SeedTopic(UserId, TopicStatus.Draft);
            Comment comment = SeedComment(draft.Id, UserId);
            ModerationService moderation = new(Db, Audit, Notifications, null!); // jeton non sollicité

            ServiceResult hiddenByModerator = await moderation.HideComment(
                ModeratorId, Roles.Moderateur, comment.Id, "Motif de modération suffisant");
            ServiceResult unhiddenByModerator = await moderation.UnhideComment(ModeratorId, Roles.Moderateur, comment.Id);
            ServiceResult hiddenByAdmin = await moderation.HideComment(
                AdminId, Roles.Admin, comment.Id, "Motif de modération suffisant");

            Assert.Equal(ServiceErrorKind.NotFound, hiddenByModerator.ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound, unhiddenByModerator.ErrorKind);
            Assert.True(hiddenByAdmin.Success);
        }

        [Fact]
        public async Task Report_TopicOrCommentOfDraft_IsNotFound()
        {
            Topic draft = SeedTopic(UserId, TopicStatus.Draft);
            Comment comment = SeedComment(draft.Id, UserId);
            ReportService reports = new(Db, Audit);

            ServiceResult topicReport = await reports.ReportTopic(OtherUserId, Roles.User, draft.Id, "Contenu douteux à vérifier");
            ServiceResult commentReport = await reports.ReportComment(OtherUserId, Roles.User, comment.Id, "Contenu douteux à vérifier");

            Assert.Equal(ServiceErrorKind.NotFound, topicReport.ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound, commentReport.ErrorKind);
            Assert.Empty(Db.Reports);
        }

        [Fact]
        public async Task Sitemap_NeverListsDraftTopics()
        {
            SeedTopic(UserId, TopicStatus.Published, slug: "public");
            SeedTopic(UserId, TopicStatus.Draft, slug: "draft");

            IReadOnlyList<SitemapInventoryItem> inventory = await new SeoInventoryService(Db).GetInventory();

            Assert.Equal("public", Assert.Single(inventory).Slug);
        }
    }
}
