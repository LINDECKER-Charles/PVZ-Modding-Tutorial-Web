using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;

namespace BoilerplateJWT.Tests.Controllers.Tutorial
{
    internal static class LessonDetailFactory
    {
        private static UserPreview Author() => new(1, "author", "author", null, Roles.Moddeur, null);

        public static LessonDetail Empty() => new(
            1, "slug", 1, "module", "Title", "summary", "body", 0, 5, 1, ContentStatus.Published,
            "en", Author(), DateTime.UtcNow, null, null, null, null, 0,
            new List<ContentBlockDto>(), null, new List<TranslationLink>());
    }

    internal static class ModuleDetailFactory
    {
        private static UserPreview Author() => new(1, "author", "author", null, Roles.Moddeur, null);

        public static ModuleDetail Empty() => new(
            1, "slug", "Title", "summary", 0, "en", ContentStatus.Published, Author(),
            DateTime.UtcNow, null, new List<LessonListItem>(), null, new List<TranslationLink>(),
            new List<string>());
    }
}
