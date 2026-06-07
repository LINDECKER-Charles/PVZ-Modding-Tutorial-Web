using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Payments;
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
        public DbSet<Donation> Donations { get; set; }
        public DbSet<ProcessedStripeEvent> ProcessedStripeEvents { get; set; }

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

            modelBuilder.Entity<Notification>()
                .HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);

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
        }
    }
}
