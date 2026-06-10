using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage
{
    /// <summary>
    /// Script one-shot idempotent de migration des uploads vers le schéma par utilisateur
    /// (feature 40). Voir <see cref="IUploadMigrationService"/>.
    /// <para>
    /// Stratégie : pour chaque source, l'auteur est déterminé (avatar via le compte, forum via
    /// l'auteur du topic/commentaire, leçon via l'auteur de la leçon, message via l'expéditeur),
    /// puis chaque fichier (+ dérivés) est déplacé via
    /// <see cref="IFileUploadService.MoveWithDerivativesAsync"/> et la référence stockée réécrite.
    /// Les fichiers restant dans les anciens dossiers après le passage (sans auteur identifiable)
    /// sont mis à l'écart sous <see cref="UserUploadPaths.OrphansFolder"/> — jamais supprimés.
    /// </para>
    /// <para>
    /// Idempotence : les références déjà rangées par utilisateur sont ignorées
    /// (<see cref="UserUploadPaths.IsUserScoped"/>) ; un fichier déjà déplacé est détecté par
    /// <c>MoveWithDerivativesAsync</c>. Une ré-exécution complète renvoie des compteurs à zéro.
    /// </para>
    /// </summary>
    public class UploadMigrationService : IUploadMigrationService
    {
        // Anciens dossiers (schéma par type) à vider.
        private const string LegacyAvatarFolder = "uploads/profile-pictures";
        private const string LegacyForumFolder = "uploads/forum-media";
        private const string LegacyLessonFolder = "uploads/lesson-media";
        private const string LegacyMessageFolder = "uploads/messages";

        private readonly AppDbContext _context;
        private readonly IFileUploadService _fileUpload;
        private readonly IWebHostEnvironment _env;

        public UploadMigrationService(
            AppDbContext context, IFileUploadService fileUpload, IWebHostEnvironment env)
        {
            _context = context;
            _fileUpload = fileUpload;
            _env = env;
        }

        public async Task<UploadMigrationReport> MigrateAsync(CancellationToken ct = default)
        {
            var c = new Counters();

            await MigrateAvatarsAsync(c, ct);
            await MigrateForumAsync(c, ct);
            await MigrateLessonsAsync(c, ct);
            await MigrateMessagesAsync(c, ct);

            // Tout fichier resté dans les anciens dossiers = sans auteur identifiable -> mise à l'écart.
            MoveOrphans(LegacyAvatarFolder, "profile-pictures", c, ct);
            MoveOrphans(LegacyForumFolder, "forum-media", c, ct);
            MoveOrphans(LegacyLessonFolder, "lesson-media", c, ct);
            MoveOrphans(LegacyMessageFolder, "messages", c, ct);

            return new UploadMigrationReport(
                c.Avatars, c.ForumFiles, c.LessonFiles, c.MessageFiles,
                c.ReferencesRewritten, c.Orphans, c.Errors);
        }

        // ------------------------------- Avatars -------------------------------

        private async Task MigrateAvatarsAsync(Counters c, CancellationToken ct)
        {
            List<User> users = await _context.Users
                .Where(u => u.PdpPath != null && u.PdpPath.Contains(LegacyAvatarFolder))
                .ToListAsync(ct);

            foreach (User user in users)
            {
                ct.ThrowIfCancellationRequested();
                if (UserUploadPaths.IsUserScoped(user.PdpPath))
                    continue;

                try
                {
                    string dest = UserUploadPaths.For(user.Id, UploadCategory.Avatar);
                    bool existed = LegacyFileExists(user.PdpPath!);
                    string? newPath = await _fileUpload.MoveWithDerivativesAsync(user.PdpPath!, dest);
                    if (newPath == null)
                    {
                        c.Errors.Add($"Avatar introuvable (user #{user.Id}) : {user.PdpPath}");
                        continue;
                    }

                    user.PdpPath = newPath;
                    c.ReferencesRewritten++;
                    if (existed) c.Avatars++;
                }
                catch (Exception ex)
                {
                    c.Errors.Add($"Avatar user #{user.Id} : {ex.Message}");
                }
            }

            await _context.SaveChangesAsync(ct);
        }

        // ------------------------------- Forum -------------------------------

        private async Task MigrateForumAsync(Counters c, CancellationToken ct)
        {
            List<Topic> topics = await _context.Topics
                .Where(t => t.BodyMarkdown.Contains(LegacyForumFolder))
                .ToListAsync(ct);

            foreach (Topic t in topics)
            {
                ct.ThrowIfCancellationRequested();
                t.BodyMarkdown = await MoveAndRewriteTextAsync(
                    t.BodyMarkdown, t.AuthorId, UploadCategory.Forum, c, isForumFiles: true)
                    ?? t.BodyMarkdown;
            }

            List<Comment> comments = await _context.Comments
                .Where(cm => cm.BodyMarkdown.Contains(LegacyForumFolder))
                .ToListAsync(ct);

            foreach (Comment cm in comments)
            {
                ct.ThrowIfCancellationRequested();
                cm.BodyMarkdown = await MoveAndRewriteTextAsync(
                    cm.BodyMarkdown, cm.AuthorId, UploadCategory.Forum, c, isForumFiles: true)
                    ?? cm.BodyMarkdown;
            }

            await _context.SaveChangesAsync(ct);
        }

        // ------------------------------- Leçons -------------------------------

        private async Task MigrateLessonsAsync(Counters c, CancellationToken ct)
        {
            List<ContentBlock> blocks = await _context.ContentBlocks
                .Include(b => b.Lesson)
                .Where(b =>
                    (b.Markdown != null && b.Markdown.Contains(LegacyLessonFolder)) ||
                    (b.ImagesJson != null && b.ImagesJson.Contains(LegacyLessonFolder)) ||
                    (b.CompareBeforeUrl != null && b.CompareBeforeUrl.Contains(LegacyLessonFolder)) ||
                    (b.CompareAfterUrl != null && b.CompareAfterUrl.Contains(LegacyLessonFolder)))
                .ToListAsync(ct);

            foreach (ContentBlock b in blocks)
            {
                ct.ThrowIfCancellationRequested();
                int authorId = b.Lesson.AuthorId;

                b.Markdown = await MoveAndRewriteTextAsync(b.Markdown, authorId, UploadCategory.Lesson, c, isForumFiles: false);
                b.ImagesJson = await MoveAndRewriteTextAsync(b.ImagesJson, authorId, UploadCategory.Lesson, c, isForumFiles: false);
                b.CompareBeforeUrl = await MoveAndRewriteTextAsync(b.CompareBeforeUrl, authorId, UploadCategory.Lesson, c, isForumFiles: false);
                b.CompareAfterUrl = await MoveAndRewriteTextAsync(b.CompareAfterUrl, authorId, UploadCategory.Lesson, c, isForumFiles: false);
            }

            await _context.SaveChangesAsync(ct);
        }

        // ------------------------------- Messages -------------------------------

        private async Task MigrateMessagesAsync(Counters c, CancellationToken ct)
        {
            List<Message> messages = await _context.Messages
                .Where(m => m.Type == MessageType.Image
                            && m.ImageUrl != null
                            && m.ImageUrl.Contains(LegacyMessageFolder))
                .ToListAsync(ct);

            foreach (Message m in messages)
            {
                ct.ThrowIfCancellationRequested();
                if (UserUploadPaths.IsUserScoped(m.ImageUrl))
                    continue;

                try
                {
                    string dest = UserUploadPaths.ForMessages(m.SenderId, m.ConversationId);
                    bool existed = LegacyFileExists(m.ImageUrl!);
                    string? newPath = await _fileUpload.MoveWithDerivativesAsync(m.ImageUrl!, dest);
                    if (newPath == null)
                    {
                        c.Errors.Add($"Photo de message introuvable (msg #{m.Id}) : {m.ImageUrl}");
                        continue;
                    }

                    // Réécrit le préfixe de dossier dans le srcset (les variantes sont déplacées avec
                    // l'original par MoveWithDerivativesAsync).
                    if (!string.IsNullOrEmpty(m.Srcset))
                    {
                        string oldDir = $"{LegacyMessageFolder}/{m.ConversationId}/";
                        string newDir = $"{dest}/";
                        m.Srcset = m.Srcset.Replace(oldDir, newDir, StringComparison.OrdinalIgnoreCase);
                    }

                    m.ImageUrl = newPath;
                    c.ReferencesRewritten++;
                    if (existed) c.MessageFiles++;
                }
                catch (Exception ex)
                {
                    c.Errors.Add($"Photo de message #{m.Id} : {ex.Message}");
                }
            }

            await _context.SaveChangesAsync(ct);
        }

        // ------------------------------- Helpers -------------------------------

        /// <summary>
        /// Déplace chaque fichier d'upload HÉRITÉ référencé dans <paramref name="text"/> vers le
        /// dossier de l'auteur (<paramref name="category"/>) et réécrit la référence en place.
        /// Les références déjà rangées par utilisateur sont ignorées (idempotence). Retourne le
        /// texte réécrit (inchangé si rien à faire).
        /// </summary>
        private async Task<string?> MoveAndRewriteTextAsync(
            string? text, int authorId, UploadCategory category, Counters c, bool isForumFiles)
        {
            if (string.IsNullOrEmpty(text) || authorId <= 0)
                return text;

            string dest = UserUploadPaths.For(authorId, category);
            string result = text;

            foreach (string reference in UploadReferenceScanner.Scan(text))
            {
                if (UserUploadPaths.IsUserScoped(reference))
                    continue; // déjà migré

                try
                {
                    bool existed = LegacyFileExists(reference);
                    string? newPath = await _fileUpload.MoveWithDerivativesAsync(reference, dest);
                    if (newPath == null)
                    {
                        c.Errors.Add($"Média introuvable : {reference}");
                        continue;
                    }

                    result = result.Replace(reference, newPath, StringComparison.OrdinalIgnoreCase);
                    c.ReferencesRewritten++;
                    if (existed)
                    {
                        if (isForumFiles) c.ForumFiles++;
                        else c.LessonFiles++;
                    }
                }
                catch (Exception ex)
                {
                    c.Errors.Add($"{reference} : {ex.Message}");
                }
            }

            return result;
        }

        /// <summary>Déplace tout fichier restant sous un ancien dossier vers <c>_orphans/{sub}/</c>.</summary>
        private void MoveOrphans(string legacyFolderRel, string orphanSub, Counters c, CancellationToken ct)
        {
            string dirFull = Path.GetFullPath(Path.Combine(
                _env.WebRootPath, legacyFolderRel.Replace('/', Path.DirectorySeparatorChar)));
            if (!Directory.Exists(dirFull))
                return;

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            foreach (string file in Directory.EnumerateFiles(dirFull, "*", options))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    string relWithin = Path.GetRelativePath(dirFull, file);
                    string destDir = Path.GetFullPath(Path.Combine(
                        _env.WebRootPath,
                        UserUploadPaths.OrphansFolder.Replace('/', Path.DirectorySeparatorChar),
                        orphanSub,
                        Path.GetDirectoryName(relWithin) ?? string.Empty));
                    Directory.CreateDirectory(destDir);
                    File.Move(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
                    c.Orphans++;
                }
                catch (Exception ex)
                {
                    c.Errors.Add($"Orphelin {file} : {ex.Message}");
                }
            }
        }

        private bool LegacyFileExists(string relativePath)
        {
            string full = Path.GetFullPath(Path.Combine(
                _env.WebRootPath, relativePath.Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar)));
            return File.Exists(full);
        }

        private sealed class Counters
        {
            public int Avatars;
            public int ForumFiles;
            public int LessonFiles;
            public int MessageFiles;
            public int ReferencesRewritten;
            public int Orphans;
            public readonly List<string> Errors = new();
        }
    }
}
