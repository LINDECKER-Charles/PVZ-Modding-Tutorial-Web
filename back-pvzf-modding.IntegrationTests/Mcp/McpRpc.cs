using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BoilerplateJWT.API_Layer.Mcp;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Mcp;

/// <summary>
/// Client JSON-RPC minimal pour piloter <c>/api/mcp</c> à la main (révision 2025-11-25), repris
/// des tests unitaires MCP : réponse JSON directe ou flux SSE, enveloppe &lt;untrusted-data&gt;.
/// </summary>
public sealed class McpRpc(HttpClient http, string? bearer)
{
    public const string Path = "/api/mcp";
    public const string ProtocolVersion = "2025-11-25";

    private int _id;

    public Task<HttpResponseMessage> SendAsync(string method, object? parameters = null)
    {
        HttpRequestMessage request = new(HttpMethod.Post, Path)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { jsonrpc = "2.0", id = ++_id, method, @params = parameters ?? new { } }),
                Encoding.UTF8,
                "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (method != "initialize")
            request.Headers.Add("MCP-Protocol-Version", ProtocolVersion);
        if (bearer != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return http.SendAsync(request);
    }

    public async Task<JsonNode> CallAsync(string method, object? parameters = null)
    {
        HttpResponseMessage response = await SendAsync(method, parameters);
        Assert.True(response.IsSuccessStatusCode,
            $"{method} -> {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await ReadMessageAsync(response);
    }

    /// <summary>Appel d'outil : (isError, texte du premier bloc).</summary>
    public async Task<(bool IsError, string Text)> CallToolAsync(string name, object? arguments = null)
    {
        JsonNode message = await CallAsync("tools/call", new { name, arguments = arguments ?? new { } });
        JsonNode result = message["result"] ?? throw new InvalidOperationException(message.ToJsonString());
        return (result["isError"]?.GetValue<bool>() ?? false, result["content"]![0]!["text"]!.GetValue<string>());
    }

    /// <summary>Appel d'outil réussi, charge utile désenveloppée.</summary>
    public async Task<JsonNode> CallToolDataAsync(string name, object? arguments = null)
    {
        (bool isError, string text) = await CallToolAsync(name, arguments);
        Assert.False(isError, $"{name} : {text}");
        return Unwrap(text);
    }

    public static async Task<JsonNode> ReadMessageAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync();
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
        {
            body = body.Split('\n')
                .Where(l => l.StartsWith("data:", StringComparison.Ordinal))
                .Select(l => l["data:".Length..].Trim())
                .LastOrDefault(l => l.Contains("\"jsonrpc\"", StringComparison.Ordinal))
                ?? throw new InvalidOperationException($"SSE sans message : {body}");
        }
        return JsonNode.Parse(body)!;
    }

    public static JsonNode Unwrap(string text)
    {
        Assert.StartsWith(McpResponder.EnvelopeOpen, text);
        Assert.EndsWith(McpResponder.EnvelopeClose, text);
        return JsonNode.Parse(text[McpResponder.EnvelopeOpen.Length..^McpResponder.EnvelopeClose.Length])!;
    }
}
