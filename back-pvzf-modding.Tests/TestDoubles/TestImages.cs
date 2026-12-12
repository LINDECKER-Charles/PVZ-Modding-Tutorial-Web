using System.Buffers.Binary;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Png.Chunks;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.Metadata.Profiles.Iptc;
using SixLabors.ImageSharp.Metadata.Profiles.Xmp;
using SixLabors.ImageSharp.PixelFormats;

namespace BoilerplateJWT.Tests.TestDoubles
{
    /// <summary>
    /// Images réelles, décodables par ImageSharp, pour les tests d'envoi : l'envoi lit désormais
    /// l'en-tête et réencode les images porteuses de métadonnées, un simple préfixe de signature ne
    /// suffit plus.
    /// </summary>
    public static class TestImages
    {
        public static readonly string[] Extensions = [".png", ".jpg", ".gif", ".webp"];

        /// <summary>PNG 1 × 1 px sans métadonnée.</summary>
        public static byte[] MinimalPng() => Encode(".png", 1, 1);

        /// <summary>Image sans métadonnée, encodée dans le format de <paramref name="extension"/>.</summary>
        public static byte[] Encode(string extension, int width = 8, int height = 8)
        {
            using Image<Rgba32> image = Filled(width, height);
            return Save(image, extension);
        }

        /// <summary>
        /// Image porteuse de métadonnées privées : EXIF (position GPS, auteur, orientation), XMP,
        /// IPTC, texte PNG ou commentaire GIF selon le format, chacun contenant
        /// <paramref name="sentinel"/> en clair.
        /// </summary>
        public static byte[] WithPrivateMetadata(
            string extension, string sentinel, int width = 40, int height = 20, ushort orientation = 1)
        {
            using Image<Rgba32> image = Filled(width, height);

            ExifProfile exif = new();
            exif.SetValue(ExifTag.GPSLatitudeRef, "N");
            exif.SetValue(ExifTag.GPSLatitude, [new Rational(48, 1), new Rational(51, 1), new Rational(24, 1)]);
            exif.SetValue(ExifTag.GPSLongitudeRef, "E");
            exif.SetValue(ExifTag.GPSLongitude, [new Rational(2, 1), new Rational(21, 1), new Rational(3, 1)]);
            exif.SetValue(ExifTag.Artist, sentinel);
            exif.SetValue(ExifTag.Orientation, orientation);
            image.Metadata.ExifProfile = exif;
            image.Metadata.XmpProfile = new XmpProfile(Encoding.UTF8.GetBytes(
                "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
                "<rdf:Description xmlns:dc=\"http://purl.org/dc/elements/1.1/\">" +
                $"<dc:creator>{sentinel}</dc:creator></rdf:Description></rdf:RDF></x:xmpmeta>"));
            IptcProfile iptc = new();
            iptc.SetValue(IptcTag.Byline, sentinel);
            image.Metadata.IptcProfile = iptc;
            image.Metadata.GetPngMetadata().TextData.Add(new PngTextData("Author", sentinel, string.Empty, string.Empty));
            image.Metadata.GetGifMetadata().Comments.Add(sentinel);

            return Save(image, extension);
        }

        /// <summary>GIF animé de <paramref name="frames"/> trames, avec un commentaire facultatif.</summary>
        public static byte[] AnimatedGif(int frames, string? comment = null)
        {
            using Image<Rgba32> image = Filled(16, 16, new Rgba32(200, 30, 30));
            for (int i = 1; i < frames; i++)
            {
                using Image<Rgba32> frame = Filled(16, 16, new Rgba32((byte)(30 * i), 120, 200));
                image.Frames.AddFrame(frame.Frames.RootFrame);
            }
            if (comment != null)
                image.Metadata.GetGifMetadata().Comments.Add(comment);
            return Save(image, ".gif");
        }

        /// <summary>
        /// PNG valide (CRC compris) réduit à IHDR + IDAT vide + IEND : l'en-tête annonce
        /// <paramref name="width"/> × <paramref name="height"/> px pour quelques dizaines d'octets,
        /// le profil d'une bombe de décompression.
        /// </summary>
        public static byte[] PngHeaderOnly(int width, int height)
        {
            using MemoryStream png = new();
            png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

            byte[] ihdr = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0), width);
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
            ihdr[8] = 8;  // profondeur
            ihdr[9] = 6;  // RGBA
            WriteChunk(png, "IHDR", ihdr);
            WriteChunk(png, "IDAT", [0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01]);
            WriteChunk(png, "IEND", []);
            return png.ToArray();
        }

        /// <summary>Vrai si <paramref name="sentinel"/> figure en clair (UTF-8/ASCII) dans <paramref name="bytes"/>.</summary>
        public static bool ContainsText(byte[] bytes, string sentinel) =>
            bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(sentinel)) >= 0;

        public static IImageEncoder EncoderFor(string extension) => extension switch
        {
            ".png" => new PngEncoder(),
            ".jpg" or ".jpeg" => new JpegEncoder { Quality = 90 },
            ".gif" => new GifEncoder(),
            ".webp" => new WebpEncoder(),
            _ => throw new ArgumentOutOfRangeException(nameof(extension), extension, null),
        };

        public static string MimeFor(string extension) => extension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => throw new ArgumentOutOfRangeException(nameof(extension), extension, null),
        };

        private static Image<Rgba32> Filled(int width, int height, Rgba32? color = null)
        {
            Image<Rgba32> image = new(width, height);
            Rgba32 fill = color ?? new Rgba32(40, 160, 90);
            image.ProcessPixelRows(rows =>
            {
                for (int y = 0; y < rows.Height; y++)
                    rows.GetRowSpan(y).Fill(fill);
            });
            return image;
        }

        private static byte[] Save(Image image, string extension)
        {
            using MemoryStream stream = new();
            image.Save(stream, EncoderFor(extension));
            return stream.ToArray();
        }

        private static void WriteChunk(Stream png, string type, byte[] data)
        {
            Span<byte> length = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
            png.Write(length);

            byte[] typeAndData = [.. Encoding.ASCII.GetBytes(type), .. data];
            png.Write(typeAndData);

            Span<byte> crc = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(typeAndData));
            png.Write(crc);
        }

        private static uint Crc32(byte[] bytes)
        {
            uint crc = 0xFFFFFFFF;
            foreach (byte b in bytes)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
            return ~crc;
        }
    }
}
