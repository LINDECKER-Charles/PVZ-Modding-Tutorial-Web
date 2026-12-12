using BoilerplateJWT.Infrastructure.Services.External.Email;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace BoilerplateJWT.Tests.Email
{
    /// <summary>
    /// <see cref="EmailSettings"/> : valeurs dérivées (expéditeur), mode TLS jamais en clair,
    /// validation d'une configuration renseignée sans fuite de valeur dans les messages.
    /// </summary>
    public class EmailSettingsTests
    {
        private const string Password = "s3cr3t-value";

        private static EmailSettings Configured(int port = 465, bool useSsl = true) => new()
        {
            Host = "smtp.hostinger.com",
            Port = port,
            UseSsl = useSsl,
            Username = "contact@example.com",
            Password = Password
        };

        [Theory]
        [InlineData(465, true, SecureSocketOptions.SslOnConnect)]
        [InlineData(587, true, SecureSocketOptions.StartTls)]
        [InlineData(587, false, SecureSocketOptions.StartTls)]
        [InlineData(2525, false, SecureSocketOptions.StartTls)]
        public void SocketOptions_AlwaysRequireTls(int port, bool useSsl, SecureSocketOptions expected)
        {
            EmailSettings settings = Configured(port, useSsl);

            Assert.Equal(expected, settings.SocketOptions);
            Assert.NotEqual(SecureSocketOptions.StartTlsWhenAvailable, settings.SocketOptions);
            Assert.NotEqual(SecureSocketOptions.None, settings.SocketOptions);
        }

        [Fact]
        public void Binding_FromConfiguration_MapsStartTlsFallbackAndDefaults()
        {
            // Mêmes clés que celles posées par compose (EmailSettings__*), variables vides comprises.
            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["App:Name"] = "PVZF-Modding",
                    ["EmailSettings:Host"] = "smtp.hostinger.com",
                    ["EmailSettings:Port"] = "587",
                    ["EmailSettings:UseSSL"] = "false",
                    ["EmailSettings:Username"] = "contact@example.com",
                    ["EmailSettings:Password"] = Password,
                    ["EmailSettings:FromName"] = "",
                    ["EmailSettings:FromAddress"] = ""
                })
                .Build();

            EmailSettings settings = new ServiceCollection()
                .AddSingleton(config)
                .AddOptions<EmailSettings>()
                .BindConfiguration(EmailSettings.SectionName)
                .PostConfigure<IConfiguration>((s, c) => s.ApplyDefaults(c["App:Name"]))
                .Services
                .BuildServiceProvider()
                .GetRequiredService<IOptions<EmailSettings>>()
                .Value;

            Assert.Equal(587, settings.Port);
            Assert.False(settings.UseSsl);
            Assert.Equal(SecureSocketOptions.StartTls, settings.SocketOptions);
            Assert.Equal("contact@example.com", settings.FromAddress);
            Assert.Equal("PVZF-Modding", settings.FromName);
            Assert.Equal(EmailSettings.DefaultTimeoutSeconds, settings.TimeoutSeconds);
            Assert.Empty(settings.GetConfigurationErrors());
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void ApplyDefaults_BlankFrom_FallsBackToUsernameAndAppName(string blank)
        {
            EmailSettings settings = Configured();
            settings.FromAddress = blank;
            settings.FromName = blank;

            settings.ApplyDefaults(" PVZF-Modding ");

            Assert.Equal("contact@example.com", settings.FromAddress);
            Assert.Equal("PVZF-Modding", settings.FromName);
        }

        [Fact]
        public void ApplyDefaults_ExplicitFrom_IsKeptTrimmed()
        {
            EmailSettings settings = Configured();
            settings.FromAddress = " no-reply@example.com ";
            settings.FromName = " Fusion Docs ";

            settings.ApplyDefaults("PVZF-Modding");

            Assert.Equal("no-reply@example.com", settings.FromAddress);
            Assert.Equal("Fusion Docs", settings.FromName);
        }

        [Fact]
        public void ApplyDefaults_NoAppName_LeavesFromNameEmpty()
        {
            EmailSettings settings = Configured();

            settings.ApplyDefaults(null);

            Assert.Equal(string.Empty, settings.FromName);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void NotConfigured_HasNoErrors(string host)
        {
            EmailSettings settings = new() { Host = host };
            settings.ApplyDefaults("App");

            Assert.False(settings.IsConfigured);
            Assert.Empty(settings.GetConfigurationErrors());
        }

        [Fact]
        public void Configured_Valid_HasNoErrors()
        {
            EmailSettings settings = Configured();
            settings.ApplyDefaults("App");

            Assert.True(settings.IsConfigured);
            Assert.Empty(settings.GetConfigurationErrors());
        }

        [Fact]
        public void Configured_MissingCredentials_ReportsEachKey()
        {
            EmailSettings settings = Configured();
            settings.Username = "";
            settings.Password = " ";
            settings.ApplyDefaults("App");

            IReadOnlyList<string> errors = settings.GetConfigurationErrors();

            Assert.Contains(errors, e => e.Contains("Username"));
            Assert.Contains(errors, e => e.Contains("Password"));
            // FromAddress dérive d'un Username vide : invalide aussi.
            Assert.Contains(errors, e => e.Contains("FromAddress"));
        }

        [Fact]
        public void Configured_ImplicitTlsPortWithoutSsl_IsRejected()
        {
            EmailSettings settings = Configured(465, useSsl: false);
            settings.ApplyDefaults("App");

            Assert.Contains(settings.GetConfigurationErrors(), e => e.Contains("UseSSL"));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(70000)]
        public void Configured_PortOutOfRange_IsRejected(int port)
        {
            EmailSettings settings = Configured(port);
            settings.ApplyDefaults("App");

            Assert.Contains(settings.GetConfigurationErrors(), e => e.Contains("Port"));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(600)]
        public void Configured_TimeoutOutOfRange_IsRejected(int seconds)
        {
            EmailSettings settings = Configured();
            settings.TimeoutSeconds = seconds;
            settings.ApplyDefaults("App");

            Assert.Contains(settings.GetConfigurationErrors(), e => e.Contains("TimeoutSeconds"));
        }

        [Fact]
        public void Configured_InvalidFromAddress_IsRejected_WithoutLeakingValues()
        {
            EmailSettings settings = Configured();
            settings.FromAddress = "Site <contact@example.com>";
            settings.ApplyDefaults("App");

            IReadOnlyList<string> errors = settings.GetConfigurationErrors();

            Assert.Contains(errors, e => e.Contains("FromAddress"));
            Assert.DoesNotContain(errors, e => e.Contains(Password) || e.Contains("contact@example.com"));
        }
    }
}
