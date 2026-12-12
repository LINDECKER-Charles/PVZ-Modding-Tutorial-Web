using System.ComponentModel;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>
    /// Téléversement de médias de mini-cours. Le contenu arrive en base64 (jamais d'URL distante à
    /// récupérer) et passe par EXACTEMENT le même service que l'upload de l'éditeur
    /// (<see cref="ITutorialMediaUploadService"/> : extension, signature binaire, MIME, taille, dérivés WebP).
    /// </summary>
    [McpServerToolType]
    public sealed class MediaTools(
        IMcpCallerAccessor callers,
        McpResponder responder,
        ITutorialMediaUploadService uploads,
        IOptionsMonitor<McpOptions> options)
    {
        private static readonly FileExtensionContentTypeProvider ContentTypes = new();

        [McpServerTool(Name = "media_upload_image", Title = "Upload a lesson image", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Uploads an image (png, jpg, jpeg, webp or gif) for lesson image/gallery/compare blocks. Send the raw " +
                     "file bytes base64-encoded (a data: URI prefix is accepted). Returns the url (plus srcset/width/height) " +
                     "to put in a block, always with a meaningful alt text.")]
        [McpScope(McpScopes.MediaWrite)]
        public async Task<CallToolResult> UploadImage(
            [Description("Original file name; only its extension is used (e.g. 'screenshot.png').")] string fileName,
            [Description("File content, base64-encoded.")] string contentBase64)
        {
            long maxBytes = options.CurrentValue.MaxUploadBytes;
            string payload = StripDataUri(contentBase64 ?? string.Empty);

            // Plafond vérifié AVANT décodage : aucune allocation proportionnelle à une entrée hors limite.
            long maxEncoded = 4 * ((maxBytes + 2) / 3);
            if (payload.Length == 0)
                return responder.Error("contentBase64 is empty.");
            if (payload.Length > maxEncoded)
                return responder.Error($"File too large: the limit is {maxBytes / (1024 * 1024)} MB.");

            byte[] buffer = new byte[(payload.Length / 4 + 1) * 3];
            if (!Convert.TryFromBase64String(payload, buffer, out int written))
                return responder.Error("contentBase64 is not valid base64.");

            string extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
            if (!ContentTypes.TryGetContentType("upload" + extension, out string? contentType))
                contentType = "application/octet-stream";

            using MemoryStream stream = new(buffer, 0, written, writable: false);
            FormFile file = new(stream, 0, written, "file", "upload" + extension)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType,
            };

            TutorialMediaUploadResult uploaded = await uploads.UploadAsync(file, callers.Caller.OwnerId);
            return responder.Data(new { url = uploaded.Url, srcset = uploaded.Srcset, width = uploaded.Width, height = uploaded.Height });
        }

        private static string StripDataUri(string value)
        {
            string trimmed = value.Trim();
            if (!trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                return trimmed;

            int comma = trimmed.IndexOf(',');
            return comma < 0 ? string.Empty : trimmed[(comma + 1)..];
        }
    }
}
