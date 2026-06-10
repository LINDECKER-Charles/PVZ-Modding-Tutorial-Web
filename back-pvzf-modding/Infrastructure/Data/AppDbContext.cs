using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options) { }

        public DbSet<User> Users { get; set; }
        public DbSet<VerificationToken> VerificationTokens { get; set; }
        public DbSet<ResetToken> ResetTokens { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<FriendRequest> FriendRequests { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<Conversation> Conversations { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<Donation> Donations { get; set; }
        public DbSet<ProcessedStripeEvent> ProcessedStripeEvents { get; set; }

        public DbSet<Topic> Topics { get; set; }
        public DbSet<CodeSnippet> CodeSnippets { get; set; }
        public DbSet<Comment> Comments { get; set; }
        public DbSet<Reaction> Reactions { get; set; }
        public DbSet<Vote> Votes { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Tag> Tags { get; set; }
        public DbSet<TopicTag> TopicTags { get; set; }
        public DbSet<TopicBookmark> TopicBookmarks { get; set; }
        public DbSet<Report> Reports { get; set; }

        public DbSet<ContactRequest> ContactRequests { get; set; }

        public DbSet<Module> Modules { get; set; }
        public DbSet<Lesson> Lessons { get; set; }
        public DbSet<ContentBlock> ContentBlocks { get; set; }
        public DbSet<LessonProgress> LessonProgresses { get; set; }
        public DbSet<LessonVersion> LessonVersions { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Slug)
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<ProcessedStripeEvent>()
                .HasIndex(e => e.EventId)
                .IsUnique();

            modelBuilder.Entity<Donation>()
                .HasIndex(d => d.StripeSessionId)
                .IsUnique();

            modelBuilder.Entity<Donation>()
                .HasOne(d => d.User)
                .WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Donation>()
                .Property(d => d.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<DonationType>())
                .HasMaxLength(30);

            modelBuilder.Entity<Donation>()
                .Property(d => d.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<DonationStatus>())
                .HasMaxLength(20);

            // Relations explicites si besoin
            modelBuilder.Entity<User>()
                .HasOne(u => u.VerificationToken)
                .WithOne(t => t.User)
                .HasForeignKey<VerificationToken>(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<User>()
                .HasOne(u => u.ResetToken)
                .WithOne(t => t.User)
                .HasForeignKey<ResetToken>(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<User>()
                .HasOne(u => u.RefreshToken)
                .WithOne(t => t.User)
                .HasForeignKey<RefreshToken>(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Le token (hash) est l'unique critère de lookup au login/refresh : un index
            // unique évite le scan séquentiel et garantit l'absence de collision de hash.
            modelBuilder.Entity<RefreshToken>()
                .HasIndex(rt => rt.Token)
                .IsUnique();

            modelBuilder.Entity<Notification>()
                .HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Notification>()
                .Property(n => n.MetadataJson)
                .HasMaxLength(1000);

            // Listing du centre de notifications : par utilisateur, trié récent d'abord.
            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.CreatedAt })
                .IsDescending(false, true);
            // Compteur de non-lues : filtre couvrant (UserId, IsRead).
            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.IsRead });

            modelBuilder.Entity<FriendRequest>(entity =>
            {
                entity.HasKey(fr => new { fr.RequestSenderId, fr.RequestGetterId });

                entity.HasOne(fr => fr.RequestSender)
                    .WithMany(u => u.SentFriendRequests)
                    .HasForeignKey(fr => fr.RequestSenderId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(fr => fr.RequestGetter)
                    .WithMany(u => u.ReceivedFriendRequests)
                    .HasForeignKey(fr => fr.RequestGetterId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(fr => fr.CreatedAt)
                    .IsRequired();
            });

            modelBuilder.Entity<FriendRequest>()
                .ToTable(t => t.HasCheckConstraint(
                    "CK_FriendRequest_NoSelfRequest",
                    "\"RequestSenderId\" <> \"RequestGetterId\""
                ));

            // ========================= Messagerie =========================

            // Paire ordonnée (A = min(id), B = max(id)) : un index unique garantit
            // une seule conversation par couple d'utilisateurs (cf. Conversation).
            modelBuilder.Entity<Conversation>(entity =>
            {
                entity.HasIndex(c => new { c.ParticipantAId, c.ParticipantBId }).IsUnique();

                entity.HasOne(c => c.ParticipantA).WithMany()
                    .HasForeignKey(c => c.ParticipantAId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(c => c.ParticipantB).WithMany()
                    .HasForeignKey(c => c.ParticipantBId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.ToTable(t => t.HasCheckConstraint(
                    "CK_Conversation_OrderedDistinctPair",
                    "\"ParticipantAId\" < \"ParticipantBId\""));
            });

            modelBuilder.Entity<Message>(entity =>
            {
                entity.HasOne(m => m.Conversation).WithMany(c => c.Messages)
                    .HasForeignKey(m => m.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Type texte|image en snake_case (cohérent avec les autres enums, cf. Donation).
                entity.Property(m => m.Type)
                    .HasConversion(new SnakeCaseLowerEnumConverter<MessageType>())
                    .HasMaxLength(20)
                    .HasDefaultValue(MessageType.Text);

                // L'expéditeur quittant la plateforme : on garde l'historique (Restrict),
                // cohérent avec Comment.Author.
                entity.HasOne(m => m.Sender).WithMany()
                    .HasForeignKey(m => m.SenderId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Listing du fil d'une conversation, ordonné chronologiquement.
                entity.HasIndex(m => new { m.ConversationId, m.CreatedAt });
            });

            // ========================= Forum =========================

            // --- Slugs uniques ---
            modelBuilder.Entity<Topic>().HasIndex(t => t.Slug).IsUnique();
            modelBuilder.Entity<Category>().HasIndex(c => c.Slug).IsUnique();
            modelBuilder.Entity<Tag>().HasIndex(t => t.Slug).IsUnique();

            // --- Enums en snake_case (comme Donation) ---
            modelBuilder.Entity<Topic>().Property(t => t.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<TopicType>()).HasMaxLength(20);
            modelBuilder.Entity<Topic>().Property(t => t.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<TopicStatus>()).HasMaxLength(20);
            modelBuilder.Entity<Reaction>().Property(r => r.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<ReactionType>()).HasMaxLength(20);

            // --- Topic : auteur, catégorie ---
            modelBuilder.Entity<Topic>()
                .HasOne(t => t.Author).WithMany()
                .HasForeignKey(t => t.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);   // suppression du compte -> ses topics partent
            modelBuilder.Entity<Topic>()
                .HasOne(t => t.Category).WithMany()
                .HasForeignKey(t => t.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            // Masquage modération : on conserve l'audit du masquage si le modérateur part
            // (SetNull plutôt que cascade, l'auteur du masquage est purement informatif).
            modelBuilder.Entity<Topic>()
                .HasOne(t => t.HiddenByUser).WithMany()
                .HasForeignKey(t => t.HiddenByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            // --- CodeSnippet ---
            modelBuilder.Entity<CodeSnippet>()
                .HasOne(s => s.Topic).WithMany(t => t.CodeSnippets)
                .HasForeignKey(s => s.TopicId)
                .OnDelete(DeleteBehavior.Cascade);

            // --- Comment : topic (cascade), auteur (restrict pour éviter cycles), self-ref ---
            modelBuilder.Entity<Comment>()
                .HasOne(c => c.Topic).WithMany(t => t.Comments)
                .HasForeignKey(c => c.TopicId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Comment>()
                .HasOne(c => c.Author).WithMany()
                .HasForeignKey(c => c.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);  // on soft-delete le compte ? sinon gérer en amont
            modelBuilder.Entity<Comment>()
                .HasOne(c => c.ParentComment).WithMany(c => c.Replies)
                .HasForeignKey(c => c.ParentCommentId)
                .OnDelete(DeleteBehavior.Restrict);
            // Masquage modération : SetNull si le modérateur part (audit informatif).
            modelBuilder.Entity<Comment>()
                .HasOne(c => c.HiddenByUser).WithMany()
                .HasForeignKey(c => c.HiddenByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            // --- Reaction : table unique polymorphe ---
            modelBuilder.Entity<Reaction>()
                .HasOne(r => r.User).WithMany()
                .HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Reaction>()
                .HasOne(r => r.Topic).WithMany(t => t.Reactions)
                .HasForeignKey(r => r.TopicId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Reaction>()
                .HasOne(r => r.Comment).WithMany(c => c.Reactions)
                .HasForeignKey(r => r.CommentId).OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Reaction>().ToTable(t => t.HasCheckConstraint(
                "CK_Reaction_OneTarget",
                "((\"TopicId\" IS NOT NULL)::int + (\"CommentId\" IS NOT NULL)::int) = 1"));

            // Une seule réaction d'un type donné par user et par cible.
            modelBuilder.Entity<Reaction>()
                .HasIndex(r => new { r.UserId, r.TopicId, r.Type })
                .IsUnique().HasFilter("\"TopicId\" IS NOT NULL");
            modelBuilder.Entity<Reaction>()
                .HasIndex(r => new { r.UserId, r.CommentId, r.Type })
                .IsUnique().HasFilter("\"CommentId\" IS NOT NULL");

            // --- Vote : up/down sur topic uniquement, score dénormalisé sur Topic ---
            modelBuilder.Entity<Vote>()
                .HasOne(v => v.User).WithMany()
                .HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Vote>()
                .HasOne(v => v.Topic).WithMany(t => t.Votes)
                .HasForeignKey(v => v.TopicId).OnDelete(DeleteBehavior.Cascade);

            // Un seul vote par utilisateur et par topic (cible de l'upsert/toggle).
            modelBuilder.Entity<Vote>()
                .HasIndex(v => new { v.UserId, v.TopicId })
                .IsUnique();

            modelBuilder.Entity<Vote>().ToTable(t => t.HasCheckConstraint(
                "CK_Vote_Value", "\"Value\" IN (-1, 1)"));

            // --- TopicBookmark : favori utilisateur/topic, unicité du couple ---
            modelBuilder.Entity<TopicBookmark>()
                .HasOne(b => b.User).WithMany()
                .HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<TopicBookmark>()
                .HasOne(b => b.Topic).WithMany()
                .HasForeignKey(b => b.TopicId).OnDelete(DeleteBehavior.Cascade);
            // Un seul favori par couple (user, topic) : cible du toggle.
            modelBuilder.Entity<TopicBookmark>()
                .HasIndex(b => new { b.UserId, b.TopicId })
                .IsUnique();

            // --- Report : signalement polymorphe (topic/commentaire/message) — file de modération ---
            modelBuilder.Entity<Report>().Property(r => r.TargetType)
                .HasConversion(new SnakeCaseLowerEnumConverter<ReportTargetType>()).HasMaxLength(20);
            modelBuilder.Entity<Report>().Property(r => r.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<ReportStatus>()).HasMaxLength(20);
            modelBuilder.Entity<Report>().Property(r => r.Reason).HasMaxLength(1000);
            modelBuilder.Entity<Report>().Property(r => r.ResolutionNote).HasMaxLength(500);
            modelBuilder.Entity<Report>()
                .HasOne(r => r.ReporterUser).WithMany()
                .HasForeignKey(r => r.ReporterUserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Report>()
                .HasOne(r => r.ResolvedByUser).WithMany()
                .HasForeignKey(r => r.ResolvedByUserId).OnDelete(DeleteBehavior.SetNull);
            // Anti-doublon : un seul signalement OUVERT par (reporter, type, cible) — index partiel filtré.
            modelBuilder.Entity<Report>()
                .HasIndex(r => new { r.ReporterUserId, r.TargetType, r.TargetId })
                .IsUnique()
                .HasFilter("\"Status\" = 'open'");
            // Listing modération : signalements, plus récents d'abord.
            modelBuilder.Entity<Report>()
                .HasIndex(r => new { r.Status, r.CreatedAt })
                .IsDescending(false, true);

            // --- TopicTag : clé composite + cascade ---
            modelBuilder.Entity<TopicTag>().HasKey(tt => new { tt.TopicId, tt.TagId });
            modelBuilder.Entity<TopicTag>()
                .HasOne(tt => tt.Topic).WithMany(t => t.TopicTags)
                .HasForeignKey(tt => tt.TopicId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<TopicTag>()
                .HasOne(tt => tt.Tag).WithMany(t => t.TopicTags)
                .HasForeignKey(tt => tt.TagId).OnDelete(DeleteBehavior.Cascade);

            // Index de listing fréquents. Language en tête : le filtrage par langue est
            // appliqué par défaut sur la liste des topics (cf. spec i18n §4.2).
            modelBuilder.Entity<Topic>().HasIndex(t => new { t.Language, t.Status, t.Type, t.CreatedAt });
            // Tri par activité récente (« Recent » / fenêtre de candidats « Hot »).
            modelBuilder.Entity<Topic>()
                .HasIndex(t => new { t.Status, t.LastActivityAt })
                .IsDescending(false, true);
            // Tri « Top » (par score décroissant) sur les topics publiés visibles.
            modelBuilder.Entity<Topic>()
                .HasIndex(t => new { t.Status, t.Score })
                .IsDescending(false, true);
            modelBuilder.Entity<Comment>().HasIndex(c => new { c.TopicId, c.CreatedAt });

            // ========================= Contact (feature 21) =========================

            // Demandes du formulaire de contact public : enums en snake_case (cohérent
            // avec Donation/Report), email borné, lien optionnel vers le compte émetteur.
            modelBuilder.Entity<ContactRequest>().Property(c => c.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContactRequestType>()).HasMaxLength(20);
            modelBuilder.Entity<ContactRequest>().Property(c => c.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContactRequestStatus>()).HasMaxLength(20);
            modelBuilder.Entity<ContactRequest>()
                .HasOne(c => c.User).WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.SetNull);
            // Listing admin : filtre statut + tri récent d'abord (cf. AdminContactController).
            modelBuilder.Entity<ContactRequest>()
                .HasIndex(c => new { c.Status, c.CreatedAt })
                .IsDescending(false, true);

            // ========================= Tutoriel =========================

            // --- Slugs uniques ---
            modelBuilder.Entity<Module>().HasIndex(m => m.Slug).IsUnique();
            modelBuilder.Entity<Lesson>().HasIndex(l => l.Slug).IsUnique();

            // --- Enums en snake_case ---
            modelBuilder.Entity<Module>().Property(m => m.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContentStatus>()).HasMaxLength(20);
            modelBuilder.Entity<Lesson>().Property(l => l.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContentStatus>()).HasMaxLength(20);

            // --- Module : auteur (restrict = on ne perd pas le cursus si l'auteur part) ---
            modelBuilder.Entity<Module>()
                .HasOne(m => m.Author).WithMany()
                .HasForeignKey(m => m.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            // --- Lesson : module (cascade) + auteur (restrict) ---
            modelBuilder.Entity<Lesson>()
                .HasOne(l => l.Module).WithMany(m => m.Lessons)
                .HasForeignKey(l => l.ModuleId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Lesson>()
                .HasOne(l => l.Author).WithMany()
                .HasForeignKey(l => l.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            // --- Lesson : topic de discussion associé (optionnel, SET NULL si le topic part) ---
            modelBuilder.Entity<Lesson>()
                .HasOne(l => l.DiscussionTopic).WithMany()
                .HasForeignKey(l => l.DiscussionTopicId)
                .OnDelete(DeleteBehavior.SetNull);

            // --- Langue (PP-T3) : portée par le mini-cours, longueur bornée (code BCP-47) ---
            modelBuilder.Entity<Lesson>().Property(l => l.Language).HasMaxLength(10);

            // --- Index de listing (cursus par langue ordonné/publié ; lessons d'un module) ---
            modelBuilder.Entity<Module>().HasIndex(m => new { m.Language, m.Status, m.Order });
            modelBuilder.Entity<Lesson>().HasIndex(l => new { l.ModuleId, l.Status, l.Order });
            // Listing/agrégation des leçons d'un module par langue (DISTINCT(Language), filtrage PP-T3).
            modelBuilder.Entity<Lesson>().HasIndex(l => new { l.ModuleId, l.Language, l.Status, l.Order });

            // --- ContentBlock : blocs ordonnés d'un mini-cours ---
            modelBuilder.Entity<ContentBlock>().Property(b => b.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContentBlockType>()).HasMaxLength(20);
            modelBuilder.Entity<ContentBlock>().Property(b => b.VideoProvider)
                .HasConversion(new SnakeCaseLowerEnumConverter<VideoProvider>()).HasMaxLength(20);

            modelBuilder.Entity<ContentBlock>().Property(b => b.Language).HasMaxLength(30);
            modelBuilder.Entity<ContentBlock>().Property(b => b.FileName).HasMaxLength(200);
            modelBuilder.Entity<ContentBlock>().Property(b => b.VideoUrl).HasMaxLength(500);
            modelBuilder.Entity<ContentBlock>().Property(b => b.VideoId).HasMaxLength(64);
            modelBuilder.Entity<ContentBlock>().Property(b => b.VideoTitle).HasMaxLength(200);
            modelBuilder.Entity<ContentBlock>().Property(b => b.CalloutVariant).HasMaxLength(40);
            modelBuilder.Entity<ContentBlock>().Property(b => b.Heading).HasMaxLength(200);

            // --- Blocs média (image / gallery / compare) ---
            modelBuilder.Entity<ContentBlock>().Property(b => b.CompareBeforeUrl).HasMaxLength(500);
            modelBuilder.Entity<ContentBlock>().Property(b => b.CompareAfterUrl).HasMaxLength(500);
            modelBuilder.Entity<ContentBlock>().Property(b => b.CompareBeforeLabel).HasMaxLength(120);
            modelBuilder.Entity<ContentBlock>().Property(b => b.CompareAfterLabel).HasMaxLength(120);
            modelBuilder.Entity<ContentBlock>().Property(b => b.CompareBeforeAlt).HasMaxLength(300);
            modelBuilder.Entity<ContentBlock>().Property(b => b.CompareAfterAlt).HasMaxLength(300);

            modelBuilder.Entity<ContentBlock>()
                .HasOne(b => b.Lesson).WithMany(l => l.ContentBlocks)
                .HasForeignKey(b => b.LessonId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ContentBlock>().HasIndex(b => new { b.LessonId, b.Order });

            // --- Groupes de traduction (modules déjà géré ; lessons + topics ajoutés) ---
            modelBuilder.Entity<Lesson>().HasIndex(l => l.TranslationGroupId);
            modelBuilder.Entity<Topic>().HasIndex(t => t.TranslationGroupId);
            modelBuilder.Entity<Module>().HasIndex(m => m.TranslationGroupId);

            // --- LessonVersion : snapshots immuables d'un mini-cours ---
            modelBuilder.Entity<LessonVersion>()
                .HasOne(v => v.Lesson).WithMany(l => l.Versions)
                .HasForeignKey(v => v.LessonId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<LessonVersion>()
                .HasOne(v => v.Editor).WithMany()
                .HasForeignKey(v => v.EditorId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<LessonVersion>()
                .HasIndex(v => new { v.LessonId, v.VersionNumber })
                .IsUnique();

            // --- LessonProgress : progression par utilisateur ---
            modelBuilder.Entity<LessonProgress>().Property(p => p.State)
                .HasConversion(new SnakeCaseLowerEnumConverter<LessonProgressState>()).HasMaxLength(20);

            modelBuilder.Entity<LessonProgress>()
                .HasOne(p => p.User).WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<LessonProgress>()
                .HasOne(p => p.Lesson).WithMany()
                .HasForeignKey(p => p.LessonId)
                .OnDelete(DeleteBehavior.Cascade);

            // Une seule ligne de progression par couple user/lesson (cible de l'upsert).
            modelBuilder.Entity<LessonProgress>()
                .HasIndex(p => new { p.UserId, p.LessonId })
                .IsUnique();

            // --- Seed des catégories de base du forum ---
            modelBuilder.Entity<Category>().HasData(
                new Category { Id = 1, Slug = "annonces", Name = "Annonces", Description = "Nouvelles officielles et mises à jour du projet.", Order = 0 },
                new Category { Id = 2, Slug = "tutoriels", Name = "Tutoriels", Description = "Guides pas à pas pour modder Plants vs. Zombies Fusion.", Order = 1 },
                new Category { Id = 3, Slug = "entraide", Name = "Entraide", Description = "Questions, aide et résolution de problèmes.", Order = 2 },
                new Category { Id = 4, Slug = "showcase", Name = "Showcase", Description = "Présentez vos mods, plantes et créations.", Order = 3 },
                new Category { Id = 5, Slug = "outils-ressources", Name = "Outils & Ressources", Description = "Outils, assets et ressources utiles au modding.", Order = 4 },
                new Category { Id = 6, Slug = "discussions", Name = "Discussions générales", Description = "Discussions libres autour du modding et de la communauté.", Order = 5 }
            );
        }
    }
}
