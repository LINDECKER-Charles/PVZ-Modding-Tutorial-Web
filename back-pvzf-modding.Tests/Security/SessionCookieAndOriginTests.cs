using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Nodes;
using BoilerplateJWT.API_Layer.Middleware;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Tests.Mcp;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    /// <summary>
    /// Cookies de session préfixés <c>__Host-</c> hors développement, contrôle anti-CSRF
    /// Origin/Referer des requêtes mutantes portant la session, et hub SignalR (Origin contrôlé,
    /// connexion fermée à l'expiration du jeton). Pipeline HTTP réel, environnement « Testing ».
    /// </summary>
    public sealed class SessionCookieAndOriginTests : IDisposable
    {
        private const string Password = "Sess!0nPassw0rd";
        private const string EvilOrigin = "https://evil.test";

        private readonly McpApiFactory _factory = new();
        private readonly HttpClient _http;

        public SessionCookieAndOriginTests()
        {
            _http = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        }

        public void Dispose()
        {
            _http.Dispose();
            _factory.Dispose();
        }

        [Fact]
        public async Task Login_sets_host_prefixed_secure_cookies()
        {
            User user = await SeedUserWithPasswordAsync(20);

            HttpResponseMessage response = await _http.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = Password });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            string[] cookies = response.Headers.GetValues("Set-Cookie").ToArray();
            foreach (string name in new[] { "__Host-access_token=", "__Host-refresh_token=" })
            {
                string cookie = Assert.Single(cookies, c => c.StartsWith(name, StringComparison.Ordinal));
                Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
            }
            Assert.DoesNotContain(cookies, c => c.StartsWith("access_token=", StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData(EvilOrigin, null)]
        [InlineData("null", null)]
        [InlineData(null, "https://evil.test/page")]
        [InlineData(null, "not a url")]
        public async Task Mutating_request_with_session_cookie_from_elsewhere_is_refused(string? origin, string? referer)
        {
            User user = await _factory.SeedUserAsync(21, Roles.User);

            HttpResponseMessage response = await SendAsync(HttpMethod.Patch, "/api/user", user, origin, referer,
                JsonContent.Create(new { username = "pirate" }));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("user21", (await _factory.WithDbAsync(db => db.Users.SingleAsync(u => u.Id == 21))).Username);
        }

        [Theory]
        [InlineData(McpApiFactory.SiteOrigin, null)]
        [InlineData(null, McpApiFactory.SiteOrigin + "/fr/profil")]
        public async Task Mutating_request_from_the_site_passes(string? origin, string? referer)
        {
            User user = await _factory.SeedUserAsync(22, Roles.User);

            HttpResponseMessage response = await SendAsync(HttpMethod.Patch, "/api/user", user, origin, referer,
                JsonContent.Create(new { username = "renamed" }));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Refresh_and_logout_with_refresh_cookie_only_are_guarded()
        {
            foreach (string path in new[] { "/api/auth/refresh", "/api/auth/logout" })
            {
                HttpRequestMessage request = new(HttpMethod.Post, path);
                request.Headers.Add("Cookie", "__Host-refresh_token=deadbeef");
                request.Headers.Add("Origin", EvilOrigin);
                Assert.Equal(HttpStatusCode.Forbidden, (await _http.SendAsync(request)).StatusCode);
            }
        }

        [Fact]
        public async Task Requests_without_session_cookie_are_not_concerned()
        {
            // Login, webhook, MCP : pas de cookie de session => pas de contrôle d'origine.
            HttpRequestMessage login = new(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { email = "nobody@test.local", password = "wrong-password" }),
            };
            Assert.NotEqual(HttpStatusCode.Forbidden, (await _http.SendAsync(login)).StatusCode);

            User user = await _factory.SeedUserAsync(23, Roles.User);
            HttpRequestMessage read = new(HttpMethod.Get, "/api/user");
            read.Headers.Add("Cookie", _factory.SessionCookie(_factory.SessionJwtFor(user)));
            Assert.Equal(HttpStatusCode.OK, (await _http.SendAsync(read)).StatusCode);
        }

        [Fact]
        public async Task Hub_requires_a_site_origin_even_for_get()
        {
            User user = await _factory.SeedUserAsync(24, Roles.User);

            HttpResponseMessage foreignGet = await SendAsync(HttpMethod.Get, "/api/hubs/notification", user, EvilOrigin, null);
            Assert.Equal(HttpStatusCode.Forbidden, foreignGet.StatusCode);

            HttpResponseMessage foreignNegotiate = await SendAsync(HttpMethod.Post, "/api/hubs/notification/negotiate?negotiateVersion=1", user, EvilOrigin, null);
            Assert.Equal(HttpStatusCode.Forbidden, foreignNegotiate.StatusCode);

            HttpResponseMessage negotiate = await SendAsync(HttpMethod.Post, "/api/hubs/notification/negotiate?negotiateVersion=1", user, McpApiFactory.SiteOrigin, null);
            Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);
        }

        [Fact]
        public async Task Hub_connection_is_closed_when_the_access_token_expires()
        {
            User user = await _factory.SeedUserAsync(25, Roles.User);
            string jwt = MintJwt(user, TimeSpan.FromSeconds(2));

            HttpRequestMessage negotiateRequest = new(HttpMethod.Post, "/api/hubs/notification/negotiate?negotiateVersion=1");
            negotiateRequest.Headers.Add("Cookie", _factory.SessionCookie(jwt));
            negotiateRequest.Headers.Add("Origin", McpApiFactory.SiteOrigin);
            HttpResponseMessage negotiate = await _http.SendAsync(negotiateRequest);
            Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);
            string connectionToken = JsonNode.Parse(await negotiate.Content.ReadAsStringAsync())!["connectionToken"]!.GetValue<string>();

            var wsClient = _factory.Server.CreateWebSocketClient();
            wsClient.ConfigureRequest = r =>
            {
                r.Headers["Cookie"] = _factory.SessionCookie(jwt);
                r.Headers["Origin"] = McpApiFactory.SiteOrigin;
            };
            using WebSocket socket = await wsClient.ConnectAsync(
                new Uri(_factory.Server.BaseAddress, $"api/hubs/notification?id={Uri.EscapeDataString(connectionToken)}"), CancellationToken.None);
            await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"), WebSocketMessageType.Text, true, CancellationToken.None);

            // Le serveur ferme la connexion peu après l'expiration (balayage chaque seconde).
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(20));
            byte[] buffer = new byte[4096];
            bool closed = false;
            try
            {
                while (!closed)
                {
                    WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, timeout.Token);
                    closed = result.MessageType == WebSocketMessageType.Close;
                }
            }
            catch (WebSocketException)
            {
                closed = true;
            }
            catch (IOException)
            {
                closed = true;
            }
            Assert.True(closed);
        }

        [Theory]
        [InlineData("http://site.test", true)]
        [InlineData("http://SITE.test:80/", true)]
        [InlineData("http://site.test/fr/profil?x=1", true)]
        [InlineData("https://site.test", false)]
        [InlineData("http://site.test.evil.test", false)]
        [InlineData("javascript:alert(1)", false)]
        [InlineData("null", false)]
        [InlineData("", false)]
        public void SiteOrigins_matches_scheme_host_and_port_only(string candidate, bool allowed)
        {
            Assert.Equal(allowed, new SiteOrigins(["http://site.test/"]).Allows(candidate));
        }

        private async Task<HttpResponseMessage> SendAsync(
            HttpMethod method, string path, User user, string? origin, string? referer, HttpContent? content = null)
        {
            HttpRequestMessage request = new(method, path) { Content = content };
            request.Headers.Add("Cookie", _factory.SessionCookie(_factory.SessionJwtFor(user)));
            if (origin != null) request.Headers.TryAddWithoutValidation("Origin", origin);
            if (referer != null) request.Headers.TryAddWithoutValidation("Referer", referer);
            return await _http.SendAsync(request);
        }

        private async Task<User> SeedUserWithPasswordAsync(int id)
        {
            User user = await _factory.SeedUserAsync(id, Roles.User);
            await _factory.WithDbAsync(async db =>
            {
                (await db.Users.SingleAsync(u => u.Id == id)).Password = BCrypt.Net.BCrypt.HashPassword(Password, workFactor: 4);
                await db.SaveChangesAsync();
            });
            return user;
        }

        private static string MintJwt(User user, TimeSpan lifetime)
        {
            JwtSecurityTokenHandler handler = new();
            SecurityToken token = handler.CreateToken(new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Email, user.Email),
                    new Claim(ClaimTypes.Role, user.Role),
                    new Claim("slug", user.Slug),
                ]),
                Issuer = "pvzf-tests",
                Audience = "pvzf-tests",
                NotBefore = DateTime.UtcNow.AddMinutes(-1),
                Expires = DateTime.UtcNow.Add(lifetime),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(McpApiFactory.JwtKey)), SecurityAlgorithms.HmacSha256Signature),
            });
            return handler.WriteToken(token);
        }
    }
}
