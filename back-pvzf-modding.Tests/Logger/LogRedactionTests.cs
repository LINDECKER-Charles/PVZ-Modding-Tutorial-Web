using System.Collections.Concurrent;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Tests.Mcp;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Xunit;

namespace BoilerplateJWT.Tests.Logger
{
    /// <summary>
    /// Jetons et e-mails passés dans l'URL ne doivent jamais atteindre les journaux applicatifs :
    /// configuration Serilog de production, filtres Microsoft.Extensions.Logging hors Development
    /// (vérifiés sur le pipeline HTTP réel) et masquage des chemins cités par le code.
    /// </summary>
    public sealed class LogRedactionTests
    {
        private const string Sentinel = "SENTINEL-7f3a9c";

        [Fact]
        public void Production_serilog_drops_framework_url_logs_but_keeps_application_and_warnings()
        {
            CollectingSink sink = new();
            string file = Path.Combine(Path.GetTempPath(), $"pvzf-logs-{Guid.NewGuid():N}", "app-.log");
            using (Serilog.Core.Logger logger = LogRedaction.ConfigureProduction(new LoggerConfiguration(), file)
                       .WriteTo.Sink(sink)
                       .CreateLogger())
            using (SerilogLoggerFactory factory = new(logger))
            {
                factory.CreateLogger("Microsoft.AspNetCore.Hosting.Diagnostics")
                    .LogInformation("Request starting HTTP/1.1 GET http://site/api/user/verify?token={Token}", Sentinel);
                factory.CreateLogger("Microsoft.AspNetCore.Mvc.Infrastructure.ControllerActionInvoker")
                    .LogInformation("Route matched with {{userEmail = \"{Email}\"}}", Sentinel + "@test.local");
                factory.CreateLogger("System.Net.Http.HttpClient.Default.LogicalHandler")
                    .LogInformation("Start processing HTTP request GET https://api/x?key={Key}", Sentinel);
                factory.CreateLogger("BoilerplateJWT.Some.Service").LogInformation("application event");
                factory.CreateLogger("Microsoft.AspNetCore.Server.Kestrel").LogWarning("framework warning");
            }

            Assert.DoesNotContain(sink.Messages, m => m.Contains(Sentinel, StringComparison.Ordinal));
            Assert.Contains("application event", sink.Messages);
            Assert.Contains("framework warning", sink.Messages);
        }

        [Fact]
        public void Microsoft_logging_filters_drop_framework_url_logs()
        {
            CollectingProvider provider = new();
            using (ILoggerFactory factory = LoggerFactory.Create(b =>
                   {
                       b.SetMinimumLevel(LogLevel.Debug);
                       b.AddProvider(provider);
                       LogRedaction.Apply(b);
                   }))
            {
                factory.CreateLogger("Microsoft.AspNetCore.Hosting.Diagnostics").LogInformation("GET /x?token={T}", Sentinel);
                factory.CreateLogger("BoilerplateJWT.Some.Service").LogDebug("application debug");
            }

            Assert.DoesNotContain(provider.Messages, m => m.Contains(Sentinel, StringComparison.Ordinal));
            Assert.Contains("application debug", provider.Messages);
        }

        [Fact]
        public async Task Real_pipeline_never_logs_tokens_or_emails_from_the_url()
        {
            CollectingProvider provider = new();
            using McpApiFactory factory = new();
            using var host = factory.WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(provider)));
            using HttpClient http = host.CreateClient();

            await http.PostAsync($"/api/user/verify?token={Sentinel}", null);
            await http.PostAsync($"/api/security/send-reset-password?email={Sentinel}%40test.local", null);
            await http.GetAsync($"/api/tutorial/lessons/introuvable?token={Sentinel}");

            Assert.NotEmpty(provider.Messages);
            Assert.DoesNotContain(provider.Messages, m => m.Contains(Sentinel, StringComparison.OrdinalIgnoreCase));
        }

        [Theory]
        [InlineData("/api/admin/jane.doe@test.local/role", "/api/admin/{email}/role")]
        [InlineData("/api/admin/jane.doe%40test.local", "/api/admin/{email}")]
        [InlineData("/api/tutorial/lessons/mon-cours", "/api/tutorial/lessons/mon-cours")]
        [InlineData(null, "")]
        public void Path_masks_email_segments(string? path, string expected)
        {
            Assert.Equal(expected, LogRedaction.Path(path));
        }

        private sealed class CollectingSink : ILogEventSink
        {
            public ConcurrentQueue<string> Queue { get; } = new();
            public IEnumerable<string> Messages => Queue;
            public void Emit(LogEvent logEvent) => Queue.Enqueue(logEvent.RenderMessage());
        }

        private sealed class CollectingProvider : ILoggerProvider
        {
            private readonly ConcurrentQueue<string> _messages = new();
            public IEnumerable<string> Messages => _messages;
            public ILogger CreateLogger(string categoryName) => new CollectingLogger(_messages);
            public void Dispose() { }

            private sealed class CollectingLogger(ConcurrentQueue<string> messages) : ILogger
            {
                public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
                public bool IsEnabled(LogLevel logLevel) => true;
                public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                    messages.Enqueue(exception is null ? formatter(state, null) : $"{formatter(state, exception)} {exception.Message}");
            }
        }
    }
}
