using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;

namespace BoilerplateJWT.IntegrationTests.Infrastructure;

/// <summary>
/// Amorçage par EF sur la vraie base : identifiants générés par Postgres (jamais d'Id explicite,
/// qui laisserait la séquence d'identité en retard et ferait échouer les insertions suivantes du
/// service testé), slugs uniques, dates UTC (timestamptz refuse les DateTime Local/Unspecified).
/// Les dates explicites servent aux tris et aux lastmod : timestamptz tronque à la microseconde,
/// une date fixe se relit à l'identique, un <c>DateTime.UtcNow</c> non.
/// </summary>
public static class Seed
{
    /// <summary>Identifiant lisible et unique (préfixe + 12 hexadécimaux), sous toutes les longueurs de slug.</summary>
    public static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..(prefix.Length + 13)];

    /// <summary>Instant UTC fixe, base des dates explicites des tests.</summary>
    public static readonly DateTime Epoch = new(2026, 1, 10, 8, 0, 0, DateTimeKind.Utc);

    public static async Task<User> UserAsync(AppDbContext db, string role, string? slug = null)
    {
        slug ??= Unique(role.ToLowerInvariant());
        User user = new()
        {
            Email = $"{slug}@it.local",
            Slug = slug,
            Username = slug,
            Password = "$2a$11$integration.tests.never.log.in.with.this.hash",
            Role = role,
            IsVerified = true,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task<Module> ModuleAsync(
        AppDbContext db, User author, ContentStatus status, string language = "en", string? title = null,
        DateTime? createdAt = null, DateTime? updatedAt = null, int order = 0)
    {
        Module module = new()
        {
            Slug = Unique("module"),
            Title = title ?? $"Module {status}",
            Language = language,
            Status = status,
            AuthorId = author.Id,
            Order = order,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            UpdatedAt = updatedAt,
        };
        db.Modules.Add(module);
        await db.SaveChangesAsync();
        return module;
    }

    public static async Task<Lesson> LessonAsync(
        AppDbContext db, Module module, User author, ContentStatus status,
        string? title = null, string? summary = null,
        DateTime? createdAt = null, DateTime? updatedAt = null, int order = 0)
    {
        Lesson lesson = new()
        {
            ModuleId = module.Id,
            Slug = Unique("lesson"),
            Title = title ?? $"Lesson {status}",
            Summary = summary,
            Language = module.Language,
            BodyMarkdown = "# Body",
            Status = status,
            AuthorId = author.Id,
            Order = order,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            UpdatedAt = updatedAt,
        };
        db.Lessons.Add(lesson);
        await db.SaveChangesAsync();
        return lesson;
    }

    public static async Task<Topic> TopicAsync(
        AppDbContext db, User author, TopicStatus status, string language = "en",
        string? title = null, string body = "Body", Guid? translationGroup = null,
        DateTime? createdAt = null, bool isDeleted = false, User? hiddenBy = null, string? excerpt = null)
    {
        DateTime created = createdAt ?? DateTime.UtcNow;
        Topic topic = new()
        {
            Slug = Unique("topic"),
            Title = title ?? $"Topic {status}",
            Language = language,
            BodyMarkdown = body,
            Excerpt = excerpt,
            Status = status,
            AuthorId = author.Id,
            TranslationGroupId = translationGroup,
            CreatedAt = created,
            LastActivityAt = created,
            IsDeleted = isDeleted,
            HiddenByUserId = hiddenBy?.Id,
            HiddenAt = hiddenBy is null ? null : created,
            HiddenReason = hiddenBy is null ? null : "Masqué par les tests d'intégration",
        };
        db.Topics.Add(topic);
        await db.SaveChangesAsync();
        return topic;
    }

    public static async Task<Comment> CommentAsync(
        AppDbContext db, Topic topic, User author, string body = "Comment",
        DateTime? createdAt = null, bool isDeleted = false, User? hiddenBy = null)
    {
        Comment comment = new()
        {
            TopicId = topic.Id,
            AuthorId = author.Id,
            BodyMarkdown = body,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            IsDeleted = isDeleted,
            HiddenByUserId = hiddenBy?.Id,
            HiddenAt = hiddenBy is null ? null : createdAt ?? DateTime.UtcNow,
        };
        db.Comments.Add(comment);
        await db.SaveChangesAsync();
        return comment;
    }

    public static async Task<Tag> TagAsync(AppDbContext db, string name, params Topic[] topics)
    {
        Tag tag = new() { Slug = Unique("tag"), Name = name };
        db.Tags.Add(tag);
        await db.SaveChangesAsync();
        foreach (Topic topic in topics)
            db.TopicTags.Add(new TopicTag { TopicId = topic.Id, TagId = tag.Id });
        await db.SaveChangesAsync();
        return tag;
    }
}
