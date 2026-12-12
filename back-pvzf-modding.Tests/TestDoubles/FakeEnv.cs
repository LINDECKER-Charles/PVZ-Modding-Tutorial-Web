using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace BoilerplateJWT.Tests.TestDoubles
{
    /// <summary>
    /// Environnement d'hébergement minimal dont wwwroot et racine de contenu pointent sur un
    /// dossier temporaire de test. Aucun service testé ne dépend du nom d'environnement.
    /// </summary>
    public sealed class FakeEnv(string webRoot) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = webRoot;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = webRoot;
        public string EnvironmentName { get; set; } = "Development";
    }
}
