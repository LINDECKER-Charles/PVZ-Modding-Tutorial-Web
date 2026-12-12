using System.ComponentModel;
using System.Text;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp.Resources
{
    /// <summary>
    /// Ressources documentaires du serveur MCP, générées depuis les constantes de validation du site
    /// (<see cref="TutorialContent"/>, <see cref="McpScopes"/>) : elles ne peuvent pas diverger des règles réelles.
    /// Statiques et sans donnée membre : non soumises à scope.
    /// </summary>
    [McpServerResourceType]
    public sealed class McpDocsResources
    {
        public const string LessonBlocksUri = "pvzf://docs/lesson-blocks";
        public const string MarkdownUri = "pvzf://docs/markdown";
        public const string ScopesUri = "pvzf://docs/scopes";

        [McpServerResource(UriTemplate = LessonBlocksUri, Name = "lesson-blocks", Title = "Lesson content blocks", MimeType = "text/markdown")]
        [Description("Schema and validation rules of lesson content blocks (types, required fields, limits, allowed values).")]
        public static string LessonBlocks()
        {
            StringBuilder sb = new();
            sb.AppendLine("# Lesson content blocks");
            sb.AppendLine();
            sb.AppendLine("A lesson is an ordered list of blocks (array order = display order). Only the fields of the chosen `type` are read.");
            sb.AppendLine();
            sb.AppendLine("## Limits");
            sb.AppendLine($"- Lesson title: {TutorialContent.TitleMinLength}-{TutorialContent.LessonTitleMaxLength} characters; summary: max {TutorialContent.LessonSummaryMaxLength}.");
            sb.AppendLine($"- Module title: {TutorialContent.TitleMinLength}-{TutorialContent.ModuleTitleMaxLength} characters; summary: max {TutorialContent.ModuleSummaryMaxLength}.");
            sb.AppendLine($"- 1 to {TutorialContent.MaxBlocksPerLesson} blocks per lesson; total text (markdown + code) max {TutorialContent.BodyMaxLength} characters.");
            sb.AppendLine($"- Difficulty: {TutorialContent.MinDifficulty} (beginner) to {TutorialContent.MaxDifficulty} (advanced), optional.");
            sb.AppendLine();
            sb.AppendLine("## Types");
            sb.AppendLine("- `markdown`: `markdown` (non-empty). See pvzf://docs/markdown.");
            sb.AppendLine($"- `code`: `code` (non-empty), `language` (default `{TutorialContent.DefaultCodeLanguage}`), optional `fileName`.");
            sb.AppendLine($"  Allowed languages: {string.Join(", ", TutorialContent.AllowedCodeLanguages.Order(StringComparer.Ordinal))}.");
            sb.AppendLine("- `video`: `videoProvider` (`youtube` | `vimeo`), `videoUrl`, `videoTitle` (required, accessibility).");
            sb.AppendLine("- `callout`: `calloutVariant`, `markdown` (non-empty), optional `heading`.");
            sb.AppendLine($"  Variants: {string.Join(", ", TutorialContent.AllowedCalloutVariants.Order(StringComparer.Ordinal))}.");
            sb.AppendLine($"- `image`: `images` with exactly 1 item; `gallery`: 1-{TutorialContent.MaxGalleryImages} items.");
            sb.AppendLine($"  Item: `url`, `alt` (REQUIRED, max {TutorialContent.MediaAltMaxLength}), optional `caption` (max {TutorialContent.MediaCaptionMaxLength}), `srcset`, `width`, `height` (copy them from media_upload_image).");
            sb.AppendLine($"- `compare` (before/after slider): `compare` = {{ `beforeUrl`, `afterUrl`, `beforeAlt` and `afterAlt` (REQUIRED), optional `beforeLabel`/`afterLabel` (max {TutorialContent.CompareLabelMaxLength}) }}.");
            sb.AppendLine();
            sb.AppendLine("## Media URLs");
            sb.AppendLine("Use the `url` returned by media_upload_image (self-hosted, `uploads/users/{id}/lesson/...`), or an https URL on:");
            sb.AppendLine(string.Join(", ", TutorialContent.AllowedMediaHosts.Order(StringComparer.Ordinal)) + ". Any other URL is rejected.");
            return sb.ToString();
        }

        [McpServerResource(UriTemplate = MarkdownUri, Name = "markdown", Title = "Markdown conventions", MimeType = "text/markdown")]
        [Description("Markdown dialect and editorial conventions used by lessons and forum topics.")]
        public static string Markdown() =>
            """
            # Markdown conventions

            - Dialect: CommonMark (markdown-it) with GitHub-style autolinks. Raw HTML is NOT rendered (escaped as text),
              and the output is sanitized: never rely on HTML tags, inline styles or scripts.
            - Single line breaks are ignored: separate paragraphs with a blank line.
            - Fenced code blocks (```lang) are highlighted for: csharp, cpp, c, lua, python, javascript, typescript, json,
              markup, xml, bash, glsl, hlsl. In lessons prefer a dedicated `code` block (file name, copy button).
            - Images: `![alt text](url)` with a meaningful alt text; in lessons prefer `image`/`gallery` blocks.
              Self-hosted media URLs are relative (`uploads/...`).
            - Links: `javascript:` and other unsafe schemes are stripped; external links open in a new tab.
            - Headings: start at `##` inside a lesson block (the lesson title is the page `h1`).
            - Write in the language of the module or topic; one module (and each of its lessons) has exactly one language.
              To translate a module, duplicate it (tutorial_duplicate_module with targetLanguage), then rewrite the copy.
            - New content is a draft: it stays invisible to members until published by an administrator.
            """;

        [McpServerResource(UriTemplate = ScopesUri, Name = "scopes", Title = "Access scopes", MimeType = "text/markdown")]
        [Description("Catalog of MCP access scopes (domain x action) and what they allow.")]
        public static string Scopes()
        {
            StringBuilder sb = new();
            sb.AppendLine("# Access scopes");
            sb.AppendLine();
            sb.AppendLine("| Scope | Write | Minimum site role |");
            sb.AppendLine("|---|---|---|");
            foreach (McpScopeDefinition scope in McpScopes.All)
                sb.AppendLine($"| `{scope.Name}` | {(scope.IsWrite ? "yes" : "no")} | {scope.MinRole} |");
            sb.AppendLine();
            sb.AppendLine("Effective scopes = granted scopes, capped by the token owner's CURRENT role (the token stops working if " +
                          "the owner is no longer an administrator), minus write scopes for read-only tokens. Call mcp_whoami.");
            return sb.ToString();
        }
    }
}
