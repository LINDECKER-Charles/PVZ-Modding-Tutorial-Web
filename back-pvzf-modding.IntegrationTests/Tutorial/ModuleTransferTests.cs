using System.IO.Compression;
using System.Text.Json;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Tutorial;

/// <summary>
/// Export / import de modules sur Postgres : aller-retour vers une base vierge, réimport sur la
/// même base (suppression puis réinsertion de slugs UNIQUES dans un seul SaveChanges, suffixes du
/// mode create) et atomicité réelle d'un import en échec — la transaction EF est un no-op en
/// InMemory, qui n'applique de surcroît aucun index unique.
/// </summary>
public sealed class ModuleTransferTests : DatabaseTest, IDisposable
{
    private const string ForeignKeyViolation = "23503";

    private static readonly JsonSerializerOptions ArchiveJson = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly TempWebHostEnvironment _web = new();

    public void Dispose() => _web.Dispose();

    [Fact]
    public async Task Export_then_import_into_a_fresh_database_recreates_module_lessons_and_blocks()
    {
        User author = await Seed.UserAsync(Db, Roles.Moddeur);
        Module source = await SeedModuleAsync(author, "fr", ContentStatus.Published);
        byte[] archive = await ExportAsync(Db, author, source);

        await using TestDatabase target = await PostgresServer.CreateMigratedDatabaseAsync();
        await using AppDbContext targetDb = target.CreateContext();
        User importer = await Seed.UserAsync(targetDb, Roles.Moddeur);

        ImportReport report = await ImportAsync(targetDb, importer, archive, "export.zip", "upsert");

        ModuleImportResult result = Assert.Single(report.Modules);
        Assert.Equal(("created", source.Slug, 2, 2), (result.Action, result.Slug, result.Lessons, result.Blocks));

        await using AppDbContext read = target.CreateContext();
        Module imported = await read.Modules
            .Include(m => m.Lessons).ThenInclude(l => l.ContentBlocks)
            .SingleAsync();
        Assert.Equal((source.Slug, source.Title, "fr", ContentStatus.Published, importer.Id),
            (imported.Slug, imported.Title, imported.Language, imported.Status, imported.AuthorId));

        List<Lesson> lessons = imported.Lessons.OrderBy(l => l.Order).ToList();
        Assert.Equal(source.Lessons.OrderBy(l => l.Order).Select(l => (l.Slug, l.Status)), lessons.Select(l => (l.Slug, l.Status)));
        Assert.All(lessons, l => Assert.Equal("fr", l.Language));
        List<ContentBlock> blocks = lessons[0].ContentBlocks.OrderBy(b => b.Order).ToList();
        Assert.Equal(
            [(ContentBlockType.Markdown, "# Titre", (string?)null), (ContentBlockType.Code, null, "csharp")],
            blocks.Select(b => (b.Type, b.Markdown, b.Language)));
    }

    [Fact]
    public async Task Reimport_in_upsert_mode_revises_lessons_in_place_and_keeps_their_history()
    {
        User author = await Seed.UserAsync(Db, Roles.Moddeur);
        Module module = await SeedModuleAsync(author, "en", ContentStatus.Draft);
        byte[] archive = await ExportAsync(Db, author, module);
        int[] originalIds = module.Lessons.Select(l => l.Id).ToArray();

        await using (AppDbContext edit = NewContext())
        {
            await edit.Modules.Where(m => m.Id == module.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.Title, "Titre local"));
        }

        for (int pass = 0; pass < 2; pass++)
        {
            await using AppDbContext db = NewContext();
            ImportReport report = await ImportAsync(db, author, archive, "export.zip", "upsert");
            Assert.Equal("updated", Assert.Single(report.Modules).Action);
        }

