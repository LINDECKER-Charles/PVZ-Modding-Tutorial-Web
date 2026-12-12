using Xunit;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BoilerplateJWT.API_Layer.Dtos.Mcp;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace BoilerplateJWT.Tests.Mcp
{
    /// <summary>
    /// Hôte d'intégration sur le VRAI pipeline (Program.cs) : environnement « Testing » (ni migration
    /// ni Serilog), racine de contenu temporaire (aucun appsettings, médias et audit isolés), base
    /// EF InMemory. Sert à prouver ce qui n'a de sens qu'à travers le pipeline HTTP complet : refus du
    /// cookie de session, filtrage de tools/list, Origin, kill switch, débit.
    /// </summary>
    public sealed class McpApiFactory : WebApplicationFactory<Program>
    {
        public const string JwtKey = "mcp-integration-tests-signing-key-0123456789abcdef";
        public const string SiteOrigin = "http://site.test";

        private readonly string _root = Path.Combine(Path.GetTempPath(), $"pvzf-mcp-it-{Guid.NewGuid():N}");
        private readonly string _databaseName = $"mcp-it-{Guid.NewGuid():N}";
        private readonly IReadOnlyDictionary<string, string?> _settings;

        public McpApiFactory(IReadOnlyDictionary<string, string?>? settings = null)
        {
            _settings = settings ?? new Dictionary<string, string?>();
            Directory.CreateDirectory(Path.Combine(_root, "wwwroot"));
        }

        public string AuditDirectory => Path.Combine(_root, "audit");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseContentRoot(_root);
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=unused");
            builder.UseSetting("App:JWTKey", JwtKey);
            builder.UseSetting("App:JWTIssuer", "pvzf-tests");
            builder.UseSetting("App:JWTAudience", "pvzf-tests");
            builder.UseSetting("App:LogsPath", AuditDirectory + Path.DirectorySeparatorChar);
            builder.UseSetting("App:BaseUrl", SiteOrigin);
            builder.UseSetting("Mcp:Enabled", "true");
            foreach ((string key, string? value) in _settings)
                builder.UseSetting(key, value);

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                services.AddDbContext<AppDbContext>(o => o
                    .UseInMemoryDatabase(_databaseName)
                    .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
            });
        }

        public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
        {
            using IServiceScope scope = Services.CreateScope();
            return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        }

        public Task WithDbAsync(Func<AppDbContext, Task> action) =>
            WithDbAsync(async db => { await action(db); return true; });

        public async Task<User> SeedUserAsync(int id, string role)
        {
            User user = new()
            {
                Id = id,
                Email = $"user{id}@test.local",
                Slug = $"user{id}",
                Username = $"user{id}",
                Password = "x",
                Role = role,
                IsVerified = true,
            };
            await WithDbAsync(async db => { db.Users.Add(user); await db.SaveChangesAsync(); });
            return user;
        }

        /// <summary>Émet un jeton via le vrai service (mêmes validations que l'admin) et renvoie le secret.</summary>
        public async Task<McpTokenCreated> IssueTokenAsync(
            User owner, IReadOnlyList<string> scopes, bool readOnly = false, IReadOnlyList<string>? allowedIps = null)
        {
            using IServiceScope scope = Services.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<IMcpTokenService>()
                .CreateAsync(owner.Id, owner.Role, new CreateMcpTokenRequest("tests", scopes, 7, readOnly, allowedIps));
            Assert.True(result.Success, result.Message);
            return result.Data!;
        }

        public string SessionJwtFor(User user) =>
            Services.GetRequiredService<JwtService>().GenerateToken(user);

        /// <summary>Valeur d'en-tête <c>Cookie</c> portant ce jeton d'accès, sous le nom du cookie de session de l'environnement.</summary>
        public string SessionCookie(string jwt) =>
            $"{AuthCookieNames.AccessToken(Services.GetRequiredService<IHostEnvironment>())}={jwt}";

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            try { Directory.Delete(_root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Client JSON-RPC minimal (révision à handshake 2025-11-25) pour piloter /api/mcp à la main.</summary>
    public sealed class McpRpc(HttpClient http, string? bearer)
    {
        public const string Path = "/api/mcp";
        public const string ProtocolVersion = "2025-11-25";
        private int _id;

        public static HttpRequestMessage Request(string? bearer, object payload, bool withVersionHeader = true)
        {
            HttpRequestMessage request = new(HttpMethod.Post, Path)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
            if (withVersionHeader)
                request.Headers.Add("MCP-Protocol-Version", ProtocolVersion);
            if (bearer != null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            return request;
        }

        public async Task<JsonNode> CallAsync(string method, object? parameters = null)
        {
            HttpResponseMessage response = await SendAsync(method, parameters);
            Assert.True(response.IsSuccessStatusCode, $"{method} -> {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            return await ReadMessageAsync(response);
        }

        public Task<HttpResponseMessage> SendAsync(string method, object? parameters = null) =>
            http.SendAsync(Request(bearer, new { jsonrpc = "2.0", id = ++_id, method, @params = parameters ?? new { } },
                withVersionHeader: method != "initialize"));

        public Task<JsonNode> InitializeAsync() => CallAsync("initialize", new
        {
            protocolVersion = ProtocolVersion,
            capabilities = new { },
            clientInfo = new { name = "tests", version = "1.0" },
        });

        public async Task<IReadOnlyList<string>> ListToolNamesAsync()
        {
            JsonNode message = await CallAsync("tools/list");
            return message["result"]!["tools"]!.AsArray().Select(t => t!["name"]!.GetValue<string>()).ToList();
        }

        /// <summary>Appel d'outil : (isError, texte du premier bloc).</summary>
        public async Task<(bool IsError, string Text)> CallToolAsync(string name, object? arguments = null)
        {
            JsonNode message = await CallAsync("tools/call", new { name, arguments = arguments ?? new { } });
            JsonNode result = message["result"] ?? throw new InvalidOperationException(message.ToJsonString());
            bool isError = result["isError"]?.GetValue<bool>() ?? false;
            string text = result["content"]![0]!["text"]!.GetValue<string>();
            return (isError, text);
        }

        /// <summary>Réponse JSON directe ou flux SSE (premier événement <c>data:</c>).</summary>
        public static async Task<JsonNode> ReadMessageAsync(HttpResponseMessage response)
        {
            string body = await response.Content.ReadAsStringAsync();
            if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
            {
                string? data = body.Split('\n')
                    .Where(l => l.StartsWith("data:", StringComparison.Ordinal))
                    .Select(l => l["data:".Length..].Trim())
                    .LastOrDefault(l => l.Contains("\"jsonrpc\"", StringComparison.Ordinal));
                body = data ?? throw new InvalidOperationException($"SSE sans message : {body}");
            }
            return JsonNode.Parse(body)!;
        }

        /// <summary>Extrait le JSON encapsulé dans l'enveloppe &lt;untrusted-data&gt;.</summary>
        public static JsonNode Unwrap(string text)
        {
            Assert.StartsWith(API_Layer.Mcp.McpResponder.EnvelopeOpen, text);
            Assert.EndsWith(API_Layer.Mcp.McpResponder.EnvelopeClose, text);
            string json = text[API_Layer.Mcp.McpResponder.EnvelopeOpen.Length..^API_Layer.Mcp.McpResponder.EnvelopeClose.Length];
            return JsonNode.Parse(json)!;
        }
    }
}
