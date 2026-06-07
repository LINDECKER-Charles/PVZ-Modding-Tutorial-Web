namespace BoilerplateJWT.Infrastructure.Services.Security.RateLimiting
{
    public interface IRateLimiter
    {
        bool IsAllowed(string key, int limit, TimeSpan window);
    }
}
