using Xunit;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using BoilerplateJWT.API_Layer.Dtos.Mcp;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Mcp;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace BoilerplateJWT.Tests.Mcp
{
    /// <summary>
    /// Bout en bout sur le pipeline réel : authentification par jeton seule, filtrage de tools/list,
    /// revérification des scopes à l'appel, brouillon par défaut, plafonnement par le rôle COURANT,
    /// Origin, CORS, kill switch et limitation de débit.
    /// </summary>
    public sealed class McpEndpointTests : IAsyncLifetime
    {
        private const int AdminId = 1;
        private const int SuperAdminId = 2;

        private readonly McpApiFactory _factory = new();
        private HttpClient _http = null!;
        private User _admin = null!;

        public async Task InitializeAsync()
        {
            _http = _factory.CreateClient();
            _admin = await _factory.SeedUserAsync(AdminId, Roles.Admin);
            await _factory.SeedUserAsync(SuperAdminId, Roles.SuperAdmin);
        }

        public Task DisposeAsync()
        {
            _http.Dispose();
            _factory.Dispose();
            return Task.CompletedTask;
        }

        // ----------------------------- Authentification -----------------------------

        [Fact]
        public async Task Request_without_token_is_401_with_bearer_challenge()
        {
            HttpResponseMessage response = await new McpRpc(_http, null).SendAsync("tools/list");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains("Bearer", response.Headers.WwwAuthenticate.ToString());
        }

        [Fact]
        public async Task Session_cookie_of_an_admin_is_never_accepted()
        {
            string jwt = _factory.SessionJwtFor(_admin);

            // Preuve que le cookie est valide pour le site…
            HttpRequestMessage adminCall = new(HttpMethod.Get, "/api/admin/mcp/config");
            adminCall.Headers.Add("Cookie", _factory.SessionCookie(jwt));
            Assert.Equal(HttpStatusCode.OK, (await _http.SendAsync(adminCall)).StatusCode);

            // …mais refusé par le point d'accès MCP, en cookie comme en Bearer.
            HttpRequestMessage withCookie = McpRpc.Request(null, new { jsonrpc = "2.0", id = 1, method = "tools/list" });
            withCookie.Headers.Add("Cookie", _factory.SessionCookie(jwt));
            Assert.Equal(HttpStatusCode.Unauthorized, (await _http.SendAsync(withCookie)).StatusCode);

            HttpResponseMessage withBearerJwt = await new McpRpc(_http, jwt).SendAsync("tools/list");
            Assert.Equal(HttpStatusCode.Unauthorized, withBearerJwt.StatusCode);
        }

        [Fact]
        public async Task Valid_token_plus_session_cookie_acts_as_token_owner_only()
        {
            McpTokenCreated token = await _factory.IssueTokenAsync(_admin, [McpScopes.TutorialRead]);
            string superJwt = _factory.SessionJwtFor(await _factory.WithDbAsync(db => db.Users.SingleAsync(u => u.Id == SuperAdminId)));

            HttpRequestMessage request = McpRpc.Request(token.Secret, new
            {
                jsonrpc = "2.0", id = 1, method = "tools/call",
                @params = new { name = "mcp_whoami", arguments = new { } },
            });
            request.Headers.Add("Cookie", _factory.SessionCookie(superJwt));

            HttpResponseMessage response = await _http.SendAsync(request);
            JsonNode message = await McpRpc.ReadMessageAsync(response);
            JsonNode data = McpRpc.Unwrap(message["result"]!["content"]![0]!["text"]!.GetValue<string>());

            Assert.Equal(AdminId, data["owner"]!["id"]!.GetValue<int>());
            Assert.Equal(Roles.Admin, data["owner"]!["role"]!.GetValue<string>());
        }

        [Fact]
        public async Task Revoked_expired_or_demoted_tokens_stop_working_immediately()
        {
            McpTokenCreated revoked = await _factory.IssueTokenAsync(_admin, [McpScopes.TutorialRead]);
            McpTokenCreated expired = await _factory.IssueTokenAsync(_admin, [McpScopes.TutorialRead]);
            User other = await _factory.SeedUserAsync(3, Roles.Admin);
            McpTokenCreated demoted = await _factory.IssueTokenAsync(other, [McpScopes.TutorialRead]);

            await new McpRpc(_http, demoted.Secret).InitializeAsync();

            await _factory.WithDbAsync(async db =>
            {
                (await db.McpAccessTokens.SingleAsync(t => t.Id == revoked.Token.Id)).RevokedAt = DateTime.UtcNow;
                (await db.McpAccessTokens.SingleAsync(t => t.Id == expired.Token.Id)).ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
                (await db.Users.SingleAsync(u => u.Id == other.Id)).Role = Roles.Moddeur;
                await db.SaveChangesAsync();
            });

            foreach (McpTokenCreated token in new[] { revoked, expired, demoted })
                Assert.Equal(HttpStatusCode.Unauthorized, (await new McpRpc(_http, token.Secret).SendAsync("tools/list")).StatusCode);
        }

        // ----------------------------- Scopes -----------------------------

        [Fact]
        public async Task Tools_list_only_shows_tools_allowed_by_the_token()
        {
            McpTokenCreated readOnly = await _factory.IssueTokenAsync(
                _admin, McpScopes.Presets["read_only"], readOnly: true);
            McpRpc rpc = new(_http, readOnly.Secret);

            JsonNode init = await rpc.InitializeAsync();
            Assert.Equal("pvzf-modding", init["result"]!["serverInfo"]!["name"]!.GetValue<string>());

            IReadOnlyList<string> tools = await rpc.ListToolNamesAsync();
            Assert.Contains("mcp_whoami", tools);
            Assert.Contains("tutorial_get_lesson", tools);
            Assert.Contains("audit_query", tools);
            Assert.DoesNotContain("tutorial_create_lesson", tools);
            Assert.DoesNotContain("media_upload_image", tools);
            Assert.DoesNotContain("tutorial_set_module_status", tools);

            McpTokenCreated forumOnly = await _factory.IssueTokenAsync(_admin, [McpScopes.ForumRead]);
            IReadOnlyList<string> forumTools = await new McpRpc(_http, forumOnly.Secret).ListToolNamesAsync();
            Assert.All(forumTools, t => Assert.True(t.StartsWith("forum_") || t == "mcp_whoami", t));
        }

        [Fact]
        public async Task Out_of_scope_or_unknown_tool_call_is_refused_and_audited()
        {
            McpTokenCreated token = await _factory.IssueTokenAsync(_admin, [McpScopes.TutorialRead]);
            McpRpc rpc = new(_http, token.Secret);

            (bool isError, string text) = await rpc.CallToolAsync("tutorial_create_module", new { title = "Pirate module" });
            Assert.True(isError);
            Assert.Contains("not allowed", text);
            Assert.Equal(0, await _factory.WithDbAsync(db => db.Modules.CountAsync()));

            (bool unknownError, _) = await rpc.CallToolAsync("does_not_exist");
            Assert.True(unknownError);

            string audit = await ReadAuditAsync();
            Assert.Contains("MCP_TOOL_CALL", audit);
            Assert.Contains("tool=tutorial_create_module outcome=denied", audit);
            Assert.DoesNotContain("Pirate module", audit);
        }

        [Fact]
        public async Task Write_scope_creates_a_draft_owned_by_the_token_owner()
        {
            McpTokenCreated token = await _factory.IssueTokenAsync(_admin, McpScopes.Presets["editor"]);
            McpRpc rpc = new(_http, token.Secret);

            (bool moduleError, string moduleText) = await rpc.CallToolAsync("tutorial_create_module",
                new { title = "Créer une plante", summary = "Bases du modding", language = "fr" });
            Assert.False(moduleError, moduleText);
            string moduleSlug = McpRpc.Unwrap(moduleText)["slug"]!.GetValue<string>();

            (bool lessonError, string lessonText) = await rpc.CallToolAsync("tutorial_create_lesson", new
            {
                moduleSlug,
                title = "Premier pas",
                blocks = new object[]
                {
                    new { type = "markdown", markdown = "## Objectif\n\nCréer une plante." },
                    new { type = "code", code = "print('hi')", language = "lua" },
                },
            });
            Assert.False(lessonError, lessonText);

            Module module = await _factory.WithDbAsync(db => db.Modules.Include(m => m.Lessons).SingleAsync());
            Assert.Equal(ContentStatus.Draft, module.Status);
            Assert.Equal(AdminId, module.AuthorId);
            Lesson lesson = Assert.Single(module.Lessons);
            Assert.Equal(ContentStatus.Draft, lesson.Status);
            Assert.Equal(AdminId, lesson.AuthorId);

            // Lecture : le brouillon est visible du propriétaire, blocs compris, dans l'enveloppe.
            (bool readError, string readText) = await rpc.CallToolAsync("tutorial_get_lesson", new { slug = lesson.Slug });
            Assert.False(readError, readText);
            JsonNode detail = McpRpc.Unwrap(readText);
            Assert.Equal("draft", detail["status"]!.GetValue<string>());
            Assert.Equal(2, detail["contentBlocks"]!.AsArray().Count);
        }

        [Fact]
        public async Task Published_content_cannot_be_edited_without_publish_scope()
        {
            McpTokenCreated editor = await _factory.IssueTokenAsync(_admin, McpScopes.Presets["editor"]);
            await _factory.WithDbAsync(async db =>
            {
                db.Modules.Add(new Module { Slug = "live", Title = "Live module", Language = "en", Status = ContentStatus.Published, AuthorId = AdminId });
                await db.SaveChangesAsync();
            });

            (bool isError, string text) = await new McpRpc(_http, editor.Secret)
                .CallToolAsync("tutorial_update_module", new { slug = "live", title = "Defaced" });

            Assert.True(isError);
            Assert.Contains("tutorial:publish", text);
            Assert.Equal("Live module", await _factory.WithDbAsync(db => db.Modules.Select(m => m.Title).SingleAsync()));
        }

        [Fact]
        public async Task Read_only_token_never_gets_write_scopes_even_if_role_allows()
        {
            McpTokenCreated token = await _factory.IssueTokenAsync(_admin, [McpScopes.TutorialRead], readOnly: true);
            await _factory.WithDbAsync(async db =>
            {
                // Altération directe en base : la lecture seule reste prioritaire à l'exécution.
                McpAccessToken row = await db.McpAccessTokens.SingleAsync();
                row.Scopes = "tutorial:read tutorial:write";
                await db.SaveChangesAsync();
            });

            IReadOnlyList<string> tools = await new McpRpc(_http, token.Secret).ListToolNamesAsync();
            Assert.DoesNotContain("tutorial_create_module", tools);
        }

        [Fact]
        public async Task Member_and_audit_tools_never_expose_email_addresses()
        {
            McpTokenCreated token = await _factory.IssueTokenAsync(_admin, [McpScopes.UsersRead, McpScopes.AuditRead]);
            McpRpc rpc = new(_http, token.Secret);

            // Recherche limitée au pseudo : une adresse e-mail ne doit pas servir d'oracle d'existence.
            JsonNode byEmail = McpRpc.Unwrap((await rpc.CallToolAsync("users_list", new { search = "@test.local" })).Text);
            Assert.Equal(0, byEmail["total"]!.GetValue<int>());
            JsonNode byName = McpRpc.Unwrap((await rpc.CallToolAsync("users_list", new { search = "user1", role = "admin" })).Text);
            Assert.Equal(1, byName["total"]!.GetValue<int>());
            Assert.DoesNotContain("@", byName.ToJsonString());

            using (IServiceScope scope = _factory.Services.CreateScope())
                await scope.ServiceProvider.GetRequiredService<IAuditLogger>()
                    .LogAsync("USER_PROFILE_UPDATED", AdminId, "User: user1@test.local updated their profile");

            (bool isError, string text) = await rpc.CallToolAsync("audit_query", new { action = "USER_PROFILE_UPDATED" });
            Assert.False(isError, text);
            Assert.Contains("User: [email] updated their profile", text);
            Assert.DoesNotContain("user1@test.local", text);
        }

        // ----------------------------- Transport -----------------------------

        [Fact]
        public async Task Foreign_or_site_origin_is_rejected_and_no_cors_is_granted()
        {
            McpTokenCreated token = await _factory.IssueTokenAsync(_admin, [McpScopes.TutorialRead]);

            foreach (string origin in new[] { "http://evil.test", McpApiFactory.SiteOrigin })
            {
                HttpRequestMessage post = McpRpc.Request(token.Secret, new { jsonrpc = "2.0", id = 1, method = "tools/list" });
                post.Headers.Add("Origin", origin);
                HttpResponseMessage response = await _http.SendAsync(post);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
                Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));

                HttpRequestMessage preflight = new(HttpMethod.Options, McpRpc.Path);
                preflight.Headers.Add("Origin", origin);
                preflight.Headers.Add("Access-Control-Request-Method", "POST");
                preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
                HttpResponseMessage pre = await _http.SendAsync(preflight);
                Assert.False(pre.Headers.Contains("Access-Control-Allow-Origin"));
            }
        }

        [Fact]
        public async Task Sdk_client_on_latest_revision_discovers_and_calls_tools()
        {
            McpTokenCreated token = await _factory.IssueTokenAsync(_admin, [McpScopes.TutorialRead]);
            HttpClient sdkHttp = _factory.CreateClient();

            HttpClientTransport transport = new(new HttpClientTransportOptions
            {
                Endpoint = new Uri(sdkHttp.BaseAddress!, McpRpc.Path),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {token.Secret}" },
            }, sdkHttp, Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance, ownsHttpClient: true);

            await using McpClient client = await McpClient.CreateAsync(transport,
                new McpClientOptions { ProtocolVersion = "2026-07-28" });

            IList<McpClientTool> tools = await client.ListToolsAsync();
            Assert.Contains(tools, t => t.Name == "tutorial_list_modules");
            Assert.DoesNotContain(tools, t => t.Name == "tutorial_create_module");

            CallToolResult result = await client.CallToolAsync("mcp_whoami");
            Assert.NotEqual(true, result.IsError);
            Assert.Contains("tutorial:read", Assert.IsType<TextContentBlock>(result.Content[0]).Text);
        }

        [Fact]
        public async Task Kill_switch_hides_the_endpoint()
        {
            using McpApiFactory disabled = new(new Dictionary<string, string?> { ["Mcp:Enabled"] = "false" });
            User admin = await disabled.SeedUserAsync(AdminId, Roles.Admin);
            McpTokenCreated token = await disabled.IssueTokenAsync(admin, [McpScopes.TutorialRead]);

            HttpResponseMessage response = await new McpRpc(disabled.CreateClient(), token.Secret).SendAsync("tools/list");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Requests_are_rate_limited_per_token()
        {
            using McpApiFactory limited = new(new Dictionary<string, string?> { ["Mcp:RequestsPerMinute"] = "3" });
            User admin = await limited.SeedUserAsync(AdminId, Roles.Admin);
            McpTokenCreated first = await limited.IssueTokenAsync(admin, [McpScopes.TutorialRead]);
            McpTokenCreated second = await limited.IssueTokenAsync(admin, [McpScopes.TutorialRead]);
            HttpClient http = limited.CreateClient();

            McpRpc rpc = new(http, first.Secret);
            for (int i = 0; i < 3; i++)
                Assert.Equal(HttpStatusCode.OK, (await rpc.SendAsync("tools/list")).StatusCode);

            HttpResponseMessage throttled = await rpc.SendAsync("tools/list");
            Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
            Assert.NotNull(throttled.Headers.RetryAfter);

            // Seau par jeton : un autre jeton n'est pas affecté.
            Assert.Equal(HttpStatusCode.OK, (await new McpRpc(http, second.Secret).SendAsync("tools/list")).StatusCode);
        }

        [Fact]
        public async Task Usage_is_recorded_on_the_token()
        {
            McpTokenCreated token = await _factory.IssueTokenAsync(_admin, [McpScopes.TutorialRead]);
            McpRpc rpc = new(_http, token.Secret);
            await rpc.InitializeAsync();
            await rpc.CallToolAsync("mcp_whoami");

            McpAccessToken row = await _factory.WithDbAsync(db => db.McpAccessTokens.AsNoTracking().SingleAsync());
            Assert.Equal(2, row.UseCount);
            Assert.NotNull(row.LastUsedAt);
        }

        // ----------------------------- Administration -----------------------------

        [Fact]
        public async Task Admin_api_issues_a_working_token_once_and_refuses_non_admins()
        {
            HttpRequestMessage create = new(HttpMethod.Post, "/api/admin/mcp/tokens")
            {
                Content = JsonContent.Create(new { name = "Claude Code", scopes = new[] { McpScopes.TutorialRead }, expiresInDays = 30 }),
            };
            create.Headers.Add("Cookie", _factory.SessionCookie(_factory.SessionJwtFor(_admin)));
            create.Headers.Add("Origin", McpApiFactory.SiteOrigin);
            HttpResponseMessage created = await _http.SendAsync(create);

            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            Assert.True(created.Headers.CacheControl?.NoStore);
            JsonNode body = JsonNode.Parse(await created.Content.ReadAsStringAsync())!;
            string secret = body["secret"]!.GetValue<string>();
            Assert.Equal("active", body["token"]!["status"]!.GetValue<string>());
            Assert.Equal(HttpStatusCode.OK, (await new McpRpc(_http, secret).SendAsync("tools/list")).StatusCode);

            HttpRequestMessage list = new(HttpMethod.Get, "/api/admin/mcp/tokens");
            list.Headers.Add("Cookie", _factory.SessionCookie(_factory.SessionJwtFor(_admin)));
            string listed = await (await _http.SendAsync(list)).Content.ReadAsStringAsync();
            Assert.Contains(body["token"]!["displayPrefix"]!.GetValue<string>(), listed);
            Assert.DoesNotContain(secret, listed);

            User moderator = await _factory.SeedUserAsync(9, Roles.Moderateur);
            HttpRequestMessage denied = new(HttpMethod.Get, "/api/admin/mcp/config");
            denied.Headers.Add("Cookie", _factory.SessionCookie(_factory.SessionJwtFor(moderator)));
            Assert.Equal(HttpStatusCode.Forbidden, (await _http.SendAsync(denied)).StatusCode);
        }

        private async Task<string> ReadAuditAsync()
        {
            // L'écriture d'audit est synchrone dans le filtre ; lecture directe des fichiers du jour.
            if (!Directory.Exists(_factory.AuditDirectory)) return string.Empty;
            IEnumerable<string> files = Directory.EnumerateFiles(_factory.AuditDirectory, "audit-*.jsonl");
            string[] contents = await Task.WhenAll(files.Select(f => File.ReadAllTextAsync(f)));
            return string.Concat(contents);
        }
    }
}
