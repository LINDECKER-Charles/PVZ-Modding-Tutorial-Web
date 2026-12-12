using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Metadata;
using SixLabors.ImageSharp.Processing;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Retire des images servies les métadonnées qui peuvent identifier ou localiser leur auteur :
    /// EXIF (position GPS, appareil, date), XMP, IPTC, textes PNG et commentaires GIF, au niveau de
    /// l'image comme de chaque trame. Le profil ICC est conservé : il porte le rendu des couleurs,
    /// pas de donnée personnelle. L'orientation EXIF est appliquée aux pixels avant le retrait, sans
    /// quoi une photo de téléphone s'afficherait couchée.
    /// </summary>
    internal static class ImageMetadataScrubber
    {
        /// <summary>Qualité WebP avec perte, commune aux dérivés et aux originaux réencodés.</summary>
        internal const int WebpQuality = 80;

        public static bool HasPrivateMetadata(ImageInfo info) =>
            HasPrivateMetadata(info.Metadata, info.FrameMetadataCollection);

        public static void Scrub(Image image)
        {
            image.Mutate(ctx => ctx.AutoOrient());

            ImageMetadata metadata = image.Metadata;
            metadata.ExifProfile = null;
            metadata.XmpProfile = null;
            metadata.IptcProfile = null;
            if (metadata.DecodedImageFormat is PngFormat)
                metadata.GetPngMetadata().TextData.Clear();
            if (metadata.DecodedImageFormat is GifFormat)
                metadata.GetGifMetadata().Comments.Clear();

            foreach (ImageFrame frame in image.Frames)
            {
                frame.Metadata.ExifProfile = null;
                frame.Metadata.XmpProfile = null;
                frame.Metadata.IptcProfile = null;
            }
        }

        /// <summary>
        /// Encodeur du format d'origine qui en reprend les réglages (qualité JPEG estimée, WebP avec
        /// ou sans perte, profondeur PNG, palette et trames GIF) : l'image réencodée ne diffère de
        /// l'originale que par ses métadonnées, à la perte de génération JPEG/WebP près.
        /// </summary>
        public static IImageEncoder SameFormatEncoder(Image image) => image.Metadata.DecodedImageFormat switch
        {
            JpegFormat => new JpegEncoder { Quality = Math.Clamp(image.Metadata.GetJpegMetadata().Quality, 1, 100) },
            WebpFormat => new WebpEncoder { FileFormat = image.Metadata.GetWebpMetadata().FileFormat, Quality = WebpQuality },
            PngFormat => new PngEncoder(),
            GifFormat => new GifEncoder(),
            var format => throw new NotSupportedException($"Format d'image non pris en charge : {format?.Name ?? "inconnu"}."),
        };

        private static bool HasPrivateMetadata(ImageMetadata metadata, IEnumerable<ImageFrameMetadata> frames) =>
            metadata.ExifProfile != null
            || metadata.XmpProfile != null
            || metadata.IptcProfile != null
            || (metadata.DecodedImageFormat is PngFormat && metadata.GetPngMetadata().TextData.Count > 0)
            || (metadata.DecodedImageFormat is GifFormat && metadata.GetGifMetadata().Comments.Count > 0)
            || frames.Any(f => f.ExifProfile != null || f.XmpProfile != null || f.IptcProfile != null);
    }
}
