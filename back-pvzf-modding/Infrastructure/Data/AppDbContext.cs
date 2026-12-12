using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Mcp;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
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

        public DbSet<McpAccessToken> McpAccessTokens { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configurations par agrégat : Infrastructure/Data/Configurations/*.
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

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