        await using AppDbContext read = NewContext();
        Module after = await read.Modules.Include(m => m.Lessons).SingleAsync();
        Assert.Equal(module.Title, after.Title);
        Assert.Equal(
            module.Lessons.Select(l => l.Slug).Order(),
            after.Lessons.Select(l => l.Slug).Order());
        // Révision en place, comme l'éditeur : mêmes Id et auteur, état antérieur versionné.
        Assert.Equal(originalIds.Order(), after.Lessons.Select(l => l.Id).Order());
        Assert.All(after.Lessons, l => Assert.Equal(author.Id, l.AuthorId));
        Assert.Equal(2, await read.ContentBlocks.CountAsync());
        Assert.Equal(2 * originalIds.Length, await read.LessonVersions.CountAsync(v => originalIds.Contains(v.LessonId)));
    }

    [Fact]
    public async Task Reimport_in_create_mode_suffixes_module_and_lesson_slugs()
    {
        User author = await Seed.UserAsync(Db, Roles.Moddeur);
        Module module = await SeedModuleAsync(author, "en", ContentStatus.Draft);
        byte[] archive = await ExportAsync(Db, author, module);

        ImportReport report = await ImportAsync(NewContext(), author, archive, "export.zip", "create");

        ModuleImportResult result = Assert.Single(report.Modules);
        Assert.Equal(("created", $"{module.Slug}-2"), (result.Action, result.Slug));
        Assert.Equal(3, report.Warnings.Count); // module + deux mini-cours suffixés

        await using AppDbContext read = NewContext();
        Assert.Equal(2, await read.Modules.CountAsync());
        Module copy = await read.Modules.Include(m => m.Lessons).SingleAsync(m => m.Slug == result.Slug);
        Assert.Equal(
            module.Lessons.Select(l => $"{l.Slug}-2").Order(),
            copy.Lessons.Select(l => l.Slug).Order());
    }

    [Fact]
    public async Task Import_of_a_slug_already_used_in_another_language_creates_a_new_module()
    {
        User author = await Seed.UserAsync(Db, Roles.Moddeur);
        Module french = await Seed.ModuleAsync(Db, author, ContentStatus.Published, "fr", title: "Module français");
        byte[] archive = JsonArchive(Node(french.Slug, "en", Lesson(Seed.Unique("lesson"))));

        ServiceResult<ImportReport> result = await Transfer(NewContext())
            .ImportAsync(author.Id, author.Role, new MemoryStream(archive), "module.json", "upsert");

        // Indépendant du correctif (suffixe ou identité slug + langue) : import réussi, module
        // français intact, un module anglais de plus.
        Assert.True(result.Success, result.Message);
        ModuleImportResult imported = Assert.Single(result.Data!.Modules);
        Assert.Equal("created", imported.Action);
        await using AppDbContext read = NewContext();
        Module untouched = await read.Modules.SingleAsync(m => m.Id == french.Id);
        Assert.Equal(("Module français", "fr"), (untouched.Title, untouched.Language));
        Assert.Equal("en", (await read.Modules.SingleAsync(m => m.Id != french.Id)).Language);
    }

    [Fact]
    public async Task Import_of_the_same_slugs_twice_in_one_archive_suffixes_the_second_module_and_its_lessons()
    {
        User author = await Seed.UserAsync(Db, Roles.Moddeur);
        string module = Seed.Unique("module");
        string lesson = Seed.Unique("lesson");
        byte[] archive = JsonArchive(Node(module, "fr", Lesson(lesson)), Node(module, "en", Lesson(lesson)));

        ServiceResult<ImportReport> result = await Transfer(NewContext())
            .ImportAsync(author.Id, author.Role, new MemoryStream(archive), "module.json", "upsert");

        // Slugs encore non persistés (un seul SaveChanges) : sans réservation, le second module et
        // sa leçon violaient IX_Modules_Slug / IX_Lessons_Slug (500).
        Assert.True(result.Success, result.Message);
        Assert.Equal(
            [("created", module), ("created", $"{module}-2")],
            result.Data!.Modules.Select(m => (m.Action, m.Slug)));
        await using AppDbContext read = NewContext();
        Assert.Equal([lesson, $"{lesson}-2"], (await read.Lessons.Select(l => l.Slug).ToListAsync()).Order());
    }

    [Fact]
    public async Task A_failing_import_leaves_neither_rows_nor_media_behind()
    {
        User author = await Seed.UserAsync(Db, Roles.Moddeur);
        Module existing = await SeedModuleAsync(author, "fr", ContentStatus.Published);
        int[] existingLessonIds = existing.Lessons.Select(l => l.Id).Order().ToArray();

        // Upsert du module existant (titre, mini-cours remplacés, média importé) par un compte
        // supprimé dont le jeton reste valide : les mini-cours recréés violent la clé étrangère
        // de leur auteur au SaveChanges final, après l'écriture du média.
        string imagesJson = JsonSerializer.Serialize(new[] { new { url = "/uploads/lesson-media/pixel.png", alt = "pixel" } });
        byte[] archive = ZipArchiveOf(
            Export(
                Node(existing.Slug, "fr", Lesson(Seed.Unique("lesson"), new BlockNode("Image", 0, ImagesJson: imagesJson))) with
                {
                    Title = "Titre écrasé",
                }),
            ("pixel.png", MinimalPng()));

        RecordingUploads uploads = new(new FileUploadService(_web, new ImageDecodeGuard()));
        DbUpdateException failure = await Assert.ThrowsAsync<DbUpdateException>(() =>
            Transfer(NewContext(), uploads).ImportAsync(int.MaxValue, Roles.Admin, new MemoryStream(archive), "import.zip", "upsert"));
        Assert.Equal(ForeignKeyViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);

        await using AppDbContext read = NewContext();
        Module after = await read.Modules.Include(m => m.Lessons).SingleAsync();
        Assert.Equal((existing.Id, existing.Title), (after.Id, after.Title));
        Assert.Equal(existingLessonIds, after.Lessons.Select(l => l.Id).Order());
        Assert.Equal(2, await read.Lessons.CountAsync());
        Assert.Equal(2, await read.ContentBlocks.CountAsync());
        string written = Assert.Single(uploads.Uploaded);
        Assert.Equal([written], uploads.Deleted); // média réellement écrit, puis supprimé au rollback
        Assert.Empty(_web.Files());
    }

    // --------------------------------------------------------------------------------------

    private ModuleTransferService Transfer(AppDbContext db, IFileUploadService? uploads = null)
    {
        IFileUploadService upload = uploads ?? new FileUploadService(_web, new ImageDecodeGuard());
        NoOpImageProcessing imaging = new();
        return new ModuleTransferService(
            new ModuleExportService(db, _web, NoOpAuditLogger.Instance),
            new ModuleImportService(db, upload, imaging, new LessonVersioningService(db, NoOpAuditLogger.Instance), NoOpAuditLogger.Instance),
            new ModuleDuplicationService(db, new SlugService(db), upload, imaging, _web, NoOpAuditLogger.Instance));
    }

    /// <summary>Module de l'auteur : mini-cours publié (bloc markdown + bloc code) puis mini-cours brouillon.</summary>
    private async Task<Module> SeedModuleAsync(User author, string language, ContentStatus status)
    {
        Module module = await Seed.ModuleAsync(Db, author, status, language, title: "Prise en main");
        Lesson intro = await Seed.LessonAsync(Db, module, author, ContentStatus.Published, title: "Intro", order: 0);
        await Seed.LessonAsync(Db, module, author, ContentStatus.Draft, title: "Suite", order: 1);
        Db.ContentBlocks.AddRange(
            new ContentBlock { LessonId = intro.Id, Order = 0, Type = ContentBlockType.Markdown, Markdown = "# Titre" },
            new ContentBlock { LessonId = intro.Id, Order = 1, Type = ContentBlockType.Code, Code = "var x = 1;", Language = "csharp" });
        await Db.SaveChangesAsync();
        return module;
    }

    private async Task<byte[]> ExportAsync(AppDbContext db, User actor, Module module)
    {
        ServiceResult<ModuleExportFile> result = await Transfer(db).ExportAsync(actor.Id, actor.Role, module.Id);
        Assert.True(result.Success, result.Message);
        return result.Data!.Bytes;
    }

    private async Task<ImportReport> ImportAsync(AppDbContext db, User actor, byte[] archive, string fileName, string mode)
    {
        ServiceResult<ImportReport> result = await Transfer(db)
            .ImportAsync(actor.Id, actor.Role, new MemoryStream(archive), fileName, mode);
        Assert.True(result.Success, result.Message);
        return result.Data!;
    }

    private static ModuleExport Export(params ModuleNode[] modules) =>
        new(ModuleTransferService.SchemaVersion, new ExportMetadata(DateTime.UtcNow, null, null), modules);

    private static ModuleNode Node(string slug, string language, params LessonNode[] lessons) =>
        new(slug, $"Module {slug}", null, 0, nameof(ContentStatus.Draft), language, lessons);

    private static LessonNode Lesson(string slug, params BlockNode[] blocks) =>
        new(slug, $"Leçon {slug}", null, string.Empty, 0, nameof(ContentStatus.Draft), null, null,
            blocks.Length == 0 ? [new BlockNode("Markdown", 0, Markdown: "corps")] : blocks, "en");

    private static byte[] JsonArchive(params ModuleNode[] modules) =>
        JsonSerializer.SerializeToUtf8Bytes(Export(modules), ArchiveJson);

    private static byte[] ZipArchiveOf(ModuleExport export, params (string Name, byte[] Content)[] media)
    {
        using MemoryStream buffer = new();
        using (ZipArchive zip = new(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (Stream json = zip.CreateEntry("module.json").Open())
                JsonSerializer.Serialize(json, export, ArchiveJson);
            foreach ((string name, byte[] content) in media)
            {
                using Stream entry = zip.CreateEntry($"media/{name}").Open();
                entry.Write(content);
            }
        }
        return buffer.ToArray();
    }

    /// <summary>Stockage réel des médias, chemins écrits et supprimés relevés.</summary>
    private sealed class RecordingUploads(IFileUploadService inner) : IFileUploadService
    {
        public List<string> Uploaded { get; } = [];

        public List<string> Deleted { get; } = [];

        public async Task<string> UploadAsync(
            Microsoft.AspNetCore.Http.IFormFile file, string targetFolder, string[] allowedExtensions, long maxSizeBytes, string? fileName = null)
        {
            string path = await inner.UploadAsync(file, targetFolder, allowedExtensions, maxSizeBytes, fileName);
            Uploaded.Add(path);
            return path;
        }

        public Task DeleteAsync(string relativePath) => inner.DeleteAsync(relativePath);

        public async Task DeleteWithDerivativesAsync(string relativePath)
        {
            Deleted.Add(relativePath);
            await inner.DeleteWithDerivativesAsync(relativePath);
        }

        public Task<string?> MoveWithDerivativesAsync(string sourceRelative, string destFolder) =>
            inner.MoveWithDerivativesAsync(sourceRelative, destFolder);
    }

    /// <summary>PNG 1×1 valide (signature reconnue par FileUploadService).</summary>
    private static byte[] MinimalPng() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");
}
