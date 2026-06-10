using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    /// <summary>
    /// Mapping centralisé chemin de stockage -> endpoint média gaté (feature 40), pour les deux
    /// schémas (par utilisateur et hérité). Aucune URL statique n'est jamais produite.
    /// </summary>
    public class MessageMediaPathTests
    {
        [Theory]
        // Nouveau schéma : uploads/users/{ownerId}/messages/{convId}/{file}
        [InlineData("uploads/users/5/messages/8/abc.webp", "api/messages/media/5/8/abc.webp")]
        [InlineData("/uploads/users/12/messages/3/x.png", "api/messages/media/12/3/x.png")]
        // Schéma hérité : uploads/messages/{convId}/{file}
        [InlineData("uploads/messages/8/abc.webp", "api/messages/media/8/abc.webp")]
        public void ToGatedUrlPath_MapsBothSchemes(string input, string expected)
        {
            Assert.Equal(expected, MessageMediaPath.ToGatedUrlPath(input));
        }

        [Theory]
        [InlineData("uploads/forum-media/x.png")]      // pas un média de message
        [InlineData("uploads/users/5/avatar/x.webp")]  // catégorie non-message
        [InlineData("uploads/users/5/messages")]        // segments insuffisants
        [InlineData(null)]
        [InlineData("")]
        public void ToGatedUrlPath_ReturnsNull_ForNonMessageOrInvalid(string? input)
        {
            Assert.Null(MessageMediaPath.ToGatedUrlPath(input));
        }
    }
}
