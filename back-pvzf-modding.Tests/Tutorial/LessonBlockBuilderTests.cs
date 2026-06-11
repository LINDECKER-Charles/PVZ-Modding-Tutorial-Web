using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Tests purs (sans DB) de <see cref="LessonBlockBuilder"/> : validation des métadonnées,
    /// construction/validation des blocs et projections DTO &lt;-&gt; entité.
    /// </summary>
    public sealed class LessonBlockBuilderTests
    {
        private const string AllowedUploadUrl = "uploads/lesson-media/abc.png";

        // ----------------------------- ValidateLessonMeta -----------------------------

        [Fact]
        public void ValidateLessonMeta_TitleTooShort_Fails()
        {
            string? error = LessonBlockBuilder.ValidateLessonMeta("ab", null, out _);
            Assert.NotNull(error);
        }

        [Fact]
        public void ValidateLessonMeta_TitleTooLong_Fails()
        {
            string title = new('a', TutorialContent.LessonTitleMaxLength + 1);
            Assert.NotNull(LessonBlockBuilder.ValidateLessonMeta(title, null, out _));
        }

        [Fact]
        public void ValidateLessonMeta_SummaryTooLong_Fails()
        {
            string summary = new('s', TutorialContent.LessonSummaryMaxLength + 1);
            Assert.NotNull(LessonBlockBuilder.ValidateLessonMeta("Titre valide", summary, out _));
        }

        [Fact]
        public void ValidateLessonMeta_BlankSummary_NormalizedToNull()
        {
            string? error = LessonBlockBuilder.ValidateLessonMeta("Titre valide", "   ", out string? summary);
            Assert.Null(error);
            Assert.Null(summary);
        }

        [Fact]
        public void ValidateLessonMeta_Valid_TrimsSummary()
        {
            string? error = LessonBlockBuilder.ValidateLessonMeta("Titre valide", "  résumé  ", out string? summary);
            Assert.Null(error);
            Assert.Equal("résumé", summary);
        }

        // ----------------------------- ValidateDifficulty -----------------------------

        [Theory]
        [InlineData(null)]
        [InlineData(TutorialContent.MinDifficulty)]
        [InlineData(TutorialContent.MaxDifficulty)]
        public void ValidateDifficulty_NullOrInRange_Ok(int? difficulty)
        {
            Assert.Null(LessonBlockBuilder.ValidateDifficulty(difficulty));
        }

        [Theory]
        [InlineData(TutorialContent.MinDifficulty - 1)]
        [InlineData(TutorialContent.MaxDifficulty + 1)]
        public void ValidateDifficulty_OutOfRange_Fails(int difficulty)
        {
            Assert.NotNull(LessonBlockBuilder.ValidateDifficulty(difficulty));
        }

        // ----------------------------- BuildBlocks : fallback legacy -----------------------------

        [Fact]
        public void BuildBlocks_NoInputs_EmptyLegacyBody_Fails()
        {
            string? error = LessonBlockBuilder.BuildBlocks(null, "   ", out _, out _);
            Assert.NotNull(error);
        }

        [Fact]
        public void BuildBlocks_NoInputs_LegacyBody_ProducesSingleMarkdownBlock()
        {
            string? error = LessonBlockBuilder.BuildBlocks(null, "  corps  ",
                out List<ContentBlock> blocks, out string bodyText);

            Assert.Null(error);
            ContentBlock block = Assert.Single(blocks);
            Assert.Equal(ContentBlockType.Markdown, block.Type);
            Assert.Equal("corps", block.Markdown);
            Assert.Equal("corps", bodyText);
        }

        // ----------------------------- BuildBlocks : bornes -----------------------------

        [Fact]
        public void BuildBlocks_EmptyList_Fails()
        {
            Assert.NotNull(LessonBlockBuilder.BuildBlocks(new List<ContentBlockInput>(), null, out _, out _));
        }

        [Fact]
        public void BuildBlocks_TooManyBlocks_Fails()
        {
            List<ContentBlockInput> inputs = Enumerable.Range(0, TutorialContent.MaxBlocksPerLesson + 1)
                .Select(i => new ContentBlockInput(0, i, ContentBlockType.Markdown, Markdown: "x"))
                .ToList();

            Assert.NotNull(LessonBlockBuilder.BuildBlocks(inputs, null, out _, out _));
        }

        // ----------------------------- BuildBlocks : par type -----------------------------

        [Fact]
        public void BuildBlocks_MarkdownBlock_Empty_Fails()
        {
            List<ContentBlockInput> inputs = new() { new(0, 0, ContentBlockType.Markdown, Markdown: "   ") };
            Assert.NotNull(LessonBlockBuilder.BuildBlocks(inputs, null, out _, out _));
        }

        [Fact]
        public void BuildBlocks_CodeBlock_EmptyCode_Fails()
        {
            List<ContentBlockInput> inputs = new() { new(0, 0, ContentBlockType.Code, Code: "") };
            Assert.NotNull(LessonBlockBuilder.BuildBlocks(inputs, null, out _, out _));
        }

        [Fact]
        public void BuildBlocks_CodeBlock_UnknownLanguage_Fails()
        {
            List<ContentBlockInput> inputs = new() { new(0, 0, ContentBlockType.Code, Code: "x", Language: "brainfuck") };
            Assert.NotNull(LessonBlockBuilder.BuildBlocks(inputs, null, out _, out _));
        }

        [Fact]
        public void BuildBlocks_CodeBlock_NoLanguage_FallsBackToDefault_AndNormalizesCase()
        {
            List<ContentBlockInput> inputs = new()
            {
                new(0, 0, ContentBlockType.Code, Code: "a"),
                new(0, 1, ContentBlockType.Code, Code: "b", Language: "  CSharp ", FileName: "  Main.cs ")
            };

            string? error = LessonBlockBuilder.BuildBlocks(inputs, null, out List<ContentBlock> blocks, out _);

            Assert.Null(error);
            Assert.Equal(TutorialContent.DefaultCodeLanguage, blocks[0].Language);
            Assert.Equal("csharp", blocks[1].Language);
            Assert.Equal("Main.cs", blocks[1].FileName);
        }

        [Fact]
        public void BuildBlocks_VideoBlock_MissingProvider_Fails()
        {
            List<ContentBlockInput> inputs = new() { new(0, 0, ContentBlockType.Video, VideoUrl: "https://youtu.be/x", VideoTitle: "t") };
            Assert.NotNull(LessonBlockBuilder.BuildBlocks(inputs, null, out _, out _));
        }

        [Fact]
        public void BuildBlocks_VideoBlock_MissingTitle_Fails()
        {
            List<ContentBlockInput> inputs = new()
            {
                new(0, 0, ContentBlockType.Video, VideoProvider: VideoProvider.Youtube, VideoUrl: "https://youtu.be/x", VideoTitle: "  ")
            };
            Assert.NotNull(LessonBlockBuilder.BuildBlocks(inputs, null, out _, out _));
        }

        [Fact]
        public void BuildBlocks_CalloutBlock_UnknownVariant_Fails()
        {
            List<ContentBlockInput> inputs = new() { new(0, 0, ContentBlockType.Callout, Markdown: "x", CalloutVariant: "shiny") };
            Assert.NotNull(LessonBlockBuilder.BuildBlocks(inputs, null, out _, out _));
        }

        [Fact]
        public void BuildBlocks_CalloutBlock_Valid_NormalizesVariant()
        {
            List<ContentBlockInput> inputs = new() { new(0, 0, ContentBlockType.Callout, Markdown: "Attention", CalloutVariant: " Warning ", Heading: "  Titre ") };

            string? error = LessonBlockBuilder.BuildBlocks(inputs, null, out List<ContentBlock> blocks, out string bodyText);

            Assert.Null(error);
            Assert.Equal("warning", blocks[0].CalloutVariant);
            Assert.Equal("Titre", blocks[0].Heading);
            Assert.Equal("Attention", bodyText);
        }

        [Fact]
        public void BuildBlocks_AggregatesBodyText_FromMarkdownCodeAndCallout()
        {
            List<ContentBlockInput> inputs = new()
            {
                new(0, 0, ContentBlockType.Markdown, Markdown: "intro"),
                new(0, 1, ContentBlockType.Code, Code: "code", Language: "lua"),
                new(0, 2, ContentBlockType.Callout, Markdown: "note", CalloutVariant: "note"),
                new(0, 3, ContentBlockType.Image, Images: new[] { new MediaImage(AllowedUploadUrl, null, "alt") })
            };

            string? error = LessonBlockBuilder.BuildBlocks(inputs, null, out List<ContentBlock> blocks, out string bodyText);

            Assert.Null(error);
            Assert.Equal(4, blocks.Count);
            Assert.Equal(new[] { 0, 1, 2, 3 }, blocks.Select(b => b.Order).ToArray());
            Assert.Equal("intro\n\ncode\n\nnote", bodyText); // l'image n'apporte pas de texte
        }

        [Fact]
        public void BuildBlocks_UnknownType_Fails()
        {
            List<ContentBlockInput> inputs = new() { new(0, 0, (ContentBlockType)999) };
            Assert.NotNull(LessonBlockBuilder.BuildBlocks(inputs, null, out _, out _));
        }

        // ----------------------------- Projections DTO <-> entité -----------------------------

        [Fact]
        public void ToBlockDto_FromBlockDto_RoundTripsCompareBlock()
        {
            List<ContentBlockInput> inputs = new()
            {
                new(0, 0, ContentBlockType.Compare,
                    Compare: new CompareMedia(AllowedUploadUrl, AllowedUploadUrl, "Avant", "Après", "alt avant", "alt après"))
            };
            Assert.Null(LessonBlockBuilder.BuildBlocks(inputs, null, out List<ContentBlock> blocks, out _));

            ContentBlockDto dto = LessonBlockBuilder.ToBlockDto(blocks[0]);
            ContentBlock restored = LessonBlockBuilder.FromBlockDto(dto, order: 5);

            Assert.Equal(5, restored.Order);
            Assert.Equal(AllowedUploadUrl, restored.CompareBeforeUrl);
            Assert.Equal("Après", restored.CompareAfterLabel);
            Assert.Equal("alt avant", restored.CompareBeforeAlt);
            Assert.Equal("alt après", restored.CompareAfterAlt);
        }

        [Fact]
        public void ToBlockDto_FromBlockDto_RoundTripsImagesJson()
        {
            List<ContentBlockInput> inputs = new()
            {
                new(0, 0, ContentBlockType.Image,
                    Images: new[] { new MediaImage(AllowedUploadUrl, " légende ", " alt ", "srcset-x", 800, 600) })
            };
            Assert.Null(LessonBlockBuilder.BuildBlocks(inputs, null, out List<ContentBlock> blocks, out _));

            ContentBlockDto dto = LessonBlockBuilder.ToBlockDto(blocks[0]);
            MediaImage image = Assert.Single(dto.Images!);
            Assert.Equal("légende", image.Caption); // normalisé au build
            Assert.Equal("alt", image.Alt);
            Assert.Equal(800, image.Width);

            ContentBlock restored = LessonBlockBuilder.FromBlockDto(dto, order: 0);
            Assert.Equal(blocks[0].ImagesJson, restored.ImagesJson);
        }

        [Fact]
        public void BodyTextFromBlocks_OrdersByOrder_AndSkipsNonText()
        {
            List<ContentBlock> blocks = new()
            {
                new ContentBlock { Order = 1, Type = ContentBlockType.Code, Code = "second" },
                new ContentBlock { Order = 0, Type = ContentBlockType.Markdown, Markdown = "premier" },
                new ContentBlock { Order = 2, Type = ContentBlockType.Video, VideoUrl = "https://youtu.be/x" }
            };

            Assert.Equal("premier\n\nsecond", LessonBlockBuilder.BodyTextFromBlocks(blocks));
        }

        // ----------------------------- TrimToNull -----------------------------

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void TrimToNull_BlankInputs_ReturnNull(string? value)
        {
            Assert.Null(LessonBlockBuilder.TrimToNull(value, 10));
        }

        [Fact]
        public void TrimToNull_TrimsAndTruncates()
        {
            Assert.Equal("abc", LessonBlockBuilder.TrimToNull("  abc  ", 10));
            Assert.Equal("abc", LessonBlockBuilder.TrimToNull("abcdef", 3));
        }
    }
}
