using System.IO.Compression;
using System.Text.Json;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.AspNetCore.Http;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>Erreur métier d'import (message destiné au client, mappé en 400).</summary>
    internal sealed class TransferException : Exception
    {
        public TransferException(string message) : base(message) { }
    }

    /// <summary>Archive analysée : export désérialisé + médias embarqués.</summary>
    internal sealed record ParsedArchive(ModuleExport Export, IReadOnlyList<MediaEntry> Media);

    /// <summary>Média embarqué dans l'archive (nom de fichier + octets bruts).</summary>
    internal sealed record MediaEntry(string FileName, byte[] Content);

    /// <summary>
    /// Codec SANS ÉTAT de l'archive de transfert de module : lecture/désérialisation (.zip/.json),
    /// compatibilité de versions de schéma, normalisation des archives legacy, validation stricte
    /// du payload (anti contenu hostile) et helpers de parsing/MIME partagés par l'export, l'import
    /// et la duplication.
    /// </summary>
    internal static class ModuleArchiveCodec
    {
        // Version courante du schéma.
        // - 1.0 : langue portée par le module (ModuleNode.Language), leçons sans langue propre.
        // - 2.0 (PP-T3) : langue portée par chaque mini-cours (LessonNode.Language).
        // Feature 37 (mono-langue par module) : Module.Language redevient autoritative ; l'export
        // continue d'émettre la version 2.0 (langue du module reflétée sur chaque LessonNode, donc
        // structurellement identique) et l'import force la langue de chaque leçon = langue du module.
        // Les archives 1.x ET 2.x restent importables (cf. SupportedImportVersions / NormalizeLegacy).
        public const string SchemaVersion = "2.0";

        // Versions d'archive acceptées à l'import (rétro-compat). 1.0 = langue au niveau module ;
        // 2.0 = langue au niveau leçon. Dans les deux cas la langue du module est résolue puis
        // appliquée à toutes ses leçons (modèle mono-langue, feature 37).
        public static readonly string[] SupportedImportVersions = { "2.0", "1.0" };

        private const string LegacyLanguageSchemaVersion = "1.0";

        // --- Bornes de sécurité (ne jamais faire confiance au fichier importé) ---
        private const long MaxJsonBytes = 16 * 1024 * 1024;       // module.json décompressé
        public const long MaxMediaBytes = 8 * 1024 * 1024;         // par média (aligné tuto)
        private const int MaxModules = 50;
        private const int MaxLessonsPerModule = 200;
        private const int MaxMediaEntries = 500;
        // Cumul décompressé des médias, tous gardés en mémoire jusqu'à l'import : sans ce plafond,
        // 500 × 8 Mo de zéros (quelques Mo zippés) saturaient la mémoire de l'api. Large devant une
        // archive légitime (≤ 50 Mo, images déjà compressées).
        internal const long MaxTotalMediaBytes = 128L * 1024 * 1024;

        public const string MediaFolder = "media";                 // dossier dans le zip

        public static readonly string[] AllowedMediaExtensions =
            { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

        public static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        // =========================================================================================
        // Lecture & validation de l'archive
        // =========================================================================================

        public static async Task<ParsedArchive> ReadArchiveAsync(Stream fileStream, string fileName)
        {
            bool isJson = fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

            // Bufferise pour permettre une lecture aléatoire (ZipArchive) et borner la taille.
            using var buffer = new MemoryStream();
            await fileStream.CopyToAsync(buffer);
            buffer.Position = 0;

            if (isJson)
            {
                if (buffer.Length > MaxJsonBytes)
                    throw new TransferException("Fichier JSON trop volumineux.");
                ModuleExport export = DeserializeJson(buffer.ToArray());
                return new ParsedArchive(export, Array.Empty<MediaEntry>());
            }

            return ReadZip(buffer);
        }

        private static ParsedArchive ReadZip(MemoryStream buffer)
        {
            ModuleExport? export = null;
            var media = new List<MediaEntry>();
            long totalMediaBytes = 0;

            using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);

            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                string name = entry.FullName.Replace('\\', '/');

                // Anti path-traversal : pas de chemin absolu ni de "..".
                if (Path.IsPathRooted(name) || name.Contains("..", StringComparison.Ordinal))
                    throw new TransferException($"Entrée d'archive non sécurisée : {entry.FullName}");

                if (string.Equals(name, "module.json", StringComparison.OrdinalIgnoreCase))
                {
                    export = DeserializeJson(ReadBounded(entry, MaxJsonBytes, "module.json trop volumineux."));
                }
                else if (name.StartsWith($"{MediaFolder}/", StringComparison.OrdinalIgnoreCase))
                {
                    string mediaFile = Path.GetFileName(name);
                    if (string.IsNullOrEmpty(mediaFile))
                        continue; // entrée de dossier
                    if (media.Count >= MaxMediaEntries)
                        throw new TransferException("Trop de médias dans l'archive.");

                    byte[] content = ReadBounded(entry, MaxMediaBytes, $"Média trop volumineux : {mediaFile}");
                    totalMediaBytes += content.Length;
                    if (totalMediaBytes > MaxTotalMediaBytes)
                        throw new TransferException("Médias trop volumineux une fois décompressés.");
                    media.Add(new MediaEntry(mediaFile, content));
                }
                // toute autre entrée est ignorée
            }

            if (export == null)
                throw new TransferException("Archive invalide : module.json manquant.");

            return new ParsedArchive(export, media);
        }

        /// <summary>
        /// Lit une entrée en bornant les octets réellement décompressés : la taille annoncée par
        /// l'archive (<see cref="ZipArchiveEntry.Length"/>) est déclarative, donc falsifiable.
        /// </summary>
        private static byte[] ReadBounded(ZipArchiveEntry entry, long maxBytes, string tooLargeMessage)
        {
            if (entry.Length > maxBytes)
                throw new TransferException(tooLargeMessage);

            using Stream source = entry.Open();
            using var content = new MemoryStream();
            byte[] chunk = new byte[81920];
            int read;
            while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (content.Length + read > maxBytes)
                    throw new TransferException(tooLargeMessage);
                content.Write(chunk, 0, read);
            }
            return content.ToArray();
        }

        private static ModuleExport DeserializeJson(byte[] bytes)
        {
            try
            {
                ModuleExport? export = JsonSerializer.Deserialize<ModuleExport>(bytes, JsonOptions);
                if (export == null)
                    throw new TransferException("module.json vide ou illisible.");
                if (string.IsNullOrWhiteSpace(export.SchemaVersion))
                    throw new TransferException("schemaVersion manquant.");
                // La compatibilité de version n'est PAS vérifiée ici : la prévisualisation doit
                // pouvoir la rapporter (Compatible=false) sans échouer ; l'import la rejette via
                // EnsureCompatible avant toute persistance.
                if (export.Modules == null || export.Modules.Count == 0)
                    throw new TransferException("Aucun module dans l'archive.");
                return export;
            }
            catch (JsonException ex)
            {
                throw new TransferException($"JSON invalide : {ex.Message}");
            }
        }

        /// <summary>Refuse net une version de schéma non supportée (avant toute persistance).</summary>
        public static void EnsureCompatible(ModuleExport export)
        {
            if (!SupportedImportVersions.Contains(export.SchemaVersion, StringComparer.Ordinal))
                throw new TransferException(
                    $"Version de schéma incompatible : '{export.SchemaVersion}' " +
                    $"(supportées : {string.Join(", ", SupportedImportVersions)}).");
        }

        /// <summary>
        /// Rétro-compat PP-T3 : pour une archive 1.x (langue au niveau module), propage la langue du
        /// module à chaque mini-cours qui n'en porte pas, et renvoie un export normalisé. Après cet
        /// appel, chaque LessonNode a une <c>Language</c> renseignée (validée par <see cref="ValidatePayload"/>).
        /// Les archives 2.0 sont renvoyées telles quelles.
        /// </summary>
        public static ModuleExport NormalizeLegacy(ModuleExport export)
        {
            if (!string.Equals(export.SchemaVersion, LegacyLanguageSchemaVersion, StringComparison.Ordinal))
                return export;

            var modules = export.Modules
                .Select(m =>
                {
                    string moduleLang = m.Language ?? string.Empty;
                    var lessons = (m.Lessons ?? Array.Empty<LessonNode>())
                        .Select(l => string.IsNullOrWhiteSpace(l.Language) ? l with { Language = moduleLang } : l)
                        .ToList();
                    return m with { Lessons = lessons };
                })
                .ToList();

            return export with { Modules = modules };
        }

        /// <summary>Validation stricte des bornes et enums (anti contenu hostile).</summary>
        public static void ValidatePayload(ModuleExport export)
        {
            if (export.Modules.Count > MaxModules)
                throw new TransferException($"Trop de modules ({export.Modules.Count} > {MaxModules}).");

            foreach (ModuleNode m in export.Modules)
            {
                if (string.IsNullOrWhiteSpace(m.Slug))
                    throw new TransferException("Module sans slug.");
                Require(m.Title, TutorialContent.ModuleTitleMaxLength, $"Titre de module '{m.Slug}'");
                MaxLen(m.Summary, TutorialContent.ModuleSummaryMaxLength, $"Résumé de module '{m.Slug}'");
                // PP-T3 : langue du module optionnelle (défaut de pré-remplissage), bornée si présente.
                MaxLen(m.Language, 10, $"Langue de module '{m.Slug}'");
                MaxLen(m.Slug, 80, $"Slug de module '{m.Slug}'");
                _ = ParseStatus(m.Status);

                var lessons = m.Lessons ?? Array.Empty<LessonNode>();
                if (lessons.Count > MaxLessonsPerModule)
                    throw new TransferException($"Module '{m.Slug}' : trop de leçons ({lessons.Count}).");

                foreach (LessonNode l in lessons)
                {
                    if (string.IsNullOrWhiteSpace(l.Slug))
                        throw new TransferException($"Module '{m.Slug}' : leçon sans slug.");
                    Require(l.Title, TutorialContent.LessonTitleMaxLength, $"Titre de leçon '{l.Slug}'");
                    MaxLen(l.Summary, TutorialContent.LessonSummaryMaxLength, $"Résumé de leçon '{l.Slug}'");
                    MaxLen(l.Slug, 90, $"Slug de leçon '{l.Slug}'");
                    // PP-T3 : langue du mini-cours requise (après normalisation des archives 1.x).
                    Require(l.Language, 10, $"Langue de leçon '{l.Slug}'");
                    MaxLen(l.BodyMarkdown, TutorialContent.BodyMaxLength, $"Corps de leçon '{l.Slug}'");
                    _ = ParseStatus(l.Status);
                    if (l.Difficulty is { } d && (d < TutorialContent.MinDifficulty || d > TutorialContent.MaxDifficulty))
                        throw new TransferException($"Leçon '{l.Slug}' : difficulté hors bornes.");

                    var blocks = l.Blocks ?? Array.Empty<BlockNode>();
                    if (blocks.Count > TutorialContent.MaxBlocksPerLesson)
                        throw new TransferException($"Leçon '{l.Slug}' : trop de blocs ({blocks.Count}).");

                    foreach (BlockNode b in blocks)
                    {
                        _ = ParseBlockType(b.Type); // rejette un type inconnu
                        _ = ParseVideoProvider(b.VideoProvider);
                        MaxLen(b.Language, 30, $"Langage de bloc (leçon '{l.Slug}')");
                        MaxLen(b.FileName, 200, $"Nom de fichier de bloc (leçon '{l.Slug}')");
                        MaxLen(b.VideoUrl, 500, $"VideoUrl de bloc (leçon '{l.Slug}')");
                        MaxLen(b.VideoId, 64, $"VideoId de bloc (leçon '{l.Slug}')");
                        MaxLen(b.VideoTitle, 200, $"VideoTitle de bloc (leçon '{l.Slug}')");
                        MaxLen(b.CalloutVariant, 40, $"CalloutVariant de bloc (leçon '{l.Slug}')");
                        MaxLen(b.Heading, 200, $"Heading de bloc (leçon '{l.Slug}')");
                        MaxLen(b.CompareBeforeUrl, 500, $"CompareBeforeUrl (leçon '{l.Slug}')");
                        MaxLen(b.CompareAfterUrl, 500, $"CompareAfterUrl (leçon '{l.Slug}')");
                        MaxLen(b.CompareBeforeLabel, TutorialContent.CompareLabelMaxLength, $"CompareBeforeLabel (leçon '{l.Slug}')");
                        MaxLen(b.CompareAfterLabel, TutorialContent.CompareLabelMaxLength, $"CompareAfterLabel (leçon '{l.Slug}')");
                        MaxLen(b.CompareBeforeAlt, TutorialContent.MediaAltMaxLength, $"CompareBeforeAlt (leçon '{l.Slug}')");
                        MaxLen(b.CompareAfterAlt, TutorialContent.MediaAltMaxLength, $"CompareAfterAlt (leçon '{l.Slug}')");
                    }
                }
            }
        }

        private static void Require(string? value, int max, string label)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new TransferException($"{label} : valeur requise.");
            MaxLen(value, max, label);
        }

        private static void MaxLen(string? value, int max, string label)
        {
            if (value != null && value.Length > max)
                throw new TransferException($"{label} : dépasse {max} caractères.");
        }

        // --- Parsing d'enums (refus net si invalide) ---

        public static ContentStatus ParseStatus(string? value) =>
            Enum.TryParse(value, ignoreCase: true, out ContentStatus s)
                ? s
                : throw new TransferException($"Statut inconnu : '{value}'.");

        public static ContentBlockType ParseBlockType(string? value) =>
            Enum.TryParse(value, ignoreCase: true, out ContentBlockType t)
                ? t
                : throw new TransferException($"Type de bloc inconnu : '{value}'.");

        public static VideoProvider? ParseVideoProvider(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return null;
            return Enum.TryParse(value, ignoreCase: true, out VideoProvider p)
                ? p
                : throw new TransferException($"Fournisseur vidéo inconnu : '{value}'.");
        }

        // --- Helpers divers ---

        public static IFormFile ToFormFile(byte[] content, string fileName, string contentType)
        {
            var ms = new MemoryStream(content);
            return new FormFile(ms, 0, content.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }

        public static string MimeFor(string ext) => ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            _ => "application/octet-stream"
        };

        public static string? AppVersion() =>
            typeof(ModuleArchiveCodec).Assembly.GetName().Version?.ToString();

        public static string? SourceInstance() =>
            Environment.GetEnvironmentVariable("INSTANCE_NAME") ?? Environment.MachineName;
    }
}
