using BoilerplateJWT.Domain.Entities.Mcp;

namespace BoilerplateJWT.Tests.TestDoubles
{
    public static class McpTokenFixtures
    {
        public static McpAccessToken Active(int ownerId) => new()
        {
            OwnerId = ownerId,
            Name = "test",
            DisplayPrefix = "pvzf_mcp_test",
            TokenHash = Guid.NewGuid().ToString("N"),
            Scopes = "tutorial:read",
            ExpiresAt = DateTime.UtcNow.AddDays(30),
        };
    }
}
