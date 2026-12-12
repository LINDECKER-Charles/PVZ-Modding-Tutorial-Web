using System.Formats.Tar;
using System.IO.Compression;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;

namespace BoilerplateJWT.Infrastructure.Services.External.Backup
{
    /// <summary>
    /// Archive tar.gz (PAX) des médias uploadés, écrite en flux. Les entrées sont préfixées
    /// <c>uploads/</c> : <c>tar -xzf … -C /app/wwwroot</c> restaure l'arborescence telle quelle.
    /// Les liens symboliques sont ignorés (rien ne doit sortir du dossier des médias).
    /// </summary>
    internal static class MediaArchiveWriter
    {
        public const string EntryRoot = "uploads";

        private const UnixFileMode DirectoryMode =
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
            | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

        public static async Task<BackupArchiveStats> WriteAsync(string uploadsRoot, Stream sink, CancellationToken ct)
        {
            long bytes = 0;
            int files = 0;

            await using (GZipStream gzip = new(sink, CompressionLevel.Optimal, leaveOpen: true))
            await using (TarWriter tar = new(gzip, TarEntryFormat.Pax, leaveOpen: true))
            {
                // Entrée du dossier racine d'abord : une archive sans média reste un tar valide.
                await tar.WriteEntryAsync(new PaxTarEntry(TarEntryType.Directory, EntryRoot + "/")
                {
                    Mode = DirectoryMode,
                }, ct);

                DirectoryInfo root = new(uploadsRoot);
                if (root.Exists)
                {
                    EnumerationOptions options = new()
                    {
                        RecurseSubdirectories = true,
                        AttributesToSkip = FileAttributes.ReparsePoint,
                        IgnoreInaccessible = false,
                    };
                    IEnumerable<FileInfo> ordered = root
                        .EnumerateFiles("*", options)
                        .OrderBy(f => f.FullName, StringComparer.Ordinal);

                    foreach (FileInfo file in ordered)
                    {
                        ct.ThrowIfCancellationRequested();
                        string relative = Path.GetRelativePath(root.FullName, file.FullName)
                            .Replace(Path.DirectorySeparatorChar, '/');
                        try
                        {
                            await tar.WriteEntryAsync(file.FullName, $"{EntryRoot}/{relative}", ct);
                        }
                        catch (FileNotFoundException)
                        {
                            // Supprimé entre l'énumération et la lecture : rien à archiver.
                            continue;
                        }
                        bytes += file.Length;
                        files++;
                    }
                }
            }

            return new BackupArchiveStats(bytes, files);
        }
    }
}
