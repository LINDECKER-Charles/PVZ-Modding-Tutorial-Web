using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Messaging
{
    /// <summary>
    /// Implémentation de <see cref="IMessageMediaService"/>. Toute résolution disque revérifie
    /// l'appartenance à la conversation côté service : le front n'est jamais une source de confiance.
    /// </summary>
    public class MessageMediaService : IMessageMediaService
    {
        private const string MediaRootFolder = "uploads/messages";
        private static readonly string[] AllowedImageExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".gif" };
        private static readonly FileExtensionContentTypeProvider MimeProvider = new();

        private readonly AppDbContext _context;
        private readonly IFileUploadService _fileUpload;
        private readonly IWebHostEnvironment _env;
        private readonly IHttpContextAccessor _httpContext;

        public MessageMediaService(
            AppDbContext context,
            IFileUploadService fileUpload,
            IWebHostEnvironment env,
            IHttpContextAccessor httpContext)
        {
            _context = context;
            _fileUpload = fileUpload;
            _env = env;
            _httpContext = httpContext;
        }

        public Task<string> UploadAsync(IFormFile file, int senderId, int conversationId)
        {
            // Upload sécurisé (extension + magic-number + MIME) dans le dossier de l'expéditeur,
            // sous-bucketé par conversation (uploads/users/{senderId}/messages/{convId}, feature 40),
            // HORS arborescence statique : l'accès reste gaté par l'endpoint média.
            string targetFolder = UserUploadPaths.ForMessages(senderId, conversationId);
            return _fileUpload.UploadAsync(
                file, targetFolder, AllowedImageExtensions, IMessageMediaService.MaxImageSizeBytes);
        }

        /// <summary>
        /// Transforme un chemin de stockage relatif en URL ABSOLUE de l'endpoint média gaté.
        /// Délègue le mapping des deux schémas (par utilisateur / hérité) à
        /// <see cref="MessageMediaPath"/>. Retourne null si l'entrée est vide ou hors d'un dossier
        /// de médias de message (jamais une URL statique exploitable).
        /// </summary>
        public string? MediaUrl(string? relativePath)
        {
            string? gatedPath = MessageMediaPath.ToGatedUrlPath(relativePath);
            return gatedPath == null ? null : $"{BaseUrl()}/{gatedPath}";
        }

        /// <summary>
        /// Réécrit chaque URL d'un <c>srcset</c> (entrées <c>url 480w, ...</c>) vers l'endpoint média gaté.
        /// Préserve l'ordre et les descripteurs de largeur. Retourne null si vide.
        /// </summary>
        public string? RewriteSrcset(string? srcset)
        {
            if (string.IsNullOrWhiteSpace(srcset))
                return null;

            IEnumerable<string> rewritten = srcset
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(entry =>
                {
                    int sep = entry.LastIndexOf(' ');
                    if (sep < 0)
                        return MediaUrl(entry) ?? entry;
                    string url = entry[..sep];
                    string descriptor = entry[sep..]; // inclut l'espace + "<w>w"
                    return (MediaUrl(url) ?? url) + descriptor;
                });

            string result = string.Join(", ", rewritten);
            return string.IsNullOrEmpty(result) ? null : result;
        }

        public async Task<MessageMediaFile?> ResolveMediaAsync(
            int actorId, int ownerId, int conversationId, string fileName)
        {
            if (conversationId <= 0 || ownerId <= 0 || string.IsNullOrWhiteSpace(fileName))
                return null;

            // Confidentialité : l'acteur ET le propriétaire du fichier (dans le dossier duquel il
            // réside) doivent être membres de la conversation. Le propriétaire est un participant
            // par construction ; on le revérifie pour ne jamais servir un dossier arbitraire.
            if (!await IsMemberAsync(conversationId, actorId)
                || !await IsMemberAsync(conversationId, ownerId))
                return null;

            string mediaDir = Path.GetFullPath(Path.Combine(
                _env.WebRootPath,
                UserUploadPaths.ForMessages(ownerId, conversationId).Replace('/', Path.DirectorySeparatorChar)));

            return ResolveFile(mediaDir, fileName);
        }

        public async Task<MessageMediaFile?> ResolveMediaAsync(int actorId, int conversationId, string fileName)
        {
            if (conversationId <= 0 || string.IsNullOrWhiteSpace(fileName))
                return null;

            // Confidentialité : seul un membre de la conversation accède aux médias.
            if (!await IsMemberAsync(conversationId, actorId))
                return null;

            // Schéma hérité (pré-migration feature 40) : uploads/messages/{convId}/{file}.
            string mediaDir = Path.GetFullPath(Path.Combine(
                _env.WebRootPath, MediaRootFolder, conversationId.ToString()));

            return ResolveFile(mediaDir, fileName);
        }

        /// <summary>
        /// Résout un fichier média dans <paramref name="mediaDir"/> (chemin absolu) : refuse tout
        /// nom de fichier composé (anti path-traversal), vérifie que le chemin reste sous le dossier
        /// et l'existence du fichier, puis déduit le content-type. Retourne null sinon.
        /// </summary>
        private static MessageMediaFile? ResolveFile(string mediaDir, string fileName)
        {
            // Anti path-traversal : on n'accepte qu'un nom de fichier simple (pas de séparateur).
            string safeName = Path.GetFileName(fileName);
            if (string.IsNullOrEmpty(safeName) || safeName != fileName)
                return null;

            string fullPath = Path.GetFullPath(Path.Combine(mediaDir, safeName));

            string dirWithSep = mediaDir.EndsWith(Path.DirectorySeparatorChar)
                ? mediaDir
                : mediaDir + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(dirWithSep, StringComparison.OrdinalIgnoreCase))
                return null;

            if (!File.Exists(fullPath))
                return null;

            if (!MimeProvider.TryGetContentType(fullPath, out string? contentType))
                contentType = "application/octet-stream";

            return new MessageMediaFile(fullPath, contentType);
        }

        private string BaseUrl()
        {
            HttpRequest? req = _httpContext.HttpContext?.Request;
            if (req == null)
                return string.Empty;
            return $"{req.Scheme}://{req.Host}{req.PathBase}";
        }

        private Task<bool> IsMemberAsync(int conversationId, int userId) =>
            _context.Conversations.AsNoTracking().AnyAsync(c =>
                c.Id == conversationId &&
                (c.ParticipantAId == userId || c.ParticipantBId == userId));
    }
}
