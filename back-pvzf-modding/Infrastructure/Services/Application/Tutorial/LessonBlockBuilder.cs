using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Entities.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Logique pure de validation des métadonnées et de construction/projection des blocs
    /// de contenu d'un mini-cours. Aucune dépendance (pas de DbContext) : partagée par
    /// <see cref="LessonService"/> et <see cref="LessonVersioningService"/>.
    /// </summary>
    internal static class LessonBlockBuilder
    {
        public static string? ValidateLessonMeta(string title, string? rawSummary, out string? summary)
        {
            summary = string.IsNullOrWhiteSpace(rawSummary) ? null : rawSummary.Trim();

            if (title.Length < TutorialContent.TitleMinLength || title.Length > TutorialContent.LessonTitleMaxLength)
                return $"Le titre doit contenir entre {TutorialContent.TitleMinLength} et {TutorialContent.LessonTitleMaxLength} caractères.";

            if (summary != null && summary.Length > TutorialContent.LessonSummaryMaxLength)
                return $"Le résumé ne peut pas dépasser {TutorialContent.LessonSummaryMaxLength} caractères.";

            return null;
        }

        public static string? ValidateDifficulty(int? difficulty)
        {
            if (difficulty.HasValue &&
                (difficulty.Value < TutorialContent.MinDifficulty || difficulty.Value > TutorialContent.MaxDifficulty))
                return $"La difficulté doit être comprise entre {TutorialContent.MinDifficulty} et {TutorialContent.MaxDifficulty}.";

            return null;
        }

        /// <summary>
        /// Valide et construit la liste ordonnée de <see cref="ContentBlock"/> depuis la requête.
        /// Si <paramref name="inputs"/> est null, retombe sur un unique bloc markdown legacy
        /// construit depuis <paramref name="legacyBody"/>. <paramref name="bodyText"/> agrège le
        /// texte markdown/code des blocs (pour l'estimation de durée et la colonne dépréciée).
        /// Retourne un message d'erreur de validation, ou null si tout est valide.
        /// </summary>
        public static string? BuildBlocks(
            List<ContentBlockInput>? inputs, string? legacyBody,
            out List<ContentBlock> blocks, out string bodyText)
        {
            blocks = new List<ContentBlock>();
            bodyText = string.Empty;

            // Compatibilité ascendante : pas de blocs fournis -> un seul bloc markdown legacy.
            if (inputs == null)
            {
                string body = (legacyBody ?? string.Empty).Trim();
                if (body.Length == 0)
                    return "Le corps ne peut pas être vide.";
                if (body.Length > TutorialContent.BodyMaxLength)
                    return $"Le corps ne peut pas dépasser {TutorialContent.BodyMaxLength} caractères.";

                blocks.Add(new ContentBlock { Order = 0, Type = ContentBlockType.Markdown, Markdown = body });
                bodyText = body;
                return null;
            }

            if (inputs.Count == 0)
                return "Le mini-cours doit contenir au moins un bloc de contenu.";

            if (inputs.Count > TutorialContent.MaxBlocksPerLesson)
                return $"Un mini-cours ne peut pas dépasser {TutorialContent.MaxBlocksPerLesson} blocs.";

            List<string> textParts = new();

            for (int i = 0; i < inputs.Count; i++)
            {
                ContentBlockInput input = inputs[i];
                ContentBlock block = new() { Order = i, Type = input.Type };

                switch (input.Type)
                {
                    case ContentBlockType.Markdown:
                    {
                        string markdown = (input.Markdown ?? string.Empty).Trim();
                        if (markdown.Length == 0)
                            return $"Bloc #{i + 1} : le markdown ne peut pas être vide.";
                        block.Markdown = markdown;
                        textParts.Add(markdown);
                        break;
                    }
                    case ContentBlockType.Code:
                    {
                        if (input.Code == null || input.Code.Length == 0)
                            return $"Bloc #{i + 1} : le code ne peut pas être vide.";

                        string language = string.IsNullOrWhiteSpace(input.Language)
                            ? TutorialContent.DefaultCodeLanguage
                            : input.Language.Trim().ToLowerInvariant();
                        if (!TutorialContent.AllowedCodeLanguages.Contains(language))
                            return $"Bloc #{i + 1} : langage de code non supporté ('{language}').";

                        block.Code = input.Code;
                        block.Language = language;
                        block.FileName = string.IsNullOrWhiteSpace(input.FileName) ? null : input.FileName.Trim();
                        textParts.Add(input.Code);
                        break;
                    }
                    case ContentBlockType.Video:
                    {
                        if (input.VideoProvider is not { } provider)
                            return $"Bloc #{i + 1} : un fournisseur vidéo (youtube/vimeo) est requis.";

                        if (string.IsNullOrWhiteSpace(input.VideoTitle))
                            return $"Bloc #{i + 1} : un titre de vidéo est requis (accessibilité).";

                        if (!VideoEmbedParser.TryParse(provider, input.VideoUrl, out VideoEmbed embed))
                            return $"Bloc #{i + 1} : URL vidéo invalide ou non reconnue pour {provider}.";

                        block.VideoProvider = embed.Provider;
                        block.VideoId = embed.VideoId;
                        block.VideoUrl = embed.CanonicalUrl;
                        block.VideoTitle = input.VideoTitle.Trim();
                        break;
                    }
                    case ContentBlockType.Callout:
                    {
                        string variant = (input.CalloutVariant ?? string.Empty).Trim().ToLowerInvariant();
                        if (variant.Length == 0)
                            return $"Bloc #{i + 1} : une variante de callout est requise.";
                        if (!TutorialContent.AllowedCalloutVariants.Contains(variant))
                            return $"Bloc #{i + 1} : variante de callout non supportée ('{variant}').";

                        string markdown = (input.Markdown ?? string.Empty).Trim();
                        if (markdown.Length == 0)
                            return $"Bloc #{i + 1} : le contenu du callout ne peut pas être vide.";

                        block.CalloutVariant = variant;
                        block.Heading = string.IsNullOrWhiteSpace(input.Heading) ? null : input.Heading.Trim();
                        block.Markdown = markdown;
                        textParts.Add(markdown);
                        break;
                    }
                    case ContentBlockType.Image:
                    {
                        string? imageError = BuildImageBlock(input, i, expectedCount: 1, block);
                        if (imageError != null)
                            return imageError;
                        break;
                    }
                    case ContentBlockType.Gallery:
                    {
                        string? galleryError = BuildImageBlock(input, i, expectedCount: null, block);
                        if (galleryError != null)
                            return galleryError;
                        break;
                    }
                    case ContentBlockType.Compare:
                    {
                        if (input.Compare is not { } compare)
                            return $"Bloc #{i + 1} : un objet 'compare' (beforeUrl/afterUrl) est requis.";

                        if (!TutorialContent.IsAllowedMediaUrl(compare.BeforeUrl))
                            return $"Bloc #{i + 1} : 'beforeUrl' invalide (https + hôte autorisé ou média auto-hébergé requis).";
                        if (!TutorialContent.IsAllowedMediaUrl(compare.AfterUrl))
                            return $"Bloc #{i + 1} : 'afterUrl' invalide (https + hôte autorisé ou média auto-hébergé requis).";

                        // a11y/SEO (feature 02) : un texte alternatif explicite est requis pour chaque
                        // côté du compare. Pas de repli sur le label (sémantiquement distinct : overlay
                        // visuel ≠ description de l'image).
                        string? beforeAlt = TrimToNull(compare.BeforeAlt, TutorialContent.MediaAltMaxLength);
                        if (beforeAlt == null)
                            return $"Bloc #{i + 1} : un texte alternatif (beforeAlt) est requis pour l'image « avant » (accessibilité).";
                        string? afterAlt = TrimToNull(compare.AfterAlt, TutorialContent.MediaAltMaxLength);
                        if (afterAlt == null)
                            return $"Bloc #{i + 1} : un texte alternatif (afterAlt) est requis pour l'image « après » (accessibilité).";

                        block.CompareBeforeUrl = compare.BeforeUrl.Trim();
                        block.CompareAfterUrl = compare.AfterUrl.Trim();
                        block.CompareBeforeLabel = TrimToNull(compare.BeforeLabel, TutorialContent.CompareLabelMaxLength);
                        block.CompareAfterLabel = TrimToNull(compare.AfterLabel, TutorialContent.CompareLabelMaxLength);
                        block.CompareBeforeAlt = beforeAlt;
                        block.CompareAfterAlt = afterAlt;
                        break;
                    }
                    default:
                        return $"Bloc #{i + 1} : type de bloc inconnu.";
                }

                blocks.Add(block);
            }

            bodyText = string.Join("\n\n", textParts);
            if (bodyText.Length > TutorialContent.BodyMaxLength)
                return $"Le contenu cumulé ne peut pas dépasser {TutorialContent.BodyMaxLength} caractères.";

            return null;
        }

        /// <summary>
        /// Construit un bloc image/galerie depuis <paramref name="input"/>.Images. <paramref name="expectedCount"/>
        /// = 1 force exactement une image (type image) ; null applique la borne galerie (1..12).
        /// Chaque URL est validée (https + hôte autorisé ou média auto-hébergé) et un <c>alt</c> est
        /// requis (repli sur la légende) pour l'accessibilité. Sérialise dans <c>ImagesJson</c>.
        /// </summary>
        private static string? BuildImageBlock(ContentBlockInput input, int i, int? expectedCount, ContentBlock block)
        {
            IReadOnlyList<MediaImage> images = input.Images ?? Array.Empty<MediaImage>();

            if (images.Count == 0)
                return $"Bloc #{i + 1} : au moins une image est requise.";

            if (expectedCount is { } exact && images.Count != exact)
                return $"Bloc #{i + 1} : un bloc image doit contenir exactement {exact} image.";

            if (expectedCount == null && images.Count > TutorialContent.MaxGalleryImages)
                return $"Bloc #{i + 1} : une galerie ne peut pas dépasser {TutorialContent.MaxGalleryImages} images.";

            List<MediaImage> normalized = new(images.Count);
            for (int j = 0; j < images.Count; j++)
            {
                MediaImage image = images[j];
                if (!TutorialContent.IsAllowedMediaUrl(image.Url))
                    return $"Bloc #{i + 1}, image #{j + 1} : URL invalide (https + hôte autorisé ou média auto-hébergé requis).";

                string? caption = TrimToNull(image.Caption, TutorialContent.MediaCaptionMaxLength);
                // a11y/SEO (feature 02) : alt explicite OBLIGATOIRE (refusé si vide/blanc). Pas de repli
                // sur la légende : caption (visible) et alt (description a11y) sont sémantiquement distincts.
                string? alt = TrimToNull(image.Alt, TutorialContent.MediaAltMaxLength);
                if (alt == null)
                    return $"Bloc #{i + 1}, image #{j + 1} : un texte alternatif (alt) est requis (accessibilité).";

                // Conserve srcset/dimensions fournis par l'upload (dérivés WebP), s'ils sont présents.
                normalized.Add(new MediaImage(
                    image.Url.Trim(), caption, alt,
                    TrimToNull(image.Srcset, int.MaxValue),
                    image.Width is > 0 ? image.Width : null,
                    image.Height is > 0 ? image.Height : null));
            }

            block.ImagesJson = LessonContentSerializer.SerializeImages(normalized);
            return null;
        }

        /// <summary>Reconstruit un <see cref="ContentBlock"/> persistant depuis un DTO de snapshot.</summary>
        public static ContentBlock FromBlockDto(ContentBlockDto b, int order) => new()
        {
            Order = order,
            Type = b.Type,
            Markdown = b.Markdown,
            Code = b.Code,
            Language = b.Language,
            FileName = b.FileName,
            VideoProvider = b.VideoProvider,
            VideoUrl = b.VideoUrl,
            VideoId = b.VideoId,
            VideoTitle = b.VideoTitle,
            CalloutVariant = b.CalloutVariant,
            Heading = b.Heading,
            ImagesJson = b.Images is { Count: > 0 } ? LessonContentSerializer.SerializeImages(b.Images) : null,
            CompareBeforeUrl = b.Compare?.BeforeUrl,
            CompareAfterUrl = b.Compare?.AfterUrl,
            CompareBeforeLabel = b.Compare?.BeforeLabel,
            CompareAfterLabel = b.Compare?.AfterLabel,
            CompareBeforeAlt = b.Compare?.BeforeAlt,
            CompareAfterAlt = b.Compare?.AfterAlt
        };

        public static ContentBlockDto ToBlockDto(ContentBlock b)
        {
            IReadOnlyList<MediaImage>? images = b.Type is ContentBlockType.Image or ContentBlockType.Gallery
                ? LessonContentSerializer.DeserializeImages(b.ImagesJson)
                : null;

            CompareMedia? compare = b.Type == ContentBlockType.Compare && b.CompareBeforeUrl != null && b.CompareAfterUrl != null
                ? new CompareMedia(b.CompareBeforeUrl, b.CompareAfterUrl, b.CompareBeforeLabel, b.CompareAfterLabel,
                    b.CompareBeforeAlt, b.CompareAfterAlt)
                : null;

            return new ContentBlockDto(
                b.Id, b.Order, b.Type, b.Markdown, b.Code, b.Language, b.FileName,
                b.VideoProvider, b.VideoUrl, b.VideoId, b.VideoTitle,
                b.CalloutVariant, b.Heading, images, compare);
        }

        /// <summary>Texte cumulé (markdown/code) d'une liste de blocs, pour durée de lecture et colonne dépréciée.</summary>
        public static string BodyTextFromBlocks(IEnumerable<ContentBlock> blocks)
        {
            IEnumerable<string> parts = blocks
                .OrderBy(b => b.Order)
                .Select(b => b.Type switch
                {
                    ContentBlockType.Markdown => b.Markdown,
                    ContentBlockType.Callout => b.Markdown,
                    ContentBlockType.Code => b.Code,
                    _ => null
                })
                .Where(s => !string.IsNullOrEmpty(s))
                .Select(s => s!);

            return string.Join("\n\n", parts);
        }

        /// <summary>Trim + null si vide/blanc, tronqué à <paramref name="maxLength"/>.</summary>
        internal static string? TrimToNull(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            string trimmed = value.Trim();
            return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
        }
    }
}
